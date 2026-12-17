namespace Maroon1.Persistence.Tests;

public class ChatWorkItemRepositoryTests
{
    [Fact]
    public async Task Enqueue_then_list_pending_returns_queued_item()
    {
        var repo = new FakeChatWorkItemRepository();
        var subscriberId = Guid.NewGuid();

        var queued = await repo.EnqueueAsync(new ChatWorkItemEnqueue(
            subscriberId,
            Guid.NewGuid(),
            MessageChannel.Web,
            "hello",
            Guid.NewGuid()));

        var pending = await repo.ListPendingBySubscriberAsync(subscriberId);

        Assert.Equal(ChatWorkItemStatus.Queued, queued.Status);
        Assert.Equal(queued.Id, Assert.Single(pending).Id);
    }

    [Fact]
    public async Task Dequeue_claims_oldest_queued_and_complete_removes_from_pending()
    {
        var repo = new FakeChatWorkItemRepository();
        var subscriberId = Guid.NewGuid();
        var first = await repo.EnqueueAsync(new ChatWorkItemEnqueue(
            subscriberId, Guid.NewGuid(), MessageChannel.Web, "a", Guid.NewGuid()));
        await repo.EnqueueAsync(new ChatWorkItemEnqueue(
            subscriberId, Guid.NewGuid(), MessageChannel.Web, "b", Guid.NewGuid()));

        var claimed = await repo.DequeueAsync();

        Assert.NotNull(claimed);
        Assert.Equal(first.Id, claimed.Id);
        Assert.Equal(ChatWorkItemStatus.Processing, claimed.Status);
        Assert.Equal(1, claimed.AttemptCount);

        await repo.CompleteAsync(claimed.Id, Guid.NewGuid());
        var pending = await repo.ListPendingBySubscriberAsync(subscriberId);
        Assert.Single(pending);
        Assert.Equal("b", pending[0].Body);
    }

    [Fact]
    public async Task Dequeue_reclaims_processing_item_after_lease_expires()
    {
        var repo = new FakeChatWorkItemRepository();
        await repo.EnqueueAsync(new ChatWorkItemEnqueue(
            Guid.NewGuid(), Guid.NewGuid(), MessageChannel.Web, "stale", Guid.NewGuid()));

        var first = await repo.DequeueAsync(leaseSeconds: 0);
        Assert.NotNull(first);
        repo.Items.Single().LeaseExpiresAtUtc = DateTime.UtcNow.AddSeconds(-1);

        var reclaimed = await repo.DequeueAsync();

        Assert.NotNull(reclaimed);
        Assert.Equal(first.Id, reclaimed.Id);
        Assert.Equal(2, reclaimed.AttemptCount);
    }
}
