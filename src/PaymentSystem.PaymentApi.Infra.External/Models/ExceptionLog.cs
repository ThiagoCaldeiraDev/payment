using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace PaymentSystem.PaymentApi.Infra.External.Models;

public class ExceptionLog
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    public string CorrelationId { get; set; } = string.Empty;

    public string ExceptionType { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public string? StackTrace { get; set; }

    public string? InnerException { get; set; }

    public string RequestMethod { get; set; } = string.Empty;

    public string RequestPath { get; set; } = string.Empty;

    public string? QueryString { get; set; }

    public int StatusCode { get; set; }

    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
