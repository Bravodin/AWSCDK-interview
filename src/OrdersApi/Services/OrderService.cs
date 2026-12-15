using OrdersApi.Data;
using OrdersApi.Domain;

namespace OrdersApi.Services;

public abstract record OrderResult
{
    public sealed record Ok(Order Order) : OrderResult;
    public sealed record NotFound : OrderResult;
    public sealed record Invalid(IDictionary<string, string[]> Errors) : OrderResult;
}

public sealed class OrderService(IOrderRepository repository, TimeProvider clock)
{
    public Task<IReadOnlyList<Order>> ListAsync(CancellationToken ct = default) =>
        repository.ListAsync(ct);

    public Task<Order?> GetAsync(Guid id, CancellationToken ct = default) =>
        repository.GetAsync(id, ct);

    public async Task<OrderResult> CreateAsync(CreateOrderRequest request, CancellationToken ct = default)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
            return new OrderResult.Invalid(errors);

        var order = new Order(
            Guid.NewGuid(),
            request.CustomerName.Trim(),
            request.Total,
            OrderStatus.Pending,
            clock.GetUtcNow());

        await repository.AddAsync(order, ct);
        return new OrderResult.Ok(order);
    }

    public async Task<OrderResult> CancelAsync(Guid id, CancellationToken ct = default)
    {
        var order = await repository.GetAsync(id, ct);
        if (order is null)
            return new OrderResult.NotFound();

        if (order.Status == OrderStatus.Paid)
            return new OrderResult.Invalid(new Dictionary<string, string[]>
            {
                ["status"] = ["Paid orders cannot be cancelled."]
            });

        var cancelled = order with { Status = OrderStatus.Cancelled };
        await repository.UpdateAsync(cancelled, ct);
        return new OrderResult.Ok(cancelled);
    }

    public Task<int> ClearAsync(CancellationToken ct = default) =>
        repository.ClearAsync(ct);

    private static Dictionary<string, string[]> Validate(CreateOrderRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.CustomerName))
            errors["customerName"] = ["Customer name is required."];
        if (request.Total <= 0)
            errors["total"] = ["Total must be greater than zero."];
        return errors;
    }
}
