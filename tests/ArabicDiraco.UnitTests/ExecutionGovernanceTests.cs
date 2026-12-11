using FluentAssertions;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Application.Ledger;
using ArabicDiraco.Application.Products;
using Xunit;

namespace ArabicDiraco.UnitTests;

/// <summary>DIRACO 3.0 G1: impact classes and their floors.</summary>
public class ExecutionGovernanceTests
{
    [Theory]
    [InlineData("low", 1)]
    [InlineData("medium", 1)]
    [InlineData("high", 1)]
    [InlineData("critical", 2)]
    public void Floors_never_let_critical_operations_through_with_one_person(string impact, int floor)
    {
        CmsImpact.Floor(impact).Should().Be(floor);
        CmsImpact.Default(impact).Should().BeGreaterThanOrEqualTo(CmsImpact.Floor(impact));
        CmsImpact.MaxApprovers.Should().BeGreaterThanOrEqualTo(CmsImpact.Floor(impact));
    }

    [Theory]
    [InlineData("read", "low")]
    [InlineData("create", "medium")]
    [InlineData("update", "medium")]
    [InlineData("publish", "high")]
    [InlineData("manage", "high")]
    [InlineData("delete", "high")]
    public void Direct_actions_have_a_class(string action, string impact) => CmsImpact.ForAction(action).Should().Be(impact);

    [Fact]
    public void Ranks_order_the_classes_and_unknown_values_are_refused()
    {
        CmsImpact.All.Select(CmsImpact.Rank).Should().BeInAscendingOrder();
        CmsImpact.IsValid("critical").Should().BeTrue();
        CmsImpact.IsValid("extreme").Should().BeFalse();
        CmsImpact.IsValid(null).Should().BeFalse();
    }

    [Fact]
    public void Every_operation_declares_a_known_class_and_a_label()
    {
        ICmsApprovalOperation[] operations =
        {
            CmsRecordApprovalOperation.Delete, CmsRecordApprovalOperation.Publish, new CmsCollectionDeleteApprovalOperation(),
            new CmsRoleRequestApprovalOperation(), new CmsGovernanceLowerApprovalOperation(), new LedgerPostApprovalOperation(),
            new LedgerReverseApprovalOperation(), new ProductStatusApprovalOperation(), new ProductDeleteApprovalOperation()
        };
        foreach (var op in operations)
        {
            CmsImpact.IsValid(op.Impact).Should().BeTrue(op.Key);
            op.Label.Should().NotBe(op.Key, $"{op.Key} needs a readable label");
        }
        new CmsGovernanceLowerApprovalOperation().Impact.Should().Be(CmsImpact.Critical, "weakening a control is critical itself");
        new CmsCollectionDeleteApprovalOperation().Impact.Should().Be(CmsImpact.Critical);
        CmsRecordApprovalOperation.Delete.Impact.Should().Be(CmsImpact.High);
        CmsRecordApprovalOperation.Publish.Impact.Should().Be(CmsImpact.Medium);
    }
}
