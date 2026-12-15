using OrdersApi.Domain;
using OrdersApi.Services;

namespace OrdersApi.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/orders").WithTags("Orders");

        group.MapGet("/", async (OrderService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(ct)))
            .WithName("ListOrders")
            .WithSummary("List all orders");

        group.MapGet("/{id:guid}", GetById)
            .WithName("GetOrder")
            .WithSummary("Get an order by id")
            .Produces<Order>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/", Create)
            .WithName("CreateOrder")
            .WithSummary("Create a new order")
            .Produces<Order>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        group.MapPost("/{id:guid}/cancel", Cancel)
            .WithName("CancelOrder")
            .WithSummary("Cancel an order (paid orders cannot be cancelled)")
            .Produces<Order>()
            .Produces(StatusCodes.Status404NotFound)
            .ProducesValidationProblem();

        group.MapDelete("/", async (OrderService service, CancellationToken ct) =>
                TypedResults.Ok(new ClearOrdersResponse(await service.ClearAsync(ct))))
            .WithName("ClearOrders")
            .WithSummary("Delete ALL orders (lab/demo helper)")
            .WithDescription("Removes every order and returns how many were deleted. "
                + "Note: storage is in-memory per Lambda execution environment, so this clears only "
                + "the environment that handles the request. In a real service this would be "
                + "restricted to admins or not exposed at all.");

        return app;
    }

    public sealed record ClearOrdersResponse(int Deleted);

    internal static async Task<IResult> GetById(Guid id, OrderService service, CancellationToken ct) =>
        await service.GetAsync(id, ct) is { } order
            ? TypedResults.Ok(order)
            : TypedResults.NotFound();

    internal static async Task<IResult> Create(CreateOrderRequest request, OrderService service, CancellationToken ct) =>
        await service.CreateAsync(request, ct) switch
        {
            OrderResult.Ok ok => TypedResults.Created($"/orders/{ok.Order.Id}", ok.Order),
            OrderResult.Invalid invalid => TypedResults.ValidationProblem(invalid.Errors),
            _ => TypedResults.Problem()
        };

    internal static async Task<IResult> Cancel(Guid id, OrderService service, CancellationToken ct) =>
        await service.CancelAsync(id, ct) switch
        {
            OrderResult.Ok ok => TypedResults.Ok(ok.Order),
            OrderResult.NotFound => TypedResults.NotFound(),
            OrderResult.Invalid invalid => TypedResults.ValidationProblem(invalid.Errors),
            _ => TypedResults.Problem()
        };
}
