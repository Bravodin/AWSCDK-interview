using NSubstitute;
using OrdersApi.Data;
using OrdersApi.Domain;
using OrdersApi.Services;

namespace OrdersApi.Tests;

public class OrderServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 15, 14, 0, 0, TimeSpan.Zero);

    private readonly IOrderRepository _repository = Substitute.For<IOrderRepository>();
    private readonly OrderService _sut;

    public OrderServiceTests() => _sut = new OrderService(_repository, new FixedTimeProvider(Now));

    [Fact]
    public async Task Create_with_valid_request_persists_pending_order()
    {
        var result = await _sut.CreateAsync(new CreateOrderRequest("  Ana Souza ", 150m));

        var ok = Assert.IsType<OrderResult.Ok>(result);
        Assert.Equal("Ana Souza", ok.Order.CustomerName);
        Assert.Equal(150m, ok.Order.Total);
        Assert.Equal(OrderStatus.Pending, ok.Order.Status);
        Assert.Equal(Now, ok.Order.CreatedAt);
        await _repository.Received(1).AddAsync(ok.Order, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("", 10, "customerName")]
    [InlineData("   ", 10, "customerName")]
    [InlineData("Ana", 0, "total")]
    [InlineData("Ana", -5, "total")]
    public async Task Create_with_invalid_request_returns_errors_and_does_not_persist(
        string customer, decimal total, string expectedErrorKey)
    {
        var result = await _sut.CreateAsync(new CreateOrderRequest(customer, total));

        var invalid = Assert.IsType<OrderResult.Invalid>(result);
        Assert.Contains(expectedErrorKey, invalid.Errors.Keys);
        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Cancel_pending_order_sets_status_cancelled()
    {
        var order = NewOrder(OrderStatus.Pending);
        _repository.GetAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _repository.UpdateAsync(Arg.Any<Order>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await _sut.CancelAsync(order.Id);

        var ok = Assert.IsType<OrderResult.Ok>(result);
        Assert.Equal(OrderStatus.Cancelled, ok.Order.Status);
        await _repository.Received(1).UpdateAsync(
            Arg.Is<Order>(o => o.Id == order.Id && o.Status == OrderStatus.Cancelled),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cancel_paid_order_is_rejected()
    {
        var order = NewOrder(OrderStatus.Paid);
        _repository.GetAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var result = await _sut.CancelAsync(order.Id);

        Assert.IsType<OrderResult.Invalid>(result);
        await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Fact]
    public async Task Cancel_unknown_order_returns_not_found()
    {
        _repository.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Order?)null);

        var result = await _sut.CancelAsync(Guid.NewGuid());

        Assert.IsType<OrderResult.NotFound>(result);
    }

    private static Order NewOrder(OrderStatus status) =>
        new(Guid.NewGuid(), "Ana", 10m, status, Now);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
