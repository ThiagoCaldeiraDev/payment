using PaymentSystem.Common.Enums;
using MediatR;

namespace PaymentSystem.PaymentApi.Application.Features.Payments.CreatePayment;

public sealed record CreatePaymentCommand : IRequest<PaymentResponse>
{
    public Guid OrderId { get; init; }
    public Guid CustomerId { get; init; }
    public decimal Amount { get; init; }
    public PaymentMethod Method { get; init; }
    public string CorrelationId { get; init; } = string.Empty;
}
