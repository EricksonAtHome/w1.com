using System.Collections.Concurrent;
using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Events;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Persistence;
using ArabicDiraco.Infrastructure.Persistence.Cms;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>A consumer of product.created that records what it got and can be told to fail.</summary>
public sealed class RecordingEventConsumer : IPlatformEventConsumer
{
    public const string ConsumerName = "test-recorder";
    public string Name => ConsumerName;
    public string Description => "Records product.created events for tests.";
    public int MaxAttempts => 3;
    public volatile bool Fail;
    public ConcurrentQueue<string> Received { get; } = new();

    public bool Handles(PlatformEventDefinition definition) => definition.Type == "product.created";

    public Task HandleAsync(PlatformEventEnvelope envelope, IServiceProvider services, CancellationToken ct)
    {
        Received.Enqueue(envelope.EventId);
        if (Fail) throw new InvalidOperationException("The downstream system is down.");
        return Task.CompletedTask;
    }
}

/// <summary>The API with delivery left to the test (no background worker) and one recording consumer.</summary>
public sealed class EventWebApplicationFactory : CustomWebApplicationFactory
{
    public RecordingEventConsumer Consumer { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["PlatformEvents:WorkerEnabled"] = "false" }));
        builder.ConfigureServices(services => services.AddSingleton<IPlatformEventConsumer>(Consumer));
    }

    /// <summary>Runs one delivery pass, as the worker would, optionally as if it were later.</summary>
    public Task<int> DeliverAsync(DateTime? asOfUtc = null) =>
        Services.GetRequiredService<PlatformEventProcessor>().ProcessDueAsync("test-worker", 200, CancellationToken.None, asOfUtc);
}

/// <summary>
/// DIRACO 3.0 §16 over HTTP and on the database: events written with the change they describe, per-consumer delivery,
/// retries with backoff, dead letters and replay, payload classification, developer webhooks, correlation with
/// approvals, idempotency, and the database guard.
/// </summary>
public class PlatformEventIntegrationTests : PlatformApiTestBase, IClassFixture<EventWebApplicationFactory>
{
    private readonly EventWebApplicationFactory _events;

    public PlatformEventIntegrationTests(EventWebApplicationFactory factory) : base(factory) => _events = factory;

    private static string Suffix() => Guid.NewGuid().ToString("N")[..6];

    /// <summary>The newest event of a type whose payload has <paramref name="field"/> = <paramref name="value"/>.</summary>
    private static async Task<JsonNode> FindEvent(HttpClient admin, string type, string field, string value)
    {
        var list = await Get(admin, $"/api/v1/platform/events?type={type}&pageSize=200");
        list.Status.Should().Be(HttpStatusCode.OK, list.Body?.ToJsonString());
        foreach (var item in list.Json["items"]!.AsArray())
        {
            var detail = await Get(admin, $"/api/v1/platform/events/{item!["eventId"]}");
            if (detail.Json["data"]?[field]?.ToString() == value) return detail.Json;
        }
        throw new InvalidOperationException($"No {type} event with {field} = {value}.");
    }

    private static Task<Reply> Detail(HttpClient client, JsonNode ev) => Get(client, $"/api/v1/platform/events/{ev["eventId"]}");

    private static JsonNode Delivery(JsonNode detail, string consumer) =>
        detail["deliveries"]!.AsArray().Single(d => d!["consumer"]!.GetValue<string>() == consumer)!;

