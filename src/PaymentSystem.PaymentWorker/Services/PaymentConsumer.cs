using System.Text;
using System.Text.Json;
using PaymentSystem.Common.Constants;
using PaymentSystem.Common.Events;
using PaymentSystem.PaymentWorker.Models;
using MongoDB.Driver;
using Polly;
using Polly.Retry;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace PaymentSystem.PaymentWorker.Services;

public class PaymentConsumer : BackgroundService
{
    private readonly IMongoCollection<PaymentRecord> _paymentCollection;
    private readonly IMongoCollection<ProcessedPayment> _processedEventsCollection;
    private readonly ILogger<PaymentConsumer> _logger;
    private readonly IConfiguration _configuration;
    private readonly ResiliencePipeline _retryPipeline;
    private IConnection? _connection;
    private IChannel? _channel;

    public PaymentConsumer(
        IMongoDatabase mongoDatabase,
        IConfiguration configuration,
        ILogger<PaymentConsumer> logger)
    {
        _logger = logger;
        _configuration = configuration;
        _paymentCollection = mongoDatabase.GetCollection<PaymentRecord>("payments");
        _processedEventsCollection = mongoDatabase.GetCollection<ProcessedPayment>("processed_events");

        _retryPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                BackoffType = DelayBackoffType.Exponential,
                Delay = TimeSpan.FromMilliseconds(500),
                OnRetry = args =>
                {
                    _logger.LogWarning(
                        "Retry attempt {AttemptNumber} after {Delay}ms. Exception: {ExceptionMessage}",
                        args.AttemptNumber,
                        args.RetryDelay.TotalMilliseconds,
                        args.Outcome.Exception?.Message ?? "N/A");
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Payment Consumer started");

        var factory = new ConnectionFactory
        {
            HostName = _configuration["RabbitMQ:HostName"] ?? "localhost",
            Port = int.Parse(_configuration["RabbitMQ:Port"] ?? "5672"),
            UserName = _configuration["RabbitMQ:UserName"] ?? "guest",
            Password = _configuration["RabbitMQ:Password"] ?? "guest"
        };

        _connection = await factory.CreateConnectionAsync(stoppingToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await _channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, cancellationToken: stoppingToken);

        await EnsureQueuesExistAsync(stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.ReceivedAsync += async (sender, ea) =>
        {
            var body = Encoding.UTF8.GetString(ea.Body.ToArray());
            var correlationId = GetHeaderValue(ea.BasicProperties, MessageHeaders.CorrelationId);
            var eventId = $"{ea.Exchange}-{ea.RoutingKey}-{ea.DeliveryTag}";

            _logger.LogInformation(
                "Received PaymentCompleted event. EventId: {EventId}, CorrelationId: {CorrelationId}",
                eventId, correlationId);

            var success = await ProcessWithPollyAsync(eventId, body, correlationId, stoppingToken);

            if (success)
            {
                await _channel.BasicAckAsync(ea.DeliveryTag, multiple: false, stoppingToken);
            }
            else
            {
                await _channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                _logger.LogWarning(
                    "Message NACKed and sent to DLQ. EventId: {EventId}, CorrelationId: {CorrelationId}",
                    eventId, correlationId);
            }
        };

        await _channel.BasicConsumeAsync(
            queue: RabbitMqQueues.PaymentCompleted,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private async Task<bool> ProcessWithPollyAsync(string eventId, string payload, string correlationId, CancellationToken cancellationToken)
    {
        try
        {
            await _retryPipeline.ExecuteAsync(async ct =>
            {
                await ProcessPaymentAsync(eventId, payload, correlationId, ct);
            }, cancellationToken);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "All retry attempts exhausted for EventId: {EventId}, CorrelationId: {CorrelationId}",
                eventId, correlationId);
            return false;
        }
    }

    internal async Task ProcessPaymentAsync(string eventId, string payload, string correlationId, CancellationToken cancellationToken)
    {
        var existing = await _processedEventsCollection
            .Find(e => e.EventId == eventId)
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            _logger.LogInformation(
                "Event {EventId} already processed (PaymentId: {PaymentId}). Skipping. CorrelationId: {CorrelationId}",
                eventId, existing.PaymentId, correlationId);
            return;
        }

        var evt = JsonSerializer.Deserialize<PaymentCompletedEvent>(payload)
            ?? throw new InvalidOperationException("Failed to deserialize PaymentCompletedEvent");

        var filter = Builders<PaymentRecord>.Filter.Eq(p => p.PaymentId, evt.PaymentId);
        var existingPayment = await _paymentCollection.Find(filter).FirstOrDefaultAsync(cancellationToken);

        if (existingPayment is not null)
        {
            _logger.LogInformation(
                "Payment {PaymentId} already recorded. Skipping insert. CorrelationId: {CorrelationId}",
                evt.PaymentId, correlationId);
        }
        else
        {
            var record = new PaymentRecord
            {
                PaymentId = evt.PaymentId,
                OrderId = evt.OrderId,
                CustomerId = evt.CustomerId,
                Amount = evt.Amount,
                Method = evt.Method.ToString(),
                Status = evt.Status.ToString(),
                CompletedAt = evt.OccurredAt,
                ProcessedAt = DateTime.UtcNow,
                CorrelationId = correlationId
            };

            await _paymentCollection.InsertOneAsync(record, cancellationToken: cancellationToken);

            _logger.LogInformation(
                "Payment {PaymentId} for Order {OrderId} processed successfully. Amount: {Amount}, Method: {Method}. CorrelationId: {CorrelationId}",
                evt.PaymentId, evt.OrderId, evt.Amount, evt.Method, correlationId);
        }

        await _processedEventsCollection.InsertOneAsync(new ProcessedPayment
        {
            EventId = eventId,
            PaymentId = evt.PaymentId,
            EventType = nameof(PaymentCompletedEvent),
            ProcessedAt = DateTime.UtcNow
        }, cancellationToken: cancellationToken);
    }

    private async Task EnsureQueuesExistAsync(CancellationToken cancellationToken)
    {
        if (_channel is null) return;

        await _channel.ExchangeDeclareAsync(
            exchange: RabbitMqQueues.Exchange,
            type: ExchangeType.Direct,
            durable: true,
            cancellationToken: cancellationToken);

        await _channel.ExchangeDeclareAsync(
            exchange: RabbitMqQueues.DeadLetterExchange,
            type: ExchangeType.Direct,
            durable: true,
            cancellationToken: cancellationToken);

        await _channel.QueueDeclareAsync(
            queue: RabbitMqQueues.PaymentDeadLetter,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await _channel.QueueBindAsync(
            queue: RabbitMqQueues.PaymentDeadLetter,
            exchange: RabbitMqQueues.DeadLetterExchange,
            routingKey: RabbitMqQueues.DeadLetterRoutingKey,
            cancellationToken: cancellationToken);

        var arguments = new Dictionary<string, object?>
        {
            { "x-dead-letter-exchange", RabbitMqQueues.DeadLetterExchange },
            { "x-dead-letter-routing-key", RabbitMqQueues.DeadLetterRoutingKey }
        };

        await _channel.QueueDeclareAsync(
            queue: RabbitMqQueues.PaymentCompleted,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: arguments,
            cancellationToken: cancellationToken);

        await _channel.QueueBindAsync(
            queue: RabbitMqQueues.PaymentCompleted,
            exchange: RabbitMqQueues.Exchange,
            routingKey: RabbitMqQueues.RoutingKey,
            cancellationToken: cancellationToken);

        _logger.LogInformation("RabbitMQ queues and exchanges configured");
    }

    private static string GetHeaderValue(IReadOnlyBasicProperties properties, string key)
    {
        if (properties.Headers is not null && properties.Headers.TryGetValue(key, out var value) && value is byte[] bytes)
        {
            return Encoding.UTF8.GetString(bytes);
        }

        return properties.CorrelationId ?? Guid.NewGuid().ToString();
    }

    public override void Dispose()
    {
        if (_channel is not null)
        {
            _channel.CloseAsync().GetAwaiter().GetResult();
            _channel.Dispose();
        }

        if (_connection is not null)
        {
            _connection.CloseAsync().GetAwaiter().GetResult();
            _connection.Dispose();
        }

        base.Dispose();
    }
}
