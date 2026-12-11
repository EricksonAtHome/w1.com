using Microsoft.EntityFrameworkCore;
using ArabicDiraco.Application.Interfaces;
using ArabicDiraco.Domain.Entities;

namespace ArabicDiraco.Application.Brokerage;

/// <summary>
/// Simulated market data: a starting list of instruments, a seeded year of daily bars per instrument and price ticks
/// that move during the day. The numbers are generated, never real quotes, and every response says so. A real market
/// data provider replaces this class behind the same queries later.
/// </summary>
public sealed class BrokerageMarket
{
    public const string SimulatedSource = "simulated";
    public const string ManualSource = "manual";
    public const int HistoryDays = 260;

    /// <summary>Symbols, names, sectors and listing venues: reference data only. Prices are generated from the symbol.</summary>
    public static readonly IReadOnlyList<(string Symbol, string Name, string Kind, string Exchange, string Sector)> DefaultInstruments = new[]
    {
        ("AAPL", "Apple Inc.", InstrumentKinds.Stock, "XNAS", "Technology"),
        ("MSFT", "Microsoft Corporation", InstrumentKinds.Stock, "XNAS", "Technology"),
        ("NVDA", "NVIDIA Corporation", InstrumentKinds.Stock, "XNAS", "Technology"),
        ("GOOGL", "Alphabet Inc.", InstrumentKinds.Stock, "XNAS", "Communication"),
        ("AMZN", "Amazon.com, Inc.", InstrumentKinds.Stock, "XNAS", "Consumer"),
        ("META", "Meta Platforms, Inc.", InstrumentKinds.Stock, "XNAS", "Communication"),
        ("TSLA", "Tesla, Inc.", InstrumentKinds.Stock, "XNAS", "Consumer"),
        ("AMD", "Advanced Micro Devices, Inc.", InstrumentKinds.Stock, "XNAS", "Technology"),
        ("NFLX", "Netflix, Inc.", InstrumentKinds.Stock, "XNAS", "Communication"),
        ("AVGO", "Broadcom Inc.", InstrumentKinds.Stock, "XNAS", "Technology"),
        ("JPM", "JPMorgan Chase & Co.", InstrumentKinds.Stock, "XNYS", "Financials"),
        ("V", "Visa Inc.", InstrumentKinds.Stock, "XNYS", "Financials"),
        ("MA", "Mastercard Incorporated", InstrumentKinds.Stock, "XNYS", "Financials"),
        ("BRK.B", "Berkshire Hathaway Inc.", InstrumentKinds.Stock, "XNYS", "Financials"),
        ("LLY", "Eli Lilly and Company", InstrumentKinds.Stock, "XNYS", "Health care"),
        ("JNJ", "Johnson & Johnson", InstrumentKinds.Stock, "XNYS", "Health care"),
        ("XOM", "Exxon Mobil Corporation", InstrumentKinds.Stock, "XNYS", "Energy"),
        ("KO", "The Coca-Cola Company", InstrumentKinds.Stock, "XNYS", "Consumer"),
        ("MCD", "McDonald's Corporation", InstrumentKinds.Stock, "XNYS", "Consumer"),
        ("WMT", "Walmart Inc.", InstrumentKinds.Stock, "XNYS", "Consumer"),
        ("SPY", "SPDR S&P 500 ETF Trust", InstrumentKinds.Etf, "ARCX", "Index fund"),
        ("QQQ", "Invesco QQQ Trust", InstrumentKinds.Etf, "XNAS", "Index fund"),
        ("DIA", "SPDR Dow Jones Industrial Average ETF", InstrumentKinds.Etf, "ARCX", "Index fund"),
        ("IWM", "iShares Russell 2000 ETF", InstrumentKinds.Etf, "ARCX", "Index fund"),
    };

    private readonly IApplicationDbContext _db;

    public BrokerageMarket(IApplicationDbContext db) => _db = db;

