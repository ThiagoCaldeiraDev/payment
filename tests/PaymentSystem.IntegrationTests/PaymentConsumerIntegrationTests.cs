using System.Text.Json;
using Bogus;
using PaymentSystem.Common.Enums;
using PaymentSystem.Common.Events;
using PaymentSystem.PaymentWorker.Models;
using PaymentSystem.PaymentWorker.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using Moq;

namespace PaymentSystem.IntegrationTests;

public class PaymentConsumerIntegrationTests
{
    private readonly Mock<IMongoCollection<PaymentRecord>> _paymentCollectionMock;
    private readonly Mock<IMongoCollection<ProcessedPayment>> _processedEventsCollectionMock;
    private readonly PaymentConsumer _worker;
    private readonly Faker _faker = new();

    public PaymentConsumerIntegrationTests()
    {
        _paymentCollectionMock = new Mock<IMongoCollection<PaymentRecord>>();
        _processedEventsCollectionMock = new Mock<IMongoCollection<ProcessedPayment>>();

        var mongoDatabaseMock = new Mock<IMongoDatabase>();
        mongoDatabaseMock
            .Setup(db => db.GetCollection<PaymentRecord>("payments", null))
            .Returns(_paymentCollectionMock.Object);
        mongoDatabaseMock
            .Setup(db => db.GetCollection<ProcessedPayment>("processed_events", null))
            .Returns(_processedEventsCollectionMock.Object);

        var configMock = new Mock<IConfiguration>();
        configMock.Setup(c => c["RabbitMQ:HostName"]).Returns("localhost");
        configMock.Setup(c => c["RabbitMQ:Port"]).Returns("5673");

        var loggerMock = new Mock<ILogger<PaymentConsumer>>();

        SetupProcessedEventsFind(null);
        SetupPaymentFind(null);

        _worker = new PaymentConsumer(
            mongoDatabaseMock.Object,
            configMock.Object,
            loggerMock.Object);
    }

    [Fact]
    public async Task FullFlow_ProcessMultiplePayments_ShouldInsertAllRecords()
    {
        // Arrange
        SetupPaymentFind(null);

        var events = Enumerable.Range(0, 3).Select(_ => CreatePaymentCompletedEvent()).ToList();

        // Act
        for (int i = 0; i < events.Count; i++)
        {
            var payload = JsonSerializer.Serialize(events[i]);
            await _worker.ProcessPaymentAsync($"event-flow-{i}", payload, events[i].CorrelationId, CancellationToken.None);
        }

        // Assert
        _paymentCollectionMock.Verify(
            c => c.InsertOneAsync(It.IsAny<PaymentRecord>(), null, It.IsAny<CancellationToken>()),
            Times.Exactly(3));

        _processedEventsCollectionMock.Verify(
            c => c.InsertOneAsync(It.IsAny<ProcessedPayment>(), null, It.IsAny<CancellationToken>()),
            Times.Exactly(3));
    }

