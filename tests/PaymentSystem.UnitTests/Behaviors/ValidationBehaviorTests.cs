using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Moq;
using PaymentSystem.PaymentApi.Application.Behaviors;
using Xunit;

namespace PaymentSystem.UnitTests.Behaviors;

public class ValidationBehaviorTests
{
    [Fact]
    public async Task Handle_NoValidators_ShouldCallNext()
    {
        // Arrange
        var validators = Enumerable.Empty<IValidator<TestRequest>>();
        var behavior = new ValidationBehavior<TestRequest, TestResponse>(validators);
        var nextCalled = false;

        // Act
        var result = await behavior.Handle(new TestRequest(), () =>
        {
            nextCalled = true;
            return Task.FromResult(new TestResponse());
        }, CancellationToken.None);

        // Assert
        nextCalled.Should().BeTrue();
        result.Should().NotBeNull();
    }

    [Fact]
    public async Task Handle_ValidRequest_ShouldCallNext()
    {
        // Arrange
        var validatorMock = new Mock<IValidator<TestRequest>>();
        validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<ValidationContext<TestRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult());

        var behavior = new ValidationBehavior<TestRequest, TestResponse>([validatorMock.Object]);
        var nextCalled = false;

        // Act
        var result = await behavior.Handle(new TestRequest(), () =>
        {
            nextCalled = true;
            return Task.FromResult(new TestResponse());
        }, CancellationToken.None);

        // Assert
        nextCalled.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_InvalidRequest_ShouldThrowValidationException()
    {
        // Arrange
        var validatorMock = new Mock<IValidator<TestRequest>>();
        validatorMock
            .Setup(v => v.ValidateAsync(It.IsAny<ValidationContext<TestRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult([
                new ValidationFailure("Property", "Error message")
            ]));

        var behavior = new ValidationBehavior<TestRequest, TestResponse>([validatorMock.Object]);

        // Act
        var act = async () => await behavior.Handle(new TestRequest(), () =>
            Task.FromResult(new TestResponse()), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<PaymentSystem.PaymentApi.Application.Exceptions.ValidationException>();
    }

    [Fact]
    public async Task Handle_MultipleValidatorsWithErrors_ShouldAggregateErrors()
    {
        // Arrange
        var validator1 = new Mock<IValidator<TestRequest>>();
        validator1
            .Setup(v => v.ValidateAsync(It.IsAny<ValidationContext<TestRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult([new ValidationFailure("Prop1", "Error1")]));

        var validator2 = new Mock<IValidator<TestRequest>>();
        validator2
            .Setup(v => v.ValidateAsync(It.IsAny<ValidationContext<TestRequest>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ValidationResult([new ValidationFailure("Prop2", "Error2")]));

        var behavior = new ValidationBehavior<TestRequest, TestResponse>([validator1.Object, validator2.Object]);

        // Act
        var act = async () => await behavior.Handle(new TestRequest(), () =>
            Task.FromResult(new TestResponse()), CancellationToken.None);

        // Assert
        var ex = await act.Should().ThrowAsync<PaymentSystem.PaymentApi.Application.Exceptions.ValidationException>();
        ex.Which.Errors.Should().HaveCount(2);
    }

    public record TestRequest : IRequest<TestResponse>;
    public record TestResponse;
}
