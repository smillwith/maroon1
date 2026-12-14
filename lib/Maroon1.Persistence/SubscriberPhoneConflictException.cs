namespace Maroon1.Persistence;

public sealed class SubscriberPhoneConflictException(string phoneNumber, Exception inner)
    : Exception($"A subscriber already exists for phone {phoneNumber}.", inner)
{
    public string PhoneNumber { get; } = phoneNumber;
}
