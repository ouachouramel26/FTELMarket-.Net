namespace FTELMarket.Infrastructure.Entities;

public class OrderLine
{
    public int Id { get; set; }
    public Guid OrderId { get; set; }
    public Order? Order { get; set; }
    public Guid ProductExternalId { get; set; }
    public int? ProductId { get; set; }
    public Product? Product { get; set; }
    public string ProductReference { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}