using Grpc.Core;
using Tracking.Contracts;

namespace Tracking.Api;

// Chapter 04: field selection, arguments/variables, nested resolvers. Writes use REST.
public sealed class TrackingQuery
{
    public Task<Shipment?> GetShipment(string trackingCode, [Service] TrackingGateway gateway, CancellationToken ct) =>
        gateway.Get(trackingCode, ct);

    public Task<List<ShipmentEvent>> GetHistory(string trackingCode, [Service] TrackingGateway gateway, CancellationToken ct) =>
        gateway.History(trackingCode, ct);
}

public sealed class ShipmentGraphType : ObjectType<Shipment>
{
    protected override void Configure(IObjectTypeDescriptor<Shipment> descriptor)
    {
        descriptor.Field("history")
            .Type<NonNullType<ListType<NonNullType<ObjectType<ShipmentEvent>>>>>()
            .Resolve(context => context.Service<TrackingGateway>().History(context.Parent<Shipment>().TrackingCode, context.RequestAborted));
    }
}

public sealed class TrackingQueryErrors : IErrorFilter
{
    public IError OnError(IError error) => error.Exception is RpcException rpc
        ? error.WithMessage(RpcErrors.Detail(rpc)).WithCode(rpc.StatusCode.ToString().ToUpperInvariant())
        : error;
}
