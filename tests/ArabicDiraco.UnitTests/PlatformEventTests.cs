using System.Text.Json.Nodes;
using FluentAssertions;
using ArabicDiraco.Application.Events;
using ArabicDiraco.Domain.Entities;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>DIRACO 3.0 §16: the event catalogue, payload schemas, the retry schedule and how an event's status follows its deliveries.</summary>
public class PlatformEventTests
{
    private static readonly PlatformEventCatalogue Catalogue = PlatformEventCatalogue.Default;

    [Fact]
    public void The_embedded_catalogue_loads_and_every_type_has_a_strict_schema()
    {
        Catalogue.Events.Should().HaveCountGreaterThanOrEqualTo(9);
        Catalogue.Events.Select(e => e.Type).Should().Contain(new[]
        {
            "user.registered", "product.created", "product.status_changed", "ledger.entry.posted", "ledger.entry.reversed",
            "approval.decided", "content.article.published", "content.episode.published", "technology.project.approved"
        });
        foreach (var e in Catalogue.Events)
        {
            PlatformEventClassifications.All.Should().Contain(e.Classification, e.Type);
            e.SchemaJson["additionalProperties"]!.GetValue<bool>().Should().BeFalse(e.Type);
            e.Title.Should().NotBeNullOrWhiteSpace();
            e.Source.Should().NotBeNullOrWhiteSpace();
        }
        Catalogue.ClassificationLabels.Keys.Should().BeEquivalentTo(PlatformEventClassifications.All);
    }

    [Fact]
    public void Only_content_is_public_and_people_and_money_are_sensitive()
    {
        Catalogue.Events.Where(e => e.IsPublic).Select(e => e.Type).Should().OnlyContain(t => t.StartsWith("content."));
        Catalogue.Find("user.registered", 1)!.IsSensitive.Should().BeTrue();
        Catalogue.Find("ledger.entry.posted", 1)!.IsSensitive.Should().BeTrue();
        Catalogue.Find("ledger.entry.reversed", 1)!.IsSensitive.Should().BeTrue();
        Catalogue.Find("product.created", 1)!.IsSensitive.Should().BeFalse();
    }

    [Fact]
    public void Payloads_are_checked_against_their_schema()
    {
        var ok = new JsonObject
        {
            ["entryId"] = Guid.NewGuid().ToString(), ["legalEntity"] = "diraco-ae", ["number"] = 12, ["entryDate"] = "2026-12-11",
            ["totalMinor"] = 120000, ["currency"] = "AED"
        };
        Catalogue.Validate("ledger.entry.posted", 1, ok).Should().BeEmpty();

        var extra = (JsonObject)ok.DeepClone();
        extra["iban"] = "AE070331234567890123456";
        Catalogue.Validate("ledger.entry.posted", 1, extra).Should().NotBeEmpty("no field may be sent by accident");

        var missing = (JsonObject)ok.DeepClone();
        missing.Remove("currency");
        Catalogue.Validate("ledger.entry.posted", 1, missing).Should().NotBeEmpty();

        var wrongType = (JsonObject)ok.DeepClone();
        wrongType["totalMinor"] = "1200.00";
        Catalogue.Validate("ledger.entry.posted", 1, wrongType).Should().NotBeEmpty("amounts are integers in minor units");

        var badCurrency = (JsonObject)ok.DeepClone();
        badCurrency["currency"] = "aed";
        Catalogue.Validate("ledger.entry.posted", 1, badCurrency).Should().NotBeEmpty();

        var badDate = (JsonObject)ok.DeepClone();
        badDate["entryDate"] = "11-12-2026";
        Catalogue.Validate("ledger.entry.posted", 1, badDate).Should().NotBeEmpty();

        Catalogue.Validate("ledger.entry.posted", 2, ok).Should().ContainSingle().Which.Should().Contain("not in the event catalogue");
        Catalogue.Validate("approval.decided", 1, new JsonObject
        {
            ["requestId"] = Guid.NewGuid().ToString(), ["operation"] = "ledger.post", ["impact"] = "extreme", ["decision"] = "approved",
            ["status"] = "approved", ["approvals"] = 1, ["requiredApprovals"] = 1
        }).Should().NotBeEmpty("impact is one of the four classes");
    }

