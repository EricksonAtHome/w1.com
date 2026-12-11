using System.Text;
using FluentAssertions;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Domain.Entities;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>Phase 1 of the platform: approval rules, combining permissions, and the tamper-evident audit chain.</summary>
public class PlatformGovernanceTests
{
    private static CmsPermissionDocument Doc(params CmsPermissionRule[] rules) => new() { Rules = rules.ToList() };

    private static CmsPermissionRule Rule(string resource, params string[] actions) => new() { Resource = resource, Actions = actions.ToList() };

    // ------------------------------------------------------------------ Approval rules

    [Fact]
    public void A_rule_can_put_delete_and_publish_behind_approval_but_never_read()
    {
        var editor = Rule("collection:plans", "read", "update", "delete", "publish");
        editor.RequireApproval = new() { "delete", "publish" };
        var docs = new[] { Doc(editor) };

        var delete = CmsPermissionEngine.Evaluate(docs, "collection:plans", "delete", "Production");
        delete.Allowed.Should().BeTrue();
        delete.RequiresApproval.Should().BeTrue();
        CmsPermissionEngine.Evaluate(docs, "collection:plans", "publish", "Production").RequiresApproval.Should().BeTrue();
        CmsPermissionEngine.Evaluate(docs, "collection:plans", "update", "Production").RequiresApproval.Should().BeFalse();
        CmsPermissionEngine.Evaluate(docs, "collection:plans", "read", "Production").RequiresApproval.Should().BeFalse();
    }

    [Fact]
    public void Another_role_that_may_act_directly_removes_the_need_for_approval()
    {
        var careful = Rule("collection:plans", "delete");
        careful.RequireApproval = new() { "delete" };
        var direct = Rule("collection:plans", "delete");
        direct.Conditions = new() { new CmsFilter { Field = "status", Op = "equals", Value = System.Text.Json.Nodes.JsonValue.Create("draft") } };

        var decision = CmsPermissionEngine.Evaluate(new[] { Doc(careful), Doc(direct) }, "collection:plans", "delete", "Production");
        decision.Allowed.Should().BeTrue();
        decision.RequiresApproval.Should().BeFalse("the second role may delete drafts without asking");
        decision.Unrestricted.Should().BeFalse("only the rule that needs no approval counts, and it is limited to drafts");
        decision.Restrictions.Should().ContainSingle();
    }

    [Fact]
    public void Approval_can_only_be_required_for_actions_an_approval_can_carry_out()
    {
        var bad = Rule("collection:plans", "update");
        bad.RequireApproval = new() { "update" };
        CmsPermissionEngine.Validate(Doc(bad)).Should().NotBeEmpty();

        var good = Rule("collection:plans", "delete");
        good.RequireApproval = new() { "delete" };
        CmsPermissionEngine.Validate(Doc(good)).Should().BeEmpty();
    }

    // ------------------------------------------------------------------ Combining decisions

    [Fact]
    public void Union_prefers_the_path_without_approval_and_hides_a_field_only_when_both_hide_it()
    {
        var a = new CmsAccessDecision { Allowed = true, Unrestricted = true, DeniedFields = new(StringComparer.Ordinal) { "price", "notes" } };
        var b = new CmsAccessDecision { Allowed = true, Unrestricted = true, DeniedFields = new(StringComparer.Ordinal) { "price" } };
        CmsAccessDecision.Union(a, b).DeniedFields.Should().BeEquivalentTo(new[] { "price" });

        var needsApproval = new CmsAccessDecision { Allowed = true, Unrestricted = true, RequiresApproval = true };
        var restricted = new CmsAccessDecision { Allowed = true, Restrictions = new() { new CmsAccessRestriction { OwnOnly = true } } };
        var union = CmsAccessDecision.Union(needsApproval, restricted);
        union.RequiresApproval.Should().BeFalse();
        union.Restrictions.Should().ContainSingle(r => r.OwnOnly);

        CmsAccessDecision.Union(CmsAccessDecision.Denied, needsApproval).Should().BeSameAs(needsApproval);
    }

    [Fact]
    public void Intersect_keeps_the_narrower_of_both_and_never_combines_own_records_of_different_people()
    {
        var cond = new CmsFilter { Field = "available", Op = "equals", Value = System.Text.Json.Nodes.JsonValue.Create(true) };
        var lent = new CmsAccessDecision { Allowed = true, Unrestricted = true, DeniedFields = new(StringComparer.Ordinal) { "price" } };
        var delegatorOwn = new CmsAccessDecision { Allowed = true, Restrictions = new() { new CmsAccessRestriction { Conditions = new() { cond } } }, RequiresApproval = true };

        var both = CmsAccessDecision.Intersect(lent, delegatorOwn);
        both.Allowed.Should().BeTrue();
        both.Unrestricted.Should().BeFalse();
        both.Restrictions.Should().ContainSingle().Which.Conditions.Should().ContainSingle();
        both.DeniedFields.Should().Contain("price");
        both.RequiresApproval.Should().BeTrue();

        var ownOnly = new CmsAccessDecision { Allowed = true, Restrictions = new() { new CmsAccessRestriction { OwnOnly = true } } };
        CmsAccessDecision.Intersect(lent, ownOnly).Allowed.Should().BeFalse("the delegator's own records are not the delegate's");
        CmsAccessDecision.Intersect(lent, CmsAccessDecision.Denied).Allowed.Should().BeFalse();
    }

