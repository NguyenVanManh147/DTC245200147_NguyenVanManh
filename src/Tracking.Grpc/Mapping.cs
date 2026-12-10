using Google.Protobuf.WellKnownTypes;
using Tracking.Contracts;

namespace Tracking.Grpc;

public static class Mapping
{
    public static ShipmentMessage ToMessage(this Shipment value) => new()
    {
        TrackingCode = value.TrackingCode, Sender = value.Sender, Recipient = value.Recipient,
        Location = value.Location, Status = (ShipmentState)value.Status, Version = value.Version,
        CreatedAt = Timestamp.FromDateTimeOffset(value.CreatedAt), UpdatedAt = Timestamp.FromDateTimeOffset(value.UpdatedAt)
    };

    public static Shipment ToModel(this ShipmentMessage value) => new(value.TrackingCode, value.Sender,
        value.Recipient, value.Location, (ShipmentStatus)value.Status, value.CreatedAt.ToDateTimeOffset(),
        value.UpdatedAt.ToDateTimeOffset(), value.Version);

    public static ShipmentEventMessage ToMessage(this ShipmentEvent value)
    {
        var result = new ShipmentEventMessage
        {
            EventId = value.EventId.ToString(), TrackingCode = value.TrackingCode, Status = (ShipmentState)value.Status,
            Location = value.Location, OccurredAt = Timestamp.FromDateTimeOffset(value.OccurredAt),
            Version = value.Version, CorrelationId = value.CorrelationId
        };
        if (value.Note is not null) result.Note = value.Note;
        return result;
    }

    public static ShipmentEvent ToModel(this ShipmentEventMessage value) => new(Guid.Parse(value.EventId),
        value.TrackingCode, (ShipmentStatus)value.Status, value.Location, value.OccurredAt.ToDateTimeOffset(),
        value.HasNote ? value.Note : null, value.Version, value.CorrelationId);
}
