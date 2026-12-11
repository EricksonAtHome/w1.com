"""The licence gate: every component of an SBOM checked against the licence policy.

Exceptions (``tools/supplychain/licence-exceptions.json``) record reviewed facts, never a waiver of the policy:
- ``licence``: the real licence when the package metadata is missing or wrong (with where it was checked);
- ``use``: ``tool`` for a package that is only used at build time and never shipped.
Licences that need the owner's acceptance are accepted in the technology registry (an approval two people decide);
an exception may name that approval with ``approval``. Changes to the exceptions file go through code review.

Forbidden and owner outcomes fail the check; review outcomes are listed as warnings.
"""

from __future__ import annotations

import json
import re
from dataclasses import dataclass, field
from pathlib import Path

from .cyclonedx import Bom, Component
from .policy import LicencePolicy

DEFAULT_EXCEPTIONS = Path(__file__).resolve().parents[1] / "licence-exceptions.json"
_APPROVAL = re.compile(r"^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$")


@dataclass(frozen=True)
class Exception_:
    package: str
    reason: str
    licence: str | None = None
    use: str | None = None
    approval: str | None = None

    def matches(self, component: Component) -> bool:
        # "pkg:npm/foo" matches every version; "pkg:npm/foo@1.2.3" only that one.
        if not component.purl:
            return False
        if "@" in self.package.split("/")[-1]:
            return component.purl == self.package
        return component.purl.split("@")[0] == self.package or component.purl.rsplit("@", 1)[0] == self.package


def load_exceptions(path: Path | str | None) -> list[Exception_]:
    if path is None or not Path(path).exists():
        return []
    doc = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    result: list[Exception_] = []
    for i, e in enumerate(doc.get("exceptions", [])):
        package, reason = e.get("package"), e.get("reason")
        if not isinstance(package, str) or not package.startswith("pkg:"):
            raise ValueError(f"Exception {i}: 'package' must be a package URL (pkg:…).")
        if not isinstance(reason, str) or len(reason.strip()) < 10:
            raise ValueError(f"Exception {i} ({package}): say why, in 'reason'.")
        use = e.get("use")
        if use not in (None, "tool"):
            raise ValueError(f"Exception {i} ({package}): 'use' can only be 'tool'.")
        approval = e.get("approval")
        if approval is not None and not _APPROVAL.match(str(approval)):
            raise ValueError(f"Exception {i} ({package}): 'approval' must be the id of an approval request.")
        if e.get("licence") is None and use is None and approval is None:
            raise ValueError(f"Exception {i} ({package}): set 'licence', 'use' or 'approval'.")
        result.append(Exception_(package, reason.strip(), e.get("licence"), use, approval))
    return result


@dataclass
class Finding:
    component: Component
    licence: str
    licence_class: str
    method: str
    outcome: str
    reason: str
    exception: Exception_ | None = None


@dataclass
class Result:
    findings: list[Finding] = field(default_factory=list)
    unused_exceptions: list[Exception_] = field(default_factory=list)

    def count(self, outcome: str) -> int:
        return sum(1 for f in self.findings if f.outcome == outcome)

    @property
    def failed(self) -> list[Finding]:
        return [f for f in self.findings if f.outcome in ("forbidden", "owner")]

    @property
    def ok(self) -> bool:
        return not self.failed


def check(bom: Bom, policy: LicencePolicy, exceptions: list[Exception_]) -> Result:
    result = Result()
    used: set[int] = set()
    for c in bom.components:
        index = next((i for i, e in enumerate(exceptions) if e.matches(c)), None)
        exc = exceptions[index] if index is not None else None
        if index is not None:
            used.add(index)
        licence = exc.licence if exc and exc.licence else c.licence
        method = exc.use if exc and exc.use else c.method
        ev = policy.evaluate(licence, method)
        outcome = ev.outcome
        reason = ev.reason
        if outcome == "owner" and exc and exc.approval:
            outcome = "allowed"
            reason = f"The owner accepted this licence in the technology registry (approval {exc.approval})."
        result.findings.append(Finding(c, ev.expression, ev.licence_class, method, outcome, reason, exc))
    result.unused_exceptions = [e for i, e in enumerate(exceptions) if i not in used]
    return result


def summary_markdown(result: Result, bom: Bom, max_rows: int = 200) -> str:
    rows = sorted(result.findings, key=lambda f: ("forbidden", "owner", "review", "allowed").index(f.outcome))
    lines = [
        f"## Licence check: {'passed' if result.ok else 'failed'}",
        "",
        f"{len(result.findings)} components"
        + (f" in {bom.name}" if bom.name else "")
        + f": {result.count('allowed')} allowed, {result.count('review')} to review, "
        f"{result.count('owner')} need the owner's acceptance, {result.count('forbidden')} forbidden.",
        "",
    ]
    shown = [f for f in rows if f.outcome != "allowed"][:max_rows]
    if shown:
        lines += ["| Outcome | Package | Version | Licence | Used as | Why |", "|---|---|---|---|---|---|"]
        for f in shown:
            why = f.reason + (f" Exception: {f.exception.reason}" if f.exception else "")
            lines.append(f"| {f.outcome} | {_cell(f.component.name)} | {_cell(f.component.version or '')} | {_cell(f.licence)} | "
                         f"{f.method} | {_cell(why)} |")
    excepted = [f for f in result.findings if f.exception]
    if excepted:
        lines += ["", f"{len(excepted)} components use a reviewed exception (tools/supplychain/licence-exceptions.json)."]
    if result.unused_exceptions:
        lines += ["", "Exceptions that match no component any more (remove them):"]
        lines += [f"- {_cell(e.package)}" for e in result.unused_exceptions]
    return "\n".join(lines) + "\n"


def _cell(text: str) -> str:
    return text.replace("|", "\\|").replace("\n", " ")
