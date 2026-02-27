using Bogus;
using PaymentSystem.Common.Enums;
using PaymentSystem.PaymentApi.Application.Abstractions;
using PaymentSystem.PaymentApi.Application.Features.Payments.CreatePayment;
using PaymentSystem.PaymentApi.Domain.Entities;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace PaymentSystem.UnitTests.Handlers;

public class CreatePaymentCommandHandlerTests
{
    private readonly Mock<IPaymentRepository> _paymentRepositoryMock;
    private readonly Mock<IOutboxRepository> _outboxRepositoryMock;
    private readonly CreatePaymentCommandHandler _handler;
    private readonly Faker _faker = new();

    public CreatePaymentCommandHandlerTests()
    {
        _paymentRepositoryMock = new Mock<IPaymentRepository>();
        _outboxRepositoryMock = new Mock<IOutboxRepository>();
        var loggerMock = new Mock<ILogger<CreatePaymentCommandHandler>>();

        _handler = new CreatePaymentCommandHandler(
            _paymentRepositoryMock.Object,
            _outboxRepositoryMock.Object,
            loggerMock.Object);
    }

    [Fact]
    public async Task Handle_ValidCommand_ShouldReturnPaymentResponseWithCompletedStatus()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = _faker.Random.Guid(),
            CustomerId = _faker.Random.Guid(),
            Amount = _faker.Finance.Amount(1, 5000),
            Method = PaymentMethod.Pix,
            CorrelationId = _faker.Random.Guid().ToString()
        };

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.OrderId.Should().Be(command.OrderId);
        result.CustomerId.Should().Be(command.CustomerId);
        result.Amount.Should().Be(command.Amount);
        result.Method.Should().Be(PaymentMethod.Pix);
        result.Status.Should().Be(PaymentStatus.Completed);
        result.Id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Handle_ValidCommand_ShouldCallRepositoryAdd()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = _faker.Random.Guid(),
            CustomerId = _faker.Random.Guid(),
            Amount = _faker.Finance.Amount(1, 5000),
            Method = PaymentMethod.CreditCard,
            CorrelationId = _faker.Random.Guid().ToString()
        };

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        _paymentRepositoryMock.Verify(
            r => r.AddAsync(
                It.Is<Payment>(p =>
                    p.OrderId == command.OrderId &&
                    p.CustomerId == command.CustomerId &&
                    p.Amount == command.Amount),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_ValidCommand_ShouldSaveOutboxMessage()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = _faker.Random.Guid(),
            CustomerId = _faker.Random.Guid(),
            Amount = 1500m,
            Method = PaymentMethod.DebitCard,
            CorrelationId = _faker.Random.Guid().ToString()
        };

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        _outboxRepositoryMock.Verify(
            r => r.AddAsync(
                It.Is<OutboxMessage>(m =>
                    m.EventType == "PaymentCompletedEvent" &&
                    m.Payload.Contains("1500") &&
                    m.CorrelationId == command.CorrelationId &&
                    !m.IsProcessed),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Handle_ValidCommand_ShouldSetCorrectTimestamps()
    {
        // Arrange
        var before = DateTime.UtcNow;
        var command = new CreatePaymentCommand
        {
            OrderId = _faker.Random.Guid(),
            CustomerId = _faker.Random.Guid(),
            Amount = _faker.Finance.Amount(1, 5000),
            Method = PaymentMethod.BankTransfer,
            CorrelationId = _faker.Random.Guid().ToString()
        };

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);
        var after = DateTime.UtcNow;

        // Assert
        result.CreatedAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
        result.UpdatedAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(after);
    }

    [Fact]
    public async Task Handle_MultiplePaymentMethods_ShouldMapCorrectly()
    {
        // Arrange & Act & Assert
        foreach (var method in Enum.GetValues<PaymentMethod>())
        {
            var command = new CreatePaymentCommand
            {
                OrderId = _faker.Random.Guid(),
                CustomerId = _faker.Random.Guid(),
                Amount = _faker.Finance.Amount(1),
                Method = method,
                CorrelationId = _faker.Random.Guid().ToString()
            };

            var result = await _handler.Handle(command, CancellationToken.None);
            result.Method.Should().Be(method);
        }
    }
}
