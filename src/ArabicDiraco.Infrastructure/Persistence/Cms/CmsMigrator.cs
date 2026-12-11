using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Infrastructure.Persistence.Cms;

/// <summary>A versioned, ordered database change. Statements must be safe to run on a database that already has the change.</summary>
public sealed record CmsMigration(string Id, string Description, Func<ArabicDiracoDbContext, IReadOnlyList<string>> Statements);

/// <summary>
/// Applies database migrations in order and records each one in <c>CmsSchemaMigrations</c>, so the history can be
/// inspected and every change runs once. On PostgreSQL each migration runs in its own transaction. Databases that are
/// created from the model (the in-memory demo and tests) only record the history.
/// </summary>
public static class CmsMigrator
{
    private const string NpgsqlProvider = "Npgsql.EntityFrameworkCore.PostgreSQL";

    private static readonly string[] CoreTables =
    {
        "CmsCollections", "CmsCollectionVersions", "CmsRecords", "CmsVersions",
        "CmsLocks", "CmsRoles", "CmsUserRoles", "CmsModuleStates"
    };

    /// <summary>All migrations, oldest first. Never edit or reorder one that has shipped: add a new one.</summary>
    public static readonly IReadOnlyList<CmsMigration> Migrations = new List<CmsMigration>
    {
        new("20261210_01_cms_core",
            "Website operating system tables: collections, schema versions, records, versions, locks, roles, role assignments, module state",
            db => SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(), CoreTables)),

        new("20261210_02_cms_search_indexes",
            "GIN indexes on record data for filtering, and an index on the audit log by resource",
            _ => new[]
            {
                "CREATE INDEX IF NOT EXISTS \"IX_CmsRecords_DataJson_gin\" ON \"CmsRecords\" USING gin (\"DataJson\" jsonb_path_ops);",
                "CREATE INDEX IF NOT EXISTS \"IX_CmsRecords_PublishedJson_gin\" ON \"CmsRecords\" USING gin (\"PublishedJson\" jsonb_path_ops);",
                "CREATE INDEX IF NOT EXISTS \"IX_AuditLogs_EntityName_EntityId\" ON \"AuditLogs\" (\"EntityName\", \"EntityId\");"
            }),

        new("20261210_03_platform_authorization_audit",
            "Central authorization and audit: actor, outcome, before/after and approval on audit rows; a hash-chained audit ledger guarded by the database; temporary role assignments; delegations; approval requests",
            db => AuthorizationAndAuditStatements(db)),

