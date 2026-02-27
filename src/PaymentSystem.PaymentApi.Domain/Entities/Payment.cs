using PaymentSystem.Common.Enums;

namespace PaymentSystem.PaymentApi.Domain.Entities;

public class Payment
{
    public Guid Id { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid CustomerId { get; private set; }

    public decimal Amount { get; private set; }

    public PaymentMethod Method { get; private set; }

    public PaymentStatus Status { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public string CorrelationId { get; private set; } = string.Empty;

    private Payment() { }

    public static Payment Create(Guid orderId, Guid customerId, decimal amount, PaymentMethod method, string correlationId)
    {
        var now = DateTime.UtcNow;

        return new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            CustomerId = customerId,
            Amount = amount,
            Method = method,
            Status = PaymentStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now,
            CorrelationId = correlationId
        };
    }

    public void MarkAsCompleted()
    {
        Status = PaymentStatus.Completed;
        UpdatedAt = DateTime.UtcNow;
    }

    public void MarkAsFailed()
    {
        Status = PaymentStatus.Failed;
        UpdatedAt = DateTime.UtcNow;
    }

    public bool IsCompleted => Status == PaymentStatus.Completed;
}
