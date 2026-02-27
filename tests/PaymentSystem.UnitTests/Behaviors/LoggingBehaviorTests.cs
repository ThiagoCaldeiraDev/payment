using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using PaymentSystem.PaymentApi.Application.Behaviors;
using Xunit;

namespace PaymentSystem.UnitTests.Behaviors;

public class LoggingBehaviorTests
{
    [Fact]
    public async Task Handle_ShouldCallNextAndReturnResult()
    {
        // Arrange
        var loggerMock = new Mock<ILogger<LoggingBehavior<TestRequest, TestResponse>>>();
        var behavior = new LoggingBehavior<TestRequest, TestResponse>(loggerMock.Object);
        var expected = new TestResponse("Success");

        // Act
        var result = await behavior.Handle(new TestRequest(), () =>
            Task.FromResult(expected), CancellationToken.None);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public async Task Handle_ShouldLogRequestName()
    {
        // Arrange
        var loggerMock = new Mock<ILogger<LoggingBehavior<TestRequest, TestResponse>>>();
        var behavior = new LoggingBehavior<TestRequest, TestResponse>(loggerMock.Object);

        // Act
        await behavior.Handle(new TestRequest(), () =>
            Task.FromResult(new TestResponse("Ok")), CancellationToken.None);

        // Assert
        loggerMock.Verify(
            l => l.Log(
                LogLevel.Information,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                null,
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task Handle_WhenNextThrows_ShouldPropagateException()
    {
        // Arrange
        var loggerMock = new Mock<ILogger<LoggingBehavior<TestRequest, TestResponse>>>();
        var behavior = new LoggingBehavior<TestRequest, TestResponse>(loggerMock.Object);

        // Act
        var act = async () => await behavior.Handle(new TestRequest(), () =>
            throw new InvalidOperationException("Test error"), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("Test error");
    }

    public record TestRequest : IRequest<TestResponse>;
    public record TestResponse(string Value);
}
