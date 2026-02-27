using System.Net;
using System.Net.Http.Json;
using Bogus;
using PaymentSystem.Common.Enums;
using PaymentSystem.PaymentApi.Application.Features.Payments;
using PaymentSystem.PaymentApi.Application.Features.Payments.CreatePayment;
using FluentAssertions;

namespace PaymentSystem.IntegrationTests;

public class PaymentApiIntegrationTests(TestWebApplicationFactory factory)
    : IClassFixture<TestWebApplicationFactory>, IDisposable
{
    private readonly HttpClient _client = factory.CreateClient();
    private readonly Faker _faker = new();

    #region Create Payment

    [Fact]
    public async Task CreatePayment_ValidRequest_ShouldReturn201WithCompletedPayment()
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
        var response = await _client.PostAsJsonAsync("/api/payments", command);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var payment = await response.Content.ReadFromJsonAsync<PaymentResponse>();
        payment.Should().NotBeNull();
        payment.OrderId.Should().Be(command.OrderId);
        payment.CustomerId.Should().Be(command.CustomerId);
        payment.Amount.Should().Be(command.Amount);
        payment.Method.Should().Be(PaymentMethod.Pix);
        payment.Status.Should().Be(PaymentStatus.Completed);
        payment.Id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task CreatePayment_CreditCard_ShouldReturn201()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = _faker.Random.Guid(),
            CustomerId = _faker.Random.Guid(),
            Amount = 2500m,
            Method = PaymentMethod.CreditCard
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/payments", command);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var payment = await response.Content.ReadFromJsonAsync<PaymentResponse>();
        payment.Should().NotBeNull();
        payment.Method.Should().Be(PaymentMethod.CreditCard);
        payment.Status.Should().Be(PaymentStatus.Completed);
    }

    [Fact]
    public async Task CreatePayment_InvalidAmount_ShouldReturn400()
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
        var response = await _client.PostAsJsonAsync("/api/payments", command);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreatePayment_EmptyOrderId_ShouldReturn400()
    {
        // Arrange
        var command = new CreatePaymentCommand
        {
            OrderId = Guid.Empty,
            CustomerId = _faker.Random.Guid(),
            Amount = 100m,
            Method = PaymentMethod.DebitCard
        };

        // Act
        var response = await _client.PostAsJsonAsync("/api/payments", command);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    #endregion

    #region Get Payment

    [Fact]
    public async Task GetPayment_ExistingPayment_ShouldReturn200()
    {
        // Arrange
        var created = await CreateTestPaymentAsync();

        // Act
        var response = await _client.GetAsync($"/api/payments/{created.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payment = await response.Content.ReadFromJsonAsync<PaymentResponse>();
        payment.Should().NotBeNull();
        payment.Id.Should().Be(created.Id);
        payment.Amount.Should().Be(created.Amount);
    }

    [Fact]
    public async Task GetPayment_NonExistentPayment_ShouldReturn404()
    {
        // Arrange
        var nonExistentId = _faker.Random.Guid();

        // Act
        var response = await _client.GetAsync($"/api/payments/{nonExistentId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    #endregion

    #region Get Payments by Customer

    [Fact]
    public async Task GetPaymentsByCustomer_MultiplePayments_ShouldReturnAll()
    {
        // Arrange
        var customerId = _faker.Random.Guid();
        for (var i = 0; i < 3; i++)
        {
            await _client.PostAsJsonAsync("/api/payments", new CreatePaymentCommand
            {
                OrderId = _faker.Random.Guid(),
                CustomerId = customerId,
                Amount = _faker.Finance.Amount(1, 500),
                Method = PaymentMethod.Pix
            });
        }

        // Act
        var response = await _client.GetAsync($"/api/payments/customer/{customerId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payments = await response.Content.ReadFromJsonAsync<List<PaymentResponse>>();
        payments.Should().NotBeNull();
        payments.Count.Should().Be(3);
        payments.Should().AllSatisfy(p => p.CustomerId.Should().Be(customerId));
    }

    #endregion

    #region Get All Payments

    [Fact]
    public async Task GetAllPayments_AfterCreatingMultiple_ShouldReturnAll()
    {
        // Arrange
        await CreateTestPaymentAsync();
        await CreateTestPaymentAsync();

        // Act
        var response = await _client.GetAsync("/api/payments");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payments = await response.Content.ReadFromJsonAsync<List<PaymentResponse>>();
        payments.Should().NotBeNull();
        payments.Count.Should().BeGreaterThanOrEqualTo(2);
    }

    #endregion

    #region Infrastructure

    [Fact]
    public async Task HealthCheck_ShouldReturnHealthStatus()
    {
        // Arrange / Act
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var response = await _client.GetAsync("/health", cts.Token);

        // Assert
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task CorrelationId_WhenProvided_ShouldBeReturnedInResponseHeader()
    {
        // Arrange
        var correlationId = _faker.Random.Guid().ToString();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/payments");
        request.Headers.Add("X-Correlation-Id", correlationId);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        response.Headers.Should().ContainKey("X-Correlation-Id");
        response.Headers.GetValues("X-Correlation-Id").First().Should().Be(correlationId);
    }

    [Fact]
    public async Task CorrelationId_WhenNotProvided_ShouldBeGeneratedAutomatically()
    {
        // Arrange
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/payments");

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        response.Headers.Should().ContainKey("X-Correlation-Id");
        var returnedId = response.Headers.GetValues("X-Correlation-Id").First();
        returnedId.Should().NotBeNullOrEmpty();
    }

    #endregion

    #region Helpers

    private async Task<PaymentResponse> CreateTestPaymentAsync()
    {
        var command = new CreatePaymentCommand
        {
            OrderId = _faker.Random.Guid(),
            CustomerId = _faker.Random.Guid(),
            Amount = _faker.Finance.Amount(1, 5000),
            Method = _faker.PickRandom<PaymentMethod>()
        };
        var response = await _client.PostAsJsonAsync("/api/payments", command);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<PaymentResponse>())!;
    }

    #endregion

    public void Dispose() => _client.Dispose();
}
