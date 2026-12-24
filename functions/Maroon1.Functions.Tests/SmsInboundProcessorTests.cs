using Maroon1.Agent;
using Maroon1.Functions.Chat;
using Maroon1.Functions.Twilio;
using Maroon1.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Maroon1.Functions.Tests;

public class SmsInboundProcessorTests
{
  [Fact]
  public async Task Rejects_invalid_signature_when_auth_token_is_configured()
  {
    var processor = CreateProcessor(new TwilioOptions { AuthToken = "secret" }, sqlConfigured: true);
    var context = new DefaultHttpContext();
    context.Request.Headers["X-Twilio-Signature"] = "nope";
    context.Request.Path = "/api/webhook";
    context.Request.Host = new HostString("example.test");
    context.Request.Scheme = "https";

    var (status, result) = await processor.ProcessAsync(
      context.Request,
      "MessageSid=SM1&From=%2B15555550100&Body=hi",
      "application/x-www-form-urlencoded",
      Guid.NewGuid());

    Assert.Equal(StatusCodes.Status403Forbidden, status);
    Assert.Equal("invalid_signature", result.SkipReason);
  }

  [Fact]
  public async Task Skips_agent_on_duplicate_message_sid()
  {
    var store = new RecordingChatStore { DuplicateSid = "SMDUP" };
    var subscribers = new FakeSubscribers();
    var phone = "+15555550100";
    subscribers.Items[phone] = new Subscriber
    {
      Id = Guid.NewGuid(),
      PhoneNumber = phone,
      LastChatAgentId = ChatAgentIds.Default,
    };
    var agent = new ThrowingAgent();
    var processor = CreateProcessor(
      new TwilioOptions(),
      sqlConfigured: true,
      store,
      subscribers,
      agent);

    var context = new DefaultHttpContext();
    var (status, result) = await processor.ProcessAsync(
      context.Request,
      "MessageSid=SMDUP&From=%2B15555550100&Body=hi",
      "application/x-www-form-urlencoded",
      Guid.NewGuid());

    Assert.Equal(StatusCodes.Status200OK, status);
    Assert.True(result.Duplicate);
    Assert.False(agent.Invoked);
  }

  [Fact]
  public async Task Unregistered_number_does_not_create_conversation()
  {
    var store = new RecordingChatStore();
    var sender = new RecordingSmsSender();
    var processor = CreateProcessor(
      new TwilioOptions { EnrollMessage = "Please register." },
      sqlConfigured: true,
      store,
      new FakeSubscribers(),
      new ThrowingAgent(),
      sender);

    var context = new DefaultHttpContext();
    var (status, result) = await processor.ProcessAsync(
      context.Request,
      "MessageSid=SMNEW&From=%2B15555550199&Body=hello",
      "application/x-www-form-urlencoded",
      Guid.NewGuid());

    Assert.Equal(StatusCodes.Status200OK, status);
    Assert.Equal("unregistered", result.SkipReason);
    Assert.Empty(store.Appends);
    Assert.Equal("Please register.", sender.LastBody);
  }

  [Fact]
  public async Task Skips_transcript_and_agent_when_last_chat_agent_not_set()
  {
    var store = new RecordingChatStore();
    var subscribers = new FakeSubscribers();
    var phone = "+15555550100";
    subscribers.Items[phone] = new Subscriber { Id = Guid.NewGuid(), PhoneNumber = phone };
    var agent = new ThrowingAgent();
    var processor = CreateProcessor(
      new TwilioOptions(),
      sqlConfigured: true,
      store,
      subscribers,
      agent);

    var context = new DefaultHttpContext();
    var (status, result) = await processor.ProcessAsync(
      context.Request,
      "MessageSid=SMNEW&From=%2B15555550100&Body=hello",
      "application/x-www-form-urlencoded",
      Guid.NewGuid());

    Assert.Equal(StatusCodes.Status200OK, status);
    Assert.Equal("agent_not_selected", result.SkipReason);
    Assert.Empty(store.Appends);
    Assert.False(agent.Invoked);
  }

  private static SmsInboundProcessor CreateProcessor(
    TwilioOptions twilio,
    bool sqlConfigured,
    RecordingChatStore? store = null,
    FakeSubscribers? subscribers = null,
    IAgentConversationClient? agent = null,
    RecordingSmsSender? sender = null)
  {
    store ??= new RecordingChatStore();
    subscribers ??= new FakeSubscribers();
    agent ??= new ThrowingAgent();
    sender ??= new RecordingSmsSender();
    var protector = new MessageProtector();
    var chatService = new AgentChatService(
      store,
      new StubAgentRequestLogRepository(),
      protector,
      new SubscriberMessageKeyProvider(subscribers),
      agent,
      new StubChatAgentRepository(),
      NullLogger<AgentChatService>.Instance);
    return new SmsInboundProcessor(
      new ToggleSqlFactory(sqlConfigured),
      subscribers,
      store,
      protector,
      new SubscriberMessageKeyProvider(subscribers),
      chatService,
      sender,
      Options.Create(twilio),
      NullLogger<SmsInboundProcessor>.Instance);
  }

