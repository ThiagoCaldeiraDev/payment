using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PaymentSystem.PaymentApi.Application.Abstractions;

namespace PaymentSystem.PaymentApi.Application.Services;

public sealed class OutboxProcessor(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxProcessor> logger)
    : BackgroundService
{
    private readonly TimeSpan _pollingInterval = TimeSpan.FromSeconds(5);
    private const int BatchSize = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("OutboxProcessor started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingMessagesAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error processing outbox messages");
            }

            await Task.Delay(_pollingInterval, stoppingToken);
        }

        logger.LogInformation("OutboxProcessor stopped");
    }

    private async Task ProcessPendingMessagesAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var outboxRepository = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();
        var eventPublisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();

        var messages = await outboxRepository.GetPendingMessagesAsync(BatchSize, cancellationToken);

        if (messages.Count == 0) return;

        logger.LogInformation("Processing {Count} pending outbox messages", messages.Count);

        foreach (var message in messages)
        {
            try
            {
                await eventPublisher.PublishPaymentCompletedAsync(
                    message.Id,
                    message.Payload,
                    message.CorrelationId,
                    cancellationToken);

                await outboxRepository.MarkAsProcessedAsync(message.Id, cancellationToken);

                logger.LogInformation(
                    "Outbox message {OutboxId} published successfully. CorrelationId: {CorrelationId}",
                    message.Id, message.CorrelationId);
            }
            catch (Exception ex)
            {
                logger.LogError(ex,
                    "Failed to publish outbox message {OutboxId}. CorrelationId: {CorrelationId}",
                    message.Id, message.CorrelationId);

                await outboxRepository.MarkAsFailedAsync(message.Id, ex.Message, cancellationToken);
            }
        }
    }
}
