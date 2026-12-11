import json
from pathlib import Path

import pytest

from supplychain import check as gate
from supplychain import cyclonedx
from supplychain.__main__ import main
from supplychain.policy import LicencePolicy

POLICY = LicencePolicy.load()


def _bom(*components, spec="1.6"):
    return {"bomFormat": "CycloneDX", "specVersion": spec, "metadata": {"component": {"name": "test"}}, "components": list(components)}


def _lib(name, licence=None, purl=None, scope=None, group=None, nested=None, expression=None):
    c = {"type": "library", "name": name, "version": "1.0.0", "purl": purl or f"pkg:npm/{name}@1.0.0"}
    if licence:
        c["licenses"] = [{"license": {"id": l}} for l in (licence if isinstance(licence, list) else [licence])]
    if expression:
        c["licenses"] = [{"expression": expression}]
    if scope:
        c["scope"] = scope
    if group:
        c["group"] = group
    if nested:
        c["components"] = nested
    return c


def test_components_are_read_like_the_api_reads_them():
    bom = cyclonedx.read(_bom(
        _lib("kit", "MIT", purl="pkg:npm/%40sveltejs/kit@1.0.0", group="@sveltejs"),
        _lib("Npgsql", "PostgreSQL", purl="pkg:nuget/Npgsql@1.0.0"),
        _lib("build", "GPL-3.0-only", scope="excluded"),
        _lib("two", ["MIT", "GPL-3.0-only"]),
        _lib("kit", "MIT", purl="pkg:npm/%40sveltejs/kit@1.0.0", group="@sveltejs"),
        _lib("parent", "ISC", nested=[_lib("child", expression="MIT OR Apache-2.0")]),
        {"type": "file", "name": "README"},
    ))
    names = {c.name: c for c in bom.components}
    assert set(names) == {"@sveltejs/kit", "Npgsql", "build", "two", "parent", "child"}
    assert names["Npgsql"].ecosystem == "nuget"
    assert names["build"].method == "tool"
    assert names["two"].licence == "MIT AND GPL-3.0-only"
    assert POLICY.evaluate(names["two"].licence, "library").outcome == "forbidden", "several entries all count"
    assert names["child"].licence == "MIT OR Apache-2.0"


@pytest.mark.parametrize("doc", [{"bomFormat": "SPDX"}, _bom(spec="1.2"), []])
def test_other_formats_are_refused(doc):
    with pytest.raises(cyclonedx.BomError):
        cyclonedx.read(doc)


def test_the_gate_fails_on_forbidden_and_owner_and_warns_on_review():
    bom = cyclonedx.read(_bom(_lib("ok", "MIT"), _lib("gpl", "GPL-3.0-only"), _lib("unknown"), _lib("busl", "BUSL-1.1", scope="excluded"),
                              _lib("gpl-build", "GPL-3.0-only", scope="excluded")))
    result = gate.check(bom, POLICY, [])
    outcomes = {f.component.name: f.outcome for f in result.findings}
    assert outcomes == {"ok": "allowed", "gpl": "forbidden", "unknown": "review", "busl": "owner", "gpl-build": "allowed"}
    assert not result.ok
    assert {f.component.name for f in result.failed} == {"gpl", "busl"}
    text = gate.summary_markdown(result, bom)
    assert "Licence check: failed" in text
    assert text.index("| forbidden |") < text.index("| owner |") < text.index("| review |")


def test_exceptions_record_facts_and_never_waive_the_policy(tmp_path):
    exceptions = tmp_path / "exceptions.json"
    exceptions.write_text(json.dumps({"exceptions": [
        {"package": "pkg:npm/unknown", "licence": "MIT", "reason": "LICENSE file in the repository is MIT."},
        {"package": "pkg:npm/gpl-cli@1.0.0", "use": "tool", "reason": "Only runs in CI to lint; never shipped."},
        {"package": "pkg:npm/agpl-svc", "approval": "0b3c2c39-6a43-4f39-9f4b-0d6a2b1f9c11", "reason": "Accepted for use as a service."},
        {"package": "pkg:npm/gone", "licence": "MIT", "reason": "Was needed once, no longer."},
    ]}))
    loaded = gate.load_exceptions(exceptions)
    bom = cyclonedx.read(_bom(_lib("unknown"), _lib("gpl-cli", "GPL-3.0-only"), _lib("agpl-svc", "AGPL-3.0-only"), _lib("agpl-lib", "AGPL-3.0-only")))
    result = gate.check(bom, POLICY, loaded)
    outcomes = {f.component.name: f.outcome for f in result.findings}
    assert outcomes["unknown"] == "allowed"
    assert outcomes["gpl-cli"] == "allowed"
    assert outcomes["agpl-svc"] == "forbidden", "an approval only covers an owner outcome: AGPL as a library stays forbidden"
    assert outcomes["agpl-lib"] == "forbidden"
    assert [e.package for e in result.unused_exceptions] == ["pkg:npm/gone"]


