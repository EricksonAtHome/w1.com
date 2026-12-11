using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Domain.Enums;
using ArabicDiraco.Infrastructure.Persistence;
using Xunit;

namespace ArabicDiraco.IntegrationTests;

/// <summary>
/// DIRACO 3.0 G1, execution governance over HTTP: impact classes, the approvers policy with its floors, dual
/// authorization (different people, one rejection ends it), and weakening the policy being a critical operation itself.
/// </summary>
public class ExecutionGovernanceIntegrationTests : PlatformApiTestBase
{
    public ExecutionGovernanceIntegrationTests(CustomWebApplicationFactory factory) : base(factory) { }

    /// <summary>Gives editor@ a role that may manage the governance policy, next to the editor role, so a third person can approve.</summary>
    private async Task<HttpClient> GovernanceEditor(HttpClient superAdmin, string suffix)
    {
        var role = await Post(superAdmin, "/api/v1/cms/roles", new
        {
            name = $"Governance officer {suffix}",
            permissions = new { rules = new object[] { new { resource = "security.governance", actions = new[] { "read", "manage" } } } }
        });
        role.Status.Should().Be(HttpStatusCode.Created, role.Body?.ToJsonString());
        var editorId = await UserId(superAdmin, "editor@diraco.com");
        (await Put(superAdmin, $"/api/v1/cms/access/users/{editorId}", new { roles = new[] { "editor", role.Json["key"]!.GetValue<string>() } }))
            .Status.Should().Be(HttpStatusCode.OK);
        return await As("editor@diraco.com");
    }

    private static int Required(JsonNode policy, string impact) =>
        policy["rules"]!.AsArray().Single(r => r!["impact"]!.GetValue<string>() == impact)!["requiredApprovers"]!.GetValue<int>();