    [Fact]
    public async Task Events_are_written_with_the_change_and_each_consumer_gets_them_once()
    {
        var admin = await As("superadmin@diraco.com");
        var key = $"evt-a-{Suffix()}";
        (await Post(admin, "/api/v1/products", new { key, name = "Event product", description = "Test" })).Status.Should().Be(HttpStatusCode.Created);

        var created = await FindEvent(admin, "product.created", "productKey", key);
        created["status"]!.GetValue<string>().Should().Be("pending", "nothing delivers until the worker runs");
        created["version"]!.GetValue<int>().Should().Be(1);
        created["source"]!.GetValue<string>().Should().Be("products");
        created["classification"]!.GetValue<string>().Should().Be("internal");
        created["eventId"]!.GetValue<string>().Should().StartWith("evt_");
        created["data"]!["status"]!.GetValue<string>().Should().Be("draft");
        created["actorEmail"]!.GetValue<string>().Should().Be("superadmin@diraco.com");
        created["deliveries"]!.AsArray().Should().BeEmpty();

        (await Post(admin, $"/api/v1/products/{key}/status", new { status = "retired" })).Status.Should().Be(HttpStatusCode.OK);
        var changed = await FindEvent(admin, "product.status_changed", "productKey", key);
        changed["data"]!["from"]!.GetValue<string>().Should().Be("draft");
        changed["data"]!["to"]!.GetValue<string>().Should().Be("retired");

        _events.Consumer.Fail = false;
        await _events.DeliverAsync();
        var delivered = (await Detail(admin, created)).Json;
        delivered["status"]!.GetValue<string>().Should().Be("delivered");
        var delivery = Delivery(delivered, RecordingEventConsumer.ConsumerName);
        delivery["status"]!.GetValue<string>().Should().Be("succeeded");
        delivery["attempts"]!.GetValue<int>().Should().Be(1);
        (await Detail(admin, changed)).Json["status"]!.GetValue<string>().Should().Be("no_consumers", "nothing in this build listens to status changes");

        await _events.DeliverAsync();
        var id = created["eventId"]!.GetValue<string>();
        _events.Consumer.Received.Count(e => e == id).Should().Be(1, "a delivery that succeeded is never repeated");

        var catalogue = (await Get(admin, "/api/v1/platform/events/catalogue")).Json;
        var type = catalogue["types"]!.AsArray().Single(t => t!["type"]!.GetValue<string>() == "product.created")!;
        type["consumers"]!.AsArray().Select(c => c!.GetValue<string>()).Should().Contain(RecordingEventConsumer.ConsumerName);
        type["count"]!.GetValue<int>().Should().BeGreaterThan(0);
        catalogue["types"]!.AsArray().Single(t => t!["type"]!.GetValue<string>() == "content.article.published")!["consumers"]!.AsArray()
            .Select(c => c!.GetValue<string>()).Should().Contain(DeveloperWebhooksConsumer.ConsumerName);
        (await Get(admin, "/api/v1/platform/events/consumers")).Json.AsArray()
            .Select(c => c!["name"]!.GetValue<string>()).Should().Contain(new[] { RecordingEventConsumer.ConsumerName, DeveloperWebhooksConsumer.ConsumerName });
    }

