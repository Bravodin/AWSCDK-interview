using System.Text.Json.Serialization;
using Amazon.Lambda.AspNetCoreServer.Hosting;
using OrdersApi.Data;
using OrdersApi.Endpoints;
using OrdersApi.Services;

var builder = WebApplication.CreateBuilder(args);

// When running inside Lambda, this swaps Kestrel for the Lambda runtime and
// translates API Gateway HTTP API (payload v2) events into HttpContext.
// Locally it's a no-op, so `dotnet run` still starts Kestrel.
builder.Services.AddAWSLambdaHosting(LambdaEventSource.HttpApi);

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IOrderRepository, InMemoryOrderRepository>();
builder.Services.AddScoped<OrderService>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o => o.SwaggerDoc("v1", new() { Title = "Orders API", Version = "v1" }));
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();

// Swagger is exposed in every environment on purpose: this is a lab.
// In a real service, gate it by environment or put it behind auth.
app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/health", () => TypedResults.Ok(new { status = "healthy" }))
    .WithTags("Health")
    .WithSummary("Liveness check");

app.MapOrderEndpoints();

app.Run();

// Makes Program visible to WebApplicationFactory in the integration tests.
public partial class Program;