    [Fact]
    public void A_catalogue_with_mistakes_is_refused()
    {
        static string Doc(string events) =>
            "{\"classifications\":{\"public\":\"p\",\"internal\":\"i\",\"personal\":\"x\",\"financial\":\"f\"},\"events\":[" + events + "]}";
        const string schema = "{\"type\":\"object\",\"additionalProperties\":false,\"properties\":{\"id\":{\"type\":\"string\"}}}";
        string Event(string type, int version, string classification = "internal", string s = schema, bool deprecated = false) =>
            $"{{\"type\":\"{type}\",\"version\":{version},\"title\":\"T\",\"description\":\"D\",\"source\":\"s\",\"classification\":\"{classification}\",\"deprecated\":{(deprecated ? "true" : "false")},\"schema\":{s}}}";

        PlatformEventCatalogue.Parse(Doc(Event("a.b", 1) + "," + Event("a.b", 2))).Events.Should().HaveCount(2);

        var cases = new[]
        {
            Event("NotDotted", 1),
            Event("a.b", 0),
            Event("a.b", 1, "secret"),
            Event("a.b", 1) + "," + Event("a.b", 1),
            Event("a.b", 1) + "," + Event("a.b", 3),
            Event("a.b", 1, deprecated: true),
            Event("a.b", 1, s: "{\"type\":\"object\",\"properties\":{}}"),
        };
        foreach (var bad in cases)
        {
            var parse = () => PlatformEventCatalogue.Parse(Doc(bad));
            parse.Should().Throw<InvalidOperationException>(bad);
        }
    }

    [Fact]
    public void Retries_wait_longer_each_time_up_to_an_hour()
    {
        PlatformEventProcessor.Backoff(1, 0).Should().Be(TimeSpan.FromSeconds(5));
        PlatformEventProcessor.Backoff(2, 0).Should().Be(TimeSpan.FromSeconds(10));
        PlatformEventProcessor.Backoff(3, 0).Should().Be(TimeSpan.FromSeconds(20));
        PlatformEventProcessor.Backoff(30, 0).Should().Be(PlatformEventProcessor.MaxBackoff);
        PlatformEventProcessor.Backoff(1, 0.2).Should().Be(TimeSpan.FromSeconds(6));
        PlatformEventProcessor.Backoff(1, 5).Should().Be(TimeSpan.FromSeconds(6), "jitter is capped at 20 %");
        PlatformEventProcessor.Backoff(1, -5).Should().Be(TimeSpan.FromSeconds(4));
    }

    [Fact]
    public void An_events_status_follows_its_deliveries()
    {
        OutboxMessage With(params (string Status, string? Error, DateTime? Next)[] deliveries) => new()
        {
            Deliveries = deliveries.Select((d, i) => new OutboxDelivery
            {
                Consumer = $"c{i}", Status = d.Status, LastError = d.Error, NextAttemptAtUtc = d.Next
            }).ToList()
        };

        var allDone = With(("succeeded", null, null), ("succeeded", null, null));
        PlatformEventProcessor.Settle(allDone);
        allDone.Status.Should().Be(PlatformEventStatuses.Delivered);
        allDone.ProcessedAtUtc.Should().NotBeNull();
        allDone.Error.Should().BeNull();

        var next = DateTime.UtcNow.AddMinutes(3);
        var waiting = With(("succeeded", null, null), ("pending", "timeout", next), ("dead_letter", "gone", null));
        PlatformEventProcessor.Settle(waiting);
        waiting.Status.Should().Be(PlatformEventStatuses.Pending, "a consumer still has attempts left");
        waiting.NextRetryAtUtc.Should().Be(next);
        waiting.ProcessedAtUtc.Should().BeNull();
        waiting.Error.Should().Be("c2: gone", "the dead letter is reported first");

        var dead = With(("succeeded", null, null), ("dead_letter", "gone", null));
        PlatformEventProcessor.Settle(dead);
        dead.Status.Should().Be(PlatformEventStatuses.DeadLetter);
        dead.DeadLetteredAtUtc.Should().NotBeNull();
        dead.NextRetryAtUtc.Should().BeNull();
        dead.Attempts.Should().Be(1);
    }

    [Fact]
    public void Event_ids_are_unique_and_prefixed()
    {
        var ids = Enumerable.Range(0, 1000).Select(_ => PlatformEvents.NewEventId()).ToList();
        ids.Should().OnlyHaveUniqueItems();
        ids.Should().OnlyContain(id => id.StartsWith("evt_") && id.Length == 36);
    }
}
