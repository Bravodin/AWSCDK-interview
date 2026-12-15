using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using OrdersApi.Domain;

namespace OrdersApi.Tests;

/// <summary>
/// In-process HTTP tests: the real pipeline (routing, DI, JSON, validation)
/// without Kestrel or AWS. One factory (and one in-memory store) per test class.
/// </summary>
public class OrderEndpointsTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Health_returns_ok()
    {
        var response = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Create_then_get_round_trips_the_order()
    {
        var created = await _client.PostAsJsonAsync("/orders", new CreateOrderRequest("Ana", 99.9m));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var order = (await created.Content.ReadFromJsonAsync<Order>(Json))!;
        Assert.Equal($"/orders/{order.Id}", created.Headers.Location!.OriginalString);

        var fetched = await _client.GetFromJsonAsync<Order>($"/orders/{order.Id}", Json);
        Assert.Equal(order, fetched);

        var list = await _client.GetFromJsonAsync<List<Order>>("/orders", Json);
        Assert.Contains(list!, o => o.Id == order.Id);
    }

    [Fact]
    public async Task Create_invalid_order_returns_400_problem_details()
    {
        var response = await _client.PostAsJsonAsync("/orders", new CreateOrderRequest("", 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Get_unknown_order_returns_404()
    {
        var response = await _client.GetAsync($"/orders/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Cancel_order_returns_cancelled_status()
    {
        var created = await _client.PostAsJsonAsync("/orders", new CreateOrderRequest("Ana", 10m));
        var order = (await created.Content.ReadFromJsonAsync<Order>(Json))!;

        var response = await _client.PostAsync($"/orders/{order.Id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cancelled = await response.Content.ReadFromJsonAsync<Order>(Json);
        Assert.Equal(OrderStatus.Cancelled, cancelled!.Status);
    }

    [Fact]
    public async Task Cancel_unknown_order_returns_404()
    {
        var response = await _client.PostAsync($"/orders/{Guid.NewGuid()}/cancel", null);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_all_orders_empties_the_list()
    {
        await _client.PostAsJsonAsync("/orders", new CreateOrderRequest("Ana", 10m));

        var response = await _client.DeleteAsync("/orders");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Endpoints.OrderEndpoints.ClearOrdersResponse>(Json);
        Assert.True(body!.Deleted >= 1);
        var list = await _client.GetFromJsonAsync<List<Order>>("/orders", Json);
        Assert.Empty(list!);
    }

    [Fact]
    public async Task Swagger_document_lists_the_orders_endpoints()
    {
        var doc = await _client.GetStringAsync("/swagger/v1/swagger.json");

        Assert.Contains("\"/orders\"", doc);
        Assert.Contains("\"/orders/{id}/cancel\"", doc);
    }
}
