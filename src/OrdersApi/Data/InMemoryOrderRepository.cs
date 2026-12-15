using System.Collections.Concurrent;
using OrdersApi.Domain;

namespace OrdersApi.Data;

/// <summary>
/// Thread-safe in-memory store. Good for local runs and tests; in Lambda each
/// execution environment has its own copy, so data is not shared or durable.
/// Phase 5 replaces it with DynamoDB behind the same interface.
/// </summary>
public sealed class InMemoryOrderRepository : IOrderRepository
{
    private readonly ConcurrentDictionary<Guid, Order> _orders = new();

    public Task<IReadOnlyList<Order>> ListAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Order>>(
            _orders.Values.OrderBy(o => o.CreatedAt).ToList());

    public Task<Order?> GetAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(_orders.TryGetValue(id, out var order) ? order : null);

    public Task AddAsync(Order order, CancellationToken ct = default)
    {
        if (!_orders.TryAdd(order.Id, order))
            throw new InvalidOperationException($"Order {order.Id} already exists.");
        return Task.CompletedTask;
    }

    public Task<bool> UpdateAsync(Order order, CancellationToken ct = default)
    {
        if (!_orders.TryGetValue(order.Id, out var current))
            return Task.FromResult(false);
        return Task.FromResult(_orders.TryUpdate(order.Id, order, current));
    }

    public Task<int> ClearAsync(CancellationToken ct = default)
    {
        var removed = 0;
        foreach (var id in _orders.Keys)
            if (_orders.TryRemove(id, out _))
                removed++;
        return Task.FromResult(removed);
    }
}
