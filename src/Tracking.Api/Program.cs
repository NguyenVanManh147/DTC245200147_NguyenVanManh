using Tracking.Contracts;
using Tracking.Api;
using Microsoft.AspNetCore.SignalR;
using Grpc.Core;
using Grpc.Net.Client;
using Tracking.Grpc;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(o => { o.IncludeScopes = true; o.TimestampFormat = "HH:mm:ss "; });
builder.Services.AddSingleton(_ => GrpcChannel.ForAddress(builder.Configuration["DataService:Address"] ?? "http://localhost:5101"));
builder.Services.AddSingleton(provider => new TrackingData.TrackingDataClient(provider.GetRequiredService<GrpcChannel>()));
builder.Services.AddSingleton<TrackingGateway>();
builder.Services.AddGraphQLServer()
    .DisableIntrospection(false)
    .AddQueryType<TrackingQuery>()
    .AddType<ShipmentGraphType>()
    .AddErrorFilter<TrackingQueryErrors>()
    .ModifyRequestOptions(options => options.IncludeExceptionDetails = false)
    .AddMaxExecutionDepthRule(8);
builder.Services.AddSignalR().AddJsonProtocol(o =>
    o.PayloadSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter<ShipmentStatus>(allowIntegerValues: false)));
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter<ShipmentStatus>(allowIntegerValues: false)));
var app = builder.Build();
app.Use(async (context, next) =>
{
    var supplied = context.Request.Headers["X-Correlation-ID"].ToString();
    var correlation = Guid.TryParse(supplied, out var id) ? id.ToString() : Guid.NewGuid().ToString();
    context.TraceIdentifier = correlation;
    context.Response.Headers["X-Correlation-ID"] = correlation;
    using var scope = app.Logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlation });
    try { await next(context); }
    catch (RpcException ex) when (!context.RequestAborted.IsCancellationRequested)
    {
        app.Logger.LogWarning("gRPC failed: {StatusCode}, correlation {CorrelationId}", ex.StatusCode, correlation);
        await Results.Problem(statusCode: RpcErrors.HttpStatus(ex), detail: RpcErrors.Detail(ex)).ExecuteAsync(context);
    }
});
app.MapGet("/", () => Results.Ok(new { name = "Đề 08 — Hệ thống theo dõi bưu gửi", chapters = "01–05", hub = "/hubs/tracking", graphql = "/graphql" }));
app.MapHub<TrackingHub>("/hubs/tracking");
app.MapGraphQL("/graphql");
app.MapGet("/health/live", () => Results.Ok(new { status = "healthy" }));
app.MapGet("/health/ready", async (TrackingGateway gateway, CancellationToken ct) =>
{
    try { await gateway.Ready(ct); return Results.Ok(new { status = "ready" }); }
    catch (RpcException) { return Results.StatusCode(503); }
});
app.MapPost("/shipments", async (CreateShipment request, TrackingGateway gateway, HttpContext context, IHubContext<TrackingHub> hub) =>
{
    var reply = await gateway.Create(request, context.Request.Headers["Idempotency-Key"].FirstOrDefault(), context.TraceIdentifier, context.RequestAborted);
    var shipment = reply.Shipment.ToModel();
    app.Logger.LogInformation("Created shipment {TrackingCode}, correlation {CorrelationId}", shipment.TrackingCode, context.TraceIdentifier);
    await Notify(reply.Event.ToModel(), hub);
    return Results.Created($"/shipments/{shipment.TrackingCode}", shipment);
});
app.MapGet("/shipments/{trackingCode}", async (string trackingCode, TrackingGateway gateway, CancellationToken ct) =>
    await gateway.Get(trackingCode, ct) is { } shipment ? Results.Ok(shipment) : Results.NotFound(new { error = "Không tìm thấy bưu gửi." }));
app.MapPost("/shipments/{trackingCode}/events", async (string trackingCode, AddShipmentEvent request, TrackingGateway gateway, HttpContext context, IHubContext<TrackingHub> hub) =>
{
    var reply = await gateway.Add(trackingCode, request, context.Request.Headers["Idempotency-Key"].FirstOrDefault(), context.TraceIdentifier, context.RequestAborted);
    var shipment = reply.Shipment.ToModel();
    app.Logger.LogInformation("Updated shipment {TrackingCode} to {Status}, version {Version}", trackingCode, shipment.Status, shipment.Version);
    await Notify(reply.Event.ToModel(), hub);
    return Results.Created($"/shipments/{trackingCode}/history", shipment);
});
app.MapGet("/shipments/{trackingCode}/history", async (string trackingCode, TrackingGateway gateway, CancellationToken ct) => Results.Ok(await gateway.History(trackingCode, ct)));
app.Run();

async Task Notify(ShipmentEvent evt, IHubContext<TrackingHub> hub)
{
    // Chỉ phát sau khi transaction đã commit. REST history là nguồn khôi phục nếu client offline.
    try
    {
        await hub.Clients.Group(TrackingHub.GroupName(evt.TrackingCode)).SendAsync("ShipmentUpdated", evt);
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Không đẩy được thông báo {TrackingCode} v{Version}; dữ liệu đã lưu, client có thể đọc lịch sử",
            evt.TrackingCode, evt.Version);
    }
}
