using System.Reflection;
using System.Text.Json;

namespace ArabicDiraco.Application.Technology;

/// <summary>How a project or package is used; the licence policy decides per method.</summary>
public static class TechnologyMethods
{
    public const string Library = "library", Service = "service", Tool = "tool", Reference = "reference";
    public static readonly IReadOnlyList<string> All = new[] { Library, Service, Tool, Reference };
    public static bool IsValid(string? value) => value is not null && All.Contains(value);
}

/// <summary>What the licence policy says about one use: allowed, review, owner (licence acceptance) or forbidden.</summary>
public static class LicenceOutcomes
{
    public const string Allowed = "allowed", Review = "review", Owner = "owner", Forbidden = "forbidden";
    public static readonly IReadOnlyList<string> All = new[] { Allowed, Review, Owner, Forbidden };
    public static int Rank(string outcome) => outcome switch { Allowed => 0, Review => 1, Owner => 2, Forbidden => 3, _ => 1 };
}

public sealed record LicenceEvaluation(string Expression, string LicenceClass, string ClassLabel, string Method, string Outcome, string Reason);

/// <summary>
/// The licence policy in <c>Technology/licence-policy.json</c>: licence classes, what each class allows per use, and
/// how SPDX expressions combine (OR = the user may choose the friendliest licence, AND = every licence applies, so the
/// strictest counts). The same file drives the CI licence check in <c>tools/supplychain</c>, and both are checked
/// against the shared vectors in <c>tools/supplychain/testdata/policy-vectors.json</c>.
/// </summary>
public sealed class TechnologyLicencePolicy
{
    public const string Unknown = "unknown";

    private static readonly Lazy<TechnologyLicencePolicy> _default = new(LoadEmbedded);
    public static TechnologyLicencePolicy Default => _default.Value;

    private readonly Dictionary<string, (string Class, string Canonical)> _licences = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _aliases = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _linkingExceptions = new(StringComparer.OrdinalIgnoreCase);

    public int Version { get; }
    public IReadOnlyList<string> Order { get; }
    public IReadOnlyDictionary<string, string> Labels { get; }
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Rules { get; }

    public TechnologyLicencePolicy(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Version = root.GetProperty("version").GetInt32();
        Order = root.GetProperty("order").EnumerateArray().Select(e => e.GetString()!).ToList();
        var labels = new Dictionary<string, string>();
        var rules = new Dictionary<string, IReadOnlyDictionary<string, string>>();
        foreach (var cls in root.GetProperty("classes").EnumerateObject())
        {
            labels[cls.Name] = cls.Value.GetProperty("label").GetString()!;
            rules[cls.Name] = cls.Value.GetProperty("rules").EnumerateObject().ToDictionary(r => r.Name, r => r.Value.GetString()!);
            foreach (var licence in cls.Value.GetProperty("licences").EnumerateArray())
                _licences[licence.GetString()!] = (cls.Name, licence.GetString()!);
        }
        foreach (var alias in root.GetProperty("aliases").EnumerateObject()) _aliases[alias.Name] = alias.Value.GetString()!;
        foreach (var e in root.GetProperty("exceptions").GetProperty("linking").EnumerateArray()) _linkingExceptions.Add(e.GetString()!);
        Labels = labels;
        Rules = rules;
        if (Order.Any(o => !rules.ContainsKey(o)) || rules.Keys.Any(k => !Order.Contains(k)))
            throw new InvalidOperationException("The licence policy's order must list every class exactly once.");
        foreach (var (cls, perMethod) in rules)
            foreach (var method in TechnologyMethods.All)
                if (!perMethod.TryGetValue(method, out var outcome) || !LicenceOutcomes.All.Contains(outcome))
                    throw new InvalidOperationException($"The licence policy has no valid rule for {cls}/{method}.");
    }

