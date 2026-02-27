using PaymentSystem.PaymentApi.Application.Abstractions;
using PaymentSystem.PaymentApi.Application.Mappings;
using MediatR;

namespace PaymentSystem.PaymentApi.Application.Features.Payments.GetPaymentsByCustomer;

public sealed class GetPaymentsByCustomerQueryHandler(IPaymentRepository paymentRepository)
    : IRequestHandler<GetPaymentsByCustomerQuery, IEnumerable<PaymentResponse>>
{
    public async Task<IEnumerable<PaymentResponse>> Handle(GetPaymentsByCustomerQuery request, CancellationToken cancellationToken)
    {
        var payments = await paymentRepository.GetByCustomerIdAsync(request.CustomerId, cancellationToken);
        return payments.Select(p => p.ToResponse());
    }
}
