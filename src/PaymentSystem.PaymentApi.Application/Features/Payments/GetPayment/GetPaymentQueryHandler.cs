using PaymentSystem.PaymentApi.Application.Abstractions;
using PaymentSystem.PaymentApi.Application.Mappings;
using MediatR;

namespace PaymentSystem.PaymentApi.Application.Features.Payments.GetPayment;

public sealed class GetPaymentQueryHandler(IPaymentRepository paymentRepository)
    : IRequestHandler<GetPaymentQuery, PaymentResponse?>
{
    public async Task<PaymentResponse?> Handle(GetPaymentQuery request, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetByIdAsync(request.Id, cancellationToken);
        return payment?.ToResponse();
    }
}
