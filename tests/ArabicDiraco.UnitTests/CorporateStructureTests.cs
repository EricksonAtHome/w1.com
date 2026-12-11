using System.Text.Json.Nodes;
using FluentAssertions;
using ArabicDiraco.Application.Corporate;
using ArabicDiraco.Application.Events;
using ArabicDiraco.Domain.Entities;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>DIRACO 3.0 §2: the rules of the group structure, the calendar recurrence, the resolution fingerprint and the corporate events.</summary>
public class CorporateStructureTests
{
    private static readonly Guid Holding = Guid.NewGuid(), Insurance = Guid.NewGuid(), Automotive = Guid.NewGuid(), Leasing = Guid.NewGuid();
    private static DateOnly D(string s) => DateOnly.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    private static HoldingSpan Span(Guid held, Guid? owner, decimal shares, string from, string? to = null, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), held, owner, shares, D(from), to is null ? null : D(to));

    [Fact]
    public void A_span_is_active_from_its_start_until_the_day_before_its_end()
    {
        var s = Span(Insurance, Holding, 60, "2026-01-01", "2026-07-01");
        s.ActiveOn(D("2025-12-31")).Should().BeFalse();
        s.ActiveOn(D("2026-01-01")).Should().BeTrue();
        s.ActiveOn(D("2026-06-30")).Should().BeTrue();
        s.ActiveOn(D("2026-07-01")).Should().BeFalse("the end date is the first day the holding no longer applies");
        s.Overlaps(D("2026-07-01"), null).Should().BeFalse();
        s.Overlaps(D("2025-01-01"), D("2026-01-01")).Should().BeFalse();
        s.Overlaps(D("2026-06-30"), D("2026-07-01")).Should().BeTrue();
    }

    [Fact]
    public void The_total_counts_every_day_of_the_new_period_not_only_its_first_day()
    {
        var stored = new[]
        {
            Span(Insurance, Holding, 60, "2026-01-01"),
            Span(Insurance, null, 30, "2026-06-01"),           // a person comes in later
            Span(Insurance, null, 20, "2025-01-01", "2026-01-01") // ended before
        };
        CorporateStructureMath.MaxTotal(stored, Span(Insurance, null, 10, "2026-02-01")).Should().Be(100m);
        CorporateStructureMath.MaxTotal(stored, Span(Insurance, null, 11, "2026-02-01")).Should().Be(101m, "from June the three together hold 101 %");
        CorporateStructureMath.MaxTotal(stored, Span(Insurance, null, 11, "2026-02-01", "2026-06-01")).Should().Be(71m, "it ends before the person comes in");
        CorporateStructureMath.MaxTotal(stored, Span(Automotive, Holding, 100, "2026-01-01")).Should().Be(100m, "other companies don't count");
    }

    [Fact]
    public void Changing_a_holding_replaces_the_stored_one_instead_of_adding_to_it()
    {
        var id = Guid.NewGuid();
        var stored = new[] { Span(Insurance, Holding, 60, "2026-01-01", id: id), Span(Insurance, null, 40, "2026-01-01") };
        CorporateStructureMath.MaxTotal(stored, Span(Insurance, Holding, 60, "2026-01-01", id: id)).Should().Be(100m);
        CorporateStructureMath.MaxTotal(stored, Span(Insurance, Holding, 61, "2026-01-01", id: id)).Should().Be(101m);
    }

    [Fact]
    public void A_company_cannot_hold_itself_directly_or_through_others()
    {
        var stored = new[]
        {
            Span(Insurance, Holding, 100, "2026-01-01"),
            Span(Leasing, Insurance, 50, "2026-01-01"),
        };
        CorporateStructureMath.WouldCreateCycle(stored, Holding, Holding, D("2026-01-01"), null).Should().BeTrue();
        CorporateStructureMath.WouldCreateCycle(stored, Leasing, Holding, D("2026-01-01"), null).Should().BeTrue("Holding → Insurance → Leasing → Holding");
        CorporateStructureMath.WouldCreateCycle(stored, Holding, Leasing, D("2026-01-01"), null).Should().BeFalse("a second path down is no circle");
        CorporateStructureMath.WouldCreateCycle(stored, Automotive, Leasing, D("2026-01-01"), null).Should().BeFalse();
    }

    [Fact]
    public void A_holding_that_ended_before_the_new_one_starts_does_not_make_a_circle()
    {
        var old = Guid.NewGuid();
        var stored = new[] { Span(Insurance, Holding, 100, "2024-01-01", "2026-01-01", old) };
        CorporateStructureMath.WouldCreateCycle(stored, Insurance, Holding, D("2026-01-01"), null).Should().BeFalse();
        CorporateStructureMath.WouldCreateCycle(stored, Insurance, Holding, D("2025-06-01"), null).Should().BeTrue();
        CorporateStructureMath.WouldCreateCycle(stored, Insurance, Holding, D("2025-06-01"), null, ignoreId: old).Should().BeFalse("the row being changed doesn't count");
    }

    [Fact]
    public void Group_interest_multiplies_along_every_chain_and_adds_the_chains()
    {
        var all = new[] { Holding, Insurance, Automotive, Leasing };
        var holdings = new[]
        {
            Span(Insurance, Holding, 80, "2026-01-01"),
            Span(Insurance, null, 20, "2026-01-01"),
            Span(Automotive, Holding, 100, "2026-01-01"),
            Span(Leasing, Insurance, 50, "2026-01-01"),
            Span(Leasing, Automotive, 25, "2026-01-01"),
            Span(Leasing, null, 25, "2026-01-01"),
        };
        var interest = CorporateStructureMath.GroupInterest(all, holdings, D("2026-03-01"));
        interest[Holding].Should().Equal(new Dictionary<Guid, decimal> { [Holding] = 100m });
        interest[Insurance][Holding].Should().Be(80m);
        interest[Automotive][Holding].Should().Be(100m);
        interest[Leasing][Holding].Should().Be(65m, "80 % × 50 % + 100 % × 25 %");
        interest[Leasing].Should().ContainSingle();
    }

    [Fact]
    public void Group_interest_follows_the_chosen_day_and_rounds_to_four_decimals()
    {
        var all = new[] { Holding, Insurance, Leasing };
        var holdings = new[]
        {
            Span(Insurance, Holding, 33.3333m, "2026-01-01"),
            Span(Leasing, Insurance, 33.3333m, "2026-01-01", "2026-06-01"),
        };
        CorporateStructureMath.GroupInterest(all, holdings, D("2026-03-01"))[Leasing][Holding].Should().Be(11.1111m);
        var later = CorporateStructureMath.GroupInterest(all, holdings, D("2026-06-01"));
        later[Leasing].Should().ContainKey(Leasing).WhoseValue.Should().Be(100m, "with no owner in the group it is its own top parent");
        CorporateStructureMath.GroupInterest(all, holdings, D("2025-12-31"))[Insurance].Should().ContainKey(Insurance);
    }

    [Fact]
    public void A_recurring_calendar_item_moves_by_its_period()
    {
        CalendarRecurrences.Next(D("2026-03-31"), CalendarRecurrences.Monthly).Should().Be(D("2026-04-30"));
        CalendarRecurrences.Next(D("2026-01-15"), CalendarRecurrences.Quarterly).Should().Be(D("2026-04-15"));
        CalendarRecurrences.Next(D("2028-02-29"), CalendarRecurrences.Yearly).Should().Be(D("2029-02-28"));
        var act = () => CalendarRecurrences.Next(D("2026-01-01"), CalendarRecurrences.None);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void The_resolution_fingerprint_changes_with_anything_an_approver_agrees_to()
    {
        var r = new BoardResolution
        {
            Id = Guid.NewGuid(), Body = ResolutionBodies.Board, Title = "Appoint auditor", Text = "The board appoints the auditor for 2027.",
            MeetingOn = D("2026-12-10"), EffectiveOn = D("2027-01-01")
        };
        var digest = BoardResolutionService.Digest(r);
        digest.Should().MatchRegex("^[0-9a-f]{64}$");
        BoardResolutionService.Digest(r).Should().Be(digest, "the same content gives the same fingerprint");
        foreach (var change in new Action<BoardResolution>[]
        {
            x => x.Title += ".", x => x.Text += " ", x => x.Body = ResolutionBodies.Shareholders,
            x => x.MeetingOn = D("2026-12-11"), x => x.EffectiveOn = null
        })
        {
            var copy = new BoardResolution { Id = r.Id, Body = r.Body, Title = r.Title, Text = r.Text, MeetingOn = r.MeetingOn, EffectiveOn = r.EffectiveOn };
            change(copy);
            BoardResolutionService.Digest(copy).Should().NotBe(digest);
        }
        var notes = new BoardResolution { Id = r.Id, Body = r.Body, Title = r.Title, Text = r.Text, MeetingOn = r.MeetingOn, EffectiveOn = r.EffectiveOn, UpdatedById = Guid.NewGuid() };
        BoardResolutionService.Digest(notes).Should().Be(digest, "who last saved it is not part of the decision");
    }

    [Fact]
    public void The_corporate_events_are_in_the_catalogue_and_accept_empty_optional_fields()
    {
        var catalogue = PlatformEventCatalogue.Default;
        catalogue.Find("corporate.ownership.changed", 1)!.Classification.Should().Be("internal");
        catalogue.Find("corporate.appointment.changed", 1)!.IsSensitive.Should().BeTrue("it names people");
        catalogue.Find("corporate.resolution.adopted", 1)!.IsPublic.Should().BeFalse();

        var byParty = JsonNode.Parse("""
            {"ownershipId":"6f1c0d9e-3a0b-4a53-9a39-0f6c4c3b8a10","heldEntity":"diraco-insurance","change":"added","ownerType":"party",
             "ownerEntity":null,"ownerPartyId":"0b8f2f4c-1d3e-4b8a-9d55-6a5f1c2e3d40","sharesPercent":20.5,"votingPercent":null,
             "effectiveFrom":"2026-01-01","effectiveTo":null}
            """);
        catalogue.Validate("corporate.ownership.changed", 1, byParty).Should().BeEmpty();

        var tooMuch = byParty!.DeepClone();
        tooMuch["sharesPercent"] = 100.5m;
        catalogue.Validate("corporate.ownership.changed", 1, tooMuch).Should().NotBeEmpty();
        var none = byParty.DeepClone();
        none["sharesPercent"] = 0;
        catalogue.Validate("corporate.ownership.changed", 1, none).Should().NotBeEmpty("a holding of nothing is no holding");
        var extra = byParty.DeepClone();
        extra["name"] = "A person";
        catalogue.Validate("corporate.ownership.changed", 1, extra).Should().NotBeEmpty("names of people are not sent in this event");

        var appointment = JsonNode.Parse("""
            {"appointmentId":"1e7b1c2d-3f4a-4b5c-8d6e-7f8091a2b3c4","entity":"diraco-insurance","change":"ended","role":"director",
             "partyId":"0b8f2f4c-1d3e-4b8a-9d55-6a5f1c2e3d40","holderEntity":null,"signingAuthority":"joint",
             "startsOn":"2025-01-01","endsOn":"2026-12-31"}
            """);
        catalogue.Validate("corporate.appointment.changed", 1, appointment).Should().BeEmpty();
        var badSigning = appointment!.DeepClone();
        badSigning["signingAuthority"] = "always";
        catalogue.Validate("corporate.appointment.changed", 1, badSigning).Should().NotBeEmpty();

        var adopted = JsonNode.Parse("""
            {"resolutionId":"2a3b4c5d-6e7f-4a8b-9c0d-1e2f3a4b5c6d","entity":"diraco-holding","number":1,"body":"board",
             "title":"Appoint auditor","effectiveOn":null,"approvalRequestId":"3b4c5d6e-7f80-4a9b-8c1d-2e3f4a5b6c7d"}
            """);
        catalogue.Validate("corporate.resolution.adopted", 1, adopted).Should().BeEmpty();
    }
}
