using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Brokerage;

/// <summary>
/// DIRACO Brokerage in simulation: practice accounts, orders, a client ledger, a simulated broker and reconciliation.
/// No real money, orders or securities move; a live broker needs partners, licences and owner approval.
/// </summary>
public sealed class BrokeragePlatformModule : ICmsModule
{
    public const string ModuleKey = "brokerage";

    public CmsModuleDefinition Definition { get; } = new()
    {
        Key = ModuleKey,
        Name = "Brokerage (simulation)",
        Description = "Practice investing: accounts with simulated money, market, limit and stop orders, a double-entry client ledger, a simulated broker, reconciliation and risk limits.",
        Version = "1.0.0",
        CanDisable = true,
        Dependencies = new Dictionary<string, string> { ["core"] = "1.0.0", ["security"] = "1.0.0" },
        Resources = new[]
        {
            new CmsResourceDefinition
            {
                Key = BrokerageResources.Accounts, Label = "Brokerage accounts", Group = "Brokerage",
                Actions = new[] { CmsActions.Read, CmsActions.Update }
            },
            new CmsResourceDefinition
            {
                Key = BrokerageResources.Orders, Label = "Brokerage orders", Group = "Brokerage",
                Actions = new[] { CmsActions.Read, CmsActions.Update }
            },
            new CmsResourceDefinition
            {
                Key = BrokerageResources.Instruments, Label = "Instruments and simulated prices", Group = "Brokerage",
                Actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update }
            },
            new CmsResourceDefinition
            {
                Key = BrokerageResources.Reconciliation, Label = "Reconciliation and corrections", Group = "Brokerage",
                Actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Publish }
            },
            new CmsResourceDefinition
            {
                Key = BrokerageResources.Settings, Label = "Brokerage settings and trading switch", Group = "Brokerage",
                Actions = new[] { CmsActions.Read, CmsActions.Manage }
            }
        },
        Navigation = new[]
        {
            new CmsNavItem { Label = "Overview", Path = "/brokerage", Icon = "candlestick", Group = "brokerage", Resource = BrokerageResources.Orders, Keywords = "brokerage trading simulation" },
            new CmsNavItem { Label = "Accounts", Path = "/brokerage/accounts", Icon = "wallet", Group = "brokerage", Resource = BrokerageResources.Accounts, Keywords = "investors practice accounts" },
            new CmsNavItem { Label = "Orders", Path = "/brokerage/orders", Icon = "list", Group = "brokerage", Resource = BrokerageResources.Orders, Keywords = "orders executions fills" },
            new CmsNavItem { Label = "Instruments", Path = "/brokerage/instruments", Icon = "activity", Group = "brokerage", Resource = BrokerageResources.Instruments, Keywords = "stocks etf prices market" },
            new CmsNavItem { Label = "Reconciliation", Path = "/brokerage/reconciliation", Icon = "scale", Group = "brokerage", Resource = BrokerageResources.Reconciliation, Keywords = "breaks corrections" },
            new CmsNavItem { Label = "Trading settings", Path = "/brokerage/settings", Icon = "settings", Group = "brokerage", Resource = BrokerageResources.Settings, Keywords = "kill switch limits fees" },
        }
    };
}

/// <summary>Corrects a practice account's cash with a compensating entry, once someone else approves (maker-checker).</summary>
public sealed class BrokerageCorrectionApprovalOperation : ICmsApprovalOperation
{
    public string Key => "brokerage.correction";
    public string Label => "Correct a brokerage account's cash";
    public string Impact => CmsImpact.High;

    public Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct) =>
        services.GetRequiredService<BrokerageAdminService>().PlanCorrectionAsync(BrokerageAdminService.ParseCorrection(input), ct);

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct)
    {
        var (entryId, number) = await services.GetRequiredService<BrokerageAdminService>()
            .ExecuteCorrectionAsync(BrokerageAdminService.ParseCorrection(input), request.Id, ct);
        return new { entry = entryId, number };
    }
}
