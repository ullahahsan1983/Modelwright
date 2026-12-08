namespace Modelwright.Samples.Basic.Domain;

public enum OrderStatus { Draft, Confirmed, Shipped, Cancelled }

public abstract class Entity
{
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? InternalNotes { get; set; }
}

public class Customer : Entity
{
    public string Name { get; set; } = "";
    public string? Email { get; set; }
    public string? PasswordHash { get; set; }
}

public class Order : Entity
{
    public string OrderNumber { get; set; } = "";
    public OrderStatus Status { get; set; }
    public DateTime? ShippedAt { get; set; }
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "EUR";
    public Customer? Customer { get; set; }
    public Guid CustomerId { get; set; }
    public List<OrderLine> Lines { get; set; } = [];
    public Dictionary<string, string> Tags { get; set; } = new();
    public byte[]? Signature { get; set; }
}

public class OrderLine
{
    public Guid Id { get; set; }
    public int LineNumber { get; set; }
    public string Sku { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
