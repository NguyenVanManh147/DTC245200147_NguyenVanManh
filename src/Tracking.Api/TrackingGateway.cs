using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Tracking.Contracts;
using Tracking.Grpc;

namespace Tracking.Api;

// API-facing adapter: DTO/JSON outside, generated protobuf client inside.
public sealed class TrackingGateway(TrackingData.TrackingDataClient client, IConfiguration configuration)
{
    private readonly double timeoutSeconds = Math.Clamp(configuration.GetValue("DataService:TimeoutSeconds", 3d), 0.1, 30);
    private DateTime Deadline => DateTime.UtcNow.AddSeconds(timeoutSeconds);

    public async Task Ready(CancellationToken ct) => await client.ReadyAsync(new Empty(), deadline: Deadline, cancellationToken: ct);

    public async Task<Shipment?> Get(string code, CancellationToken ct)
    {
        try { return (await client.GetShipmentAsync(new TrackingRequest { TrackingCode = code }, deadline: Deadline, cancellationToken: ct)).ToModel(); }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound) { return null; }
    }

    public async Task<List<ShipmentEvent>> History(string code, CancellationToken ct) =>
        (await client.GetHistoryAsync(new TrackingRequest { TrackingCode = code }, deadline: Deadline, cancellationToken: ct))
            .Events.Select(Mapping.ToModel).ToList();

    public async Task<MutationReply> Create(CreateShipment input, string? key, string correlationId, CancellationToken ct)
    {
        var request = new CreateRequest { Sender = input.Sender ?? "", Recipient = input.Recipient ?? "", Location = input.Location ?? "", CorrelationId = correlationId };
        if (key is not null) request.IdempotencyKey = key;
        return await client.CreateShipmentAsync(request, deadline: Deadline, cancellationToken: ct);
    }

    public async Task<MutationReply> Add(string code, AddShipmentEvent input, string? key, string correlationId, CancellationToken ct)
    {
        var request = new EventRequest { TrackingCode = code, Status = (ShipmentState)input.Status, Location = input.Location ?? "", CorrelationId = correlationId };
        if (input.Note is not null) request.Note = input.Note;
        if (key is not null) request.IdempotencyKey = key;
        return await client.AddEventAsync(request, deadline: Deadline, cancellationToken: ct);
    }
}

public static class RpcErrors
{
    public static int HttpStatus(RpcException error) => error.StatusCode switch
    {
        StatusCode.InvalidArgument => 400, StatusCode.NotFound => 404,
        StatusCode.FailedPrecondition or StatusCode.AlreadyExists or StatusCode.Aborted => 409,
        StatusCode.Unavailable => 503, StatusCode.DeadlineExceeded => 504,
        StatusCode.Cancelled => 499, _ => 502
    };

    public static string Detail(RpcException error) => error.StatusCode switch
    {
        StatusCode.InvalidArgument or StatusCode.NotFound or StatusCode.FailedPrecondition or StatusCode.AlreadyExists => error.Status.Detail,
        StatusCode.DeadlineExceeded => "Dịch vụ dữ liệu phản hồi quá thời hạn. Tra cứu lại hoặc gửi lại với cùng Idempotency-Key.",
        StatusCode.Unavailable => "Chưa kết nối được dịch vụ dữ liệu. Kiểm tra Tracking.DataService và thử lại.",
        _ => "Không hoàn tất được lời gọi tới dịch vụ dữ liệu."
    };
}
