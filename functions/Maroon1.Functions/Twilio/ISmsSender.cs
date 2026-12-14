namespace Maroon1.Functions.Twilio;

public interface ISmsSender
{
    bool CanSend { get; }

    Task<string?> SendAsync(string toE164, string body, CancellationToken cancellationToken = default);
}
