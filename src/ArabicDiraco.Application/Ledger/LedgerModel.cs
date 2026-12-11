using System.Globalization;
using System.Text.RegularExpressions;

namespace ArabicDiraco.Application.Ledger;

public static class LedgerAccountTypes
{
    public const string Asset = "asset", Liability = "liability", Equity = "equity", Income = "income", Expense = "expense";
    public static readonly string[] All = { Asset, Liability, Equity, Income, Expense };
    /// <summary>Assets and expenses grow with debits; liabilities, equity and income with credits.</summary>
    public static bool IsDebitNormal(string type) => type is Asset or Expense;
}

public static class LedgerEntryStatuses
{
    public const string Draft = "draft", Posted = "posted";
}

public static class LedgerPeriodStatuses
{
    public const string Open = "open", Closed = "closed", Locked = "locked";
}

public static class LedgerSources
{
    public const string Manual = "manual", Reversal = "reversal";
}

/// <summary>Permission resources of the ledger.</summary>
public static class LedgerResources
{
    public const string Currencies = "ledger.currencies";
    public static string Entity(string entityKey) => $"ledger:{entityKey}";
    public const string AllEntities = "ledger:*";
}

/// <summary>
/// Money arithmetic for the ledger. Amounts are whole numbers of a currency's minor unit; conversions use decimal and
/// round half away from zero once, when a line is saved. Nothing here uses floating point.
/// </summary>
public static partial class LedgerMoney
{
    /// <summary>Largest amount on one line, in minor units (a quadrillion): keeps every conversion inside decimal range.</summary>
    public const long MaxLineMinor = 1_000_000_000_000_000;
    public const decimal MaxRate = 1_000_000m;

    [GeneratedRegex("^[0-9]{1,16}(\\.[0-9]{1,4})?$")]
    private static partial Regex AmountPattern();

    [GeneratedRegex("^[0-9]{1,7}(\\.[0-9]{1,10})?$")]
    private static partial Regex RatePattern();

    private static decimal Pow10(int n)
    {
        var result = 1m;
        for (var i = 0; i < n; i++) result *= 10m;
        return result;
    }