    [Fact]
    public async Task FullFlow_IdempotentProcessing_ShouldNotDuplicatePayment()
    {
        // Arrange
        SetupPaymentFind(null);

        var evt = CreatePaymentCompletedEvent();
        var payload = JsonSerializer.Serialize(evt);

        // Act — process first time
        await _worker.ProcessPaymentAsync("event-idem-1", payload, evt.CorrelationId, CancellationToken.None);

        // Simulate event already processed for second call
        SetupProcessedEventsFind(new ProcessedPayment
        {
            EventId = "event-idem-1",
            PaymentId = evt.PaymentId,
            EventType = nameof(PaymentCompletedEvent),
            ProcessedAt = DateTime.UtcNow
        });

        // Act — process second time (duplicate)
        await _worker.ProcessPaymentAsync("event-idem-1", payload, evt.CorrelationId, CancellationToken.None);

        // Assert — only one insert for payment
        _paymentCollectionMock.Verify(
            c => c.InsertOneAsync(It.IsAny<PaymentRecord>(), null, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task FullFlow_DifferentCustomers_ShouldProcessIndependently()
    {
        // Arrange
        SetupPaymentFind(null);

        var evt1 = CreatePaymentCompletedEvent();
        var evt2 = CreatePaymentCompletedEvent();

        // Act
        await _worker.ProcessPaymentAsync("event-cust-1", JsonSerializer.Serialize(evt1), evt1.CorrelationId, CancellationToken.None);
        await _worker.ProcessPaymentAsync("event-cust-2", JsonSerializer.Serialize(evt2), evt2.CorrelationId, CancellationToken.None);

        // Assert
        _paymentCollectionMock.Verify(
            c => c.InsertOneAsync(
                It.Is<PaymentRecord>(p => p.PaymentId == evt1.PaymentId),
                null, It.IsAny<CancellationToken>()),
            Times.Once);

        _paymentCollectionMock.Verify(
            c => c.InsertOneAsync(
                It.Is<PaymentRecord>(p => p.PaymentId == evt2.PaymentId),
                null, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task FullFlow_PaymentRecordFields_ShouldMapCorrectlyFromEvent()
    {
        // Arrange
        SetupPaymentFind(null);

        var evt = new PaymentCompletedEvent
        {
            PaymentId = Guid.NewGuid(),
            OrderId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            Amount = 2500.75m,
            Method = PaymentMethod.BankTransfer,
            Status = PaymentStatus.Completed,
            OccurredAt = new DateTime(2026, 2, 25, 15, 0, 0, DateTimeKind.Utc),
            CorrelationId = Guid.NewGuid().ToString()
        };

        var payload = JsonSerializer.Serialize(evt);

        // Act
        await _worker.ProcessPaymentAsync("event-map-1", payload, evt.CorrelationId, CancellationToken.None);

        // Assert
        _paymentCollectionMock.Verify(
            c => c.InsertOneAsync(
                It.Is<PaymentRecord>(p =>
                    p.PaymentId == evt.PaymentId &&
                    p.OrderId == evt.OrderId &&
                    p.CustomerId == evt.CustomerId &&
                    p.Amount == 2500.75m &&
                    p.Method == "BankTransfer" &&
                    p.Status == "Completed" &&
                    p.CorrelationId == evt.CorrelationId),
                null, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    #region Helpers

    private PaymentCompletedEvent CreatePaymentCompletedEvent() => new()
    {
        PaymentId = _faker.Random.Guid(),
        OrderId = _faker.Random.Guid(),
        CustomerId = _faker.Random.Guid(),
        Amount = _faker.Finance.Amount(1, 10000),
        Method = _faker.PickRandom<PaymentMethod>(),
        Status = PaymentStatus.Completed,
        OccurredAt = DateTime.UtcNow,
        CorrelationId = _faker.Random.Guid().ToString()
    };

    private void SetupProcessedEventsFind(ProcessedPayment? result)
    {
        _processedEventsCollectionMock
            .Setup(c => c.FindAsync(
                It.IsAny<FilterDefinition<ProcessedPayment>>(),
                It.IsAny<FindOptions<ProcessedPayment, ProcessedPayment>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                var cursorMock = new Mock<IAsyncCursor<ProcessedPayment>>();
                cursorMock.Setup(c => c.Current).Returns(result is null ? [] : [result]);
                cursorMock.SetupSequence(c => c.MoveNextAsync(It.IsAny<CancellationToken>()))
                    .ReturnsAsync(result is not null)
                    .ReturnsAsync(false);
                return cursorMock.Object;
            });
    }

    private void SetupPaymentFind(PaymentRecord? result)
    {
        _paymentCollectionMock
            .Setup(c => c.FindAsync(
                It.IsAny<FilterDefinition<PaymentRecord>>(),
                It.IsAny<FindOptions<PaymentRecord, PaymentRecord>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                var cursorMock = new Mock<IAsyncCursor<PaymentRecord>>();
                cursorMock.Setup(c => c.Current).Returns(result is null ? [] : [result]);
                cursorMock.SetupSequence(c => c.MoveNextAsync(It.IsAny<CancellationToken>()))
                    .ReturnsAsync(result is not null)
                    .ReturnsAsync(false);
                return cursorMock.Object;
            });
    }

    #endregion
}
