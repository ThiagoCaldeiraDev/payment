using MediatR;

namespace PaymentSystem.PaymentApi.Application.Features.Payments.GetPaymentsByCustomer;

public sealed record GetPaymentsByCustomerQuery(Guid CustomerId) : IRequest<IEnumerable<PaymentResponse>>;