    /// <summary>Parses "1250.5" for a currency with <paramref name="minorUnits"/> decimals into minor units (125050).</summary>
    public static long? ParseMinor(string? text, int minorUnits, out string? error)
    {
        error = null;
        var value = (text ?? string.Empty).Trim().Replace(",", string.Empty).Replace(" ", string.Empty);
        if (!AmountPattern().IsMatch(value)) { error = "Enter an amount such as 1250.50."; return null; }
        var dot = value.IndexOf('.');
        if (dot >= 0 && value.Length - dot - 1 > minorUnits)
        {
            error = minorUnits == 0 ? "This currency has no decimals." : $"This currency has {minorUnits} decimals.";
            return null;
        }
        var minor = decimal.Parse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) * Pow10(minorUnits);
        if (minor > MaxLineMinor) { error = "The amount is too large."; return null; }
        return (long)minor;
    }

    public static decimal? ParseRate(string? text, out string? error)
    {
        error = null;
        var value = (text ?? string.Empty).Trim();
        if (!RatePattern().IsMatch(value)) { error = "Enter a rate such as 3.6725 (up to 10 decimals)."; return null; }
        var rate = decimal.Parse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        if (rate <= 0m || rate > MaxRate) { error = "The rate must be above 0 and at most 1,000,000."; return null; }
        return rate;
    }

    /// <summary>
    /// Converts an amount in minor units of one currency into minor units of the functional currency:
    /// amount × rate, scaled between the two currencies' decimals, rounded half away from zero.
    /// </summary>
    public static long Convert(long amountMinor, int fromMinorUnits, decimal rate, int toMinorUnits) =>
        TryConvert(amountMinor, fromMinorUnits, rate, toMinorUnits)
        ?? throw new OverflowException("The converted amount is larger than one line can hold.");

    /// <summary>As <see cref="Convert"/>, or null when the result is above <see cref="MaxLineMinor"/>.</summary>
    public static long? TryConvert(long amountMinor, int fromMinorUnits, decimal rate, int toMinorUnits)
    {
        // At most 1e15 × 1e6 × 10^4: inside decimal's range (about 7.9e28), so nothing here overflows.
        var value = amountMinor * rate;
        value = toMinorUnits >= fromMinorUnits ? value * Pow10(toMinorUnits - fromMinorUnits) : value / Pow10(fromMinorUnits - toMinorUnits);
        value = decimal.Round(value, 0, MidpointRounding.AwayFromZero);
        return value > MaxLineMinor || value < -MaxLineMinor ? null : decimal.ToInt64(value);
    }

    /// <summary>Minor units as a plain decimal string with the currency's decimals: 125050 → "1250.50".</summary>
    public static string Format(long minor, int minorUnits)
    {
        if (minorUnits == 0) return minor.ToString(CultureInfo.InvariantCulture);
        var value = minor / Pow10(minorUnits);
        return value.ToString("F" + minorUnits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    public static string FormatRate(decimal rate) => rate.ToString("0.##########", CultureInfo.InvariantCulture);
}

// ---------------------------------------------------------------- Requests and results

public sealed class LedgerCurrencyInput
{
    public string? Code { get; set; }
    public string? Name { get; set; }
    public int? MinorUnits { get; set; }
    public bool? IsActive { get; set; }
}

public sealed record LedgerCurrencyDto(Guid Id, string Code, string Name, int MinorUnits, bool IsActive, bool InUse);

public sealed record LedgerCurrencyListDto(List<LedgerCurrencyDto> Items, bool CanCreate, bool CanUpdate);

public sealed record LedgerEntityAccessDto(bool CanCreate, bool CanUpdate, bool CanPost, bool CanManage, bool PostNeedsApproval);

/// <summary>A legal entity's ledger at a glance.</summary>
public sealed record LedgerEntitySummaryDto(
    string Key, string Name, string CountryCode, string FunctionalCurrency, int FunctionalMinorUnits, string Status,
    int AccountCount, int DraftCount, int PostedCount, LedgerEntityAccessDto Access);

public sealed class LedgerAccountInput
{
    public string? Code { get; set; }
    public string? Name { get; set; }
    public string? Type { get; set; }
    /// <summary>Fixed currency of the account; an empty string clears it.</summary>
    public string? Currency { get; set; }
    public string? Description { get; set; }
    public bool? IsActive { get; set; }
}

public sealed record LedgerAccountDto(
    Guid Id, string Code, string Name, string Type, string? Currency, string? Description, bool IsActive, bool HasEntries);

public sealed class LedgerPeriodInput
{
    public int Year { get; set; }
    public int Month { get; set; }
}

public sealed record LedgerPeriodDto(Guid Id, int Year, int Month, string Status, DateTime? ClosedAtUtc, int PostedCount, int DraftCount);

public sealed class LedgerLineInput
{
    public Guid AccountId { get; set; }
    public string? Description { get; set; }
    /// <summary>Amount as text in the line's currency ("1250.50"). Fill either debit or credit.</summary>
    public string? Debit { get; set; }
    public string? Credit { get; set; }
    /// <summary>Currency of the amount; empty: the entity's functional currency.</summary>
    public string? Currency { get; set; }
    /// <summary>Functional currency units for one unit of <see cref="Currency"/>; required for another currency.</summary>
    public string? ExchangeRate { get; set; }
    public string? RateSource { get; set; }
    public DateOnly? RateDate { get; set; }
}

public sealed class LedgerEntryInput
{
    public DateOnly? EntryDate { get; set; }
    public string? Description { get; set; }
    public string? Reference { get; set; }
    public List<LedgerLineInput> Lines { get; set; } = new();
}

public sealed class LedgerReverseInput
{
    /// <summary>Date of the reversing entry; empty: today.</summary>
    public DateOnly? EntryDate { get; set; }
    public string? Description { get; set; }
}

public sealed record LedgerLineDto(
    int LineNumber, Guid AccountId, string AccountCode, string AccountName, string? Description,
    long DebitMinor, long CreditMinor, string Debit, string Credit, string Currency, string ExchangeRate, string? RateSource,
    DateOnly? RateDate, long FunctionalDebitMinor, long FunctionalCreditMinor, string FunctionalDebit, string FunctionalCredit);

public sealed record LedgerEntryAccessDto(bool CanEdit, bool CanPost, bool CanReverse, List<string> NeedsApproval);

/// <summary>Totals of an entry in the functional currency; drafts can be unbalanced while they are being prepared.</summary>
public sealed record LedgerEntryTotalsDto(long DebitMinor, long CreditMinor, string Debit, string Credit, string Difference, bool Balanced);

public sealed record LedgerEntryDto(
    Guid Id, string EntityKey, long? Number, DateOnly EntryDate, string Status, string Description, string? Reference,
    string SourceType, string? SourceId, Guid? ReversalOfId, long? ReversalOfNumber, Guid? ReversedById, long? ReversedByNumber,
    string FunctionalCurrency, List<LedgerLineDto> Lines, LedgerEntryTotalsDto Totals, string? PeriodLabel,
    DateTime? PostedAtUtc, DateTime CreatedAtUtc, DateTime? UpdatedAtUtc, LedgerEntryAccessDto Access);

public sealed record LedgerEntrySummaryDto(
    Guid Id, long? Number, DateOnly EntryDate, string Status, string Description, string? Reference, string SourceType,
    string Total, int LineCount, bool Balanced, Guid? ReversalOfId, bool Reversed, DateTime? PostedAtUtc);

public sealed record LedgerEntryListDto(List<LedgerEntrySummaryDto> Items, int Total, int Page, int PageSize);

public sealed record LedgerTrialBalanceRowDto(
    Guid AccountId, string Code, string Name, string Type, long DebitMinor, long CreditMinor, string Debit, string Credit,
    long BalanceMinor, string Balance);

public sealed record LedgerTrialBalanceDto(
    string EntityKey, string FunctionalCurrency, DateOnly? From, DateOnly To, List<LedgerTrialBalanceRowDto> Rows,
    long TotalDebitMinor, long TotalCreditMinor, string TotalDebit, string TotalCredit, bool Balanced, int EntryCount);

public sealed record LedgerAccountLineDto(
    Guid EntryId, long Number, DateOnly EntryDate, string Description, string? LineDescription, string? Reference,
    string Debit, string Credit, string Balance, long BalanceMinor, string OriginalAmount, string Currency);

public sealed record LedgerAccountStatementDto(
    LedgerAccountDto Account, string FunctionalCurrency, DateOnly? From, DateOnly To, string Opening, long OpeningMinor,
    List<LedgerAccountLineDto> Lines, string Closing, long ClosingMinor, bool Truncated);
