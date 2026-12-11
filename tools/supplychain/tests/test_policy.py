import json
from pathlib import Path

import pytest

from supplychain.policy import DEFAULT_POLICY, METHODS, LicencePolicy, PolicyError

VECTORS = Path(__file__).resolve().parents[1] / "testdata" / "policy-vectors.json"
POLICY = LicencePolicy.load()


def _cases():
    return json.loads(VECTORS.read_text())["cases"]


@pytest.mark.parametrize("case", _cases(), ids=lambda c: repr(c["expression"]))
def test_shared_vectors_give_the_same_answers_as_the_api(case):
    assert POLICY.classify(case["expression"]) == case["class"]
    for method, outcome in case["outcomes"].items():
        assert POLICY.evaluate(case["expression"], method).outcome == outcome, method


def test_the_policy_is_the_file_the_api_embeds():
    assert DEFAULT_POLICY.name == "licence-policy.json"
    assert DEFAULT_POLICY.parent.name == "Technology"
    doc = json.loads(DEFAULT_POLICY.read_text(encoding="utf-8-sig"))
    assert POLICY.version == doc["version"]
    for cls in POLICY.order:
        assert set(POLICY.rules[cls]) >= set(METHODS)


@pytest.mark.parametrize("licence", ["AGPL-3.0-only", "SSPL-1.0", "BUSL-1.1", "GPL-3.0-only", "LicenseRef-Commercial"])
def test_restricted_licences_never_pass_as_a_library(licence):
    assert POLICY.evaluate(licence, "library").outcome != "allowed"


def test_normalize_writes_canonical_ids():
    assert POLICY.normalize("mit or apache-2.0") == "MIT OR Apache-2.0"
    assert POLICY.normalize("Apache License, Version 2.0") == "Apache-2.0"
    assert POLICY.normalize("(mit)") == "(MIT)"


def test_a_policy_without_every_rule_is_refused():
    doc = json.loads(DEFAULT_POLICY.read_text(encoding="utf-8-sig"))
    del doc["classes"]["permissive"]["rules"]["tool"]
    with pytest.raises(PolicyError):
        LicencePolicy(doc)
    doc = json.loads(DEFAULT_POLICY.read_text(encoding="utf-8-sig"))
    doc["order"] = doc["order"][:-1]
    with pytest.raises(PolicyError):
        LicencePolicy(doc)