    [Fact]
    public async Task The_policy_lists_every_operation_with_its_impact_and_keeps_the_floors()
    {
        var superAdmin = await As("superadmin@diraco.com");
        var listener = await As("listener@diraco.com");
        (await Get(listener, "/api/v1/cms/governance")).Status.Should().Be(HttpStatusCode.Forbidden);

        var policy = await Get(superAdmin, "/api/v1/cms/governance");
        policy.Status.Should().Be(HttpStatusCode.OK, policy.Body?.ToJsonString());
        var rules = policy.Json["rules"]!.AsArray();
        rules.Select(r => r!["impact"]!.GetValue<string>()).Should().Equal("low", "medium", "high", "critical");
        rules.Single(r => r!["impact"]!.GetValue<string>() == "critical")!["floor"]!.GetValue<int>().Should().Be(2);
        Required(policy.Json, "critical").Should().BeGreaterThanOrEqualTo(2);
        policy.Json["canManage"]!.GetValue<bool>().Should().BeTrue();

        var operations = policy.Json["operations"]!.AsArray().ToDictionary(o => o!["key"]!.GetValue<string>(), o => o!["impact"]!.GetValue<string>());
        operations["governance.policy.lower"].Should().Be("critical");
        operations["cms.collection.delete"].Should().Be("critical");
        operations["cms.record.delete"].Should().Be("high");
        operations["cms.record.publish"].Should().Be("medium");
        operations["ledger.post"].Should().Be("high");
        operations["security.role.request"].Should().Be("high");
        var actions = policy.Json["actions"]!.AsArray().ToDictionary(a => a!["action"]!.GetValue<string>(), a => a!["impact"]!.GetValue<string>());
        actions["read"].Should().Be("low");
        actions["update"].Should().Be("medium");
        actions["delete"].Should().Be("high");

        (await Put(superAdmin, "/api/v1/cms/governance", new { impact = "critical", requiredApprovers = 1, reason = "x" }))
            .Status.Should().Be(HttpStatusCode.BadRequest, "critical operations always need two people");
        (await Put(superAdmin, "/api/v1/cms/governance", new { impact = "high", requiredApprovers = 4 })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Put(superAdmin, "/api/v1/cms/governance", new { impact = "extreme", requiredApprovers = 2 })).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Put(listener, "/api/v1/cms/governance", new { impact = "high", requiredApprovers = 2 }))
            .Status.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Stricter_applies_at_once_and_looser_waits_for_two_other_people()
    {
        var superAdmin = await As("superadmin@diraco.com");
        var officer = await GovernanceEditor(superAdmin, "dual");
        var admin = await As("admin@diraco.com");

        // Stricter: applies at once and is recorded.
        var raise = await Put(superAdmin, "/api/v1/cms/governance", new { impact = "high", requiredApprovers = 2, reason = "Year-end controls" });
        raise.Status.Should().Be(HttpStatusCode.OK, raise.Body?.ToJsonString());
        raise.Json["applied"]!.GetValue<bool>().Should().BeTrue();
        Required(raise.Json["policy"]!, "high").Should().Be(2);
        var raised = await Audit(superAdmin, "action=governance.policy.update");
        raised.Should().NotBeEmpty();
        var detail = await Get(superAdmin, $"/api/v1/cms/audit/{raised[0]!["id"]}");
        detail.Json["before"]!["requiredApprovers"]!.GetValue<int>().Should().Be(1);
        detail.Json["after"]!["requiredApprovers"]!.GetValue<int>().Should().Be(2);

        // Looser: needs a reason, then becomes a critical request for two people besides the one who asked.
        (await Put(admin, "/api/v1/cms/governance", new { impact = "high", requiredApprovers = 1 })).Status.Should().Be(HttpStatusCode.BadRequest);
        var lower = await Put(admin, "/api/v1/cms/governance", new { impact = "high", requiredApprovers = 1, reason = "Controls back to normal" });
        lower.Status.Should().Be(HttpStatusCode.OK, lower.Body?.ToJsonString());
        lower.Json["applied"]!.GetValue<bool>().Should().BeFalse();
        Required(lower.Json["policy"]!, "high").Should().Be(2, "nothing changes before the request is approved");
        var approval = lower.Json["approval"]!;
        approval["impact"]!.GetValue<string>().Should().Be("critical");
        approval["requiredApprovals"]!.GetValue<int>().Should().Be(2);
        approval["status"]!.GetValue<string>().Should().Be("pending");
        approval["title"]!.GetValue<string>().Should().Contain("2 → 1");
        var id = approval["id"]!.GetValue<string>();

        (await Post(admin, $"/api/v1/cms/approvals/{id}/approve")).Status.Should().Be(HttpStatusCode.Forbidden, "nobody approves their own request");

        var first = await Post(superAdmin, $"/api/v1/cms/approvals/{id}/approve", new { note = "Agreed" });
        first.Status.Should().Be(HttpStatusCode.OK, first.Body?.ToJsonString());
        first.Json["status"]!.GetValue<string>().Should().Be("pending", "one of two approvals");
        first.Json["approvalCount"]!.GetValue<int>().Should().Be(1);
        first.Json["hasMyVote"]!.GetValue<bool>().Should().BeTrue();
        first.Json["canDecide"]!.GetValue<bool>().Should().BeFalse();
        Required((await Get(superAdmin, "/api/v1/cms/governance")).Json, "high").Should().Be(2);

        var again = await Post(superAdmin, $"/api/v1/cms/approvals/{id}/approve");
        again.Status.Should().Be(HttpStatusCode.Conflict);
        again.ErrorCode.Should().Be("ALREADY_DECIDED");
        (await Get(superAdmin, "/api/v1/cms/approvals?scope=inbox")).Json.AsArray().Select(a => a!["id"]!.GetValue<string>())
            .Should().NotContain(id, "it waits for someone else now");
        (await Get(officer, "/api/v1/cms/approvals?scope=inbox")).Json.AsArray().Select(a => a!["id"]!.GetValue<string>()).Should().Contain(id);

        var second = await Post(officer, $"/api/v1/cms/approvals/{id}/approve", new { note = "Second pair of eyes" });
        second.Status.Should().Be(HttpStatusCode.OK, second.Body?.ToJsonString());
        second.Json["status"]!.GetValue<string>().Should().Be("executed", second.Json["error"]?.ToJsonString());
        second.Json["approvalCount"]!.GetValue<int>().Should().Be(2);
        second.Json["votes"]!.AsArray().Select(v => v!["userEmail"]!.GetValue<string>()).Should().Equal("superadmin@diraco.com", "editor@diraco.com");
        Required((await Get(superAdmin, "/api/v1/cms/governance")).Json, "high").Should().Be(1);

        // The trail has the request, both approvals and the change, run as the person who asked.
        var trail = await Audit(superAdmin, $"approvalId={id}&pageSize=50");
        var actions = trail.Select(i => i!["action"]!.GetValue<string>()).ToList();
        actions.Count(a => a == "approval.approve").Should().Be(2);
        actions.Should().Contain(new[] { "approval.request", "governance.policy.update", "approval.execute" });
        trail.First(i => i!["action"]!.GetValue<string>() == "governance.policy.update")!["userEmail"]!.GetValue<string>().Should().Be("admin@diraco.com");
    }

