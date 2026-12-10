using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Tracking.Contracts;
using Tracking.Grpc;

namespace Tracking.DataService;

public sealed class TrackingDataService(ShipmentStore store, ILogger<TrackingDataService> logger) : TrackingData.TrackingDataBase
{
    private T Execute<T>(Func<T> action, string correlationId = "")
    {
        using var scope = logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId });
        try { return action(); }
        catch (DomainException ex)
        {
            var code = ex.Status switch
            {
                400 => StatusCode.InvalidArgument, 404 => StatusCode.NotFound,
                409 => StatusCode.FailedPrecondition, _ => StatusCode.Internal
            };
            logger.LogWarning("Business error {Status}: {Detail}", ex.Status, ex.Message);
            throw new RpcException(new Status(code, ex.Message));
        }
    }

    public override Task<Empty> Ready(Empty request, ServerCallContext context) => Task.FromResult(Execute(() =>
        store.Ready() ? new Empty() : throw new RpcException(new Status(StatusCode.Unavailable, "SQLite chưa sẵn sàng."))));

    public override Task<MutationReply> CreateShipment(CreateRequest request, ServerCallContext context) => Task.FromResult(Execute(() =>
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        var shipment = store.Create(new CreateShipment(request.Sender, request.Recipient, request.Location),
            request.HasIdempotencyKey ? request.IdempotencyKey : null, request.CorrelationId);
        logger.LogInformation("Created/replayed {TrackingCode} v{Version}, correlation {CorrelationId}", shipment.TrackingCode, shipment.Version, request.CorrelationId);
        return Reply(shipment);
    }, request.CorrelationId));

    public override Task<ShipmentMessage> GetShipment(TrackingRequest request, ServerCallContext context) => Task.FromResult(Execute(() =>
        Required(request.TrackingCode).ToMessage()));

    public override Task<MutationReply> AddEvent(EventRequest request, ServerCallContext context) => Task.FromResult(Execute(() =>
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        var shipment = store.Add(request.TrackingCode, new AddShipmentEvent((ShipmentStatus)request.Status,
            request.Location, request.HasNote ? request.Note : null),
            request.HasIdempotencyKey ? request.IdempotencyKey : null, request.CorrelationId);
        logger.LogInformation("Updated/replayed {TrackingCode} v{Version}, correlation {CorrelationId}", shipment.TrackingCode, shipment.Version, request.CorrelationId);
        return Reply(shipment);
    }, request.CorrelationId));

    public override Task<HistoryReply> GetHistory(TrackingRequest request, ServerCallContext context) => Task.FromResult(Execute(() =>
    {
        _ = Required(request.TrackingCode);
        var reply = new HistoryReply();
        reply.Events.AddRange(store.History(request.TrackingCode).Select(Mapping.ToMessage));
        return reply;
    }));

    public override async Task StreamHistory(TrackingRequest request, IServerStreamWriter<ShipmentEventMessage> responseStream, ServerCallContext context)
    {
        var events = Execute(() =>
        {
            _ = Required(request.TrackingCode);
            return store.History(request.TrackingCode);
        });
        foreach (var evt in events)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            await responseStream.WriteAsync(evt.ToMessage(), context.CancellationToken);
        }
    }

    public override async Task WatchShipment(WatchRequest request, IServerStreamWriter<ShipmentEventMessage> responseStream, ServerCallContext context)
    {
        var shipment = Execute(() => Required(request.TrackingCode));
        if (request.AfterVersion < 0 || request.AfterVersion > shipment.Version)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "after_version phải nằm từ 0 đến version hiện tại."));
        var cursor = request.AfterVersion;
        while (true)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            // SQLite is the source of truth. Reading by version also recovers missed events.
            foreach (var evt in store.History(request.TrackingCode, cursor))
            {
                await responseStream.WriteAsync(evt.ToMessage(), context.CancellationToken);
                cursor = evt.Version;
                if (evt.Status == ShipmentStatus.Delivered) return;
            }
            var latest = Required(request.TrackingCode);
            if (latest.Status == ShipmentStatus.Delivered && cursor >= latest.Version) return;
            await Task.Delay(TimeSpan.FromMilliseconds(250), context.CancellationToken);
        }
    }

    private Shipment Required(string code) => store.Get(code) ?? throw new DomainException(404, "Không tìm thấy bưu gửi.");
    private MutationReply Reply(Shipment shipment) => new() { Shipment = shipment.ToMessage(), Event = store.Event(shipment.TrackingCode, shipment.Version).ToMessage() };
}
