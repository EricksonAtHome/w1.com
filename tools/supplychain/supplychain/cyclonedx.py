"""CycloneDX JSON: reading components (mirrors ``CycloneDxReader`` in the API), merging SBOMs, and building one from pnpm.

Components with scope ``excluded`` or ``optional`` are build-time only and are checked as tools; everything else as a
library. npm packages are all treated as libraries: SvelteKit, Nuxt and Vite bundle devDependencies into what the
browser downloads, so "dev" doesn't mean "not shipped". A package that really is build-only can be marked as a tool in
the exceptions file, with the reason.
"""

from __future__ import annotations

import json
import subprocess
import uuid
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from urllib.parse import quote

SUPPORTED_SPECS = ("1.4", "1.5", "1.6", "1.7")
MAX_COMPONENTS = 20000
KNOWN_ECOSYSTEMS = ("nuget", "npm", "pypi", "golang", "maven", "cargo", "gem", "github")
COMPONENT_TYPES = (None, "library", "framework", "application", "container", "platform")


@dataclass(frozen=True)
class Component:
    ecosystem: str
    name: str
    version: str | None
    purl: str | None
    licence: str | None
    method: str


@dataclass(frozen=True)
class Bom:
    spec_version: str
    name: str | None
    commit: str | None
    branch: str | None
    components: list[Component]


class BomError(ValueError):
    pass


def ecosystem(purl: str | None) -> str:
    if not purl or not purl.startswith("pkg:"):
        return "other"
    rest = purl[4:]
    kind = rest.split("/", 1)[0]
    return kind if kind in KNOWN_ECOSYSTEMS else "other"


def licences_of(component: dict) -> str | None:
    entries = component.get("licenses")
    if not isinstance(entries, list):
        return None
    parts: list[str] = []
    for entry in entries:
        if not isinstance(entry, dict):
            continue
        expr = entry.get("expression")
        if isinstance(expr, str) and expr:
            parts.append(expr)
            continue
        lic = entry.get("license")
        if not isinstance(lic, dict):
            continue
        value = lic.get("id") if isinstance(lic.get("id"), str) else lic.get("name")
        if isinstance(value, str) and value.strip():
            parts.append(value)
    if not parts:
        return None
    if len(parts) == 1:
        return parts[0]
    # CycloneDX doesn't say whether several entries are a choice or all apply; a gate must not miss copyleft: AND.
    return " AND ".join(f"({p})" if " " in p and not p.startswith("(") else p for p in parts)


def read(document: dict) -> Bom:
    if not isinstance(document, dict) or document.get("bomFormat") != "CycloneDX":
        raise BomError("This is not a CycloneDX JSON document.")
    spec = document.get("specVersion") or ""
    if spec not in SUPPORTED_SPECS:
        raise BomError(f"CycloneDX {spec} is not supported; use 1.4 to 1.7.")
    name = commit = branch = None
    meta = document.get("metadata")
    if isinstance(meta, dict):
        mc = meta.get("component")
        if isinstance(mc, dict) and isinstance(mc.get("name"), str):
            name = mc["name"]
        for prop in meta.get("properties") or []:
            if isinstance(prop, dict):
                if prop.get("name") == "diraco:commit":
                    commit = prop.get("value")
                elif prop.get("name") == "diraco:branch":
                    branch = prop.get("value")
    components: list[Component] = []
    seen: set[str] = set()
    _collect(document.get("components") or [], components, seen)
    return Bom(spec, name, commit, branch, components)


def _collect(items: list, into: list[Component], seen: set[str]) -> None:
    for c in items:
        if not isinstance(c, dict):
            continue
        if len(into) >= MAX_COMPONENTS:
            raise BomError(f"The SBOM has more than {MAX_COMPONENTS} components.")
        kind = c.get("type")
        name = c.get("name")
        if isinstance(name, str) and name.strip() and kind in COMPONENT_TYPES:
            group = c.get("group") or ""
            purl = c.get("purl") if isinstance(c.get("purl"), str) else None
            eco = ecosystem(purl)
            full = name if not group else (f"{group}/{name}" if eco == "npm" else f"{group}:{name}")
            version = c.get("version") if isinstance(c.get("version"), str) else None
            key = purl or f"{eco}:{full}@{version}"
            if key not in seen:
                seen.add(key)
                method = "tool" if c.get("scope") in ("excluded", "optional") else "library"
                lic = licences_of(c)
                into.append(Component(eco, full[:300], version[:100] if version else None, purl[:500] if purl else None,
                                      lic[:500] if lic else None, method))
        nested = c.get("components")
        if isinstance(nested, list):
            _collect(nested, into, seen)


