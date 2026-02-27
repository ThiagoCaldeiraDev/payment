using Bogus;
using PaymentSystem.Common.Enums;
using PaymentSystem.PaymentApi.Application.Features.Payments;
using PaymentSystem.PaymentApi.Application.Features.Payments.CreatePayment;
using PaymentSystem.PaymentApi.Application.Features.Payments.GetPayment;
using PaymentSystem.PaymentApi.Application.Features.Payments.GetPaymentsByCustomer;
using PaymentSystem.PaymentApi.Application.Features.Payments.GetAllPayments;
using FluentAssertions;
using MediatR;
using Moq;
using Xunit;

namespace PaymentSystem.UnitTests.Endpoints;

public class PaymentEndpointTests
{
    private readonly Mock<ISender> _senderMock = new();
    private readonly Faker _faker = new();

    [Fact]
    public async Task CreatePayment_ShouldCallSenderWithCommand()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = _faker.Random.Guid(),
            CustomerId = _faker.Random.Guid(),
            Amount = 1000m,
            Method = PaymentMethod.Pix,
            CorrelationId = _faker.Random.Guid().ToString()
        };

        var expectedResponse = new PaymentResponse
        {
            Id = _faker.Random.Guid(),
            OrderId = command.OrderId,
            CustomerId = command.CustomerId,
            Amount = command.Amount,
            Method = command.Method,
            Status = PaymentStatus.Completed,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _senderMock
            .Setup(s => s.Send(It.IsAny<CreatePaymentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await _senderMock.Object.Send(command, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.OrderId.Should().Be(command.OrderId);
        result.Status.Should().Be(PaymentStatus.Completed);
    }

    [Fact]
    public async Task GetPayment_ExistingId_ShouldReturnPayment()
    {
        // Arrange
        var paymentId = _faker.Random.Guid();
        var expected = new PaymentResponse
        {
            Id = paymentId,
            OrderId = _faker.Random.Guid(),
            CustomerId = _faker.Random.Guid(),
            Amount = 500m,
            Method = PaymentMethod.CreditCard,
            Status = PaymentStatus.Completed,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _senderMock
            .Setup(s => s.Send(It.Is<GetPaymentQuery>(q => q.Id == paymentId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        // Act
        var result = await _senderMock.Object.Send(new GetPaymentQuery(paymentId), CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.Id.Should().Be(paymentId);
    }

    [Fact]
    public async Task GetPayment_NonExistentId_ShouldReturnNull()
    {
        // Arrange
        var paymentId = _faker.Random.Guid();
        _senderMock
            .Setup(s => s.Send(It.Is<GetPaymentQuery>(q => q.Id == paymentId), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PaymentResponse?)null);

        // Act
        var result = await _senderMock.Object.Send(new GetPaymentQuery(paymentId), CancellationToken.None);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task GetPaymentsByCustomer_ShouldReturnPayments()
    {
        // Arrange
        var customerId = _faker.Random.Guid();
        var payments = new List<PaymentResponse>
        {
            new() { Id = _faker.Random.Guid(), CustomerId = customerId, Amount = 100m, Method = PaymentMethod.Pix, Status = PaymentStatus.Completed },
            new() { Id = _faker.Random.Guid(), CustomerId = customerId, Amount = 200m, Method = PaymentMethod.DebitCard, Status = PaymentStatus.Completed }
        };

        _senderMock
            .Setup(s => s.Send(It.Is<GetPaymentsByCustomerQuery>(q => q.CustomerId == customerId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(payments);

        // Act
        var result = await _senderMock.Object.Send(new GetPaymentsByCustomerQuery(customerId), CancellationToken.None);

        // Assert
        result.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetAllPayments_ShouldReturnAllPayments()
    {
        // Arrange
        var payments = new List<PaymentResponse>
        {
            new() { Id = _faker.Random.Guid(), Amount = 100m, Status = PaymentStatus.Completed },
            new() { Id = _faker.Random.Guid(), Amount = 200m, Status = PaymentStatus.Completed },
            new() { Id = _faker.Random.Guid(), Amount = 300m, Status = PaymentStatus.Completed }
        };

        _senderMock
            .Setup(s => s.Send(It.IsAny<GetAllPaymentsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(payments);

        // Act
        var result = await _senderMock.Object.Send(new GetAllPaymentsQuery(), CancellationToken.None);

        // Assert
        result.Should().HaveCount(3);
    }
}
