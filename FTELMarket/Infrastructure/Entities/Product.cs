namespace FTELMarket.Infrastructure.Entities;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    // Clé étrangère et propriété de navigation vers Category
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
}