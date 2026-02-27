namespace PaymentSystem.PaymentApi.Application.Abstractions;

public interface IEventPublisher
{
    Task PublishPaymentCompletedAsync(Guid paymentId, string payload, string correlationId, CancellationToken cancellationToken = default);
}
