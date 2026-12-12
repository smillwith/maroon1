namespace Maroon1.Api.Models;

public sealed class IncomingSmsLog
{
    public long Id { get; set; }

    public required string MessageSid { get; set; }

    public string? AccountSid { get; set; }

    public string? From { get; set; }

    public string? To { get; set; }

    public string? Body { get; set; }

    public int? NumMedia { get; set; }

    public required string RawFormJson { get; set; }

    public DateTime ReceivedAtUtc { get; set; }
}