    // ------------------------------------------------------------------ Audit chain

    private static List<(AuditChainEntry Entry, AuditLog? Row)> Seal(byte[]? key, params AuditLog[] rows)
    {
        var chain = new List<(AuditChainEntry, AuditLog?)>();
        var previous = CmsAuditChainMath.GenesisHash;
        long sequence = 1;
        foreach (var row in rows)
        {
            var hash = CmsAuditChainMath.Hash(key, row, previous);
            chain.Add((new AuditChainEntry { Sequence = sequence++, AuditLogId = row.Id, PreviousHash = previous, Hash = hash, KeyId = CmsAuditChainMath.KeyId(key) }, row));
            previous = hash;
        }
        return chain;
    }

    private static AuditLog Row(string action, string? before = null, string? after = null) => new()
    {
        Action = action,
        EntityName = "CmsRecord",
        EntityId = Guid.NewGuid().ToString(),
        UserId = Guid.NewGuid(),
        UserEmail = "someone@example.com",
        IpAddress = "10.0.0.1",
        ActorType = CmsActorTypes.User,
        Outcome = CmsAuditOutcomes.Success,
        BeforeJson = before,
        AfterJson = after,
        TimestampUtc = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc)
    };

    [Fact]
    public void An_untouched_chain_verifies_and_a_changed_record_is_found_at_its_place()
    {
        var key = Encoding.UTF8.GetBytes("test-key-of-reasonable-length-123");
        var rows = new[] { Row("cms.record.create"), Row("cms.record.update", "{\"price\":10}", "{\"price\":12}"), Row("cms.record.delete") };
        var chain = Seal(key, rows);

        var ok = CmsAuditChainMath.Verify(chain, key);
        ok.Intact.Should().BeTrue();
        ok.Checked.Should().Be(3);
        ok.LastHash.Should().Be(chain[^1].Entry.Hash);

        rows[1].AfterJson = "{\"price\":99}";
        var broken = CmsAuditChainMath.Verify(chain, key);
        broken.Intact.Should().BeFalse();
        broken.BrokenAtSequence.Should().Be(2);
        broken.BrokenAuditLogId.Should().Be(rows[1].Id);
    }

    [Fact]
    public void Deleted_records_removed_entries_and_rewritten_links_are_all_detected()
    {
        var rows = new[] { Row("a"), Row("b"), Row("c") };

        var deleted = Seal(null, rows);
        deleted[1] = (deleted[1].Entry, null);
        CmsAuditChainMath.Verify(deleted, null).Problem.Should().Contain("deleted");

        var gap = Seal(null, rows);
        gap.RemoveAt(1);
        CmsAuditChainMath.Verify(gap, null).BrokenAtSequence.Should().Be(2);

        // Rewriting a row and re-hashing only its own entry still breaks the next link.
        var rewritten = Seal(null, rows);
        rows[1].Action = "something-else";
        rewritten[1].Entry.Hash = CmsAuditChainMath.Hash(null, rows[1], rewritten[1].Entry.PreviousHash);
        CmsAuditChainMath.Verify(rewritten, null).BrokenAtSequence.Should().Be(3);
    }

    [Fact]
    public void Personal_details_can_be_erased_without_breaking_the_chain()
    {
        var rows = new[] { Row("a"), Row("b") };
        var chain = Seal(null, rows);
        rows[0].UserEmail = null;
        rows[0].IpAddress = null;
        rows[0].UserAgent = null;
        CmsAuditChainMath.Verify(chain, null).Intact.Should().BeTrue();
    }

    [Fact]
    public void Without_the_key_an_entry_can_not_be_forged_and_entries_from_an_older_key_are_counted()
    {
        var key = Encoding.UTF8.GetBytes("the-real-key-the-attacker-lacks-0001");
        var rows = new[] { Row("a"), Row("b") };
        var chain = Seal(key, rows);

        // An attacker with database access but no key rewrites row 2 and seals it with plain SHA-256.
        rows[1].Action = "forged";
        chain[1].Entry.Hash = CmsAuditChainMath.Hash(key: null, rows[1], chain[1].Entry.PreviousHash);
        CmsAuditChainMath.Verify(chain, key).Intact.Should().BeFalse();

        // After a key change, older entries can't be checked with the new key but are reported, not hidden.
        var older = Seal(Encoding.UTF8.GetBytes("old-key-0000000000000000000000000"), Row("x"), Row("y"));
        var result = CmsAuditChainMath.Verify(older, key);
        result.Intact.Should().BeTrue();
        result.SealedWithOtherKey.Should().Be(2);
        CmsAuditChainMath.KeyId(key).Should().StartWith("hmac:").And.NotContain("the-real-key");
    }
}
