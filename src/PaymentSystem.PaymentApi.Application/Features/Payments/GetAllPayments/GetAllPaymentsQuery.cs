using MediatR;

namespace PaymentSystem.PaymentApi.Application.Features.Payments.GetAllPayments;

public sealed record GetAllPaymentsQuery : IRequest<IEnumerable<PaymentResponse>>;
