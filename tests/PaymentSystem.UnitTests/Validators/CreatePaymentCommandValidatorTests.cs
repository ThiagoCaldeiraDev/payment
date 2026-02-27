using Bogus;
using PaymentSystem.Common.Enums;
using PaymentSystem.PaymentApi.Application.Features.Payments.CreatePayment;
using FluentAssertions;
using Xunit;

namespace PaymentSystem.UnitTests.Validators;

public class CreatePaymentCommandValidatorTests
{
    private readonly CreatePaymentCommandValidator _validator = new();
    private readonly Faker _faker = new();

    [Fact]
    public async Task Validate_ValidCommand_ShouldPass()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = _faker.Random.Guid(),
            CustomerId = _faker.Random.Guid(),
            Amount = _faker.Finance.Amount(1, 5000),
            Method = PaymentMethod.Pix
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Validate_EmptyOrderId_ShouldFail()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = Guid.Empty,
            CustomerId = _faker.Random.Guid(),
            Amount = 100m,
            Method = PaymentMethod.CreditCard
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "OrderId");
    }

    [Fact]
    public async Task Validate_EmptyCustomerId_ShouldFail()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = _faker.Random.Guid(),
            CustomerId = Guid.Empty,
            Amount = 100m,
            Method = PaymentMethod.DebitCard
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "CustomerId");
    }

    [Fact]
    public async Task Validate_ZeroAmount_ShouldFail()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = _faker.Random.Guid(),
            CustomerId = _faker.Random.Guid(),
            Amount = 0m,
            Method = PaymentMethod.Pix
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Amount");
    }

    [Fact]
    public async Task Validate_NegativeAmount_ShouldFail()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = _faker.Random.Guid(),
            CustomerId = _faker.Random.Guid(),
            Amount = -100m,
            Method = PaymentMethod.BankTransfer
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Amount");
    }

    [Fact]
    public async Task Validate_MultipleErrors_ShouldReturnAll()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = Guid.Empty,
            CustomerId = Guid.Empty,
            Amount = 0m,
            Method = PaymentMethod.Pix
        };

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().HaveCountGreaterThanOrEqualTo(3);
    }
}