    /// <summary>Adds the settings row and the default instruments with their history when they are missing. Never changes existing rows.</summary>
    public static async Task EnsureDefaultsAsync(IApplicationDbContext db, CancellationToken ct)
    {
        if (!await db.BrokerageSettings.IgnoreQueryFilters().AnyAsync(ct))
        {
            db.BrokerageSettings.Add(new BrokerageSettings());
            await db.SaveChangesAsync(ct);
        }
        var existing = await db.BrokerageInstruments.IgnoreQueryFilters().Select(i => i.Symbol).ToListAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var (symbol, name, kind, exchange, sector) in DefaultInstruments)
        {
            if (existing.Contains(symbol)) continue;
            var instrument = new BrokerageInstrument
            {
                Symbol = symbol, Name = name, Kind = kind, Exchange = exchange, Currency = "USD", Sector = sector,
                QuantityDecimals = 4, PriceTick = 0.01m
            };
            db.BrokerageInstruments.Add(instrument);
            AddHistory(db, instrument, StartPrice(symbol), today);
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>The generated starting level of a symbol: between 20 and 500, the same everywhere.</summary>
    public static decimal StartPrice(string symbol) => 20 + BrokerageMath.Seed(symbol) % 48_000 / 100m;

    /// <summary>
    /// Adds a seeded year of weekday bars ending yesterday, and today's opening tick. Each day is a small random move;
    /// the same symbol always gets the same history.
    /// </summary>
    public static void AddHistory(IApplicationDbContext db, BrokerageInstrument instrument, decimal startPrice, DateOnly today)
    {
        var random = new Random(BrokerageMath.Seed(instrument.Symbol));
        var days = new List<DateOnly>();
        for (var d = today.AddDays(-1); days.Count < HistoryDays; d = d.AddDays(-1))
            if (d.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday) days.Add(d);
        days.Reverse();
        var close = startPrice;
        var baseVolume = 2_000_000 + BrokerageMath.Seed(instrument.Symbol + ":v") % 40_000_000;
        foreach (var day in days)
        {
            var open = Tick(close * (decimal)(1 + Normal(random) * 0.004), instrument.PriceTick);
            close = Tick(open * (decimal)(1 + 0.0003 + Normal(random) * 0.017), instrument.PriceTick);
            var high = Tick(Math.Max(open, close) * (decimal)(1 + Math.Abs(Normal(random)) * 0.006), instrument.PriceTick);
            var low = Tick(Math.Min(open, close) * (decimal)(1 - Math.Abs(Normal(random)) * 0.006), instrument.PriceTick);
            db.BrokeragePriceBars.Add(new BrokeragePriceBar
            {
                InstrumentId = instrument.Id, Day = day, Open = open, High = high, Low = low, Close = close,
                Volume = (long)(baseVolume * (0.6 + random.NextDouble() * 0.8)), Source = SimulatedSource
            });
        }
        var first = Tick(close * (decimal)(1 + Normal(random) * 0.004), instrument.PriceTick);
        db.BrokeragePriceTicks.Add(new BrokeragePriceTick { InstrumentId = instrument.Id, Price = first, AtUtc = DateTime.UtcNow, Source = SimulatedSource });
        db.BrokeragePriceBars.Add(new BrokeragePriceBar
        {
            InstrumentId = instrument.Id, Day = today, Open = first, High = first, Low = first, Close = first, Volume = 0, Source = SimulatedSource
        });
    }

    private static decimal Tick(decimal price, decimal tick) => BrokerageMath.RoundToTick(price, tick);

    private static double Normal(Random random)
    {
        // Box–Muller: a standard normal number from two uniform ones.
        var u1 = 1.0 - random.NextDouble();
        var u2 = random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }

    // ------------------------------------------------------------------ quotes

    /// <summary>The latest price of each instrument, with the change against the previous day's close.</summary>
    public async Task<Dictionary<Guid, QuoteDto>> QuotesAsync(IReadOnlyCollection<Guid> instrumentIds, CancellationToken ct)
    {
        var result = new Dictionary<Guid, QuoteDto>();
        if (instrumentIds.Count == 0) return result;
        var ids = instrumentIds.Distinct().ToList();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var ticks = await _db.BrokeragePriceTicks.AsNoTracking().Where(t => ids.Contains(t.InstrumentId))
            .GroupBy(t => t.InstrumentId)
            .Select(g => g.OrderByDescending(t => t.AtUtc).ThenByDescending(t => t.CreatedAtUtc).First())
            .ToListAsync(ct);
        var previous = await _db.BrokeragePriceBars.AsNoTracking().Where(b => ids.Contains(b.InstrumentId) && b.Day < today)
            .GroupBy(b => b.InstrumentId)
            .Select(g => g.OrderByDescending(b => b.Day).First())
            .ToListAsync(ct);
        var previousById = previous.ToDictionary(b => b.InstrumentId, b => b.Close);
        foreach (var tick in ticks)
        {
            decimal? prev = previousById.TryGetValue(tick.InstrumentId, out var p) ? p : null;
            decimal? change = prev is { } pc ? tick.Price - pc : null;
            decimal? percent = prev is { } pp && pp != 0 ? decimal.Round((tick.Price - pp) / pp * 100, 2, MidpointRounding.AwayFromZero) : null;
            result[tick.InstrumentId] = new QuoteDto(BrokerageMath.Clean(tick.Price), BrokerageMath.Clean(prev), BrokerageMath.Clean(change), percent, DateTime.SpecifyKind(tick.AtUtc, DateTimeKind.Utc), tick.Source);
        }
        // An instrument without ticks falls back to its last close.
        foreach (var id in ids.Where(id => !result.ContainsKey(id)))
        {
            var bar = await _db.BrokeragePriceBars.AsNoTracking().Where(b => b.InstrumentId == id).OrderByDescending(b => b.Day).FirstOrDefaultAsync(ct);
            if (bar is not null) result[id] = new QuoteDto(BrokerageMath.Clean(bar.Close), null, null, null, bar.Day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), bar.Source);
        }
        return result;
    }

