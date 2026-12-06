using System.Diagnostics;
using System.Net.Http.Json;
using FTELMarket.Infrastructure;
using FTELMarket.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace FTELMarket.Services;

public class FlakyService(
    HttpClient client,
    FtelMarketDbContext dbContext,
    ILogger<FlakyService> logger)
{
    public Uri? GetBaseAddress() => client.BaseAddress;

    // 1. Récupération paginée générique depuis flaky-api
    private async Task<List<T>> FetchAllPagesAsync<T>(string endpoint, CancellationToken ct)
    {
        var allItems = new List<T>();
        int page = 1;
        const int pageSize = 500;
        int total;

        do
        {
            var url = $"{endpoint}?page={page}&pageSize={pageSize}";
            logger.LogInformation("Appel API externe : {Url}", url);

            var response = await client.GetFromJsonAsync<PagedResponse<T>>(url, ct)
                ?? throw new InvalidOperationException($"Réponse vide reçue depuis {url}");

            allItems.AddRange(response.Items);
            total = response.Total;
            page++;
        }
        while (allItems.Count < total);

        return allItems;
    }

    // 2. Section IV : Synchronisation des clients (Création / Mise à jour / Suppression)
    public async Task<SyncReport> SyncCustomersAsync(CancellationToken ct = default)
    {
        var externalCustomers = await FetchAllPagesAsync<ExternalCustomerDto>("/api/customers", ct);

        var sw = Stopwatch.StartNew();

        var existingCustomers = await dbContext.Customers.ToDictionaryAsync(c => c.Id, ct);
        var externalIds = externalCustomers.Select(c => c.Id).ToHashSet();

        int created = 0, updated = 0, deleted = 0;
        var now = DateTimeOffset.UtcNow;

        foreach (var ext in externalCustomers)
        {
            if (existingCustomers.TryGetValue(ext.Id, out var local))
            {
                if (local.FirstName != ext.FirstName ||
                    local.LastName != ext.LastName ||
                    local.Email != ext.Email ||
                    local.City != ext.City)
                {
                    local.FirstName = ext.FirstName;
                    local.LastName = ext.LastName;
                    local.Email = ext.Email;
                    local.City = ext.City;
                    local.UpdatedAt = now;
                    updated++;
                }
            }
            else
            {
                dbContext.Customers.Add(new Customer
                {
                    Id = ext.Id,
                    FirstName = ext.FirstName,
                    LastName = ext.LastName,
                    Email = ext.Email,
                    City = ext.City,
                    UpdatedAt = now
                });
                created++;
            }
        }

        // Suppression des clients locaux qui n'existent plus dans l'API externe
        var toDelete = existingCustomers.Values
            .Where(c => !externalIds.Contains(c.Id))
            .ToList();

        if (toDelete.Count > 0)
        {
            dbContext.Customers.RemoveRange(toDelete);
            deleted = toDelete.Count;
        }

        await dbContext.SaveChangesAsync(ct);
        sw.Stop();

        logger.LogInformation(
            "Sync Clients terminée en {ElapsedMs} ms : {Created} créés, {Updated} mis à jour, {Deleted} supprimés.",
            sw.ElapsedMilliseconds, created, updated, deleted);

        return new SyncReport("Customers", externalCustomers.Count, created, updated, deleted, sw.ElapsedMilliseconds);
    }

    // 3. Section V : Synchronisation des produits
    public async Task<SyncReport> SyncProductsAsync(CancellationToken ct = default)
    {
        var externalProducts = await FetchAllPagesAsync<ExternalProductDto>("/api/products", ct);

        var sw = Stopwatch.StartNew();

        // Dictionnaire des catégories existantes (insensible à la casse)
        var categoriesByName = await dbContext.Categories
            .ToDictionaryAsync(c => c.Name, StringComparer.OrdinalIgnoreCase, ct);

        // Créer automatiquement les catégories inconnues venant de l'API externe
        var missingCategoryNames = externalProducts
            .Select(p => p.Category.Trim())
            .Where(name => !string.IsNullOrEmpty(name) && !categoriesByName.ContainsKey(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (missingCategoryNames.Count > 0)
        {
            foreach (var catName in missingCategoryNames)
            {
                var newCat = new Category { Name = catName };
                dbContext.Categories.Add(newCat);
                categoriesByName[catName] = newCat;
            }
            await dbContext.SaveChangesAsync(ct);
        }

        // Indexer les produits synchronisés existants par ExternalId
        var existingProducts = await dbContext.Products
            .Where(p => p.ExternalId != null)
            .ToDictionaryAsync(p => p.ExternalId!.Value, ct);

        var externalIds = externalProducts.Select(p => p.Id).ToHashSet();
        int created = 0, updated = 0, deleted = 0;
        var now = DateTimeOffset.UtcNow;

        foreach (var ext in externalProducts)
        {
            var catId = categoriesByName[ext.Category.Trim()].Id;

            if (existingProducts.TryGetValue(ext.Id, out var local))
            {
                if (local.Reference != ext.Reference ||
                    local.Name != ext.Name ||
                    local.Price != ext.Price ||
                    local.Stock != ext.Stock ||
                    local.CategoryId != catId)
                {
                    local.Reference = ext.Reference;
                    local.Name = ext.Name;
                    local.Price = ext.Price;
                    local.Stock = ext.Stock;
                    local.CategoryId = catId;
                    local.UpdatedAt = now;
                    updated++;
                }
            }
            else
            {
                dbContext.Products.Add(new Product
                {
                    ExternalId = ext.Id,
                    Reference = ext.Reference,
                    Name = ext.Name,
                    Price = ext.Price,
                    Stock = ext.Stock,
                    CategoryId = catId,
                    CreatedAt = now.UtcDateTime,
                    UpdatedAt = now
                });
                created++;
            }
        }

        // Supprimer uniquement les produits synchronisés absents de l'API externe (sans toucher aux créations manuelles du TP1)
        var toDelete = existingProducts.Values
            .Where(p => !externalIds.Contains(p.ExternalId!.Value))
            .ToList();

        if (toDelete.Count > 0)
        {
            dbContext.Products.RemoveRange(toDelete);
            deleted = toDelete.Count;
        }

        await dbContext.SaveChangesAsync(ct);
        sw.Stop();

        logger.LogInformation(
            "Sync Produits terminée en {ElapsedMs} ms : {Created} créés, {Updated} mis à jour, {Deleted} supprimés.",
            sw.ElapsedMilliseconds, created, updated, deleted);

        return new SyncReport("Products", externalProducts.Count, created, updated, deleted, sw.ElapsedMilliseconds);
    }

    // 4. Section VI : Synchronisation optimisée des commandes (Dictionnaires + FK + chronométrage hors API)
    public async Task<SyncReport> SyncOrdersAsync(CancellationToken ct = default)
    {
        var externalOrders = await FetchAllPagesAsync<ExternalOrderDto>("/api/orders", ct);

        // Mesure du temps hors appel HTTP (consigne VI.1)
        var sw = Stopwatch.StartNew();

        // Optimisation VII.C : dictionnaires en mémoire + clés étrangères uniquement (pas d'entités complètes chargées)
        var validCustomerIds = (await dbContext.Customers
            .AsNoTracking()
            .Select(c => c.Id)
            .ToListAsync(ct))
            .ToHashSet();

        var productIdByExternalId = await dbContext.Products
            .AsNoTracking()
            .Where(p => p.ExternalId != null)
            .ToDictionaryAsync(p => p.ExternalId!.Value, p => p.Id, ct);

        var existingOrders = await dbContext.Orders
            .Include(o => o.Lines)
            .ToDictionaryAsync(o => o.Id, ct);

        var externalIds = externalOrders.Select(o => o.Id).ToHashSet();
        int created = 0, updated = 0, deleted = 0;
        var now = DateTimeOffset.UtcNow;

        foreach (var ext in externalOrders)
        {
            if (!validCustomerIds.Contains(ext.CustomerId))
            {
                logger.LogWarning("Commande {OrderNumber} ignorée : client {CustomerId} introuvable.", ext.OrderNumber, ext.CustomerId);
                continue;
            }

            if (existingOrders.TryGetValue(ext.Id, out var local))
            {
                if (local.Status != ext.Status || local.OrderNumber != ext.OrderNumber)
                {
                    local.Status = ext.Status;
                    local.OrderNumber = ext.OrderNumber;
                    local.UpdatedAt = now;
                    updated++;
                }
            }
            else
            {
                var order = new Order
                {
                    Id = ext.Id,
                    OrderNumber = ext.OrderNumber,
                    CustomerId = ext.CustomerId,
                    CreatedAt = ext.CreatedAt.ToUniversalTime(),
                    Status = ext.Status,
                    UpdatedAt = now,
                    Lines = ext.Lines.Select(line => new OrderLine
                    {
                        ProductExternalId = line.ProductId,
                        ProductId = productIdByExternalId.TryGetValue(line.ProductId, out var localProdId) ? localProdId : null,
                        ProductReference = line.ProductReference,
                        Quantity = line.Quantity,
                        UnitPrice = line.UnitPrice
                    }).ToList()
                };

                dbContext.Orders.Add(order);
                created++;
            }
        }

        var toDelete = existingOrders.Values
            .Where(o => !externalIds.Contains(o.Id))
            .ToList();

        if (toDelete.Count > 0)
        {
            dbContext.Orders.RemoveRange(toDelete);
            deleted = toDelete.Count;
        }

        await dbContext.SaveChangesAsync(ct);
        sw.Stop();

        logger.LogInformation(
            "Sync Commandes terminée en {ElapsedMs} ms (hors API) : {Created} créées, {Updated} mises à jour, {Deleted} supprimées.",
            sw.ElapsedMilliseconds, created, updated, deleted);

        return new SyncReport("Orders", externalOrders.Count, created, updated, deleted, sw.ElapsedMilliseconds);
    }
}

public record PagedResponse<T>(int Page, int PageSize, int Total, List<T> Items);

public record ExternalCustomerDto(Guid Id, string FirstName, string LastName, string Email, string City);

public record ExternalProductDto(Guid Id, string Reference, string Name, string Category, decimal Price, int Stock);

public record ExternalOrderDto(Guid Id, string OrderNumber, Guid CustomerId, DateTimeOffset CreatedAt, string Status, List<ExternalOrderLineDto> Lines);

public record ExternalOrderLineDto(Guid ProductId, string ProductReference, int Quantity, decimal UnitPrice);

public record SyncReport(string Entity, int FetchedFromApi, int Created, int Updated, int Deleted, long DbDurationMs);