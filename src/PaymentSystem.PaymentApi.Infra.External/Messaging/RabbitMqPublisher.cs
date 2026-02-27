using System.Text;
using PaymentSystem.Common.Constants;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace PaymentSystem.PaymentApi.Infra.External.Messaging;

public sealed class RabbitMqPublisher : IRabbitMqPublisher, IAsyncDisposable
{
    private readonly IConnection _connection;
    private readonly IChannel _channel;
    private readonly ILogger<RabbitMqPublisher> _logger;

    private RabbitMqPublisher(IConnection connection, IChannel channel, ILogger<RabbitMqPublisher> logger)
    {
        _connection = connection;
        _channel = channel;
        _logger = logger;
    }

    public static async Task<RabbitMqPublisher> CreateAsync(IConfiguration configuration, ILogger<RabbitMqPublisher> logger)
    {
        var factory = new ConnectionFactory
        {
            HostName = configuration["RabbitMQ:HostName"] ?? "localhost",
            Port = int.Parse(configuration["RabbitMQ:Port"] ?? "5672"),
            UserName = configuration["RabbitMQ:UserName"] ?? "guest",
            Password = configuration["RabbitMQ:Password"] ?? "guest"
        };

        var connection = await factory.CreateConnectionAsync();
        var channel = await connection.CreateChannelAsync();

        await channel.ExchangeDeclareAsync(
            exchange: RabbitMqQueues.Exchange,
            type: ExchangeType.Direct,
            durable: true);

        await channel.ExchangeDeclareAsync(
            exchange: RabbitMqQueues.DeadLetterExchange,
            type: ExchangeType.Direct,
            durable: true);

        await channel.QueueDeclareAsync(
            queue: RabbitMqQueues.PaymentDeadLetter,
            durable: true,
            exclusive: false,
            autoDelete: false);

        await channel.QueueBindAsync(
            queue: RabbitMqQueues.PaymentDeadLetter,
            exchange: RabbitMqQueues.DeadLetterExchange,
            routingKey: RabbitMqQueues.DeadLetterRoutingKey);

        var arguments = new Dictionary<string, object?>
        {
            { "x-dead-letter-exchange", RabbitMqQueues.DeadLetterExchange },
            { "x-dead-letter-routing-key", RabbitMqQueues.DeadLetterRoutingKey }
        };

        await channel.QueueDeclareAsync(
            queue: RabbitMqQueues.PaymentCompleted,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: arguments);

        await channel.QueueBindAsync(
            queue: RabbitMqQueues.PaymentCompleted,
            exchange: RabbitMqQueues.Exchange,
            routingKey: RabbitMqQueues.RoutingKey);

        return new RabbitMqPublisher(connection, channel, logger);
    }

    public async Task PublishAsync(string exchange, string routingKey, string payload, string correlationId, string eventType, CancellationToken cancellationToken = default)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            CorrelationId = correlationId,
            Headers = new Dictionary<string, object?>
            {
                { MessageHeaders.CorrelationId, Encoding.UTF8.GetBytes(correlationId) },
                { MessageHeaders.EventType, Encoding.UTF8.GetBytes(eventType) }
            }
        };

        var body = Encoding.UTF8.GetBytes(payload);

        await _channel.BasicPublishAsync(
            exchange: exchange,
            routingKey: routingKey,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);

        _logger.LogInformation(
            "Published event {EventType} to exchange {Exchange} routingKey {RoutingKey} correlationId {CorrelationId}",
            eventType, exchange, routingKey, correlationId);
    }

    public async ValueTask DisposeAsync()
    {
        await _channel.CloseAsync();
        await _connection.CloseAsync();
    }
}