    [Fact]
    public async Task A_failing_consumer_is_retried_then_dead_lettered_and_a_replay_with_a_reason_delivers_it()
    {
        var admin = await As("superadmin@diraco.com");
        var key = $"evt-f-{Suffix()}";
        (await Post(admin, "/api/v1/products", new { key, name = "Failing product" })).Status.Should().Be(HttpStatusCode.Created);
        var ev = await FindEvent(admin, "product.created", "productKey", key);
        var id = ev["eventId"]!.GetValue<string>();

        _events.Consumer.Fail = true;
        try
        {
            await _events.DeliverAsync();
            var first = (await Detail(admin, ev)).Json;
            var d1 = Delivery(first, RecordingEventConsumer.ConsumerName);
            d1["status"]!.GetValue<string>().Should().Be("pending");
            d1["attempts"]!.GetValue<int>().Should().Be(1);
            d1["lastError"]!.GetValue<string>().Should().Contain("downstream system is down");
            d1["nextAttemptAtUtc"]!.GetValue<DateTime>().Should().BeAfter(DateTime.UtcNow, "the next attempt waits");
            first["status"]!.GetValue<string>().Should().Be("pending");
            first["error"]!.GetValue<string>().Should().StartWith(RecordingEventConsumer.ConsumerName);
            var failingWhileRetrying = (await Get(admin, "/api/v1/platform/events/stats")).Json["failingLast24h"]!.GetValue<int>();
            failingWhileRetrying.Should().BeGreaterThan(0, "a delivery that failed and will be tried again is failing now");

            await _events.DeliverAsync();
            Delivery((await Detail(admin, ev)).Json, RecordingEventConsumer.ConsumerName)["attempts"]!.GetValue<int>().Should().Be(1, "not due yet");

            await _events.DeliverAsync(DateTime.UtcNow.AddHours(2));
            await _events.DeliverAsync(DateTime.UtcNow.AddHours(4));
            var dead = (await Detail(admin, ev)).Json;
            var d3 = Delivery(dead, RecordingEventConsumer.ConsumerName);
            d3["status"]!.GetValue<string>().Should().Be("dead_letter");
            d3["attempts"]!.GetValue<int>().Should().Be(3);
            dead["status"]!.GetValue<string>().Should().Be("dead_letter");
            await _events.DeliverAsync(DateTime.UtcNow.AddHours(8));
            _events.Consumer.Received.Count(e => e == id).Should().Be(3, "a dead letter is not tried again on its own");

            var letters = (await Get(admin, $"/api/v1/platform/events/dead-letters?consumer={RecordingEventConsumer.ConsumerName}")).Json.AsArray();
            var letter = letters.Single(l => l!["eventId"]!.GetValue<string>() == id)!;
            var deliveryId = letter["deliveryId"]!.GetValue<string>();
            var stats = (await Get(admin, "/api/v1/platform/events/stats")).Json;
            stats["events"]!["dead_letter"]!.GetValue<int>().Should().BeGreaterThan(0);
            stats["deliveries"]!["dead_letter"]!.GetValue<int>().Should().BeGreaterThan(0);
            stats["failingLast24h"]!.GetValue<int>().Should().Be(failingWhileRetrying - 1, "a dead letter is counted as failed, not as still retrying");

            (await Post(admin, $"/api/v1/platform/events/deliveries/{deliveryId}/replay", new { reason = "fix" })).Status
                .Should().Be(HttpStatusCode.BadRequest, "a replay needs a reason of at least ten characters");
            var listener = await As("listener@diraco.com");
            (await Post(listener, $"/api/v1/platform/events/deliveries/{deliveryId}/replay", new { reason = "I would like to try again" })).Status
                .Should().Be(HttpStatusCode.Forbidden);

            _events.Consumer.Fail = false;
            var replayed = await Post(admin, $"/api/v1/platform/events/deliveries/{deliveryId}/replay", new { reason = "The downstream system is back up" });
            replayed.Status.Should().Be(HttpStatusCode.OK, replayed.Body?.ToJsonString());
            var again = Delivery(replayed.Json, RecordingEventConsumer.ConsumerName);
            again["status"]!.GetValue<string>().Should().Be("pending");
            again["attempts"]!.GetValue<int>().Should().Be(0);
            again["replayCount"]!.GetValue<int>().Should().Be(1);
            replayed.Json["status"]!.GetValue<string>().Should().Be("pending");
            (await Post(admin, $"/api/v1/platform/events/deliveries/{deliveryId}/replay", new { reason = "The downstream system is back up" }))
                .ErrorCode.Should().Be("NOT_DEAD_LETTER");

            await _events.DeliverAsync();
            var done = (await Detail(admin, ev)).Json;
            done["status"]!.GetValue<string>().Should().Be("delivered");
            Delivery(done, RecordingEventConsumer.ConsumerName)["status"]!.GetValue<string>().Should().Be("succeeded");
            _events.Consumer.Received.Count(e => e == id).Should().Be(4);

            var trail = await Audit(admin, "action=events.delivery.replay");
            trail.Should().Contain(a => a!["entityId"]!.GetValue<string>() == deliveryId);
        }
        finally
        {
            _events.Consumer.Fail = false;
        }
    }

    [Fact]
    public async Task Reading_needs_permission_and_personal_payloads_need_manage()
    {
        var admin = await As("superadmin@diraco.com");
        var listener = await As("listener@diraco.com");
        (await Get(listener, "/api/v1/platform/events")).Status.Should().Be(HttpStatusCode.Forbidden);
        (await Get(listener, "/api/v1/platform/events/catalogue")).Status.Should().Be(HttpStatusCode.Forbidden);

        var suffix = Suffix();
        var register = await Post(Factory.CreateClient(), "/api/v1/auth/register", new
        {
            email = $"evt_{suffix}@diraco.com", username = $"evt_{suffix}", password = "P@ssword1234!", displayName = $"Event {suffix}"
        });
        register.Status.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Created);
        var userId = await UserId(admin, $"evt_{suffix}@diraco.com");
        var registered = await FindEvent(admin, "user.registered", "userId", userId);
        registered["classification"]!.GetValue<string>().Should().Be("personal");
        registered["dataHidden"]!.GetValue<bool>().Should().BeFalse();
        registered["actorUserId"]!.GetValue<string>().Should().Be(userId);

