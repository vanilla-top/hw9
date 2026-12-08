public sealed class Customer
{
    public long Id { get; init; }
    public string FullName { get; init; } = "";
    public string Email { get; init; } = "";
    public DateTime CreatedAt { get; init; }
}

public sealed class Product
{
    public long Id { get; init; }
    public string Title { get; init; } = "";
    public decimal Price { get; init; }
    public int Stock { get; init; }
}

public sealed class Order
{
    public long Id { get; init; }
    public long CustomerId { get; init; }
    public DateTime CreatedAt { get; init; }
    public string Status { get; init; } = "";
}

public sealed class OrderItem
{
    public long ProductId { get; init; }
    public string Title { get; init; } = "";
    public int Qty { get; init; }
    public decimal UnitPrice { get; init; }
}

public sealed record OrderWithItems(Order Order, IReadOnlyList<OrderItem> Items);

public sealed class ProductRevenue
{
    public string Title { get; init; } = "";
    public long Units { get; init; }
    public decimal Revenue { get; init; }
}