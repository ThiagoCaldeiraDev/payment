using PaymentSystem.Common.Enums;

namespace PaymentSystem.Common.Events;

public sealed record PaymentCompletedEvent
{
    public Guid PaymentId { get; init; }
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public decimal Amount { get; init; }
    public PaymentMethod Method { get; init; }
    public PaymentStatus Status { get; init; }
    public DateTime OccurredAt { get; init; }
    public string CorrelationId { get; init; } = string.Empty;
}
