"""Command line: ``python -m supplychain <command>`` (run from tools/supplychain, or with PYTHONPATH set to it).

  pnpm-sbom  --workspace DIR --out FILE           SBOM of the pnpm workspace's packages
  merge      FILE... --out FILE [--commit SHA] [--branch NAME] [--name NAME]
  check      FILE [--exceptions FILE] [--summary FILE]   licence gate; exit 1 on forbidden or owner outcomes
  classify   EXPRESSION...                        what the policy says about licence expressions
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

from . import check as gate
from . import cyclonedx
from .policy import DEFAULT_POLICY, METHODS, LicencePolicy


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(prog="supplychain", description="SBOMs and the DIRACO licence policy.")
    parser.add_argument("--policy", type=Path, default=DEFAULT_POLICY, help="licence policy JSON")
    sub = parser.add_subparsers(dest="command", required=True)

    p = sub.add_parser("pnpm-sbom", help="SBOM of the pnpm workspace")
    p.add_argument("--workspace", type=Path, default=Path.cwd())
    p.add_argument("--out", type=Path, required=True)
    p.add_argument("--all-json", type=Path, help="saved output of 'pnpm licenses list --json' (instead of running pnpm)")
    p.add_argument("--prod-json", type=Path, help="saved output of 'pnpm licenses list --json --prod'")

    m = sub.add_parser("merge", help="merge CycloneDX SBOMs")
    m.add_argument("files", nargs="+", type=Path)
    m.add_argument("--out", type=Path, required=True)
    m.add_argument("--name", default="arabicdiraco")
    m.add_argument("--commit")
    m.add_argument("--branch")

    c = sub.add_parser("check", help="licence gate")
    c.add_argument("file", type=Path)
    c.add_argument("--exceptions", type=Path, default=gate.DEFAULT_EXCEPTIONS)
    c.add_argument("--summary", type=Path, help="append a Markdown summary here (for example $GITHUB_STEP_SUMMARY)")

    k = sub.add_parser("classify", help="classify licence expressions")
    k.add_argument("expressions", nargs="+")

    args = parser.parse_args(argv)
    policy = LicencePolicy.load(args.policy)

    if args.command == "pnpm-sbom":
        bom = cyclonedx.pnpm_bom(args.workspace, args.all_json, args.prod_json)
        _write(args.out, bom)
        print(f"{len(bom['components'])} npm components written to {args.out}")
        return 0

    if args.command == "merge":
        docs = [json.loads(f.read_text(encoding="utf-8-sig")) for f in args.files]
        merged = cyclonedx.merge(docs, args.name, args.commit, args.branch)
        _write(args.out, merged)
        print(f"{len(merged['components'])} components from {len(docs)} SBOMs written to {args.out}")
        return 0

    if args.command == "check":
        bom = cyclonedx.read(json.loads(args.file.read_text(encoding="utf-8-sig")))
        result = gate.check(bom, policy, gate.load_exceptions(args.exceptions))
        text = gate.summary_markdown(result, bom)
        print(text)
        if args.summary:
            with args.summary.open("a", encoding="utf-8") as fh:
                fh.write(text)
        for f in result.failed:
            print(f"::error title=Licence {f.outcome}::{f.component.name} {f.component.version or ''} ({f.licence}, used as {f.method}): {f.reason}")
        return 0 if result.ok else 1

    for expr in args.expressions:
        outcomes = ", ".join(f"{m}: {policy.evaluate(expr, m).outcome}" for m in METHODS)
        print(f"{policy.normalize(expr)} -> {policy.classify(expr)} ({outcomes})")
    return 0


def _write(path: Path, document: dict) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(document, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


if __name__ == "__main__":
    sys.exit(main())
