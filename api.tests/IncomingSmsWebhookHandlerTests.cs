using System.Text;
using Maroon1.Api.Models;
using Maroon1.Api.Stores;
using Maroon1.Api.Twilio;
using Maroon1.Api.Webhooks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace Maroon1.Api.Tests;

public class IncomingSmsWebhookHandlerTests
{
    [Fact]
    public async Task HandleAsync_persists_log_and_returns_empty_TwiML()
    {
        var store = new FakeIncomingSmsLogStore();
        var handler = new IncomingSmsWebhookHandler(
            new AcceptAllValidator(),
            store,
            NullLogger<IncomingSmsWebhookHandler>.Instance);

        var context = CreateFormContext(
            "MessageSid=SM123&From=%2B15005550006&To=%2B15005550009&Body=Hello");

        var result = await handler.HandleAsync(context.Request, CancellationToken.None);

        var status = Assert.IsAssignableFrom<IStatusCodeHttpResult>(result);
        Assert.Equal(200, status.StatusCode);
        Assert.Equal("ContentHttpResult", result.GetType().Name);
        Assert.NotNull(store.LastInserted);
        Assert.Equal("SM123", store.LastInserted!.MessageSid);
        Assert.Equal("Hello", store.LastInserted.Body);
    }

    [Fact]
    public async Task HandleAsync_returns_403_when_validation_fails()
    {
        var handler = new IncomingSmsWebhookHandler(
            new RejectAllValidator(),
            new FakeIncomingSmsLogStore(),
            NullLogger<IncomingSmsWebhookHandler>.Instance);

        var context = CreateFormContext("MessageSid=SM123");

        var result = await handler.HandleAsync(context.Request, CancellationToken.None);
        var status = Assert.IsAssignableFrom<IStatusCodeHttpResult>(result);
        Assert.Equal(403, status.StatusCode);
    }

    private static DefaultHttpContext CreateFormContext(string formBody)
    {
        var bytes = Encoding.UTF8.GetBytes(formBody);
        var context = new DefaultHttpContext();
        context.Request.Body = new MemoryStream(bytes);
        context.Request.ContentLength = bytes.Length;
        context.Request.ContentType = "application/x-www-form-urlencoded";
        return context;
    }

    private sealed class FakeIncomingSmsLogStore : IIncomingSmsLogStore
    {
        public IncomingSmsLog? LastInserted { get; private set; }

        public Task<long> InsertAsync(IncomingSmsLog log, CancellationToken cancellationToken = default)
        {
            LastInserted = log;
            return Task.FromResult(1L);
        }
    }

    private sealed class AcceptAllValidator : ITwilioRequestValidator
    {
        public bool IsValidationEnabled => false;

        public bool Validate(HttpRequest request, IReadOnlyDictionary<string, string> formParameters) => true;
    }

    private sealed class RejectAllValidator : ITwilioRequestValidator
    {
        public bool IsValidationEnabled => true;

        public bool Validate(HttpRequest request, IReadOnlyDictionary<string, string> formParameters) => false;
    }
}