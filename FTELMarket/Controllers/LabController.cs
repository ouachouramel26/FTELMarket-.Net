using System.Diagnostics;
using EFCore.BulkExtensions;
using FTELMarket.Infrastructure;
using FTELMarket.Infrastructure.Entities;
using FTELMarket.Performance;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FTELMarket.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LabController(FtelMarketDbContext context, LabBench bench) : ControllerBase
{
    [HttpGet("section5")]
    public async Task<IActionResult> RunSection5(CancellationToken cancellationToken)
    {
        await bench.WarmupAsync(cancellationToken);

        await context.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"BenchItems\" RESTART IDENTITY;", cancellationToken);
        var swA = Stopwatch.StartNew();
        for (int i = 0; i < 1_000; i++)
        {
            await context.BenchItems.AddAsync(new BenchItem { Label = $"Item {i}", Value = i }, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }
        swA.Stop();
        bench.Isolate();

        await context.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"BenchItems\" RESTART IDENTITY;", cancellationToken);
        var swB1 = Stopwatch.StartNew();
        for (int i = 0; i < 20_000; i++)
        {
            await context.BenchItems.AddAsync(new BenchItem { Label = $"Item {i}", Value = i }, cancellationToken);
        }
        await context.SaveChangesAsync(cancellationToken);
        swB1.Stop();
        bench.Isolate();

        await context.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"BenchItems\" RESTART IDENTITY;", cancellationToken);
        var itemsB2 = Enumerable.Range(0, 20_000)
            .Select(i => new BenchItem { Label = $"Item {i}", Value = i })
            .ToList();
        var swB2 = Stopwatch.StartNew();
        await context.BenchItems.AddRangeAsync(itemsB2, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        swB2.Stop();
        bench.Isolate();

        await context.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"BenchItems\" RESTART IDENTITY;", cancellationToken);
        var itemsC = Enumerable.Range(0, 20_000)
            .Select(i => new BenchItem { Label = $"Item {i}", Value = i })
            .ToList();
        var swC = Stopwatch.StartNew();
        await context.BulkInsertAsync(itemsC, cancellationToken: cancellationToken);
        swC.Stop();
        bench.Isolate();

        return Ok(new
        {
            a_AddAsync_SaveInLoop_1000_ms = swA.ElapsedMilliseconds,
            b1_AddAsync_Loop_SingleSave_20000_ms = swB1.ElapsedMilliseconds,
            b2_AddRangeAsync_SingleSave_20000_ms = swB2.ElapsedMilliseconds,
            c_BulkInsertAsync_20000_ms = swC.ElapsedMilliseconds
        });
    }

    [HttpGet("section6")]
    public async Task<IActionResult> RunSection6(CancellationToken cancellationToken)
    {
        await bench.WarmupAsync(cancellationToken);

        int countA = 0;
        var run61A = await bench.RunAsync(async () =>
        {
            IEnumerable<Product> productsA = await context.Products.ToListAsync(cancellationToken);
            var expensiveA = productsA.Where(p => p.Price > 1500).ToList();
            countA = expensiveA.Count;
        });

        int countB = 0;
        var run61B = await bench.RunAsync(async () =>
        {
            IQueryable<Product> productsB = context.Products;
            var expensiveB = await productsB.Where(p => p.Price > 1500).ToListAsync(cancellationToken);
            countB = expensiveB.Count;
        });

        int count62Bad = 0;
        var run62Bad = await bench.RunAsync(() =>
        {
            count62Bad = context.Products
                .Where(p => p.Price > 1500)
                .AsEnumerable()
                .Count(p => p.Stock > 0);
            return Task.CompletedTask;
        });

        int count62Good = 0;
        var run62Good = await bench.RunAsync(async () =>
        {
            count62Good = await context.Products
                .Where(p => p.Price > 1500 && p.Stock > 0)
                .CountAsync(cancellationToken);
        });

        var run63Test1 = await bench.RunAsync(() =>
        {
            var test1 = GetAllWithStock();
            return Task.CompletedTask;
        });

        var run63Test2 = await bench.RunAsync(() =>
        {
            var test2 = GetAllWithStock().ToList();
            return Task.CompletedTask;
        });

        var run63Test3 = await bench.RunAsync(() =>
        {
            var test3 = context.Products.AsEnumerable()
                .Where(p => p.Stock > 0)
                .ToList();
            return Task.CompletedTask;
        });

        var run63Test4 = await bench.RunAsync(() =>
        {
            var test4 = context.Products.ToList()
                .Where(p => p.Stock > 0)
                .ToList();
            return Task.CompletedTask;
        });

        string errorQ9;
        try
        {
            var res9 = await context.Products.Where(p => EstEnPromoMethod(p)).ToListAsync(cancellationToken);
            errorQ9 = $"Succès ({res9.Count})";
        }
        catch (Exception ex)
        {
            errorQ9 = $"{ex.GetType().Name}: {ex.Message}";
        }

        string errorQ10;
        try
        {
            var res10 = await context.Products.Where(p => p.EstEnPromo).ToListAsync(cancellationToken);
            errorQ10 = $"Succès ({res10.Count})";
        }
        catch (Exception ex)
        {
            errorQ10 = $"{ex.GetType().Name}: {ex.Message}";
        }

        return Ok(new
        {
            s61_IEnumerable = new { run61A.ElapsedMs, run61A.SqlQueryCount, AllocatedMo = Math.Round(run61A.AllocatedMo, 2), countA, sql = run61A.SqlStatements.FirstOrDefault() },
            s61_IQueryable = new { run61B.ElapsedMs, run61B.SqlQueryCount, AllocatedMo = Math.Round(run61B.AllocatedMo, 2), countB, sql = run61B.SqlStatements.FirstOrDefault() },
            s62_AsEnumerable = new { run62Bad.ElapsedMs, run62Bad.SqlQueryCount, AllocatedMo = Math.Round(run62Bad.AllocatedMo, 2), count62Bad, sql = run62Bad.SqlStatements.FirstOrDefault() },
            s62_PureQueryable = new { run62Good.ElapsedMs, run62Good.SqlQueryCount, AllocatedMo = Math.Round(run62Good.AllocatedMo, 2), count62Good, sql = run62Good.SqlStatements.FirstOrDefault() },
            s63_Test1_Queries = run63Test1.SqlQueryCount,
            s63_Test2_Queries = run63Test2.SqlQueryCount,
            s63_Test3_AsEnumerable = new { run63Test3.ElapsedMs, AllocatedMo = Math.Round(run63Test3.AllocatedMo, 2), sql = run63Test3.SqlStatements.FirstOrDefault() },
            s63_Test4_ToList = new { run63Test4.ElapsedMs, AllocatedMo = Math.Round(run63Test4.AllocatedMo, 2), sql = run63Test4.SqlStatements.FirstOrDefault() },
            q9_Exception = errorQ9,
            q10_Exception = errorQ10
        });
    }

    [HttpGet("section7")]
    public async Task<IActionResult> RunSection7(CancellationToken cancellationToken)
    {
        await bench.WarmupAsync(cancellationToken);

        // 7.1 Lazy loading (200 produits)
        var runLazy = await bench.RunAsync(() =>
        {
            var products = context.Products.Take(200).ToList();
            foreach (var p in products)
            {
                var info = $"{p.Name} | {p.Category?.Name} | {p.Seller?.CompanyName} | {p.Reviews.Count} avis";
            }
            return Task.CompletedTask;
        });

        // 7.2 Eager loading avec Include (200 produits)
        var runEager = await bench.RunAsync(async () =>
        {
            var products = await context.Products
                .Include(p => p.Category)
                .Include(p => p.Seller)
                .Include(p => p.Reviews)
                .Take(200)
                .ToListAsync(cancellationToken);

            foreach (var p in products)
            {
                var info = $"{p.Name} | {p.Category?.Name} | {p.Seller?.CompanyName} | {p.Reviews.Count} avis";
            }
        });

        // 7.3 Explicit loading (1 produit)
        var runExplicit = await bench.RunAsync(async () =>
        {
            var product = await context.Products.FirstAsync(cancellationToken);
            await context.Entry(product).Reference(p => p.Category).LoadAsync(cancellationToken);
            await context.Entry(product).Reference(p => p.Seller).LoadAsync(cancellationToken);
            await context.Entry(product).Collection(p => p.Reviews).LoadAsync(cancellationToken);
        });

        // 7.4 Projection ciblée Select (200 produits)
        var runProjection = await bench.RunAsync(async () =>
        {
            var summaries = await context.Products
                .Take(200)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    SellerName = p.Seller != null ? p.Seller.CompanyName : null,
                    CategoryName = p.Category!.Name,
                    ReviewCount = p.Reviews.Count,
                    AverageRating = p.Reviews.Average(r => (double?)r.Rating) ?? 0
                })
                .ToListAsync(cancellationToken);
        });

        return Ok(new
        {
            s71_LazyLoading = new { runLazy.SqlQueryCount, runLazy.ElapsedMs, runLazy.ColumnsFetched, AllocatedMo = Math.Round(runLazy.AllocatedMo, 2), sampleSql = runLazy.SqlStatements.Take(4) },
            s72_EagerInclude = new { runEager.SqlQueryCount, runEager.ElapsedMs, runEager.ColumnsFetched, AllocatedMo = Math.Round(runEager.AllocatedMo, 2), sql = runEager.SqlStatements.FirstOrDefault() },
            s73_ExplicitLoading_1Product = new { runExplicit.SqlQueryCount, runExplicit.ElapsedMs, runExplicit.ColumnsFetched, AllocatedMo = Math.Round(runExplicit.AllocatedMo, 2), sqls = runExplicit.SqlStatements },
            s74_ProjectionSelect = new { runProjection.SqlQueryCount, runProjection.ElapsedMs, runProjection.ColumnsFetched, AllocatedMo = Math.Round(runProjection.AllocatedMo, 2), sql = runProjection.SqlStatements.FirstOrDefault() }
        });
    }

    [HttpGet("sections8to10")]
    public async Task<IActionResult> RunSections8To10(CancellationToken cancellationToken)
    {
        await bench.WarmupAsync(cancellationToken);

        // SECTION 8 : Single query vs AsSplitQuery sur 10 000 commandes
        int singleOrdersCount = 0;
        var run8Single = await bench.RunAsync(async () =>
        {
            var orders = await context.Orders
                .Include(o => o.Lines)
                    .ThenInclude(l => l.Product)
                        .ThenInclude(p => p!.Reviews)
                .Take(10_000)
                .ToListAsync(cancellationToken);
            singleOrdersCount = orders.Count;
        });

        int splitOrdersCount = 0;
        var run8Split = await bench.RunAsync(async () =>
        {
            var orders = await context.Orders
                .Include(o => o.Lines)
                    .ThenInclude(l => l.Product)
                        .ThenInclude(p => p!.Reviews)
                .AsSplitQuery()
                .Take(10_000)
                .ToListAsync(cancellationToken);
            splitOrdersCount = orders.Count;
        });

        // SECTION 9 : Tracked vs AsNoTracking sur 50 000 produits
        var run9Tracked = await bench.RunAsync(async () =>
        {
            var tracked = await context.Products
                .Take(50_000)
                .ToListAsync(cancellationToken);
        });

        var run9NoTracking = await bench.RunAsync(async () =>
        {
            var untracked = await context.Products
                .AsNoTracking()
                .Take(50_000)
                .ToListAsync(cancellationToken);
        });

        // Vérification expérimentale Q19 & Q20
        var pDetached = await context.Products.AsNoTracking().FirstAsync(cancellationToken);
        pDetached.Name = "TEST_MODIF_NO_TRACKING";
        int q19SavedRows = await context.SaveChangesAsync(cancellationToken);
        bool q20CategoryIsNull = pDetached.Category is null;

        // SECTION 10 : Pagination mauvaise vs bonne (page = 0, pageSize = 20)
        int page = 0, pageSize = 20;
        var run10Bad = await bench.RunAsync(async () =>
        {
            var pageBad = (await context.Products.ToListAsync(cancellationToken))
                .Skip(page * pageSize)
                .Take(pageSize)
                .ToList();
        });

        var run10Good = await bench.RunAsync(async () =>
        {
            var pageGood = await context.Products
                .AsNoTracking()
                .OrderBy(p => p.Id)
                .Skip(page * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);
        });

        return Ok(new
        {
            s8_SingleQuery = new { run8Single.SqlQueryCount, run8Single.ElapsedMs, AllocatedMo = Math.Round(run8Single.AllocatedMo, 2), singleOrdersCount },
            s8_SplitQuery = new { run8Split.SqlQueryCount, run8Split.ElapsedMs, AllocatedMo = Math.Round(run8Split.AllocatedMo, 2), splitOrdersCount },
            s9_Tracked_50k = new { run9Tracked.SqlQueryCount, run9Tracked.ElapsedMs, AllocatedMo = Math.Round(run9Tracked.AllocatedMo, 2) },
            s9_NoTracking_50k = new { run9NoTracking.SqlQueryCount, run9NoTracking.ElapsedMs, AllocatedMo = Math.Round(run9NoTracking.AllocatedMo, 2) },
            q19_SavedRowsWithNoTracking = q19SavedRows,
            q20_LazyNavigationIsNullWithNoTracking = q20CategoryIsNull,
            s10_PageBad = new { run10Bad.SqlQueryCount, run10Bad.ElapsedMs, AllocatedMo = Math.Round(run10Bad.AllocatedMo, 2), sql = run10Bad.SqlStatements.FirstOrDefault() },
            s10_PageGood = new { run10Good.SqlQueryCount, run10Good.ElapsedMs, AllocatedMo = Math.Round(run10Good.AllocatedMo, 2), sql = run10Good.SqlStatements.FirstOrDefault() }
        });
    }

    private IEnumerable<Product> GetAllWithStock() => context.Products.Where(p => p.Stock > 0);
    private static bool EstEnPromoMethod(Product p) => p.Stock < 10;
}