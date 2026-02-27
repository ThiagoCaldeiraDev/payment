namespace PaymentSystem.PaymentApi.Application.Exceptions;

public sealed class NotFoundException(string name, object key) : Exception($"{name} with key ({key}) was not found.");
