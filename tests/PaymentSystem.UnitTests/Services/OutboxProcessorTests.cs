using Bogus;
using PaymentSystem.PaymentApi.Application.Abstractions;
using PaymentSystem.PaymentApi.Application.Services;
using PaymentSystem.PaymentApi.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace PaymentSystem.UnitTests.Services;

public class OutboxProcessorTests
{
    private readonly Mock<IOutboxRepository> _outboxRepositoryMock = new();
    private readonly Mock<IEventPublisher> _eventPublisherMock = new();
    private readonly Mock<ILogger<OutboxProcessor>> _loggerMock = new();
    private readonly Faker _faker = new();

    [Fact]
    public async Task ProcessPendingMessages_WithPendingMessages_ShouldPublishAndMarkAsProcessed()
    {
        // Arrange
        var message = OutboxMessage.Create(
            "PaymentCompletedEvent",
            "{\"PaymentId\":\"abc\"}",
            _faker.Random.Guid().ToString());

        _outboxRepositoryMock
            .Setup(r => r.GetPendingMessagesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OutboxMessage> { message });

        _eventPublisherMock
            .Setup(e => e.PublishPaymentCompletedAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var processor = CreateProcessor();

        // Act
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await processor.StartAsync(cts.Token);
        await Task.Delay(1500, cts.Token);
        await processor.StopAsync(CancellationToken.None);

        // Assert
        _eventPublisherMock.Verify(
            e => e.PublishPaymentCompletedAsync(
                message.Id,
                message.Payload,
                message.CorrelationId,
                It.IsAny<CancellationToken>()),
            Times.AtLeastOnce);

        _outboxRepositoryMock.Verify(
            r => r.MarkAsProcessedAsync(message.Id, It.IsAny<CancellationToken>()),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task ProcessPendingMessages_WhenPublishFails_ShouldMarkAsFailed()
    {
        // Arrange
        var message = OutboxMessage.Create(
            "PaymentCompletedEvent",
            "{\"PaymentId\":\"abc\"}",
            _faker.Random.Guid().ToString());

        _outboxRepositoryMock
            .Setup(r => r.GetPendingMessagesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OutboxMessage> { message });

        _eventPublisherMock
            .Setup(e => e.PublishPaymentCompletedAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("RabbitMQ connection failed"));

        var processor = CreateProcessor();

        // Act
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await processor.StartAsync(cts.Token);
        await Task.Delay(1500, cts.Token);
        await processor.StopAsync(CancellationToken.None);

        // Assert
        _outboxRepositoryMock.Verify(
            r => r.MarkAsFailedAsync(message.Id, "RabbitMQ connection failed", It.IsAny<CancellationToken>()),
            Times.AtLeastOnce);
    }

    [Fact]
    public async Task ProcessPendingMessages_NoPendingMessages_ShouldNotPublish()
    {
        // Arrange
        _outboxRepositoryMock
            .Setup(r => r.GetPendingMessagesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OutboxMessage>());

        var processor = CreateProcessor();

        // Act
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await processor.StartAsync(cts.Token);
        await Task.Delay(1500, cts.Token);
        await processor.StopAsync(CancellationToken.None);

        // Assert
        _eventPublisherMock.Verify(
            e => e.PublishPaymentCompletedAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessPendingMessages_MultipleMessages_ShouldProcessAll()
    {
        // Arrange
        var messages = Enumerable.Range(0, 3)
            .Select(_ => OutboxMessage.Create(
                "PaymentCompletedEvent",
                $"{{\"PaymentId\":\"{_faker.Random.Guid()}\"}}",
                _faker.Random.Guid().ToString()))
            .ToList();

        _outboxRepositoryMock
            .Setup(r => r.GetPendingMessagesAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(messages);

        _eventPublisherMock
            .Setup(e => e.PublishPaymentCompletedAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var processor = CreateProcessor();

        // Act
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await processor.StartAsync(cts.Token);
        await Task.Delay(1500, cts.Token);
        await processor.StopAsync(CancellationToken.None);

        // Assert
        _eventPublisherMock.Verify(
            e => e.PublishPaymentCompletedAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.AtLeast(3));

        foreach (var msg in messages)
        {
            _outboxRepositoryMock.Verify(
                r => r.MarkAsProcessedAsync(msg.Id, It.IsAny<CancellationToken>()),
                Times.AtLeastOnce);
        }
    }

    private OutboxProcessor CreateProcessor()
    {
        var services = new ServiceCollection();
        services.AddSingleton(_outboxRepositoryMock.Object);
        services.AddSingleton(_eventPublisherMock.Object);
        var sp = services.BuildServiceProvider();

        var scopeFactoryMock = new Mock<IServiceScopeFactory>();
        scopeFactoryMock
            .Setup(f => f.CreateScope())
            .Returns(() =>
            {
                var scopeMock = new Mock<IServiceScope>();
                scopeMock.Setup(s => s.ServiceProvider).Returns(sp);
                return scopeMock.Object;
            });

        return new OutboxProcessor(scopeFactoryMock.Object, _loggerMock.Object);
    }
}
