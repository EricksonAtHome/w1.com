# Supply-chain checks

Software bills of materials (SBOMs) and the licence check that runs in CI (`supply-chain` job in
`.github/workflows/ci.yml`). Python standard library only.

| Command | What it does |
|---|---|
| `python -m supplychain pnpm-sbom --out sbom/pnpm.cdx.json` | CycloneDX SBOM of every npm package in the pnpm workspace (runs `pnpm licenses list`) |
| `python -m supplychain merge a.json b.json --out all.json --commit SHA --branch NAME` | One SBOM from several |
| `python -m supplychain check all.json --summary $GITHUB_STEP_SUMMARY` | The licence gate: exit 1 on forbidden or owner outcomes |
| `python -m supplychain classify "MIT OR GPL-3.0-only"` | What the policy says about a licence |

Run them from the repository root with `PYTHONPATH=tools/supplychain`. Tests: `cd tools/supplychain && python -m pytest`.

The API's SBOM comes from the CycloneDX module for .NET (`dotnet-CycloneDX`, pinned in CI).

## The licence policy

`src/ArabicDiraco.Application/Technology/licence-policy.json`, the same file the API's technology registry uses
(admin panel → Technology registry), so CI and the admin panel always agree. `testdata/policy-vectors.json` holds cases
both implementations are tested against.

Each licence belongs to a class (permissive, weak copyleft, strong copyleft, network copyleft, source-available,
commercial, unknown). What a class allows depends on how the package is used:

- **library**: linked into or shipped with the closed platform (every npm package counts as one: SvelteKit, Nuxt and
  Vite bundle devDependencies into what browsers download);
- **service**: run as a separate program DIRACO talks to over the network;
- **tool**: only used to build, test or run CI, never shipped;
- **reference**: only read for ideas.

Outcomes are **allowed**, **review** (a person checks it; CI warns), **owner** (the owner must accept the licence terms,
through an approval two people decide in the technology registry; CI fails until then) and **forbidden** (CI fails).
AGPL, SSPL, BUSL and commercial code is never allowed as a library.

## Exceptions

`licence-exceptions.json` records reviewed facts, never a waiver:

- `licence`: the real licence when the package metadata is missing or wrong, with where it was checked;
- `use: "tool"`: the package is only used at build time;
- `approval`: the id of the technology-registry approval in which the owner accepted the licence for this use.

A forbidden outcome can't be excepted. Every entry needs a `reason`; changes to the file go through code review.

## Secret scanning

CI runs [gitleaks](https://github.com/gitleaks/gitleaks) (MIT, pinned by version and SHA-256) over the whole history.
`.gitleaksignore` lists findings that were reviewed and are not secrets (documentation examples, test fixtures, public
keys), each group with the reason. Any other finding fails the build.
