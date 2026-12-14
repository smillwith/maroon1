namespace Maroon1.Functions.Chat;

public sealed record SmsInboundResult(
    bool Handled,
    string? SkipReason = null,
    bool InboundPersisted = false,
    bool Duplicate = false,
    bool OutboundSent = false,
    string? AgentStatus = null);
