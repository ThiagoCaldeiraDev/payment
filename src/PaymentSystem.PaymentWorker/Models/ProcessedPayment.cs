using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace PaymentSystem.PaymentWorker.Models;

public class ProcessedPayment
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public string EventId { get; set; } = string.Empty;

    public Guid PaymentId { get; set; }

    public string EventType { get; set; } = string.Empty;

    public DateTime ProcessedAt { get; set; }
}
