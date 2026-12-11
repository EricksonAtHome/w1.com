"""The licence policy: which licence classes may be used how. Mirrors ``TechnologyLicencePolicy`` in the API.

An SPDX expression is classified with the same rules as the API: OR picks the friendliest licence (the user may
choose), AND the strictest (all apply), a linking exception turns strong copyleft into weak copyleft, ``/`` counts as
OR, and anything empty, unknown or unparsable is ``unknown``. Shared test vectors keep both implementations equal.
"""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path

METHODS = ("library", "service", "tool", "reference")
OUTCOMES = ("allowed", "review", "owner", "forbidden")
UNKNOWN = "unknown"

REPO_ROOT = Path(__file__).resolve().parents[3]
DEFAULT_POLICY = REPO_ROOT / "src" / "ArabicDiraco.Application" / "Technology" / "licence-policy.json"


@dataclass(frozen=True)
class Evaluation:
    expression: str
    licence_class: str
    class_label: str
    method: str
    outcome: str
    reason: str


class PolicyError(ValueError):
    """The policy file is incomplete or inconsistent."""


class _ParseError(ValueError):
    pass


class LicencePolicy:
    def __init__(self, document: dict):
        self.version: int = int(document["version"])
        self.order: list[str] = list(document["order"])
        self.labels: dict[str, str] = {}
        self.rules: dict[str, dict[str, str]] = {}
        self._licences: dict[str, tuple[str, str]] = {}  # lower-case id -> (class, canonical id)
        for name, cls in document["classes"].items():
            self.labels[name] = cls["label"]
            self.rules[name] = dict(cls["rules"])
            for licence in cls["licences"]:
                self._licences[licence.lower()] = (name, licence)
        self._aliases = {k.lower(): v for k, v in document["aliases"].items()}
        self._linking = {e.lower() for e in document["exceptions"]["linking"]}
        if sorted(self.order) != sorted(self.rules) or len(set(self.order)) != len(self.order):
            raise PolicyError("The licence policy's order must list every class exactly once.")
        for cls, per_method in self.rules.items():
            for method in METHODS:
                if per_method.get(method) not in OUTCOMES:
                    raise PolicyError(f"The licence policy has no valid rule for {cls}/{method}.")

    @classmethod
    def load(cls, path: Path | str = DEFAULT_POLICY) -> "LicencePolicy":
        # The file is written with a UTF-8 byte order mark by some editors; utf-8-sig reads both.
        return cls(json.loads(Path(path).read_text(encoding="utf-8-sig")))

    # ------------------------------------------------------------ lookups

    def _rank(self, cls: str) -> int:
        return self.order.index(cls) if cls in self.order else len(self.order)

    def canonical(self, licence_id: str) -> str | None:
        """Canonical SPDX id for one licence id or common name; None when it isn't known."""
        key = licence_id.strip()
        key = self._aliases.get(key.lower(), key)
        hit = self._licences.get(key.lower())
        return hit[1] if hit else None

    def classify(self, expression: str | None) -> str:
        if expression is None or not expression.strip():
            return UNKNOWN
        whole = self.canonical(expression)
        if whole is not None:
            return self._licences[whole.lower()][0]
        try:
            parser = _Parser(_tokenize(expression), self)
            cls = parser.expression()
            return cls if parser.at_end else UNKNOWN
        except _ParseError:
            return UNKNOWN

    def normalize(self, expression: str) -> str:
        whole = self.canonical(expression)
        if whole is not None:
            return whole
        try:
            tokens = _tokenize(expression)
        except _ParseError:
            return expression
        text = " ".join(self.canonical(t) or t if kind == "id" else t for kind, t in tokens)
        return text.replace("( ", "(").replace(" )", ")")

    def outcome(self, licence_class: str, method: str) -> str:
        return self.rules.get(licence_class, {}).get(method, "review")

    def evaluate(self, expression: str | None, method: str) -> Evaluation:
        cls = self.classify(expression)
        outcome = self.outcome(cls, method)
        label = self.labels.get(cls, cls)
        expr = "NOASSERTION" if expression is None or not expression.strip() else self.normalize(expression)
        if outcome == "allowed":
            reason = f"{label} licences may be used as a {method}."
        elif outcome == "review":
            reason = ("The licence is unknown: name the exact licence before this is used." if cls == UNKNOWN
                      else f"{label} licences need a check before use as a {method} (for example keeping the code unmodified).")
        elif outcome == "owner":
            reason = f"{label} licences need the owner to accept the licence terms before use as a {method}."
        else:
            reason = f"{label} licences may never be used as a {method} in the closed platform."
        return Evaluation(expr, cls, label, method, outcome, reason)


def _tokenize(expression: str) -> list[tuple[str, str]]:
    tokens: list[tuple[str, str]] = []
    i, n = 0, len(expression)
    while i < n:
        c = expression[i]
        if c.isspace():
            i += 1
        elif c == "(":
            tokens.append(("open", "(")); i += 1
        elif c == ")":
            tokens.append(("close", ")")); i += 1
        elif c == "/":
            # Some manifests write "MIT/X11" or "MIT/Apache-2.0" meaning either.
            tokens.append(("or", "OR")); i += 1
        else:
            start = i
            while i < n and not expression[i].isspace() and expression[i] not in "()/":
                i += 1
            word = expression[start:i]
            upper = word.upper()
            tokens.append((upper.lower(), upper) if upper in ("AND", "OR", "WITH") else ("id", word))
    if not tokens:
        raise _ParseError("Empty licence expression.")
    return tokens


class _Parser:
    def __init__(self, tokens: list[tuple[str, str]], policy: LicencePolicy):
        self._tokens = tokens
        self._pos = 0
        self._policy = policy

    @property
    def at_end(self) -> bool:
        return self._pos >= len(self._tokens)

    def _peek(self) -> str | None:
        return self._tokens[self._pos][0] if self._pos < len(self._tokens) else None

    def expression(self) -> str:
        best = self._and()
        while self._peek() == "or":
            self._pos += 1
            nxt = self._and()
            if self._policy._rank(nxt) < self._policy._rank(best):
                best = nxt
        return best

    def _and(self) -> str:
        worst = self._factor()
        while self._peek() == "and":
            self._pos += 1
            nxt = self._factor()
            if self._policy._rank(nxt) > self._policy._rank(worst):
                worst = nxt
        return worst

    def _factor(self) -> str:
        kind = self._peek()
        if kind is None:
            raise _ParseError("Expression ends too early.")
        if kind == "open":
            self._pos += 1
            inner = self.expression()
            if self._peek() != "close":
                raise _ParseError("Missing closing parenthesis.")
            self._pos += 1
            return inner
        if kind != "id":
            raise _ParseError("Expected a licence id.")
        text = self._tokens[self._pos][1]
        self._pos += 1
        canonical = self._policy.canonical(text)
        cls = UNKNOWN if canonical is None else self._policy._licences[canonical.lower()][0]
        if self._peek() == "with":
            self._pos += 1
            if self._peek() != "id":
                raise _ParseError("Expected an exception id.")
            exception = self._tokens[self._pos][1]
            self._pos += 1
            # A linking exception lets closed code link the library: GPL becomes weak copyleft.
            if exception.lower() in self._policy._linking and cls == "strong-copyleft":
                cls = "weak-copyleft"
        return cls