    [Fact]
    public async Task One_rejection_ends_a_request_and_three_approvers_can_be_required()
    {
        var superAdmin = await As("superadmin@diraco.com");
        var officer = await GovernanceEditor(superAdmin, "reject");
        var admin = await As("admin@diraco.com");

        (await Put(superAdmin, "/api/v1/cms/governance", new { impact = "critical", requiredApprovers = 3, reason = "Audit season" }))
            .Json["applied"]!.GetValue<bool>().Should().BeTrue();

        var lower = await Put(admin, "/api/v1/cms/governance", new { impact = "critical", requiredApprovers = 2, reason = "Audit done" });
        var approval = lower.Json["approval"]!;
        approval["requiredApprovals"]!.GetValue<int>().Should().Be(3, "the request itself is critical, so it follows the stricter policy");
        var id = approval["id"]!.GetValue<string>();

        (await Post(superAdmin, $"/api/v1/cms/approvals/{id}/approve")).Json["status"]!.GetValue<string>().Should().Be("pending");
        var rejected = await Post(officer, $"/api/v1/cms/approvals/{id}/reject", new { note = "Not yet" });
        rejected.Status.Should().Be(HttpStatusCode.OK, rejected.Body?.ToJsonString());
        rejected.Json["status"]!.GetValue<string>().Should().Be("rejected");
        rejected.Json["votes"]!.AsArray().Select(v => v!["decision"]!.GetValue<string>()).Should().Equal("approve", "reject");
        Required((await Get(superAdmin, "/api/v1/cms/governance")).Json, "critical").Should().Be(3);
        (await Post(admin, $"/api/v1/cms/approvals/{id}/cancel")).Status.Should().Be(HttpStatusCode.Conflict);

        // On PostgreSQL a decision can't be changed or removed afterwards, not even with direct SQL.
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ArabicDiracoDbContext>();
            if (db.Database.IsNpgsql())
            {
                var approvalId = Guid.Parse(id);
                foreach (var sql in new[]
                {
                    "UPDATE \"CmsApprovalVotes\" SET \"Decision\" = 'approve' WHERE \"ApprovalId\" = {0}",
                    "DELETE FROM \"CmsApprovalVotes\" WHERE \"ApprovalId\" = {0}"
                })
                {
                    var act = () => db.Database.ExecuteSqlRawAsync(sql, approvalId);
                    (await act.Should().ThrowAsync<Exception>()).Which.ToString().Should().ContainEquivalentOf("final", sql);
                }
                var truncate = () => db.Database.ExecuteSqlRawAsync("TRUNCATE \"CmsApprovalVotes\"");
                await truncate.Should().ThrowAsync<Exception>();
                (await db.CmsApprovalVotes.CountAsync(v => v.ApprovalId == approvalId)).Should().Be(2);
            }
        }

        // Requests made under the stricter policy keep the number they were made with.
        var collection = await CreateNotes(superAdmin, "dual-critical");
        var delete = await Post(admin, "/api/v1/cms/approvals", new { operation = "cms.collection.delete", input = new { collection = collection.Slug }, reason = "Test data" });
        delete.Status.Should().Be(HttpStatusCode.Created, delete.Body?.ToJsonString());
        delete.Json["impact"]!.GetValue<string>().Should().Be("critical");
        delete.Json["requiredApprovals"]!.GetValue<int>().Should().Be(3);
    }
    [Fact]
    public async Task Only_a_person_can_decide_not_an_ai_agent_or_automation()
    {
        var superAdmin = await As("superadmin@diraco.com");
        var admin = await As("admin@diraco.com");
        var raise = await Put(superAdmin, "/api/v1/cms/governance", new { impact = "medium", requiredApprovers = 2 });
        raise.Status.Should().Be(HttpStatusCode.OK, raise.Body?.ToJsonString());
        var lower = await Put(admin, "/api/v1/cms/governance", new { impact = "medium", requiredApprovers = 1, reason = "Back to normal" });
        lower.Json["applied"]!.GetValue<bool>().Should().BeFalse();
        var id = Guid.Parse(lower.Json["approval"]!["id"]!.GetValue<string>());
        var superAdminId = Guid.Parse(await UserId(superAdmin, "superadmin@diraco.com"));

        foreach (var actorType in new[] { CmsActorTypes.Ai, CmsActorTypes.Automation })
        {
            using var scope = Factory.Services.CreateScope();
            // An agent acting for the super admin, who could approve as a person.
            scope.ServiceProvider.GetRequiredService<CmsActorHolder>().Actor =
                new CmsActor(actorType, superAdminId, "superadmin@diraco.com", UserRole.SuperAdmin, ActorId: "test-agent", OnBehalfOfUserId: superAdminId);
            var approvals = scope.ServiceProvider.GetRequiredService<CmsApprovalService>();
            var listed = await approvals.GetAsync(id, CancellationToken.None);
            listed.CanDecide.Should().BeFalse($"a {actorType} actor may not decide");
            var act = () => approvals.DecideAsync(id, approve: true, note: null, CancellationToken.None);
            (await act.Should().ThrowAsync<CmsException>()).Which.Message.Should().Contain("Only a person");
        }

        var still = await Get(superAdmin, $"/api/v1/cms/approvals/{id}");
        still.Json["status"]!.GetValue<string>().Should().Be("pending");
        still.Json["approvalCount"]!.GetValue<int>().Should().Be(0);
        (await Audit(superAdmin, "action=approval.decision_by_non_person")).Should().HaveCount(2);
    }
}