        new("20261210_04_products_registry",
            "Multi-product platform: product registry and the domain registry that maps host names to products",
            db => SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(), new[] { "Products", "ProductDomains" })),

        new("20261210_05_legal_entities_regulatory",
            "Enterprise E1: legal entities, the operating entity of each product, and the regulatory register per product and jurisdiction",
            db => LegalStatements(db)),

        new("20261210_06_ledger_core",
            "Enterprise E2: currencies, chart of accounts, accounting periods, journal entries and lines in minor units; database guards that freeze posted entries and locked periods",
            db => LedgerStatements(db)),

        new("20261210_07_shared_navigation",
            "One menu bar and footer for every DIRACO website, with per-link visibility per site",
            db => SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(), new[] { "SharedNavigations" })),

        new("20261210_08_execution_governance",
            "DIRACO 3.0 G1: impact class and required number of approvers on approval requests, one row per person's decision (append-only), and the approvers policy per impact class",
            db => GovernanceStatements(db)),
        new("20261211_09_technology_registry",
            "DIRACO 3.1 G2: technology registry (open-source projects, licence policy, integration lifecycle), its append-only decision history, and imported software bills of materials (append-only)",
            db => TechnologyStatements(db)),

        new("20261211_10_event_registry",
            "DIRACO 3.0 §16 event registry: versioned, correlated events in the outbox with leases and a status, one delivery row per consumer with retries and dead letters, and a guard that keeps what happened unchanged",
            db => EventRegistryStatements(db)),

        new("20261211_11_corporate_structure",
            "DIRACO 3.0 §2 corporate structure: corporate profile per legal entity, parties outside the group, shareholdings with history, appointments, board and shareholder resolutions (frozen once adopted, guarded by the database) and the governance calendar",
            db => CorporateStatements(db)),

        new("20261211_12_brokerage_simulation",
            "DIRACO Brokerage, simulation only: instruments and simulated prices, practice accounts, an insert-only double-entry client ledger (balanced per book, currency and instrument, never negative, checked by the database), orders with their event history, executions, the simulated broker's own record, settings and reconciliation",
            db => BrokerageStatements(db)),
    };

    private static readonly string[] BrokerageTables =
    {
        "BrokerageInstruments", "BrokeragePriceBars", "BrokeragePriceTicks", "BrokerageAccounts", "BrokerageLedgerEntries", "BrokerageLedgerLines",
        "BrokerageOrders", "BrokerageOrderEvents", "BrokerageExecutions", "BrokerageSimulatedFills", "BrokerageSimulatedCashMovements",
        "BrokerageSettings", "BrokerageReconciliationRuns", "BrokerageReconciliationBreaks"
    };

    private static IReadOnlyList<string> BrokerageStatements(ArabicDiracoDbContext db)
    {
        var statements = new List<string>();
        statements.AddRange(SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(), BrokerageTables));
        statements.AddRange(BrokerageGuardStatements);
        return statements;
    }

    private static string Check(string table, string name, string condition) =>
        $"ALTER TABLE \"{table}\" DROP CONSTRAINT IF EXISTS \"{name}\"; ALTER TABLE \"{table}\" ADD CONSTRAINT \"{name}\" CHECK ({condition});";

    private static IEnumerable<string> AppendOnly(params string[] tables) => tables.SelectMany(t => new[]
    {
        $"DROP TRIGGER IF EXISTS \"TR_{t}_append_only\" ON \"{t}\";",
        $"CREATE TRIGGER \"TR_{t}_append_only\" BEFORE UPDATE OR DELETE ON \"{t}\" FOR EACH ROW EXECUTE FUNCTION platform_append_only();",
        $"DROP TRIGGER IF EXISTS \"TR_{t}_no_truncate\" ON \"{t}\";",
        $"CREATE TRIGGER \"TR_{t}_no_truncate\" BEFORE TRUNCATE ON \"{t}\" FOR EACH STATEMENT EXECUTE FUNCTION platform_append_only();",
    });

    /// <summary>
    /// The database's own checks on the brokerage. Only simulation accounts and entries can exist: a live mode needs a
    /// reviewed migration. Client ledger entries, executions, order events, the simulated broker's record and price
    /// ticks are insert-only. At commit, every entry must balance per book, currency and instrument, and leave no
    /// account with negative cash or shares.
    /// </summary>
    public static readonly IReadOnlyList<string> BrokerageGuardStatements = new List<string>
    {
        Check("BrokerageAccounts", "CK_BrokerageAccounts_simulation_only", "\"Mode\" = 'simulation'"),
        Check("BrokerageAccounts", "CK_BrokerageAccounts_status", "\"Status\" IN ('active', 'restricted', 'closed')"),
        Check("BrokerageLedgerEntries", "CK_BrokerageLedgerEntries_simulation_only", "\"Mode\" = 'simulation'"),
        Check("BrokerageLedgerEntries", "CK_BrokerageLedgerEntries_type", "\"Type\" IN ('deposit', 'withdrawal', 'trade', 'correction')"),
        Check("BrokerageLedgerLines", "CK_BrokerageLedgerLines_holder", "(\"AccountId\" IS NULL) <> (\"HouseAccount\" IS NULL)"),
        Check("BrokerageLedgerLines", "CK_BrokerageLedgerLines_book",
            "(\"Book\" = 'cash' AND \"InstrumentId\" IS NULL AND \"Quantity\" = 0 AND \"CostMinor\" = 0) OR (\"Book\" = 'securities' AND \"InstrumentId\" IS NOT NULL AND \"CashMinor\" = 0)"),
        Check("BrokerageOrders", "CK_BrokerageOrders_status",
            "\"Status\" IN ('new', 'accepted', 'triggered', 'partially_filled', 'filled', 'cancelled', 'rejected', 'expired')"),
        Check("BrokerageOrders", "CK_BrokerageOrders_quantities",
            "\"Quantity\" > 0 AND \"FilledQuantity\" >= 0 AND \"FilledQuantity\" <= \"Quantity\" AND \"ReservedCashMinor\" >= 0 AND \"FeesMinor\" >= 0 AND \"FilledValueMinor\" >= 0"),
        Check("BrokerageOrders", "CK_BrokerageOrders_prices",
            "(\"LimitPrice\" IS NULL OR \"LimitPrice\" > 0) AND (\"StopPrice\" IS NULL OR \"StopPrice\" > 0)"),
        Check("BrokerageExecutions", "CK_BrokerageExecutions_positive", "\"Quantity\" > 0 AND \"Price\" > 0 AND \"ValueMinor\" >= 0 AND \"FeeMinor\" >= 0"),
        """
CREATE OR REPLACE FUNCTION brokerage_entry_checks() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE
  entry_id uuid := NEW."EntryId";
  problem text;
BEGIN
  SELECT 'cash in ' || "Currency" || ' does not balance' INTO problem FROM "BrokerageLedgerLines"
    WHERE "EntryId" = entry_id AND "Book" = 'cash' GROUP BY "Currency" HAVING SUM("CashMinor") <> 0 LIMIT 1;
  IF problem IS NULL THEN
    SELECT 'securities do not balance' INTO problem FROM "BrokerageLedgerLines"
      WHERE "EntryId" = entry_id AND "Book" = 'securities' GROUP BY "InstrumentId", "Currency"
      HAVING SUM("Quantity") <> 0 OR SUM("CostMinor") <> 0 LIMIT 1;
  END IF;
  IF problem IS NULL THEN
    SELECT 'an account would hold negative cash' INTO problem FROM "BrokerageLedgerLines" l
      WHERE l."Book" = 'cash' AND l."AccountId" IN (SELECT "AccountId" FROM "BrokerageLedgerLines" WHERE "EntryId" = entry_id AND "AccountId" IS NOT NULL)
      GROUP BY l."AccountId", l."Currency" HAVING SUM(l."CashMinor") < 0 LIMIT 1;
  END IF;
  IF problem IS NULL THEN
    SELECT 'an account would hold a negative number of shares' INTO problem FROM "BrokerageLedgerLines" l
      WHERE l."Book" = 'securities' AND l."AccountId" IN (SELECT "AccountId" FROM "BrokerageLedgerLines" WHERE "EntryId" = entry_id AND "AccountId" IS NOT NULL)
      GROUP BY l."AccountId", l."InstrumentId" HAVING SUM(l."Quantity") < 0 LIMIT 1;
  END IF;
  IF problem IS NOT NULL THEN
    RAISE EXCEPTION 'Client ledger entry refused: %', problem USING ERRCODE = '23514';
  END IF;
  RETURN NULL;
END $$;
""",
        "DROP TRIGGER IF EXISTS \"TR_BrokerageLedgerLines_balanced\" ON \"BrokerageLedgerLines\";",
        "CREATE CONSTRAINT TRIGGER \"TR_BrokerageLedgerLines_balanced\" AFTER INSERT ON \"BrokerageLedgerLines\" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION brokerage_entry_checks();",
        """
CREATE OR REPLACE FUNCTION brokerage_entry_has_lines() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM "BrokerageLedgerLines" WHERE "EntryId" = NEW."Id") THEN
    RAISE EXCEPTION 'Client ledger entry % has no lines', NEW."Number" USING ERRCODE = '23514';
  END IF;
  RETURN NULL;
END $$;
""",
        "DROP TRIGGER IF EXISTS \"TR_BrokerageLedgerEntries_has_lines\" ON \"BrokerageLedgerEntries\";",
        "CREATE CONSTRAINT TRIGGER \"TR_BrokerageLedgerEntries_has_lines\" AFTER INSERT ON \"BrokerageLedgerEntries\" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION brokerage_entry_has_lines();",
        """
CREATE OR REPLACE FUNCTION brokerage_bar_guard() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  IF OLD."Day" < (now() AT TIME ZONE 'utc')::date THEN
    RAISE EXCEPTION 'Price bars of past days are final' USING ERRCODE = '42501';
  END IF;
  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
  RETURN NEW;
END $$;
""",
        "DROP TRIGGER IF EXISTS \"TR_BrokeragePriceBars_guard\" ON \"BrokeragePriceBars\";",
        "CREATE TRIGGER \"TR_BrokeragePriceBars_guard\" BEFORE UPDATE OR DELETE ON \"BrokeragePriceBars\" FOR EACH ROW EXECUTE FUNCTION brokerage_bar_guard();",
    }.Concat(AppendOnly("BrokerageLedgerEntries", "BrokerageLedgerLines", "BrokerageExecutions", "BrokerageOrderEvents",
        "BrokerageSimulatedFills", "BrokerageSimulatedCashMovements", "BrokeragePriceTicks")).ToList();

    private static IReadOnlyList<string> CorporateStatements(ArabicDiracoDbContext db)
    {
        var statements = new List<string>();
        statements.AddRange(SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(), new[]
        {
            "CorporateProfiles", "CorporateParties", "CorporateOwnerships", "CorporateAppointments", "BoardResolutions", "GovernanceCalendarItems"
        }));
        statements.AddRange(CorporateGuardStatements);
        return statements;
    }

    /// <summary>
    /// An adopted resolution is part of the company's record: it can't be changed, renumbered, hidden or deleted, not
    /// even by a direct database write. A resolution can only become adopted with a number and the approval behind it.
    /// </summary>
    public static readonly IReadOnlyList<string> CorporateGuardStatements = new[]
    {
        """
CREATE OR REPLACE FUNCTION board_resolution_guard() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  IF TG_OP = 'DELETE' THEN
    IF OLD."Status" = 'adopted' THEN
      RAISE EXCEPTION 'An adopted resolution can''t be deleted.' USING ERRCODE = '42501';
    END IF;
    RETURN OLD;
  END IF;
  IF TG_OP = 'UPDATE' AND OLD."Status" = 'adopted' THEN
    IF NEW."Status" IS DISTINCT FROM OLD."Status" OR NEW."Number" IS DISTINCT FROM OLD."Number"
       OR NEW."LegalEntityId" IS DISTINCT FROM OLD."LegalEntityId" OR NEW."Body" IS DISTINCT FROM OLD."Body"
       OR NEW."Title" IS DISTINCT FROM OLD."Title" OR NEW."Text" IS DISTINCT FROM OLD."Text"
       OR NEW."MeetingOn" IS DISTINCT FROM OLD."MeetingOn" OR NEW."EffectiveOn" IS DISTINCT FROM OLD."EffectiveOn"
       OR NEW."AdoptedAtUtc" IS DISTINCT FROM OLD."AdoptedAtUtc" OR NEW."AdoptedApprovalId" IS DISTINCT FROM OLD."AdoptedApprovalId"
       OR NEW."IsDeleted" IS DISTINCT FROM OLD."IsDeleted" THEN
      RAISE EXCEPTION 'An adopted resolution can''t be changed.' USING ERRCODE = '42501';
    END IF;
  END IF;
  IF NEW."Status" = 'adopted' AND (NEW."Number" IS NULL OR NEW."AdoptedAtUtc" IS NULL OR NEW."AdoptedApprovalId" IS NULL) THEN
    RAISE EXCEPTION 'A resolution is adopted only with a number and the approval that recorded it.' USING ERRCODE = '23514';
  END IF;
  IF NEW."Status" <> 'adopted' AND NEW."Number" IS NOT NULL THEN
    RAISE EXCEPTION 'Only adopted resolutions have a number.' USING ERRCODE = '23514';
  END IF;
  RETURN NEW;
END $$;
""",
        "DROP TRIGGER IF EXISTS board_resolutions_keep_adopted ON \"BoardResolutions\";",
        "CREATE TRIGGER board_resolutions_keep_adopted BEFORE INSERT OR UPDATE OR DELETE ON \"BoardResolutions\" FOR EACH ROW EXECUTE FUNCTION board_resolution_guard();",
        """
CREATE OR REPLACE FUNCTION board_resolution_no_truncate() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  RAISE EXCEPTION 'Board resolutions can''t be emptied in bulk: adopted resolutions are kept.' USING ERRCODE = '42501';
END $$;
""",
        "DROP TRIGGER IF EXISTS board_resolutions_no_truncate ON \"BoardResolutions\";",
        "CREATE TRIGGER board_resolutions_no_truncate BEFORE TRUNCATE ON \"BoardResolutions\" FOR EACH STATEMENT EXECUTE FUNCTION board_resolution_no_truncate();",
    };

    private static IReadOnlyList<string> EventRegistryStatements(ArabicDiracoDbContext db)
    {
        var statements = new List<string>
        {
            // The outbox existed but nothing wrote to it. Rows from before get an id from their key, their creation time,
            // source 'legacy', and a status from whether they were processed (nothing consumed them).
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"EventId\" character varying(64);",
            "UPDATE \"OutboxMessages\" SET \"EventId\" = 'evt_' || replace(\"Id\"::text, '-', '') WHERE \"EventId\" IS NULL;",
            "ALTER TABLE \"OutboxMessages\" ALTER COLUMN \"EventId\" SET NOT NULL;",
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"Version\" integer NOT NULL DEFAULT 1;",
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"Source\" character varying(64) NOT NULL DEFAULT 'legacy';",
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"CorrelationId\" character varying(100);",
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"ActorUserId\" uuid;",
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"IdempotencyKey\" character varying(200);",
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"OccurredAtUtc\" timestamp with time zone;",
            "UPDATE \"OutboxMessages\" SET \"OccurredAtUtc\" = \"CreatedAtUtc\" WHERE \"OccurredAtUtc\" IS NULL;",
            "ALTER TABLE \"OutboxMessages\" ALTER COLUMN \"OccurredAtUtc\" SET NOT NULL;",
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"Status\" character varying(16);",
            "UPDATE \"OutboxMessages\" SET \"Status\" = CASE WHEN \"ProcessedAtUtc\" IS NULL THEN 'pending' ELSE 'no_consumers' END WHERE \"Status\" IS NULL;",
            "ALTER TABLE \"OutboxMessages\" ALTER COLUMN \"Status\" SET NOT NULL;",
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"LockedBy\" character varying(100);",
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"LockedUntilUtc\" timestamp with time zone;",
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"LockVersion\" integer NOT NULL DEFAULT 0;",
            "ALTER TABLE \"OutboxMessages\" ADD COLUMN IF NOT EXISTS \"DeadLetteredAtUtc\" timestamp with time zone;",
        };
        statements.AddRange(SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(), new[] { "OutboxMessages", "OutboxDeliveries" }));
        statements.AddRange(EventGuardStatements);
        return statements;
    }

    /// <summary>
    /// What an event says happened (its id, type, version, payload, time, source, correlation, actor and key) never
    /// changes once written, not even by a direct database write; only its delivery state does. A delivery stays with
    /// its event and consumer.
    /// </summary>
    public static readonly IReadOnlyList<string> EventGuardStatements = new[]
    {
        """
CREATE OR REPLACE FUNCTION outbox_event_guard() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  IF NEW."EventId" IS DISTINCT FROM OLD."EventId" OR NEW."Type" IS DISTINCT FROM OLD."Type"
     OR NEW."Version" IS DISTINCT FROM OLD."Version" OR NEW."Payload" IS DISTINCT FROM OLD."Payload"
     OR NEW."OccurredAtUtc" IS DISTINCT FROM OLD."OccurredAtUtc" OR NEW."Source" IS DISTINCT FROM OLD."Source"
     OR NEW."CorrelationId" IS DISTINCT FROM OLD."CorrelationId" OR NEW."ActorUserId" IS DISTINCT FROM OLD."ActorUserId"
     OR NEW."IdempotencyKey" IS DISTINCT FROM OLD."IdempotencyKey" THEN
    RAISE EXCEPTION 'What an event says happened can''t be changed; only its delivery state can.' USING ERRCODE = '42501';
  END IF;
  RETURN NEW;
END $$;
""",
        "DROP TRIGGER IF EXISTS outbox_messages_keep_event ON \"OutboxMessages\";",
        "CREATE TRIGGER outbox_messages_keep_event BEFORE UPDATE ON \"OutboxMessages\" FOR EACH ROW EXECUTE FUNCTION outbox_event_guard();",
        """
CREATE OR REPLACE FUNCTION outbox_delivery_guard() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  IF NEW."OutboxMessageId" IS DISTINCT FROM OLD."OutboxMessageId" OR NEW."Consumer" IS DISTINCT FROM OLD."Consumer" THEN
    RAISE EXCEPTION 'A delivery stays with its event and consumer.' USING ERRCODE = '42501';
  END IF;
  RETURN NEW;
END $$;
""",
        "DROP TRIGGER IF EXISTS outbox_deliveries_keep_target ON \"OutboxDeliveries\";",
        "CREATE TRIGGER outbox_deliveries_keep_target BEFORE UPDATE ON \"OutboxDeliveries\" FOR EACH ROW EXECUTE FUNCTION outbox_delivery_guard();",
    };

    private static IReadOnlyList<string> TechnologyStatements(ArabicDiracoDbContext db)
    {
        var statements = new List<string>();
        statements.AddRange(SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(),
            new[] { "TechnologyProjects", "TechnologyDecisions", "SbomSnapshots", "SbomComponents" }));
        statements.AddRange(TechnologyGuardStatements);
        return statements;
    }

    /// <summary>
    /// The decision history of a technology project and imported SBOMs are records of what was decided and what was
    /// shipped: rows can be added, never changed or removed, not even by a direct database write.
    /// </summary>
    public static readonly IReadOnlyList<string> TechnologyGuardStatements = new[]
    {
        """
CREATE OR REPLACE FUNCTION technology_append_only_guard() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  RAISE EXCEPTION '% rows are a permanent record and can''t be changed or deleted.', TG_TABLE_NAME USING ERRCODE = '42501';
END $$;
""",
        "DROP TRIGGER IF EXISTS technology_decisions_no_change ON \"TechnologyDecisions\";",
        "CREATE TRIGGER technology_decisions_no_change BEFORE UPDATE OR DELETE ON \"TechnologyDecisions\" FOR EACH ROW EXECUTE FUNCTION technology_append_only_guard();",
        "DROP TRIGGER IF EXISTS technology_decisions_no_truncate ON \"TechnologyDecisions\";",
        "CREATE TRIGGER technology_decisions_no_truncate BEFORE TRUNCATE ON \"TechnologyDecisions\" FOR EACH STATEMENT EXECUTE FUNCTION technology_append_only_guard();",
        "DROP TRIGGER IF EXISTS sbom_snapshots_no_change ON \"SbomSnapshots\";",
        "CREATE TRIGGER sbom_snapshots_no_change BEFORE UPDATE OR DELETE ON \"SbomSnapshots\" FOR EACH ROW EXECUTE FUNCTION technology_append_only_guard();",
        "DROP TRIGGER IF EXISTS sbom_snapshots_no_truncate ON \"SbomSnapshots\";",
        "CREATE TRIGGER sbom_snapshots_no_truncate BEFORE TRUNCATE ON \"SbomSnapshots\" FOR EACH STATEMENT EXECUTE FUNCTION technology_append_only_guard();",
        "DROP TRIGGER IF EXISTS sbom_components_no_change ON \"SbomComponents\";",
        "CREATE TRIGGER sbom_components_no_change BEFORE UPDATE OR DELETE ON \"SbomComponents\" FOR EACH ROW EXECUTE FUNCTION technology_append_only_guard();",
        "DROP TRIGGER IF EXISTS sbom_components_no_truncate ON \"SbomComponents\";",
        "CREATE TRIGGER sbom_components_no_truncate BEFORE TRUNCATE ON \"SbomComponents\" FOR EACH STATEMENT EXECUTE FUNCTION technology_append_only_guard();",
    };

    private static IReadOnlyList<string> GovernanceStatements(ArabicDiracoDbContext db)
    {
        var statements = new List<string>
        {
            "ALTER TABLE \"CmsApprovalRequests\" ADD COLUMN IF NOT EXISTS \"Impact\" character varying(16) NOT NULL DEFAULT 'medium';",
            "ALTER TABLE \"CmsApprovalRequests\" ADD COLUMN IF NOT EXISTS \"RequiredApprovals\" integer NOT NULL DEFAULT 1;",
            "ALTER TABLE \"CmsApprovalRequests\" ADD COLUMN IF NOT EXISTS \"Revision\" integer NOT NULL DEFAULT 0;",
            // Requests made before this migration get the impact class their operation had when it was added. They keep
            // RequiredApprovals = 1: they were asked for under the one-approver rule.
            "UPDATE \"CmsApprovalRequests\" SET \"Impact\" = 'critical' WHERE \"Impact\" = 'medium' AND \"Operation\" = 'cms.collection.delete';",
            "UPDATE \"CmsApprovalRequests\" SET \"Impact\" = 'high' WHERE \"Impact\" = 'medium' AND \"Operation\" IN " +
            "('cms.record.delete', 'security.role.request', 'ledger.post', 'ledger.reverse', 'products.status', 'products.delete');",
        };
        statements.AddRange(SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(), new[] { "CmsApprovalVotes", "CmsGovernanceRules" }));
        statements.AddRange(ApprovalVoteGuardStatements);
        return statements;
    }

    /// <summary>A decision on an approval request is final: rows in CmsApprovalVotes can't be changed or deleted.</summary>
    public static readonly IReadOnlyList<string> ApprovalVoteGuardStatements = new[]
    {
        """
CREATE OR REPLACE FUNCTION cms_approval_votes_guard() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  RAISE EXCEPTION 'Approval decisions are final and can''t be changed or deleted.' USING ERRCODE = '42501';
END $$;
""",
        "DROP TRIGGER IF EXISTS cms_approval_votes_no_change ON \"CmsApprovalVotes\";",
        "CREATE TRIGGER cms_approval_votes_no_change BEFORE UPDATE OR DELETE ON \"CmsApprovalVotes\" FOR EACH ROW EXECUTE FUNCTION cms_approval_votes_guard();",
        "DROP TRIGGER IF EXISTS cms_approval_votes_no_truncate ON \"CmsApprovalVotes\";",
        "CREATE TRIGGER cms_approval_votes_no_truncate BEFORE TRUNCATE ON \"CmsApprovalVotes\" FOR EACH STATEMENT EXECUTE FUNCTION cms_approval_votes_guard();",
    };

    private static IReadOnlyList<string> LedgerStatements(ArabicDiracoDbContext db)
    {
        var statements = new List<string>();
        statements.AddRange(SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(),
            new[] { "LedgerCurrencies", "LedgerAccounts", "LedgerPeriods", "LedgerJournalEntries", "LedgerJournalLines" }));
        statements.AddRange(LedgerGuardStatements);
        return statements;
    }

    /// <summary>
    /// The ledger's rules in the database itself, so a direct write can't break them either:
    /// a posted entry and its lines can't be changed or deleted, no line can be added to a posted entry, an entry can
    /// only be posted with a number, into an open period, with at least two lines that balance in the functional
    /// currency, and a locked period can't change.
    /// </summary>
    public static readonly IReadOnlyList<string> LedgerGuardStatements = new[]
    {
        """
CREATE OR REPLACE FUNCTION ledger_entry_guard() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE
  debit bigint;
  credit bigint;
  line_count integer;
  period_status text;
BEGIN
  IF TG_OP = 'DELETE' THEN
    IF OLD."Status" = 'posted' THEN
      RAISE EXCEPTION 'Posted journal entries can''t be deleted; post a reversing entry' USING ERRCODE = '42501';
    END IF;
    RETURN OLD;
  END IF;
  IF TG_OP = 'UPDATE' AND OLD."Status" = 'posted' THEN
    RAISE EXCEPTION 'Posted journal entries can''t be changed; post a reversing entry' USING ERRCODE = '42501';
  END IF;
  IF NEW."Status" = 'posted' THEN
    IF TG_OP = 'INSERT' THEN
      RAISE EXCEPTION 'A journal entry is posted after its lines are saved' USING ERRCODE = '42501';
    END IF;
    IF NEW."Number" IS NULL OR NEW."PeriodId" IS NULL OR NEW."PostedAtUtc" IS NULL THEN
      RAISE EXCEPTION 'A posted journal entry needs a number, a period and a posting time' USING ERRCODE = '23514';
    END IF;
    SELECT "Status" INTO period_status FROM "LedgerPeriods" WHERE "Id" = NEW."PeriodId";
    IF period_status IS DISTINCT FROM 'open' THEN
      RAISE EXCEPTION 'Journal entries post only into an open period' USING ERRCODE = '23514';
    END IF;
    SELECT COALESCE(SUM("FunctionalDebitMinor"), 0), COALESCE(SUM("FunctionalCreditMinor"), 0), COUNT(*)
      INTO debit, credit, line_count FROM "LedgerJournalLines" WHERE "EntryId" = NEW."Id";
    IF line_count < 2 OR debit <> credit OR debit <> NEW."TotalMinor" OR debit <= 0 THEN
      RAISE EXCEPTION 'A posted journal entry must have at least two lines that balance' USING ERRCODE = '23514';
    END IF;
  END IF;
  RETURN NEW;
END $$;
""",
        """
CREATE OR REPLACE FUNCTION ledger_line_guard() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE
  entry_status text;
BEGIN
  IF TG_OP IN ('UPDATE', 'DELETE') THEN
    SELECT "Status" INTO entry_status FROM "LedgerJournalEntries" WHERE "Id" = OLD."EntryId";
    IF entry_status = 'posted' THEN
      RAISE EXCEPTION 'Lines of a posted journal entry can''t be changed' USING ERRCODE = '42501';
    END IF;
  END IF;
  IF TG_OP IN ('INSERT', 'UPDATE') THEN
    SELECT "Status" INTO entry_status FROM "LedgerJournalEntries" WHERE "Id" = NEW."EntryId";
    IF entry_status = 'posted' THEN
      RAISE EXCEPTION 'Lines can''t be added to a posted journal entry' USING ERRCODE = '42501';
    END IF;
    IF (NEW."DebitMinor" < 0 OR NEW."CreditMinor" < 0 OR NEW."FunctionalDebitMinor" < 0 OR NEW."FunctionalCreditMinor" < 0)
       OR ((NEW."DebitMinor" > 0) = (NEW."CreditMinor" > 0)) OR NEW."ExchangeRate" <= 0 THEN
      RAISE EXCEPTION 'A journal line has either a debit or a credit, both positive, and a positive rate' USING ERRCODE = '23514';
    END IF;
    RETURN NEW;
  END IF;
  RETURN OLD;
END $$;
""",
        """
CREATE OR REPLACE FUNCTION ledger_period_guard() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  IF OLD."Status" = 'locked' THEN
    RAISE EXCEPTION 'A locked accounting period is final' USING ERRCODE = '42501';
  END IF;
  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
  RETURN NEW;
END $$;
""",
        "DROP TRIGGER IF EXISTS \"TR_LedgerJournalEntries_guard\" ON \"LedgerJournalEntries\";",
        "CREATE TRIGGER \"TR_LedgerJournalEntries_guard\" BEFORE INSERT OR UPDATE OR DELETE ON \"LedgerJournalEntries\" FOR EACH ROW EXECUTE FUNCTION ledger_entry_guard();",
        "DROP TRIGGER IF EXISTS \"TR_LedgerJournalLines_guard\" ON \"LedgerJournalLines\";",
        "CREATE TRIGGER \"TR_LedgerJournalLines_guard\" BEFORE INSERT OR UPDATE OR DELETE ON \"LedgerJournalLines\" FOR EACH ROW EXECUTE FUNCTION ledger_line_guard();",
        "DROP TRIGGER IF EXISTS \"TR_LedgerPeriods_guard\" ON \"LedgerPeriods\";",
        "CREATE TRIGGER \"TR_LedgerPeriods_guard\" BEFORE UPDATE OR DELETE ON \"LedgerPeriods\" FOR EACH ROW EXECUTE FUNCTION ledger_period_guard();",
        "DROP TRIGGER IF EXISTS \"TR_LedgerJournalEntries_no_truncate\" ON \"LedgerJournalEntries\";",
        "CREATE TRIGGER \"TR_LedgerJournalEntries_no_truncate\" BEFORE TRUNCATE ON \"LedgerJournalEntries\" FOR EACH STATEMENT EXECUTE FUNCTION platform_append_only();",
        "DROP TRIGGER IF EXISTS \"TR_LedgerJournalLines_no_truncate\" ON \"LedgerJournalLines\";",
        "CREATE TRIGGER \"TR_LedgerJournalLines_no_truncate\" BEFORE TRUNCATE ON \"LedgerJournalLines\" FOR EACH STATEMENT EXECUTE FUNCTION platform_append_only();",
    };

    private static IReadOnlyList<string> LegalStatements(ArabicDiracoDbContext db)
    {
        var statements = new List<string>();
        statements.AddRange(SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(), new[] { "LegalEntities", "RegulatoryRequirements" }));
        statements.Add("ALTER TABLE \"Products\" ADD COLUMN IF NOT EXISTS \"LegalEntityId\" uuid NULL;");
        statements.Add("CREATE INDEX IF NOT EXISTS \"IX_Products_LegalEntityId\" ON \"Products\" (\"LegalEntityId\");");
        statements.Add("""
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'FK_Products_LegalEntities_LegalEntityId') THEN
    ALTER TABLE "Products" ADD CONSTRAINT "FK_Products_LegalEntities_LegalEntityId"
      FOREIGN KEY ("LegalEntityId") REFERENCES "LegalEntities" ("Id") ON DELETE RESTRICT;
  END IF;
END $$;
""");
        return statements;
    }

    private static IReadOnlyList<string> AuthorizationAndAuditStatements(ArabicDiracoDbContext db)
    {
        var statements = new List<string>
        {
            "ALTER TABLE \"AuditLogs\" ADD COLUMN IF NOT EXISTS \"ActorType\" character varying(16) NULL;",
            "ALTER TABLE \"AuditLogs\" ADD COLUMN IF NOT EXISTS \"ActorId\" character varying(100) NULL;",
            "ALTER TABLE \"AuditLogs\" ADD COLUMN IF NOT EXISTS \"OnBehalfOfUserId\" uuid NULL;",
            "ALTER TABLE \"AuditLogs\" ADD COLUMN IF NOT EXISTS \"Outcome\" character varying(16) NULL;",
            "ALTER TABLE \"AuditLogs\" ADD COLUMN IF NOT EXISTS \"BeforeJson\" text NULL;",
            "ALTER TABLE \"AuditLogs\" ADD COLUMN IF NOT EXISTS \"AfterJson\" text NULL;",
            "ALTER TABLE \"AuditLogs\" ADD COLUMN IF NOT EXISTS \"ApprovalId\" uuid NULL;",
            "CREATE INDEX IF NOT EXISTS \"IX_AuditLogs_ActorType_TimestampUtc\" ON \"AuditLogs\" (\"ActorType\", \"TimestampUtc\");",
            "ALTER TABLE \"CmsUserRoles\" ADD COLUMN IF NOT EXISTS \"ExpiresAtUtc\" timestamp with time zone NULL;",
            "ALTER TABLE \"CmsUserRoles\" ADD COLUMN IF NOT EXISTS \"Reason\" character varying(500) NULL;",
            "ALTER TABLE \"CmsUserRoles\" ADD COLUMN IF NOT EXISTS \"ApprovalId\" uuid NULL;",
        };
        statements.AddRange(SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(),
            new[] { "AuditChainEntries", "CmsAccessGrants", "CmsApprovalRequests" }));
        statements.AddRange(AuditGuardStatements);
        return statements;
    }

    /// <summary>
    /// Makes the audit trail append-only in the database itself: audit rows can't be deleted or truncated, and only
    /// their personal details (email, IP address, user agent) can be cleared, for example when an account is erased.
    /// Chain entries can't be changed at all.
    /// </summary>
    public static readonly IReadOnlyList<string> AuditGuardStatements = new[]
    {
        """
CREATE OR REPLACE FUNCTION platform_audit_guard() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  IF TG_OP <> 'UPDATE' THEN
    RAISE EXCEPTION 'Audit records are append-only (% refused on %)', TG_OP, TG_TABLE_NAME USING ERRCODE = '42501';
  END IF;
  IF ROW(NEW."Id", NEW."UserId", NEW."Action", NEW."EntityName", NEW."EntityId", NEW."DetailsJson", NEW."TimestampUtc",
         NEW."ActorType", NEW."ActorId", NEW."OnBehalfOfUserId", NEW."Outcome", NEW."BeforeJson", NEW."AfterJson", NEW."ApprovalId")
     IS DISTINCT FROM
     ROW(OLD."Id", OLD."UserId", OLD."Action", OLD."EntityName", OLD."EntityId", OLD."DetailsJson", OLD."TimestampUtc",
         OLD."ActorType", OLD."ActorId", OLD."OnBehalfOfUserId", OLD."Outcome", OLD."BeforeJson", OLD."AfterJson", OLD."ApprovalId") THEN
    RAISE EXCEPTION 'Audit records are append-only: only personal details can be cleared' USING ERRCODE = '42501';
  END IF;
  RETURN NEW;
END $$;
""",
        """
CREATE OR REPLACE FUNCTION platform_append_only() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  RAISE EXCEPTION 'Table % is append-only (% refused)', TG_TABLE_NAME, TG_OP USING ERRCODE = '42501';
END $$;
""",
        "DROP TRIGGER IF EXISTS \"TR_AuditLogs_guard\" ON \"AuditLogs\";",
        "CREATE TRIGGER \"TR_AuditLogs_guard\" BEFORE UPDATE OR DELETE ON \"AuditLogs\" FOR EACH ROW EXECUTE FUNCTION platform_audit_guard();",
        "DROP TRIGGER IF EXISTS \"TR_AuditLogs_no_truncate\" ON \"AuditLogs\";",
        "CREATE TRIGGER \"TR_AuditLogs_no_truncate\" BEFORE TRUNCATE ON \"AuditLogs\" FOR EACH STATEMENT EXECUTE FUNCTION platform_append_only();",
        "DROP TRIGGER IF EXISTS \"TR_AuditChainEntries_append_only\" ON \"AuditChainEntries\";",
        "CREATE TRIGGER \"TR_AuditChainEntries_append_only\" BEFORE UPDATE OR DELETE ON \"AuditChainEntries\" FOR EACH ROW EXECUTE FUNCTION platform_append_only();",
        "DROP TRIGGER IF EXISTS \"TR_AuditChainEntries_no_truncate\" ON \"AuditChainEntries\";",
        "CREATE TRIGGER \"TR_AuditChainEntries_no_truncate\" BEFORE TRUNCATE ON \"AuditChainEntries\" FOR EACH STATEMENT EXECUTE FUNCTION platform_append_only();",
    };

    public static bool IsPostgres(ArabicDiracoDbContext db) =>
        db.Database.IsRelational() && string.Equals(db.Database.ProviderName, NpgsqlProvider, StringComparison.Ordinal);

    /// <summary>Applies pending migrations. Returns the ids that were applied in this run.</summary>
    public static List<string> Run(ArabicDiracoDbContext db, ILogger? logger = null)
    {
        logger ??= NullLogger.Instance;
        var applied = new List<string>();
        var postgres = IsPostgres(db);

        if (postgres)
        {
            foreach (var statement in SiteContentBootstrap.BuildStatements(db.Database.GenerateCreateScript(), new[] { "CmsSchemaMigrations" }))
                db.Database.ExecuteSqlRaw(statement);
        }
        else if (db.Database.IsRelational())
        {
            // Other relational providers are not supported by these migrations.
            logger.LogWarning("Database migrations run on PostgreSQL only; provider {Provider} is skipped.", db.Database.ProviderName);
            return applied;
        }

        var done = db.CmsSchemaMigrations.AsNoTracking().Select(m => m.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var migration in Migrations)
        {
            if (done.Contains(migration.Id))
                continue;

            if (postgres)
            {
                using var transaction = db.Database.BeginTransaction();
                try
                {
                    foreach (var statement in migration.Statements(db))
                        db.Database.ExecuteSqlRaw(statement);

                    db.CmsSchemaMigrations.Add(new CmsSchemaMigration { Id = migration.Id, Description = migration.Description, Mode = "sql" });
                    db.SaveChanges();
                    transaction.Commit();
                }
                catch (Exception ex)
                {
                    transaction.Rollback();
                    db.ChangeTracker.Clear();
                    logger.LogError(ex, "Database migration {Migration} failed; later migrations were not applied.", migration.Id);
                    throw;
                }
            }
            else
            {
                db.CmsSchemaMigrations.Add(new CmsSchemaMigration { Id = migration.Id, Description = migration.Description, Mode = "model" });
                db.SaveChanges();
            }

            applied.Add(migration.Id);
            logger.LogInformation("Database migration {Migration} applied.", migration.Id);
        }

        return applied;
    }
}