@pytest.mark.parametrize("entry", [
    {"package": "npm/foo", "licence": "MIT", "reason": "Not a package URL here."},
    {"package": "pkg:npm/foo", "licence": "MIT", "reason": "short"},
    {"package": "pkg:npm/foo", "use": "library", "reason": "Only tool is a valid use."},
    {"package": "pkg:npm/foo", "approval": "yes", "reason": "Approval must be an id."},
    {"package": "pkg:npm/foo", "reason": "Says nothing about the package."},
])
def test_bad_exceptions_are_refused(tmp_path, entry):
    path = tmp_path / "e.json"
    path.write_text(json.dumps({"exceptions": [entry]}))
    with pytest.raises(ValueError):
        gate.load_exceptions(path)


def test_the_repository_exceptions_file_is_valid():
    assert gate.load_exceptions(gate.DEFAULT_EXCEPTIONS)


def test_pnpm_output_becomes_npm_components():
    all_packages = {"MIT": [{"name": "@scope/pkg", "versions": ["1.0.0", "2.0.0"], "paths": ["/x/node_modules/.pnpm/a/node_modules/@scope/pkg"], "license": "MIT"},
                            {"name": "workspace-app", "versions": ["1.0.0"], "paths": ["/x/apps/web"], "license": "MIT"}],
                    "(MIT OR Apache-2.0)": [{"name": "dual", "versions": ["3.0.0"], "paths": ["/x/node_modules/dual"], "license": "(MIT OR Apache-2.0)"}],
                    "Unknown": [{"name": "nolicence", "versions": ["0.1.0"], "paths": ["/x/node_modules/nolicence"], "license": "Unknown"}]}
    prod = {"MIT": [{"name": "@scope/pkg", "versions": ["2.0.0"], "paths": []}]}
    components = cyclonedx.pnpm_components(all_packages, prod)
    purls = [c["purl"] for c in components]
    assert purls == ["pkg:npm/%40scope/pkg@1.0.0", "pkg:npm/%40scope/pkg@2.0.0", "pkg:npm/dual@3.0.0", "pkg:npm/nolicence@0.1.0"]
    bom = cyclonedx.read(cyclonedx.new_bom("x", components))
    by = {(c.name, c.version): c for c in bom.components}
    assert by[("@scope/pkg", "2.0.0")].licence == "MIT"
    assert by[("dual", "3.0.0")].licence == "(MIT OR Apache-2.0)"
    assert by[("nolicence", "0.1.0")].licence is None
    assert all(c.method == "library" for c in bom.components), "bundlers ship devDependencies too"
    kind = {c["purl"]: c["properties"][0]["value"] for c in components}
    assert kind["pkg:npm/%40scope/pkg@1.0.0"] == "dev"
    assert kind["pkg:npm/%40scope/pkg@2.0.0"] == "prod"


def test_merge_and_check_from_the_command_line(tmp_path, capsys):
    a = tmp_path / "a.json"
    b = tmp_path / "b.json"
    a.write_text(json.dumps(_bom(_lib("one", "MIT"), _lib("two", "ISC"))))
    b.write_text(json.dumps(_bom(_lib("two", "ISC"), _lib("three", "GPL-3.0-only"))))
    out = tmp_path / "merged.json"
    assert main(["merge", str(a), str(b), "--out", str(out), "--commit", "abc123", "--branch", "main"]) == 0
    merged = cyclonedx.read(json.loads(out.read_text()))
    assert [c.name for c in merged.components] == ["one", "two", "three"]
    assert merged.commit == "abc123" and merged.branch == "main"

    summary = tmp_path / "summary.md"
    empty = tmp_path / "none.json"
    assert main(["check", str(out), "--exceptions", str(empty), "--summary", str(summary)]) == 1
    assert "three" in summary.read_text()
    assert "::error title=Licence forbidden::three" in capsys.readouterr().out
