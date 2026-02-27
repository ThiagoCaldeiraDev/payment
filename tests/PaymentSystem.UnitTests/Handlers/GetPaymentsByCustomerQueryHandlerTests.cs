using Bogus;
using PaymentSystem.Common.Enums;
using PaymentSystem.PaymentApi.Application.Abstractions;
using PaymentSystem.PaymentApi.Application.Features.Payments.GetPaymentsByCustomer;
using PaymentSystem.PaymentApi.Domain.Entities;
using FluentAssertions;
using Moq;
using PaymentSystem.PaymentApi.Application.Features.Payments;
using Xunit;

namespace PaymentSystem.UnitTests.Handlers;

public class GetPaymentsByCustomerQueryHandlerTests
{
    private readonly Mock<IPaymentRepository> _paymentRepositoryMock;
    private readonly GetPaymentsByCustomerQueryHandler _handler;
    private readonly Faker _faker = new();

    public GetPaymentsByCustomerQueryHandlerTests()
    {
        _paymentRepositoryMock = new Mock<IPaymentRepository>();
        _handler = new GetPaymentsByCustomerQueryHandler(_paymentRepositoryMock.Object);
    }

    [Fact]
    public async Task Handle_ExistingCustomer_ShouldReturnPayments()
    {
        // Arrange
        var customerId = _faker.Random.Guid();
        var payments = new List<Payment>
        {
            Payment.Create(_faker.Random.Guid(), customerId, 100m, PaymentMethod.Pix, _faker.Random.Guid().ToString()),
            Payment.Create(_faker.Random.Guid(), customerId, 200m, PaymentMethod.CreditCard, _faker.Random.Guid().ToString())
        };

        _paymentRepositoryMock
            .Setup(r => r.GetByCustomerIdAsync(customerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(payments);

        // Act
        var result = await _handler.Handle(new GetPaymentsByCustomerQuery(customerId), CancellationToken.None);

        // Assert
        var paymentResponses = result as PaymentResponse[] ?? result.ToArray();
        paymentResponses.Should().HaveCount(2);
        paymentResponses.Should().AllSatisfy(p => p.CustomerId.Should().Be(customerId));
    }

    [Fact]
    public async Task Handle_NoPaymentsForCustomer_ShouldReturnEmpty()
    {
        // Arrange
        var customerId = _faker.Random.Guid();
        _paymentRepositoryMock
            .Setup(r => r.GetByCustomerIdAsync(customerId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Payment>());

        // Act
        var result = await _handler.Handle(new GetPaymentsByCustomerQuery(customerId), CancellationToken.None);

        // Assert
        result.Should().BeEmpty();
    }
}