  private sealed class StubChatAgentRepository : IChatAgentRepository
  {
    public Task<IReadOnlyList<ChatAgent>> ListActiveAsync(CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<ChatAgent>>([ActiveDefault()]);

    public Task<ChatAgent?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
      Task.FromResult(string.Equals(id, ChatAgentIds.Default, StringComparison.Ordinal) ? ActiveDefault() : null);

    private static ChatAgent ActiveDefault() => new()
    {
      Id = ChatAgentIds.Default,
      DisplayName = "Default",
      FoundryAgentName = "foundry",
      IsActive = true,
    };
  }

  private sealed class ToggleSqlFactory(bool configured) : ISqlConnectionFactory
  {
    public bool IsConfigured => configured;

    public SqlConnection CreateConnection() => throw new InvalidOperationException();
  }

  private sealed class FakeSubscribers : ISubscriberRepository
  {
    public Dictionary<string, Subscriber> Items { get; } = new(StringComparer.Ordinal);

    public Task<Subscriber?> GetByPhoneAsync(string phoneNumber, CancellationToken cancellationToken = default) =>
      Task.FromResult(Items.TryGetValue(phoneNumber, out var row) ? row : null);

    public Task<Subscriber?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
      Task.FromResult(Items.Values.FirstOrDefault(s => s.Id == id));

    public Task<Guid> InsertAsync(Subscriber subscriber, CancellationToken cancellationToken = default) =>
      throw new NotSupportedException();

    public Task UpdateLastChatAgentIdAsync(
      Guid subscriberId,
      string chatAgentId,
      CancellationToken cancellationToken = default) =>
      Task.CompletedTask;

    public Task<string?> EnsureMessageProtectionKeyAsync(Guid subscriberId, CancellationToken cancellationToken = default) =>
      Task.FromResult<string?>(null);
  }

  private sealed class RecordingSmsSender : ISmsSender
  {
    public bool CanSend => true;

    public string? LastBody { get; private set; }

    public Task<string?> SendAsync(string toE164, string body, CancellationToken cancellationToken = default)
    {
      LastBody = body;
      return Task.FromResult<string?>("SMout");
    }
  }

  private sealed class ThrowingAgent : IAgentConversationClient
  {
    public bool IsConfigured => true;

    public bool Invoked { get; private set; }

    public Task<AgentConversationResult> AskAsync(string question, CancellationToken cancellationToken = default) =>
      throw new NotSupportedException();

    public Task<AgentInvocationResult> InvokeAsync(
      AgentInvocationRequest request,
      CancellationToken cancellationToken = default)
    {
      Invoked = true;
      throw new InvalidOperationException("agent should not be called");
    }
  }

  private sealed class RecordingChatStore : IChatStore
  {
    public string? DuplicateSid { get; init; }

    public List<AcceptedMessageInsert> Appends { get; } = [];

    public Task CompleteAgentAttemptAsync(AgentRequestLogComplete complete, CancellationToken cancellationToken = default) =>
      Task.CompletedTask;

    public Task<Conversation?> GetActiveConversationAsync(
      Guid subscriberId,
      string chatAgentId,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<Conversation?>(null);

    public Task<IReadOnlyList<Message>> ListRecentMessagesAsync(
      Guid subscriberId,
      string chatAgentId,
      int take = IChatStore.DefaultRecentMessageTake,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<Message>>([]);

    public Task<IReadOnlyList<Message>> ListRecentMessagesByConversationAsync(
      Guid conversationId,
      int take = IChatStore.DefaultRecentMessageTake,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<Message>>([]);

    public Task<Guid> LogAgentAttemptAsync(AgentRequestLogInsert log, CancellationToken cancellationToken = default) =>
      Task.FromResult(Guid.NewGuid());

    public Task<AppendAcceptedMessageResult?> TryAppendAcceptedMessageAsync(
      AcceptedMessageInsert message,
      CancellationToken cancellationToken = default)
    {
      if (DuplicateSid is not null && message.TwilioMessageSid == DuplicateSid)
      {
        var conversation = new Conversation { Id = Guid.NewGuid(), SubscriberId = message.SubscriberId };
        var existing = new Message { Id = Guid.NewGuid(), ConversationId = conversation.Id, Body = message.Body };
        return Task.FromResult<AppendAcceptedMessageResult?>(
          new AppendAcceptedMessageResult(conversation, existing, false, AlreadyExisted: true));
      }

      Appends.Add(message);
      var created = new Conversation { Id = Guid.NewGuid(), SubscriberId = message.SubscriberId };
      var row = new Message { Id = Guid.NewGuid(), ConversationId = created.Id, Body = message.Body };
      return Task.FromResult<AppendAcceptedMessageResult?>(
        new AppendAcceptedMessageResult(created, row, true, false));
    }
  }
}