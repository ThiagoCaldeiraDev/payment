using PaymentSystem.Common.Constants;
using PaymentSystem.Common.Events;
using PaymentSystem.PaymentApi.Application.Abstractions;
using PaymentSystem.PaymentApi.Infra.External.Messaging;

namespace PaymentSystem.PaymentApi.Infra.External;

public sealed class EventPublisher(IRabbitMqPublisher rabbitMqPublisher) : IEventPublisher
{
    public async Task PublishPaymentCompletedAsync(Guid paymentId, string payload, string correlationId, CancellationToken cancellationToken = default)
    {
        await rabbitMqPublisher.PublishAsync(
            RabbitMqQueues.Exchange,
            RabbitMqQueues.RoutingKey,
            payload,
            correlationId,
            nameof(PaymentCompletedEvent),
            cancellationToken);
    }
}
