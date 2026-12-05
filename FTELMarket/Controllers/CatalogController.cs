using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace FTELMarket.Controllers;

[ApiController]
[Route("api")]
public class CatalogController : ControllerBase
{
    private static readonly List<CategoryResponse> Categories =
    [
        new CategoryResponse { Id = 1, Name = "PlayStation 5" },
        new CategoryResponse { Id = 2, Name = "Nintendo Switch" },
        new CategoryResponse { Id = 3, Name = "Xbox Series X" },
        new CategoryResponse { Id = 4, Name = "PC" }
    ];

    private static readonly List<ProductResponse> Products =
    [
        new ProductResponse
        {
            Id = 1,
            Name = "The Last of Us Part II",
            Description = "Boîte et notice, disque sans rayure.",
            Price = 19.9m,
            Stock = 3,
            CategoryId = 1,
            CreatedAt = DateTimeOffset.Parse("2026-09-02T09:15:00Z"),
            CategoryName = "PlayStation 5"
        },
        new ProductResponse
        {
            Id = 2,
            Name = "Gran Turismo 7",
            Description = null,
            Price = 29.9m,
            Stock = 1,
            CategoryId = 1,
            CreatedAt = DateTimeOffset.Parse("2026-09-05T14:30:00Z"),
            CategoryName = "PlayStation 5"
        },
        new ProductResponse
        {
            Id = 3,
            Name = "The Legend of Zelda: Tears of the Kingdom",
            Description = "Cartouche seule.",
            Price = 39.9m,
            Stock = 2,
            CategoryId = 2,
            CreatedAt = DateTimeOffset.Parse("2026-09-08T10:00:00Z"),
            CategoryName = "Nintendo Switch"
        }
    ];

    [HttpGet("categories")]
    public ActionResult<IEnumerable<CategoryResponse>> GetCategories()
    {
        return Ok(Categories);
    }

    [HttpGet("products")]
    public ActionResult<IEnumerable<ProductResponse>> GetProducts()
    {
        return Ok(Products);
    }

    [HttpPost("products")]
    public ActionResult<ProductResponse> CreateProduct([FromBody] ProductUpsertRequest request)
    {
        var category = Categories.FirstOrDefault(c => c.Id == request.CategoryId);
        if (category is null)
        {
            return BadRequest($"La catégorie {request.CategoryId} n'existe pas.");
        }

        var nextId = Products.Count > 0 ? Products.Max(p => p.Id) + 1 : 1;

        var newProduct = new ProductResponse
        {
            Id = nextId,
            Name = request.Name,
            Description = request.Description,
            Price = request.Price,
            Stock = request.Stock,
            CategoryId = category.Id,
            CreatedAt = DateTimeOffset.UtcNow,
            CategoryName = category.Name
        };

        Products.Add(newProduct);

        return CreatedAtAction(nameof(GetProducts), new { id = newProduct.Id }, newProduct);
    }

    [HttpPut("products/{id:int}")]
    public ActionResult<ProductResponse> UpdateProduct(int id, [FromBody] ProductUpsertRequest request)
    {
        var existingProduct = Products.FirstOrDefault(p => p.Id == id);
        if (existingProduct is null)
        {
            return NotFound();
        }

        var category = Categories.FirstOrDefault(c => c.Id == request.CategoryId);
        if (category is null)
        {
            return BadRequest($"La catégorie {request.CategoryId} n'existe pas.");
        }

        existingProduct.Name = request.Name;
        existingProduct.Description = request.Description;
        existingProduct.Price = request.Price;
        existingProduct.Stock = request.Stock;
        existingProduct.CategoryId = category.Id;
        existingProduct.CategoryName = category.Name;

        return Ok(existingProduct);
    }

    [HttpDelete("products/{id:int}")]
    public IActionResult DeleteProduct(int id)
    {
        var existingProduct = Products.FirstOrDefault(p => p.Id == id);
        if (existingProduct is null)
        {
            return NotFound();
        }

        Products.Remove(existingProduct);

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