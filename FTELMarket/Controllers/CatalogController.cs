using System.ComponentModel.DataAnnotations;
using FTELMarket.Infrastructure;
using FTELMarket.Infrastructure.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FTELMarket.Controllers;

[ApiController]
[Route("api")]
public class CatalogController : ControllerBase
{
    private readonly FtelMarketDbContext _dbContext;

    public CatalogController(FtelMarketDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("categories")]
    public async Task<ActionResult<IEnumerable<CategoryResponse>>> GetCategories()
    {
        var categories = await _dbContext.Categories
            .OrderBy(c => c.Id)
            .Select(c => new CategoryResponse
            {
                Id = c.Id,
                Name = c.Name
            })
            .ToListAsync();

        return Ok(categories);
    }

    [HttpGet("products")]
    public async Task<ActionResult<IEnumerable<ProductResponse>>> GetProducts()
    {
        var products = await _dbContext.Products
            .Include(p => p.Category)
            .OrderBy(p => p.Id)
            .Select(p => new ProductResponse
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                Price = p.Price,
                Stock = p.Stock,
                CategoryId = p.CategoryId,
                CreatedAt = p.CreatedAt,
                CategoryName = p.Category.Name
            })
            .ToListAsync();

        return Ok(products);
    }

    [HttpPost("products")]
    public async Task<ActionResult<ProductResponse>> CreateProduct([FromBody] ProductUpsertRequest request)
    {
        var category = await _dbContext.Categories.FindAsync(request.CategoryId);
        if (category is null)
        {
            return BadRequest($"La catégorie {request.CategoryId} n'existe pas.");
        }

        var product = new Product
        {
            Name = request.Name,
            Description = request.Description,
            Price = request.Price,
            Stock = request.Stock,
            CategoryId = category.Id,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _dbContext.Products.Add(product);
        await _dbContext.SaveChangesAsync();

        var response = new ProductResponse
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            Stock = product.Stock,
            CategoryId = category.Id,
            CreatedAt = product.CreatedAt,
            CategoryName = category.Name
        };

        return CreatedAtAction(nameof(GetProducts), new { id = response.Id }, response);
    }

    [HttpPut("products/{id:int}")]
    public async Task<ActionResult<ProductResponse>> UpdateProduct(int id, [FromBody] ProductUpsertRequest request)
    {
        var existingProduct = await _dbContext.Products.FindAsync(id);
        if (existingProduct is null)
        {
            return NotFound();
        }

        var category = await _dbContext.Categories.FindAsync(request.CategoryId);
        if (category is null)
        {
            return BadRequest($"La catégorie {request.CategoryId} n'existe pas.");
        }

        existingProduct.Name = request.Name;
        existingProduct.Description = request.Description;
        existingProduct.Price = request.Price;
        existingProduct.Stock = request.Stock;
        existingProduct.CategoryId = category.Id;

        await _dbContext.SaveChangesAsync();

        var response = new ProductResponse
        {
            Id = existingProduct.Id,
            Name = existingProduct.Name,
            Description = existingProduct.Description,
            Price = existingProduct.Price,
            Stock = existingProduct.Stock,
            CategoryId = category.Id,
            CreatedAt = existingProduct.CreatedAt,
            CategoryName = category.Name
        };

        return Ok(response);
    }

    [HttpDelete("products/{id:int}")]
    public async Task<IActionResult> DeleteProduct(int id)
    {
        var existingProduct = await _dbContext.Products.FindAsync(id);
        if (existingProduct is null)
        {
            return NotFound();
        }

        _dbContext.Products.Remove(existingProduct);
        await _dbContext.SaveChangesAsync();

        return NoContent();
    }
}

public class CategoryResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class ProductResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public int CategoryId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string CategoryName { get; set; } = string.Empty;
}

public class ProductUpsertRequest
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; set; }

    [Range(0.01, 1000000)]
    public decimal Price { get; set; }

    [Range(0, int.MaxValue)]
    public int Stock { get; set; }

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }
}