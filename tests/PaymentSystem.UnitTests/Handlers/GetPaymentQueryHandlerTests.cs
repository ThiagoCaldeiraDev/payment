using Bogus;
using PaymentSystem.Common.Enums;
using PaymentSystem.PaymentApi.Application.Abstractions;
using PaymentSystem.PaymentApi.Application.Features.Payments.GetPayment;
using PaymentSystem.PaymentApi.Domain.Entities;
using FluentAssertions;
using Moq;
using Xunit;

namespace PaymentSystem.UnitTests.Handlers;

public class GetPaymentQueryHandlerTests
{
    private readonly Mock<IPaymentRepository> _paymentRepositoryMock;
    private readonly GetPaymentQueryHandler _handler;
    private readonly Faker _faker = new();

    public GetPaymentQueryHandlerTests()
    {
        _paymentRepositoryMock = new Mock<IPaymentRepository>();
        _handler = new GetPaymentQueryHandler(_paymentRepositoryMock.Object);
    }

    [Fact]
    public async Task Handle_ExistingPayment_ShouldReturnPaymentResponse()
    {
        // Arrange
        var payment = Payment.Create(
            _faker.Random.Guid(), _faker.Random.Guid(),
            1000m, PaymentMethod.Pix, _faker.Random.Guid().ToString());

        _paymentRepositoryMock
            .Setup(r => r.GetByIdAsync(payment.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);

        // Act
        var result = await _handler.Handle(new GetPaymentQuery(payment.Id), CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.Id.Should().Be(payment.Id);
        result.Amount.Should().Be(1000m);
    }

    [Fact]
    public async Task Handle_NonExistentPayment_ShouldReturnNull()
    {
        // Arrange
        var id = _faker.Random.Guid();
        _paymentRepositoryMock
            .Setup(r => r.GetByIdAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);

        // Act
        var result = await _handler.Handle(new GetPaymentQuery(id), CancellationToken.None);

        // Assert
        result.Should().BeNull();
    }
}