# ---------------------------------------------------------------- building SBOMs

def npm_purl(name: str, version: str) -> str:
    if name.startswith("@") and "/" in name:
        scope, pkg = name.split("/", 1)
        return f"pkg:npm/{quote(scope, safe='')}/{quote(pkg, safe='')}@{quote(version, safe='')}"
    return f"pkg:npm/{quote(name, safe='')}@{quote(version, safe='')}"


def _run_pnpm(args: list[str], cwd: Path) -> dict:
    out = subprocess.run(["pnpm", "licenses", "list", "--json", *args], cwd=cwd, capture_output=True, text=True)
    try:
        data = json.loads(out.stdout or "{}")
    except json.JSONDecodeError:
        data = None
    if out.returncode != 0 or not isinstance(data, dict) or "error" in data:
        message = data["error"].get("message") if isinstance(data, dict) and isinstance(data.get("error"), dict) else (out.stderr or out.stdout).strip()
        raise BomError(f"pnpm licenses list failed: {message[:500]} (run pnpm install first)")
    return data


def pnpm_components(all_packages: dict, prod_packages: dict) -> list[dict]:
    """CycloneDX components from ``pnpm licenses list --json`` (all) and the same with ``--prod``."""
    prod = {(p["name"], v) for entries in prod_packages.values() for p in entries for v in p.get("versions", [])}
    components: dict[str, dict] = {}
    for licence, entries in all_packages.items():
        for p in entries:
            # Packages of this workspace itself have no node_modules path; they aren't dependencies.
            if p.get("paths") and not any("/node_modules/" in path for path in p["paths"]):
                continue
            for version in p.get("versions", []):
                purl = npm_purl(p["name"], version)
                group, _, short = p["name"].rpartition("/") if p["name"].startswith("@") else ("", "", p["name"])
                lic = p.get("license") or licence
                comp = {"type": "library", "bom-ref": purl, "name": short, "version": version, "purl": purl,
                        "properties": [{"name": "diraco:npm-dependency", "value": "prod" if (p["name"], version) in prod else "dev"}]}
                if group:
                    comp["group"] = group
                if lic and lic not in ("Unknown", "UNKNOWN"):
                    comp["licenses"] = [{"expression": lic}] if any(op in f" {lic} " for op in (" OR ", " AND ", " WITH ")) or "(" in lic \
                        else [{"license": {"id": lic}}]
                components[purl] = comp
    return sorted(components.values(), key=lambda c: c["purl"])


def new_bom(name: str, components: list[dict], commit: str | None = None, branch: str | None = None) -> dict:
    props = []
    if commit:
        props.append({"name": "diraco:commit", "value": commit})
    if branch:
        props.append({"name": "diraco:branch", "value": branch})
    meta: dict = {"timestamp": datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
                  "tools": {"components": [{"type": "application", "name": "diraco-supplychain", "version": "1.0.0"}]},
                  "component": {"type": "application", "bom-ref": name, "name": name}}
    if props:
        meta["properties"] = props
    return {"bomFormat": "CycloneDX", "specVersion": "1.6", "serialNumber": f"urn:uuid:{uuid.uuid4()}", "version": 1,
            "metadata": meta, "components": components}


def pnpm_bom(workspace: Path, all_json: Path | None = None, prod_json: Path | None = None) -> dict:
    all_packages = json.loads(all_json.read_text()) if all_json else _run_pnpm([], workspace)
    prod_packages = json.loads(prod_json.read_text()) if prod_json else _run_pnpm(["--prod"], workspace)
    return new_bom("arabicdiraco-web-apps", pnpm_components(all_packages, prod_packages))


def merge(documents: list[dict], name: str, commit: str | None, branch: str | None) -> dict:
    """One SBOM with every top-level component of the given SBOMs (first occurrence of a purl wins)."""
    seen: set[str] = set()
    merged: list[dict] = []
    for doc in documents:
        read(doc)  # refuses anything that isn't supported CycloneDX
        for c in doc.get("components") or []:
            if not isinstance(c, dict):
                continue
            key = c.get("purl") or c.get("bom-ref") or f"{c.get('group', '')}/{c.get('name')}@{c.get('version')}"
            if key in seen:
                continue
            seen.add(key)
            merged.append(c)
    return new_bom(name, merged, commit, branch)
