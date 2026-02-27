using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace PaymentSystem.PaymentWorker.Models;

public class PaymentRecord
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public Guid PaymentId { get; set; }

    public Guid OrderId { get; set; }

    public Guid CustomerId { get; set; }

    public decimal Amount { get; set; }

    public string Method { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public DateTime CompletedAt { get; set; }

    public DateTime ProcessedAt { get; set; }

    public string CorrelationId { get; set; } = string.Empty;
}
