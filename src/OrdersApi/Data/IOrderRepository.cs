using OrdersApi.Domain;

namespace OrdersApi.Data;

public interface IOrderRepository
{
    Task<IReadOnlyList<Order>> ListAsync(CancellationToken ct = default);
    Task<Order?> GetAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Order order, CancellationToken ct = default);
    Task<bool> UpdateAsync(Order order, CancellationToken ct = default);
}
