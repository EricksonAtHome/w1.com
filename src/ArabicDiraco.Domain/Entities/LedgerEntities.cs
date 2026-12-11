using ArabicDiraco.Domain.Common;

namespace ArabicDiraco.Domain.Entities;

/// <summary>A currency the ledger accepts (ISO 4217), with the number of decimals of its minor unit.</summary>
public class LedgerCurrency : BaseEntity
{
    /// <summary>ISO 4217 code, upper case: AED, EUR, USD.</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>Decimals of the minor unit: 2 for AED (fils), 3 for KWD, 0 for JPY. Fixed once amounts exist.</summary>
    public int MinorUnits { get; set; } = 2;
    public bool IsActive { get; set; } = true;
}

/// <summary>An account in a legal entity's chart of accounts.</summary>
public class LedgerAccount : BaseEntity
{
    public Guid LegalEntityId { get; set; }
    /// <summary>Unique within the entity, for example 1100.</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    /// <summary>asset, liability, equity, income or expense.</summary>
    public string Type { get; set; } = "asset";
    /// <summary>When set, lines on this account must be in this currency (for example a USD bank account).</summary>
    public string? Currency { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }
}

/// <summary>An accounting month of a legal entity. Entries post only into open periods; locked periods are final.</summary>
public class LedgerPeriod : BaseEntity
{
    public Guid LegalEntityId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    /// <summary>open, closed or locked.</summary>
    public string Status { get; set; } = "open";
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ClosedById { get; set; }
}

/// <summary>
/// A journal entry. While it is a draft it can be edited or deleted; once posted it is frozen (also in the database)
/// and can only be corrected by a reversing entry.
/// </summary>
public class LedgerJournalEntry : BaseEntity
{
    public Guid LegalEntityId { get; set; }
    /// <summary>Entry number within the entity, assigned when the entry is posted (gap-free, in posting order).</summary>
    public long? Number { get; set; }
    public DateOnly EntryDate { get; set; }
    /// <summary>The period the entry was posted into.</summary>
    public Guid? PeriodId { get; set; }
    public string Description { get; set; } = string.Empty;
    /// <summary>The business reference: invoice number, contract number, bank statement line.</summary>
    public string? Reference { get; set; }
    /// <summary><c>manual</c>, or the module that posted it (for example <c>billing</c>).</summary>
    public string SourceType { get; set; } = "manual";
    /// <summary>The record in that module the entry belongs to.</summary>
    public string? SourceId { get; set; }
    /// <summary>draft or posted.</summary>
    public string Status { get; set; } = "draft";
    /// <summary>The posted entry this one reverses.</summary>
    public Guid? ReversalOfId { get; set; }
    /// <summary>Total debit (= total credit) in the entity's functional currency, minor units. Set when posted.</summary>
    public long TotalMinor { get; set; }
    public DateTime? PostedAtUtc { get; set; }
    public Guid? PostedById { get; set; }
    public Guid? CreatedById { get; set; }
    public Guid? UpdatedById { get; set; }

    public ICollection<LedgerJournalLine> Lines { get; set; } = new List<LedgerJournalLine>();
}

/// <summary>
/// One debit or credit of a journal entry. The original amount and currency are kept as entered; the amount in the
/// entity's functional currency is computed on the server from the recorded rate and never recalculated.
/// </summary>
public class LedgerJournalLine : BaseEntity
{
    public Guid EntryId { get; set; }
    public LedgerJournalEntry Entry { get; set; } = null!;
    public int LineNumber { get; set; }
    public Guid AccountId { get; set; }
    public string? Description { get; set; }
    /// <summary>Debit in minor units of <see cref="Currency"/>; zero when this is a credit line.</summary>
    public long DebitMinor { get; set; }
    /// <summary>Credit in minor units of <see cref="Currency"/>; zero when this is a debit line.</summary>
    public long CreditMinor { get; set; }
    /// <summary>ISO 4217 currency of the original amount.</summary>
    public string Currency { get; set; } = string.Empty;
    /// <summary>Units of functional currency for one unit of <see cref="Currency"/>; 1 when they are the same.</summary>
    public decimal ExchangeRate { get; set; } = 1m;
    /// <summary>Where the rate came from (for example the central bank, a contract, a bank statement).</summary>
    public string? RateSource { get; set; }
    public DateOnly? RateDate { get; set; }
    public long FunctionalDebitMinor { get; set; }
    public long FunctionalCreditMinor { get; set; }
}
