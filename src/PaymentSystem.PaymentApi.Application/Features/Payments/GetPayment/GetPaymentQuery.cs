using MediatR;

namespace PaymentSystem.PaymentApi.Application.Features.Payments.GetPayment;

public sealed record GetPaymentQuery(Guid Id) : IRequest<PaymentResponse?>;
