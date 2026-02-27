using PaymentSystem.PaymentApi.Application.Abstractions;
using PaymentSystem.PaymentApi.Application.Mappings;
using MediatR;

namespace PaymentSystem.PaymentApi.Application.Features.Payments.GetAllPayments;

public sealed class GetAllPaymentsQueryHandler(IPaymentRepository paymentRepository)
    : IRequestHandler<GetAllPaymentsQuery, IEnumerable<PaymentResponse>>
{
    public async Task<IEnumerable<PaymentResponse>> Handle(GetAllPaymentsQuery request, CancellationToken cancellationToken)
    {
        var payments = await paymentRepository.GetAllAsync(cancellationToken);
        return payments.Select(p => p.ToResponse());
    }
}
