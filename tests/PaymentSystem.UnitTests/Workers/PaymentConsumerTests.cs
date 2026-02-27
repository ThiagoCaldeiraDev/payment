using Bogus;
using PaymentSystem.Common.Enums;
using PaymentSystem.Common.Events;
using PaymentSystem.PaymentWorker.Models;
using PaymentSystem.PaymentWorker.Services;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using Moq;
using System.Text.Json;
using Xunit;

namespace PaymentSystem.UnitTests.Workers;

public class PaymentConsumerTests
{
    private readonly Mock<IMongoCollection<PaymentRecord>> _paymentCollectionMock;
    private readonly Mock<IMongoCollection<ProcessedPayment>> _processedEventsCollectionMock;
    private readonly PaymentConsumer _worker;
    private readonly Faker _faker = new();

    public PaymentConsumerTests()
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

        _worker = new PaymentConsumer(
            mongoDatabaseMock.Object,
            configMock.Object,
            loggerMock.Object);

        SetupProcessedEventsFind(null);
    }

    [Fact]
    public async Task ProcessPayment_NewPayment_ShouldInsertPaymentRecord()
    {
        // Arrange
        var evt = CreatePaymentCompletedEvent();
        var payload = JsonSerializer.Serialize(evt);

        SetupPaymentFind(null);

        // Act
        await _worker.ProcessPaymentAsync("event-1", payload, evt.CorrelationId, CancellationToken.None);

        // Assert
        _paymentCollectionMock.Verify(
            c => c.InsertOneAsync(
                It.Is<PaymentRecord>(p =>
                    p.PaymentId == evt.PaymentId &&
                    p.OrderId == evt.OrderId &&
                    p.CustomerId == evt.CustomerId &&
                    p.Amount == evt.Amount &&
                    p.Method == evt.Method.ToString() &&
                    p.Status == evt.Status.ToString()),
                null,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPayment_NewPayment_ShouldInsertProcessedEventRecord()
    {
        // Arrange
        var evt = CreatePaymentCompletedEvent();
        var payload = JsonSerializer.Serialize(evt);

        SetupPaymentFind(null);

        // Act
        await _worker.ProcessPaymentAsync("event-2", payload, evt.CorrelationId, CancellationToken.None);

        // Assert
        _processedEventsCollectionMock.Verify(
            c => c.InsertOneAsync(
                It.Is<ProcessedPayment>(e =>
                    e.EventId == "event-2" &&
                    e.PaymentId == evt.PaymentId &&
                    e.EventType == nameof(PaymentCompletedEvent)),
                null,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPayment_AlreadyProcessedEvent_ShouldSkip()
    {
        // Arrange
        var evt = CreatePaymentCompletedEvent();
        var payload = JsonSerializer.Serialize(evt);

        SetupProcessedEventsFind(new ProcessedPayment
        {
            EventId = "event-3",
            PaymentId = evt.PaymentId,
            EventType = nameof(PaymentCompletedEvent),
            ProcessedAt = DateTime.UtcNow
        });

        // Act
        await _worker.ProcessPaymentAsync("event-3", payload, evt.CorrelationId, CancellationToken.None);

        // Assert
        _paymentCollectionMock.Verify(
            c => c.InsertOneAsync(It.IsAny<PaymentRecord>(), null, It.IsAny<CancellationToken>()),
            Times.Never);
        _processedEventsCollectionMock.Verify(
            c => c.InsertOneAsync(It.IsAny<ProcessedPayment>(), null, It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessPayment_DuplicatePaymentId_ShouldSkipInsertButRecordProcessedEvent()
    {
        // Arrange
        var evt = CreatePaymentCompletedEvent();
        var payload = JsonSerializer.Serialize(evt);

        var existingPayment = new PaymentRecord
        {
            PaymentId = evt.PaymentId,
            OrderId = evt.OrderId,
            CustomerId = evt.CustomerId,
            Amount = evt.Amount,
            Method = evt.Method.ToString(),
            Status = evt.Status.ToString(),
            CompletedAt = evt.OccurredAt,
            ProcessedAt = DateTime.UtcNow.AddMinutes(-5),
            CorrelationId = Guid.NewGuid().ToString()
        };
        SetupPaymentFind(existingPayment);

        // Act
        await _worker.ProcessPaymentAsync("event-4", payload, evt.CorrelationId, CancellationToken.None);

        // Assert
        _paymentCollectionMock.Verify(
            c => c.InsertOneAsync(It.IsAny<PaymentRecord>(), null, It.IsAny<CancellationToken>()),
            Times.Never);

        _processedEventsCollectionMock.Verify(
            c => c.InsertOneAsync(
                It.Is<ProcessedPayment>(e => e.EventId == "event-4"),
                null,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPayment_InvalidPayload_ShouldThrow()
    {
        // Arrange
        const string payload = "invalid-json";

        // Act
        var act = async () => await _worker.ProcessPaymentAsync(
            "event-5", payload, _faker.Random.Guid().ToString(), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<JsonException>();
    }

    [Fact]
    public async Task ProcessPayment_NullDeserializedEvent_ShouldThrow()
    {
        // Arrange
        const string payload = "null";

        // Act
        var act = async () => await _worker.ProcessPaymentAsync(
            "event-6", payload, _faker.Random.Guid().ToString(), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Failed to deserialize*");
    }

    [Fact]
    public async Task ProcessPayment_ShouldSetCorrectCorrelationId()
    {
        // Arrange
        var evt = CreatePaymentCompletedEvent();
        var payload = JsonSerializer.Serialize(evt);
        var correlationId = _faker.Random.Guid().ToString();

        SetupPaymentFind(null);

        // Act
        await _worker.ProcessPaymentAsync("event-7", payload, correlationId, CancellationToken.None);

        // Assert
        _paymentCollectionMock.Verify(
            c => c.InsertOneAsync(
                It.Is<PaymentRecord>(p => p.CorrelationId == correlationId),
                null,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPayment_ShouldMapAllFieldsCorrectly()
    {
        // Arrange
        var evt = new PaymentCompletedEvent
        {
            PaymentId = Guid.NewGuid(),
            OrderId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid(),
            Amount = 1500.50m,
            Method = PaymentMethod.Pix,
            Status = PaymentStatus.Completed,
            OccurredAt = new DateTime(2026, 2, 25, 12, 0, 0, DateTimeKind.Utc),
            CorrelationId = Guid.NewGuid().ToString()
        };
        var payload = JsonSerializer.Serialize(evt);

        SetupPaymentFind(null);

        // Act
        await _worker.ProcessPaymentAsync("event-8", payload, evt.CorrelationId, CancellationToken.None);

        // Assert
        _paymentCollectionMock.Verify(
            c => c.InsertOneAsync(
                It.Is<PaymentRecord>(p =>
                    p.PaymentId == evt.PaymentId &&
                    p.OrderId == evt.OrderId &&
                    p.CustomerId == evt.CustomerId &&
                    p.Amount == 1500.50m &&
                    p.Method == "Pix" &&
                    p.Status == "Completed" &&
                    p.CompletedAt == evt.OccurredAt),
                null,
                It.IsAny<CancellationToken>()),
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
        var cursorMock = new Mock<IAsyncCursor<ProcessedPayment>>();
        cursorMock.Setup(c => c.Current).Returns(result is null ? [] : [result]);
        cursorMock.SetupSequence(c => c.MoveNextAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(result is not null)
            .ReturnsAsync(false);

        _processedEventsCollectionMock
            .Setup(c => c.FindAsync(
                It.IsAny<FilterDefinition<ProcessedPayment>>(),
                It.IsAny<FindOptions<ProcessedPayment, ProcessedPayment>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(cursorMock.Object);
    }

    private void SetupPaymentFind(PaymentRecord? result)
    {
        var cursorMock = new Mock<IAsyncCursor<PaymentRecord>>();
        cursorMock.Setup(c => c.Current).Returns(result is null ? [] : [result]);
        cursorMock.SetupSequence(c => c.MoveNextAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(result is not null)
            .ReturnsAsync(false);

        _paymentCollectionMock
            .Setup(c => c.FindAsync(
                It.IsAny<FilterDefinition<PaymentRecord>>(),
                It.IsAny<FindOptions<PaymentRecord, PaymentRecord>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(cursorMock.Object);
    }

    #endregion
}
