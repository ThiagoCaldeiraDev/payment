namespace PaymentSystem.PaymentApi.Infra.External.Messaging;

public interface IRabbitMqPublisher
{
    Task PublishAsync(string exchange, string routingKey, string payload, string correlationId, string eventType, CancellationToken cancellationToken = default);
}
