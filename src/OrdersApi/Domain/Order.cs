namespace OrdersApi.Domain;

public enum OrderStatus
{
    Pending,
    Paid,
    Cancelled
}

public sealed record Order(
    Guid Id,
    string CustomerName,
    decimal Total,
    OrderStatus Status,
    DateTimeOffset CreatedAt);

/// <summary>Payload to create a new order.</summary>
/// <param name="CustomerName">Customer full name. Required.</param>
/// <param name="Total">Order total. Must be greater than zero.</param>
public sealed record CreateOrderRequest(string CustomerName, decimal Total);
