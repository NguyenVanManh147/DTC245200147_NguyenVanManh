using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tracking.Contracts;
using Tracking.Grpc;

internal static class Chapter45Checks
{
    public static async Task Run(HttpClient http, string dataAddress, string root, string configuration, string artifacts,
        Action<bool, string> check, Func<Task> stopData, Func<Task> startData)
    {
        using var channel = GrpcChannel.ForAddress(dataAddress);
        var grpc = new TrackingData.TrackingDataClient(channel);
        var correlation = Guid.NewGuid().ToString();
        var input = new CreateRequest { Sender = "Người gửi gRPC", Recipient = "Người nhận", Location = "Hà Nội", IdempotencyKey = "grpc-create", CorrelationId = correlation };
        var created = await grpc.CreateShipmentAsync(input, deadline: DateTime.UtcNow.AddSeconds(5));
        var code = created.Shipment.TrackingCode;
        check(created.Shipment.Status == ShipmentState.Created && created.Event.Version == 1, "gRPC unary tạo bưu gửi và sự kiện Created");
        check(created.Event.CorrelationId == correlation && created.Event.OccurredAt.ToDateTimeOffset().Offset == TimeSpan.Zero && !created.Event.HasNote,
            "Protobuf giữ CorrelationId, thời gian UTC và note null");
        var replay = await grpc.CreateShipmentAsync(input);
        check(replay.Event.EventId == created.Event.EventId && replay.Shipment.TrackingCode == code, "gRPC Idempotency-Key giữ nguyên mã và EventId");
        var rest = (await http.GetFromJsonAsync<Shipment>($"/shipments/{code}", WireJson.Options))!;
        check(rest == created.Shipment.ToModel(), "REST đọc đúng dữ liệu tạo qua gRPC, DTO không đổi");
        await ExpectRpc(() => grpc.GetShipmentAsync(new TrackingRequest { TrackingCode = "UNKNOWN" }).ResponseAsync, StatusCode.NotFound, "gRPC mã không tồn tại trả NotFound", check);
        await ExpectRpc(() => grpc.CreateShipmentAsync(new CreateRequest()).ResponseAsync, StatusCode.InvalidArgument, "gRPC dữ liệu rỗng trả InvalidArgument", check);
        await ExpectRpc(() => grpc.AddEventAsync(new EventRequest { TrackingCode = code, Status = (ShipmentState)999, Location = "Huế" }).ResponseAsync,
            StatusCode.InvalidArgument, "gRPC từ chối giá trị enum không xác định", check);
        await ExpectRpc(() => grpc.AddEventAsync(new EventRequest { TrackingCode = code, Status = ShipmentState.Delivered, Location = "Huế" }).ResponseAsync,
            StatusCode.FailedPrecondition, "gRPC chuyển trạng thái trái quy tắc trả FailedPrecondition", check);
        input.Recipient = "Khác";
        await ExpectRpc(() => grpc.CreateShipmentAsync(input).ResponseAsync, StatusCode.FailedPrecondition, "gRPC khóa trùng khác nội dung trả xung đột", check);

        using (var update = await http.PostAsJsonAsync($"/shipments/{code}/events", new AddShipmentEvent(ShipmentStatus.InTransit, "Huế", "Đang vận chuyển"), WireJson.Options))
            check(update.StatusCode == HttpStatusCode.Created, "REST ghi sự kiện qua dịch vụ gRPC");
        var history = await grpc.GetHistoryAsync(new TrackingRequest { TrackingCode = code });
        var streamed = new List<ShipmentEventMessage>();
        using (var stream = grpc.StreamHistory(new TrackingRequest { TrackingCode = code }, deadline: DateTime.UtcNow.AddSeconds(5)))
            await foreach (var evt in stream.ResponseStream.ReadAllAsync()) streamed.Add(evt);
        check(history.Events.Count == 2 && streamed.SequenceEqual(history.Events), "Server streaming trả snapshot đầy đủ theo version, giống unary history");
        await ExpectRpc(async () =>
        {
            using var stream = grpc.StreamHistory(new TrackingRequest { TrackingCode = "UNKNOWN" });
            await stream.ResponseStream.MoveNext();
        }, StatusCode.NotFound, "Server streaming mã không tồn tại trả NotFound", check);
        check(history.Events[^1].ToModel().Status == ShipmentStatus.InTransit, "Lỗi gRPC không thêm lịch sử hoặc thay đổi trạng thái");

        const string compact = "query Compact($code: String!) { shipment(trackingCode: $code) { trackingCode status } }";
        using (var result = await Query(http, compact, new { code }))
        {
            var item = result.RootElement.GetProperty("data").GetProperty("shipment");
            check(item.EnumerateObject().Select(x => x.Name).Order().SequenceEqual(new[] { "status", "trackingCode" }), "GraphQL chỉ trả đúng các field được chọn");
            check(item.GetProperty("trackingCode").GetString() == code && item.GetProperty("status").GetString() == "IN_TRANSIT", "GraphQL variables trả đúng mã và enum từ dữ liệu thật");
        }
        const string details = """
            query Details($code: String!) {
              parcel: shipment(trackingCode: $code) {
                ...Summary
                history { eventId version status location note occurredAt correlationId }
                sender @skip(if: true)
              }
            }
            fragment Summary on Shipment { trackingCode location status }
            """;
        using (var result = await Query(http, "query($code: String!) { shipment(trackingCode: $code) { trackingCode status version } }", new { code }))
            check(result.RootElement.GetProperty("data").GetProperty("shipment").GetProperty("version").GetInt64() == 2,
                "GraphQL cho khách mở rộng tập trường với version của bưu gửi");
        using (var result = await Query(http, details, new { code }))
        {
            var item = result.RootElement.GetProperty("data").GetProperty("parcel");
            check(item.GetProperty("history").GetArrayLength() == 2 && item.GetProperty("location").GetString() == "Huế", "GraphQL lấy trạng thái và history lồng trong một HTTP request");
            check(item.GetProperty("history")[0].GetProperty("eventId").GetString() == created.Event.EventId && !item.TryGetProperty("sender", out _), "GraphQL hỗ trợ alias, fragment và directive skip");
        }
        using (var result = await Query(http, compact, new { code = "UNKNOWN" }))
            check(result.RootElement.GetProperty("data").GetProperty("shipment").ValueKind == JsonValueKind.Null && !result.RootElement.TryGetProperty("errors", out _), "GraphQL mã không tồn tại trả shipment null");
        foreach (var invalid in new[] { "{ shipment(trackingCode: \"x\") { secret } }", "query {", "query($code: Int!) { shipment(trackingCode: $code) { status } }" })
        {
            using var result = await Query(http, invalid, new { code = 123 }, expectErrors: true);
            check(result.RootElement.GetProperty("errors").GetArrayLength() > 0, "GraphQL từ chối field/cú pháp/kiểu biến sai");
        }
        using (var result = await Query(http, "query First { __typename } query Second { shipment(trackingCode: \"" + code + "\") { trackingCode } }", operationName: "Second"))
            check(result.RootElement.GetProperty("data").GetProperty("shipment").GetProperty("trackingCode").GetString() == code, "GraphQL chọn đúng operationName trong tài liệu nhiều query");
        using (var result = await Query(http, "{ __type(name: \"Shipment\") { fields { name } } }"))
            check(result.RootElement.GetProperty("data").GetProperty("__type").GetProperty("fields").EnumerateArray().Any(x => x.GetProperty("name").GetString() == "history"), "GraphQL schema công bố quan hệ shipment.history");

        await using (var customer = new ClientProcess(root, configuration, "Customer.Client", http.BaseAddress!.ToString()))
        {
            await customer.Input("6", code, "6", "UNKNOWN", "0");
            check(await customer.Exit() == 0 && customer.Has("[GraphQL]") && customer.Has("IN_TRANSIT") && customer.Has("Không tìm thấy bưu gửi."), "Menu Customer tra cứu tổng hợp GraphQL và xử lý mã không tồn tại");
        }
        await using (var customer = new ClientProcess(root, configuration, "Customer.Client", http.BaseAddress!.ToString(), "--graphql", code))
            check(await customer.Exit() == 0 && customer.Has("[GraphQL]") && customer.Has(code), "Customer hỗ trợ CLI --graphql");

        await Chapter5PracticeChecks.Run(http, grpc, dataAddress, root, configuration, artifacts, code, check);

        var received = new ConcurrentQueue<ShipmentEvent>();
        await using var hub = new HubConnectionBuilder().WithUrl(new Uri(http.BaseAddress!, "/hubs/tracking"))
            .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter<ShipmentStatus>())).Build();
        hub.On<ShipmentEvent>("ShipmentUpdated", evt => received.Enqueue(evt));
        await hub.StartAsync();
        await hub.InvokeAsync("Watch", code);
        await stopData();
        using (var live = await http.GetAsync("/health/live")) check(live.IsSuccessStatusCode, "DataService dừng: API vẫn sống");
        using (var ready = await http.GetAsync("/health/ready")) check(ready.StatusCode == HttpStatusCode.ServiceUnavailable, "DataService dừng: readiness trả 503");
        using (var failed = await http.GetAsync($"/shipments/{code}"))
            check(failed.StatusCode == HttpStatusCode.ServiceUnavailable && (await failed.Content.ReadAsStringAsync()).Contains("Tracking.DataService"), "Mất gRPC: REST trả 503 cùng hướng xử lý");
        using (var failed = await http.PostAsJsonAsync("/shipments", new CreateShipment("Không lưu", "Không lưu", "Không lưu")))
            check(failed.StatusCode == HttpStatusCode.ServiceUnavailable, "Mất gRPC: ghi dữ liệu trả 503, không báo thành công giả");
        using (var result = await Query(http, compact, new { code }, expectErrors: true))
            check(result.RootElement.GetProperty("errors")[0].GetProperty("extensions").GetProperty("code").GetString() == "UNAVAILABLE", "Mất gRPC: GraphQL trả errors có mã UNAVAILABLE");
        check(received.IsEmpty && hub.State == HubConnectionState.Connected, "Dữ liệu chưa lưu không phát SignalR, kết nối khách vẫn mở");
        await startData();
        await WaitApiReady(http);
        // Reuse the running API/channel and existing SignalR connection after backend restart.
        using (var update = await http.PostAsJsonAsync($"/shipments/{code}/events", new AddShipmentEvent(ShipmentStatus.AtHub, "Đà Nẵng"), WireJson.Options))
            check(update.IsSuccessStatusCode, "DataService khởi động lại: API tự dùng lại channel và ghi tiếp");
        await WaitFor(() => !received.IsEmpty);
        check(received.Single().Version == 3 && received.Single().Location == "Đà Nẵng", "Sau restart backend, khách đang nối nhận đúng SignalR mới");
        var persisted = await grpc.GetHistoryAsync(new TrackingRequest { TrackingCode = code });
        check(persisted.Events.Count == 3 && persisted.Events[0].EventId == created.Event.EventId, "Restart DataService giữ SQLite và lịch sử, không thêm dữ liệu khi mất kết nối");
        await hub.StopAsync();

        await stopData();
        await using (var slow = await StartSlowService(dataAddress))
        {
            await WaitApiReady(http);
            using var slowChannel = GrpcChannel.ForAddress(dataAddress);
            var slowClient = new TrackingData.TrackingDataClient(slowChannel);
            await ExpectRpc(() => slowClient.GetShipmentAsync(new TrackingRequest(), deadline: DateTime.UtcNow.AddMilliseconds(200)).ResponseAsync,
                StatusCode.DeadlineExceeded, "gRPC deadline chấm dứt lời gọi tới server chậm", check);
            using (var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(200)))
                await ExpectRpc(() => slowClient.GetShipmentAsync(new TrackingRequest(), cancellationToken: cancel.Token).ResponseAsync,
                    StatusCode.Cancelled, "gRPC hỗ trợ client chủ động hủy lời gọi", check);
            await WaitFor(() => SlowTrackingData.Cancelled >= 2);
            check(true, "Server nhận CancellationToken khi deadline hoặc client hủy");
            using (var timeout = await http.GetAsync($"/shipments/{code}"))
                check(timeout.StatusCode == HttpStatusCode.GatewayTimeout, "REST ánh xạ gRPC DeadlineExceeded thành HTTP 504");
            using (var result = await Query(http, compact, new { code }, expectErrors: true))
                check(result.RootElement.GetProperty("errors")[0].GetProperty("extensions").GetProperty("code").GetString() == "DEADLINEEXCEEDED", "GraphQL báo lỗi deadline có cấu trúc");
            await slow.StopAsync();
        }
        await startData();
        await WaitApiReady(http);
        using (var ready = await http.GetAsync("/health/ready")) check(ready.IsSuccessStatusCode, "Hệ thống phục hồi readiness sau lỗi và timeout");
    }

    private static async Task<JsonDocument> Query(HttpClient http, string query, object? variables = null, bool expectErrors = false, string? operationName = null)
    {
        using var response = await http.PostAsJsonAsync("/graphql", new { query, variables, operationName });
        var body = await response.Content.ReadAsStringAsync();
        var result = JsonDocument.Parse(body);
        if (!expectErrors && (!response.IsSuccessStatusCode || result.RootElement.TryGetProperty("errors", out _)))
        { result.Dispose(); throw new InvalidOperationException("GraphQL failed: " + body); }
        return result;
    }

    private static async Task ExpectRpc(Func<Task> action, StatusCode expected, string label, Action<bool, string> check)
    {
        try { await action(); throw new InvalidOperationException("Thiếu RpcException: " + label); }
        catch (RpcException ex) { check(ex.StatusCode == expected, label); }
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!condition()) await Task.Delay(25, timeout.Token);
    }

    private static async Task WaitApiReady(HttpClient http)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (true)
        {
            using var response = await http.GetAsync("/health/ready", timeout.Token);
            if (response.IsSuccessStatusCode) return;
            await Task.Delay(100, timeout.Token);
        }
    }

    private static async Task<WebApplication> StartSlowService(string address)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(address).ConfigureKestrel(o => o.ConfigureEndpointDefaults(e => e.Protocols = HttpProtocols.Http2));
        builder.Services.AddGrpc();
        var app = builder.Build();
        app.MapGrpcService<SlowTrackingData>();
        await app.StartAsync();
        return app;
    }
}

// A separate test server to exercise real HTTP/2 deadlines; no test switches in production code.
public sealed class SlowTrackingData : TrackingData.TrackingDataBase
{
    public static int Cancelled;
    public override Task<Empty> Ready(Empty request, ServerCallContext context) => Task.FromResult(new Empty());
    public override async Task<ShipmentMessage> GetShipment(TrackingRequest request, ServerCallContext context)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(20), context.CancellationToken); return new ShipmentMessage(); }
        catch (OperationCanceledException) { Interlocked.Increment(ref Cancelled); throw; }
    }
}
