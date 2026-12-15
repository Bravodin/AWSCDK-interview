using OrdersApi.Data;
using OrdersApi.Domain;

namespace OrdersApi.Tests;

public class InMemoryOrderRepositoryTests
{
    private readonly InMemoryOrderRepository _sut = new();

    [Fact]
    public async Task Add_then_get_returns_the_same_order()
    {
        var order = NewOrder();
        await _sut.AddAsync(order);

        Assert.Equal(order, await _sut.GetAsync(order.Id));
    }

    [Fact]
    public async Task Add_duplicate_id_throws()
    {
        var order = NewOrder();
        await _sut.AddAsync(order);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.AddAsync(order));
    }

    [Fact]
    public async Task List_returns_orders_sorted_by_creation_date()
    {
        var newer = NewOrder(DateTimeOffset.UtcNow);
        var older = NewOrder(DateTimeOffset.UtcNow.AddMinutes(-5));
        await _sut.AddAsync(newer);
        await _sut.AddAsync(older);

        var list = await _sut.ListAsync();

        Assert.Equal([older.Id, newer.Id], list.Select(o => o.Id));
    }

    [Fact]
    public async Task Update_existing_order_replaces_it()
    {
        var order = NewOrder();
        await _sut.AddAsync(order);

        var updated = await _sut.UpdateAsync(order with { Status = OrderStatus.Paid });

        Assert.True(updated);
        Assert.Equal(OrderStatus.Paid, (await _sut.GetAsync(order.Id))!.Status);
    }

    [Fact]
    public async Task Update_missing_order_returns_false()
    {
        Assert.False(await _sut.UpdateAsync(NewOrder()));
    }

    [Fact]
    public async Task Clear_removes_all_orders_and_returns_count()
    {
        await _sut.AddAsync(NewOrder());
        await _sut.AddAsync(NewOrder());

        var removed = await _sut.ClearAsync();

        Assert.Equal(2, removed);
        Assert.Empty(await _sut.ListAsync());
    }

    [Fact]
    public async Task Get_missing_order_returns_null()
    {
        Assert.Null(await _sut.GetAsync(Guid.NewGuid()));
    }

    private static Order NewOrder(DateTimeOffset? createdAt = null) =>
        new(Guid.NewGuid(), "Ana", 10m, OrderStatus.Pending, createdAt ?? DateTimeOffset.UtcNow);
}