        var role = await Post(admin, "/api/v1/cms/roles", new
        {
            name = $"Event reader {suffix}",
            permissions = new { rules = new object[] { new { resource = "platform-events", actions = new[] { "read" } } } }
        });
        role.Status.Should().Be(HttpStatusCode.Created, role.Body?.ToJsonString());
        var editorId = await UserId(admin, "editor@diraco.com");
        (await Put(admin, $"/api/v1/cms/access/users/{editorId}", new { roles = new[] { "editor", role.Json["key"]!.GetValue<string>() } }))
            .Status.Should().Be(HttpStatusCode.OK);
        try
        {
            var editor = await As("editor@diraco.com");
            var access = (await Get(editor, "/api/v1/platform/events/access")).Json;
            access["canRead"]!.GetValue<bool>().Should().BeTrue();
            access["canReadSensitive"]!.GetValue<bool>().Should().BeFalse();
            access["canReplay"]!.GetValue<bool>().Should().BeFalse();

            var hidden = (await Detail(editor, registered)).Json;
            hidden["dataHidden"]!.GetValue<bool>().Should().BeTrue();
            hidden["data"].Should().BeNull();
            hidden["actorUserId"].Should().BeNull();
            hidden["actorEmail"].Should().BeNull();
            hidden["type"]!.GetValue<string>().Should().Be("user.registered", "the reader still sees that it happened");
        }
        finally
        {
            (await Put(admin, $"/api/v1/cms/access/users/{editorId}", new { roles = new[] { "editor" } })).Status.Should().Be(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Published_articles_reach_subscribed_developer_webhooks_exactly_once()
    {
        var admin = await As("superadmin@diraco.com");
        Guid endpointId;
        using (var scope = _events.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
            var app = await db.DeveloperApplications.OrderBy(a => a.CreatedAtUtc).FirstAsync();
            var endpoint = new WebhookEndpoint
            {
                ApplicationId = app.Id, Url = "https://hooks.invalid/diraco", SecretHash = "test", Events = "content.article.published",
                Status = WebhookEndpointStatus.Active
            };
            db.WebhookEndpoints.Add(endpoint);
            await db.SaveChangesAsync();
            endpointId = endpoint.Id;
        }

        var editor = await As("editor@diraco.com");
        var title = $"Event article {Suffix()}";
        var article = await Post(editor, "/api/v1/news", new
        {
            title, summary = "Summary.", content = "Body of the article.", coverImageUrl = (string?)null, audioVersionUrl = (string?)null,
            publisher = "Arabic Diraco News", isBreakingNews = false, isFeatured = false, isProfessionalNews = true,
            scheduledPublishAtUtc = (DateTime?)null, categoryIds = (List<Guid>?)null, tags = new[] { "events" }
        });
        article.Status.Should().Be(HttpStatusCode.Created, article.Body?.ToJsonString());
        var articleId = article.Json["id"]!.GetValue<string>();

        var ev = await FindEvent(admin, "content.article.published", "articleId", articleId);
        ev["classification"]!.GetValue<string>().Should().Be("public");
        ev["data"]!["title"]!.GetValue<string>().Should().Be(title);

        await _events.DeliverAsync();
        var detail = (await Detail(admin, ev)).Json;
        detail["status"]!.GetValue<string>().Should().Be("delivered");
        Delivery(detail, DeveloperWebhooksConsumer.ConsumerName)["status"]!.GetValue<string>().Should().Be("succeeded");

        var eventId = ev["eventId"]!.GetValue<string>();
        using (var scope = _events.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
            var queued = await db.WebhookDeliveries.AsNoTracking().Where(d => d.EventId == eventId && d.WebhookEndpointId == endpointId).ToListAsync();
            queued.Should().ContainSingle();
            queued[0].EventType.Should().Be("content.article.published");
            var payload = JsonNode.Parse(queued[0].PayloadJson)!;
            payload["id"]!.GetValue<string>().Should().Be(eventId);
            payload["type"]!.GetValue<string>().Should().Be("content.article.published");
            payload["data"]!["articleId"]!.GetValue<string>().Should().Be(articleId);

            // The same event again (after a crash or a replay) queues nothing new.
            var webhooks = scope.ServiceProvider.GetRequiredService<IWebhookService>();
            (await webhooks.QueuePlatformEventAsync(eventId, "content.article.published", 1, DateTime.UtcNow, (JsonObject)payload["data"]!.DeepClone()))
                .Should().Be(0);
            (await db.WebhookDeliveries.CountAsync(d => d.EventId == eventId && d.WebhookEndpointId == endpointId)).Should().Be(1);

            var endpoint = await db.WebhookEndpoints.FirstAsync(e => e.Id == endpointId);
            endpoint.Status = WebhookEndpointStatus.Disabled;
            await db.SaveChangesAsync();
        }

        // Updating a published article publishes nothing new.
        var before = (await Get(admin, "/api/v1/platform/events?type=content.article.published&pageSize=1")).Json["total"]!.GetValue<int>();
        using (var scope = _events.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
            var entity = await db.Articles.FirstAsync(a => a.Id == Guid.Parse(articleId));
            entity.Summary = "Changed summary.";
            await db.SaveChangesAsync();
        }
        (await Get(admin, "/api/v1/platform/events?type=content.article.published&pageSize=1")).Json["total"]!.GetValue<int>().Should().Be(before);
    }

    [Fact]
    public async Task Ledger_postings_and_approvals_publish_financial_and_correlated_events()
    {
        var admin = await As("superadmin@diraco.com");
        var entity = $"le-evt-{Suffix()}";
        await EnterpriseIntegrationTests.CreateEntity(admin, entity);
        var acc = await EnterpriseIntegrationTests.StarterChart(admin, entity);
        var draft = await EnterpriseIntegrationTests.Draft(admin, entity, "2026-06-10", "Consulting invoice",
            EnterpriseIntegrationTests.Line(acc["1100"], debit: "1200"), EnterpriseIntegrationTests.Line(acc["4000"], credit: "1200"));
        var entryId = EnterpriseIntegrationTests.Id(draft);
        (await Post(admin, $"/api/v1/ledger/{entity}/entries/{entryId}/post")).Status.Should().Be(HttpStatusCode.OK);

        var posted = await FindEvent(admin, "ledger.entry.posted", "entryId", entryId);
        posted["classification"]!.GetValue<string>().Should().Be("financial");
        posted["data"]!["legalEntity"]!.GetValue<string>().Should().Be(entity);
        posted["data"]!["totalMinor"]!.GetValue<long>().Should().Be(120000);
        posted["data"]!["currency"]!.GetValue<string>().Should().Be("AED");
        posted["data"]!["entryDate"]!.GetValue<string>().Should().Be("2026-06-10");
        posted["data"]!["number"]!.GetValue<int>().Should().Be(1);
        posted["idempotencyKey"]!.GetValue<string>().Should().Be($"ledger-entry:{entryId}");

        var reversal = await Post(admin, $"/api/v1/ledger/{entity}/entries/{entryId}/reverse", new { entryDate = "2026-06-11" });
        reversal.Status.Should().Be(HttpStatusCode.Created, reversal.Body?.ToJsonString());
        var reversed = await FindEvent(admin, "ledger.entry.reversed", "reversalOfEntryId", entryId);
        reversed["data"]!["entryId"]!.GetValue<string>().Should().Be(EnterpriseIntegrationTests.Id(reversal.Json));
        reversed["data"]!["number"]!.GetValue<int>().Should().Be(2);

        // A posting that needs approval: the vote and the posting it runs share one correlation id.
        var suffix = Suffix();
        var role = await Post(admin, "/api/v1/cms/roles", new
        {
            name = $"Bookkeeper {entity}",
            permissions = new { rules = new object[] { new { resource = $"ledger:{entity}", actions = new[] { "read", "create", "update", "publish" }, requireApproval = new[] { "publish" } } } }
        });
        role.Status.Should().Be(HttpStatusCode.Created, role.Body?.ToJsonString());
        var editorId = await UserId(admin, "editor@diraco.com");
        (await Put(admin, $"/api/v1/cms/access/users/{editorId}", new { roles = new[] { role.Json["key"]!.GetValue<string>() } })).Status.Should().Be(HttpStatusCode.OK);
        try
        {
            var editor = await As("editor@diraco.com");
            var second = await EnterpriseIntegrationTests.Draft(editor, entity, "2026-06-12", $"Invoice {suffix}",
                EnterpriseIntegrationTests.Line(acc["1100"], debit: "50"), EnterpriseIntegrationTests.Line(acc["4000"], credit: "50"));
            var request = await Post(editor, "/api/v1/cms/approvals", new
            {
                operation = "ledger.post", input = new { entity, entry = EnterpriseIntegrationTests.Id(second) }, reason = "Month end"
            });
            request.Status.Should().Be(HttpStatusCode.Created, request.Body?.ToJsonString());
            var requestId = request.Json["id"]!.GetValue<string>();
            (await Post(admin, $"/api/v1/cms/approvals/{requestId}/approve", new { note = "Checked" })).Status.Should().Be(HttpStatusCode.OK);

            var correlated = (await Get(admin, $"/api/v1/platform/events?correlation=approval:{requestId}")).Json["items"]!.AsArray()
                .Select(i => i!["type"]!.GetValue<string>()).ToList();
            correlated.Should().BeEquivalentTo(new[] { "approval.decided", "ledger.entry.posted" });
            var decided = await FindEvent(admin, "approval.decided", "requestId", requestId);
            decided["data"]!["decision"]!.GetValue<string>().Should().Be("approved");
            decided["data"]!["status"]!.GetValue<string>().Should().Be("approved");
            decided["data"]!["operation"]!.GetValue<string>().Should().Be("ledger.post");
            decided["data"]!["impact"]!.GetValue<string>().Should().Be("high");
        }
        finally
        {
            (await Put(admin, $"/api/v1/cms/access/users/{editorId}", new { roles = new[] { "editor" } })).Status.Should().Be(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Publishing_with_an_idempotency_key_keeps_the_first_event_and_bad_payloads_are_refused()
    {
        var key = $"test:{Suffix()}";
        using var scope = _events.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var data = new { projectKey = "test-project", name = "Test project", approvalRequestId = Guid.NewGuid() };

        (await PlatformEvents.StageOnceAsync(db, "technology.project.approved", 1, key, data)).Should().NotBeNull();
        (await PlatformEvents.StageOnceAsync(db, "technology.project.approved", 1, key, data)).Should().BeNull("the first is still waiting in this unit of work");
        await db.SaveChangesAsync();
        (await PlatformEvents.StageOnceAsync(db, "technology.project.approved", 1, key, data)).Should().BeNull("the first is saved");
        (await db.OutboxMessages.CountAsync(m => m.IdempotencyKey == key)).Should().Be(1);

        var unknown = () => PlatformEvents.Stage(db, "nobody.knows", 1, new { });
        unknown.Should().Throw<InvalidOperationException>().WithMessage("*not in the event catalogue*");
        var extra = () => PlatformEvents.Stage(db, "technology.project.approved", 1, new { projectKey = "p", name = "n", approvalRequestId = Guid.NewGuid(), secret = "x" });
        extra.Should().Throw<InvalidOperationException>().WithMessage("*doesn't match its schema*");
        db.OutboxMessages.Local.Should().NotContain(m => m.Payload.Contains("\"secret\""));
    }

    [Fact]
    public async Task The_database_refuses_to_change_what_an_event_says()
    {
        using var scope = _events.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
        if (!CmsMigrator.IsPostgres(db)) return; // The guard is a PostgreSQL trigger.

        var message = PlatformEvents.Stage(db, "technology.project.approved", 1,
            new { projectKey = "guarded", name = "Guarded", approvalRequestId = Guid.NewGuid() });
        await db.SaveChangesAsync();
        var id = message.EventId;

        var change = async () => await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"OutboxMessages\" SET \"Payload\" = '{{}}' WHERE \"EventId\" = {id}");
        (await change.Should().ThrowAsync<Exception>()).Which.ToString().Should().Contain("can't be changed");
        var retype = async () => await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"OutboxMessages\" SET \"Type\" = 'product.created' WHERE \"EventId\" = {id}");
        await retype.Should().ThrowAsync<Exception>();

        (await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"OutboxMessages\" SET \"Status\" = 'no_consumers' WHERE \"EventId\" = {id}"))
            .Should().Be(1, "the delivery state may change");
        (await db.CmsSchemaMigrations.AnyAsync(m => m.Id == "20261211_10_event_registry")).Should().BeTrue();
    }
}