    private static TechnologyLicencePolicy LoadEmbedded()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ArabicDiraco.licence-policy.json")
            ?? throw new InvalidOperationException("The licence policy resource is missing.");
        using var reader = new StreamReader(stream);
        return new TechnologyLicencePolicy(reader.ReadToEnd());
    }

    private int Rank(string cls)
    {
        var i = Order is List<string> list ? list.IndexOf(cls) : Order.ToList().IndexOf(cls);
        return i < 0 ? Order.Count : i;
    }

    /// <summary>Canonical SPDX id for one licence id or common name; null when it isn't known.</summary>
    public string? Canonical(string id)
    {
        var trimmed = id.Trim();
        if (_aliases.TryGetValue(trimmed, out var alias)) trimmed = alias;
        return _licences.TryGetValue(trimmed, out var hit) ? hit.Canonical : null;
    }

    /// <summary>The class of a licence expression; <c>unknown</c> for empty, unparsable or unrecognised licences.</summary>
    public string Classify(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression)) return Unknown;
        // A whole free-text name such as "Apache License, Version 2.0" or "MIT License".
        var whole = Canonical(expression);
        if (whole is not null) return _licences[whole].Class;
        try
        {
            var parser = new Parser(Tokenize(expression));
            var cls = parser.ParseExpression(this);
            return parser.AtEnd ? cls : Unknown;
        }
        catch (FormatException)
        {
            return Unknown;
        }
    }

    /// <summary>Puts known licence ids into their canonical spelling; leaves anything else as written.</summary>
    public string Normalize(string expression)
    {
        var whole = Canonical(expression);
        if (whole is not null) return whole;
        return string.Join(" ", Tokenize(expression).Select(t => t.Kind == TokenKind.Id ? Canonical(t.Text) ?? t.Text : t.Text))
            .Replace("( ", "(").Replace(" )", ")");
    }

    public string Outcome(string licenceClass, string method) =>
        Rules.TryGetValue(licenceClass, out var perMethod) && perMethod.TryGetValue(method, out var outcome) ? outcome : LicenceOutcomes.Review;

    public LicenceEvaluation Evaluate(string? expression, string method)
    {
        var cls = Classify(expression);
        var outcome = Outcome(cls, method);
        var label = Labels.TryGetValue(cls, out var l) ? l : cls;
        var expr = string.IsNullOrWhiteSpace(expression) ? "NOASSERTION" : Normalize(expression);
        var reason = outcome switch
        {
            LicenceOutcomes.Allowed => $"{label} licences may be used as a {method}.",
            LicenceOutcomes.Review => cls == Unknown
                ? "The licence is unknown: name the exact licence before this is used."
                : $"{label} licences need a check before use as a {method} (for example keeping the code unmodified).",
            LicenceOutcomes.Owner => $"{label} licences need the owner to accept the licence terms before use as a {method}.",
            _ => $"{label} licences may never be used as a {method} in the closed platform."
        };
        return new LicenceEvaluation(expr, cls, label, method, outcome, reason);
    }

    // ------------------------------------------------------------ SPDX expression parsing

    private enum TokenKind { Id, And, Or, With, Open, Close }
    private readonly record struct Token(TokenKind Kind, string Text);

    private static List<Token> Tokenize(string expression)
    {
        var tokens = new List<Token>();
        var i = 0;
        while (i < expression.Length)
        {
            var c = expression[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (c == '(') { tokens.Add(new Token(TokenKind.Open, "(")); i++; continue; }
            if (c == ')') { tokens.Add(new Token(TokenKind.Close, ")")); i++; continue; }
            // Some package manifests write "MIT/X11" or "MIT/Apache-2.0" meaning either.
            if (c == '/') { tokens.Add(new Token(TokenKind.Or, "OR")); i++; continue; }
            var start = i;
            while (i < expression.Length && !char.IsWhiteSpace(expression[i]) && expression[i] is not '(' and not ')' and not '/') i++;
            var word = expression[start..i];
            tokens.Add(word.ToUpperInvariant() switch
            {
                "AND" => new Token(TokenKind.And, "AND"),
                "OR" => new Token(TokenKind.Or, "OR"),
                "WITH" => new Token(TokenKind.With, "WITH"),
                _ => new Token(TokenKind.Id, word)
            });
        }
        if (tokens.Count == 0) throw new FormatException("Empty licence expression.");
        return tokens;
    }

    private sealed class Parser
    {
        private readonly List<Token> _tokens;
        private int _pos;
        public Parser(List<Token> tokens) => _tokens = tokens;
        public bool AtEnd => _pos >= _tokens.Count;
        private Token? Peek => _pos < _tokens.Count ? _tokens[_pos] : null;

        // expression := and-term (OR and-term)* — the user may pick the friendliest licence.
        public string ParseExpression(TechnologyLicencePolicy policy)
        {
            var best = ParseAnd(policy);
            while (Peek is { Kind: TokenKind.Or })
            {
                _pos++;
                var next = ParseAnd(policy);
                if (policy.Rank(next) < policy.Rank(best)) best = next;
            }
            return best;
        }

        // and-term := factor (AND factor)* — every licence applies, so the strictest counts.
        private string ParseAnd(TechnologyLicencePolicy policy)
        {
            var worst = ParseFactor(policy);
            while (Peek is { Kind: TokenKind.And })
            {
                _pos++;
                var next = ParseFactor(policy);
                if (policy.Rank(next) > policy.Rank(worst)) worst = next;
            }
            return worst;
        }

        private string ParseFactor(TechnologyLicencePolicy policy)
        {
            var token = Peek ?? throw new FormatException("Expression ends too early.");
            if (token.Kind == TokenKind.Open)
            {
                _pos++;
                var inner = ParseExpression(policy);
                if (Peek is not { Kind: TokenKind.Close }) throw new FormatException("Missing closing parenthesis.");
                _pos++;
                return inner;
            }
            if (token.Kind != TokenKind.Id) throw new FormatException("Expected a licence id.");
            _pos++;
            var canonical = policy.Canonical(token.Text);
            var cls = canonical is null ? Unknown : policy._licences[canonical].Class;
            if (Peek is { Kind: TokenKind.With })
            {
                _pos++;
                var exception = Peek is { Kind: TokenKind.Id } e ? e.Text : throw new FormatException("Expected an exception id.");
                _pos++;
                // A linking exception lets closed code link the library: GPL becomes weak copyleft; permissive stays permissive.
                if (policy._linkingExceptions.Contains(exception) && cls == "strong-copyleft") cls = "weak-copyleft";
            }
            return cls;
        }
    }
}
