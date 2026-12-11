using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Ledger;

/// <summary>The financial core: the general ledger of every legal entity. It can't be switched off once entities keep books.</summary>
public sealed class LedgerPlatformModule : ICmsModule
{
    public const string ModuleKey = "ledger";

    public CmsModuleDefinition Definition { get; } = new()
    {
        Key = ModuleKey,
        Name = "General ledger",
        Description = "Currencies, chart of accounts, accounting periods and double-entry journal entries per legal entity, with trial balance and account statements.",
        Version = "1.0.0",
        CanDisable = false,
        Dependencies = new Dictionary<string, string> { ["core"] = "1.0.0", ["security"] = "1.0.0", ["legal"] = "1.0.0" },
        Resources = new[]
        {
            new CmsResourceDefinition
            {
                Key = LedgerResources.Currencies, Label = "Ledger currencies", Group = "Finance",
                Actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update }
            },
            new CmsResourceDefinition
            {
                Key = LedgerResources.AllEntities, Label = "Ledgers of all legal entities", Group = "Finance",
                Actions = new[] { CmsActions.Read, CmsActions.Create, CmsActions.Update, CmsActions.Publish, CmsActions.Manage }
            }
        },
        // The menu entry is added by the registry for anyone who may read at least one ledger.
        Navigation = Array.Empty<CmsNavItem>()
    };
}

/// <summary>Posts a draft journal entry, once approved.</summary>
public sealed class LedgerPostApprovalOperation : ICmsApprovalOperation
{
    public string Key => "ledger.post";
    public string Label => "Post a journal entry";
    public string Impact => CmsImpact.High;

    public Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct) =>
        services.GetRequiredService<LedgerService>().PlanPostAsync(
            CmsApprovalOperations.RequiredString(input, "entity", 32), EntryId(input), ct);

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct)
    {
        var entry = await services.GetRequiredService<LedgerService>().PostEntryAsync(
            CmsApprovalOperations.RequiredString(input, "entity", 32), EntryId(input), ct);
        return new { entry = entry.Id, number = entry.Number };
    }

    internal static Guid EntryId(JsonObject input) =>
        Guid.TryParse(CmsApprovalOperations.RequiredString(input, "entry", 40), out var id) ? id : throw CmsException.Invalid("Name the journal entry.", new { entry = "Not a valid id." });
}

/// <summary>Reverses a posted journal entry, once approved.</summary>
public sealed class LedgerReverseApprovalOperation : ICmsApprovalOperation
{
    public string Key => "ledger.reverse";
    public string Label => "Reverse a posted journal entry";
    public string Impact => CmsImpact.High;

    public Task<CmsApprovalPlan> PrepareAsync(IServiceProvider services, JsonObject input, CancellationToken ct) =>
        services.GetRequiredService<LedgerService>().PlanReverseAsync(
            CmsApprovalOperations.RequiredString(input, "entity", 32), LedgerPostApprovalOperation.EntryId(input), ct);

    public async Task<object?> ExecuteAsync(IServiceProvider services, CmsApprovalRequest request, JsonObject input, CancellationToken ct)
    {
        DateOnly? date = input["entryDate"] is JsonValue v && v.TryGetValue<string>(out var s) && DateOnly.TryParse(s, out var d) ? d : null;
        var description = input["description"] is JsonValue dv && dv.TryGetValue<string>(out var text) ? text : null;
        var entry = await services.GetRequiredService<LedgerService>().ReverseEntryAsync(
            CmsApprovalOperations.RequiredString(input, "entity", 32), LedgerPostApprovalOperation.EntryId(input),
            new LedgerReverseInput { EntryDate = date, Description = description }, ct);
        return new { entry = entry.Id, number = entry.Number };
    }
}