    public async Task<QuoteDto?> QuoteAsync(Guid instrumentId, CancellationToken ct) =>
        (await QuotesAsync(new[] { instrumentId }, ct)).GetValueOrDefault(instrumentId);

    public async Task<List<PriceBarDto>> BarsAsync(Guid instrumentId, int days, CancellationToken ct)
    {
        days = Math.Clamp(days, 5, HistoryDays + 5);
        var bars = await _db.BrokeragePriceBars.AsNoTracking().Where(b => b.InstrumentId == instrumentId)
            .OrderByDescending(b => b.Day).Take(days).ToListAsync(ct);
        return bars.OrderBy(b => b.Day).Select(b => new PriceBarDto(b.Day, BrokerageMath.Clean(b.Open), BrokerageMath.Clean(b.High), BrokerageMath.Clean(b.Low), BrokerageMath.Clean(b.Close), b.Volume)).ToList();
    }

    /// <summary>
    /// Records a new price for an instrument and folds it into today's bar. Staff use this to test limit and stop
    /// orders; the simulated market uses it for its own moves.
    /// </summary>
    public async Task<BrokeragePriceTick> RecordPriceAsync(BrokerageInstrument instrument, decimal price, string source, Guid? setBy, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var tick = new BrokeragePriceTick { InstrumentId = instrument.Id, Price = price, AtUtc = now, Source = source, SetById = setBy };
        _db.BrokeragePriceTicks.Add(tick);
        var bar = await _db.BrokeragePriceBars.FirstOrDefaultAsync(b => b.InstrumentId == instrument.Id && b.Day == today && b.Source == SimulatedSource, ct);
        if (bar is null)
        {
            _db.BrokeragePriceBars.Add(new BrokeragePriceBar
            {
                InstrumentId = instrument.Id, Day = today, Open = price, High = price, Low = price, Close = price, Volume = 0, Source = SimulatedSource
            });
        }
        else
        {
            bar.High = Math.Max(bar.High, price);
            bar.Low = Math.Min(bar.Low, price);
            bar.Close = price;
        }
        return tick;
    }

    /// <summary>One small random move of every active instrument. Returns the instruments that moved.</summary>
    public async Task<List<BrokerageInstrument>> StepAsync(Random random, CancellationToken ct)
    {
        var instruments = await _db.BrokerageInstruments.Where(i => i.Status == InstrumentStatuses.Active).ToListAsync(ct);
        var quotes = await QuotesAsync(instruments.Select(i => i.Id).ToList(), ct);
        var moved = new List<BrokerageInstrument>();
        foreach (var instrument in instruments)
        {
            if (!quotes.TryGetValue(instrument.Id, out var quote)) continue;
            var price = BrokerageMath.RoundToTick(quote.Price * (decimal)(1 + Normal(random) * 0.0025), instrument.PriceTick);
            if (price == quote.Price) continue;
            await RecordPriceAsync(instrument, price, SimulatedSource, null, ct);
            moved.Add(instrument);
        }
        return moved;
    }
}
