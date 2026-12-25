"""Pure validation helpers for Naught balance simulator reports."""

import json
import math
import re
from pathlib import Path

SCHEMA_VERSION = 1
DEFAULT_BANDS = {"kit": [100.0, 120.0], "lmb": [50.0, 72.0]}
COMPARABILITY_KEYS = ("scenario", "rail_hit_rate", "has_sig", "ext_debuffs", "target_source", "input_source")
COMPARABILITY_FIELDS = set(COMPARABILITY_KEYS) | {"balance_source"}
METRICS = ("kit_pct", "lmb_pct")
ROTATION_SHARES = ("lmb", "dash", "volley", "rift_dot", "ult", "charm")
SCENARIOS = {"basekit", "starter_charms", "charmed"}


def finite_number(value, label):
    if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value):
        raise ValueError(f"{label} must be a finite number")
    return float(value)


def validate_schema(document, label):
    if not isinstance(document, dict) or type(document.get("schema_version")) is not int or document["schema_version"] != SCHEMA_VERSION:
        raise ValueError(f"{label} schema_version must be integer {SCHEMA_VERSION}")


def reject_json_constant(value):
    raise ValueError(f"non-finite JSON constant {value} is not allowed")


def load_document(path, kind):
    try:
        value = json.loads(Path(path).read_text(encoding="utf-8"), parse_constant=reject_json_constant)
    except (OSError, json.JSONDecodeError, ValueError) as error:
        raise ValueError(f"cannot read {kind} JSON {path}: {error}") from error
    validate_schema(value, kind)
    return value


def validate_bands(bands):
    if not isinstance(bands, dict) or set(bands) != {"kit", "lmb"}:
        raise ValueError("bands must define exactly kit and lmb")
    clean = {}
    for metric, limits in bands.items():
        if not isinstance(limits, list) or len(limits) != 2:
            raise ValueError(f"{metric} band must be [minimum, maximum]")
        low, high = (finite_number(item, f"{metric} band") for item in limits)
        if low > high:
            raise ValueError(f"{metric} band minimum exceeds maximum")
        clean[metric] = [low, high]
    return clean


def validate_provenance(source, label):
    if not isinstance(source, dict) or set(source) != {"path", "sha256"}:
        raise ValueError(f"{label} provenance requires path and sha256 strings")
    if not isinstance(source["path"], str) or not source["path"].strip():
        raise ValueError(f"{label} provenance path must be a non-empty string")
    if not isinstance(source["sha256"], str) or not re.fullmatch(r"[0-9a-f]{64}", source["sha256"]):
        raise ValueError(f"{label} provenance sha256 must be 64 lowercase hex characters")


def comparability_matches(left, right):
    return all(type(left[key]) is type(right[key]) and left[key] == right[key] for key in COMPARABILITY_FIELDS)


def validate_comparability(metadata):
    if not isinstance(metadata, dict) or set(metadata) != COMPARABILITY_FIELDS:
        raise ValueError("comparability must define scenario, rail_hit_rate, has_sig, ext_debuffs, target_source, input_source, and balance_source")
    if not isinstance(metadata["scenario"], str) or metadata["scenario"] not in SCENARIOS:
        raise ValueError("comparability scenario is invalid")
    rate = finite_number(metadata["rail_hit_rate"], "comparability rail_hit_rate")
    if not 0.0 <= rate <= 1.0:
        raise ValueError("comparability rail_hit_rate must be in [0,1]")
    if type(metadata["has_sig"]) is not bool:
        raise ValueError("comparability has_sig must be boolean")
    if type(metadata["ext_debuffs"]) is not int or metadata["ext_debuffs"] < 0:
        raise ValueError("comparability ext_debuffs must be a non-negative integer")
    validate_provenance(metadata["target_source"], "target_source")
    validate_provenance(metadata["input_source"], "input_source")
    balance_sources = metadata["balance_source"]
    if not isinstance(balance_sources, list) or not balance_sources:
        raise ValueError("balance_source provenance must be a non-empty list")
    for source in balance_sources:
        validate_provenance(source, "balance_source")


def validate_rows(rows, bands):
    if not isinstance(rows, list) or not rows:
        raise ValueError("report rows must be a non-empty list")
    seen = set()
    checked = []
    shared_metadata = None
    for row in rows:
        if not isinstance(row, dict):
            raise ValueError("each report row must be an object")
        era, stage = row.get("era"), row.get("stage")
        if not isinstance(era, str) or not era or not isinstance(stage, str) or not stage:
            raise ValueError("each row requires non-empty era and stage strings")
        key = (era, stage)
        if key in seen:
            raise ValueError(f"duplicate stage identity: {key}")
        seen.add(key)
        metadata = row.get("comparability")
        validate_comparability(metadata)
        if shared_metadata is None:
            shared_metadata = metadata
        elif not comparability_matches(metadata, shared_metadata):
            raise ValueError("current report rows have inconsistent comparability metadata")
        entry = dict(row)
        for metric in METRICS:
            entry[metric] = finite_number(row.get(metric), f"{key} {metric}")
        shares = row.get("rotation_shares")
        if shares is not None:
            if not isinstance(shares, dict) or set(shares) != set(ROTATION_SHARES):
                raise ValueError(f"{key} rotation_shares must define {', '.join(ROTATION_SHARES)}")
            entry["rotation_shares"] = {name: finite_number(value, f"{key} rotation share {name}") for name, value in shares.items()}
        entry["deviations"] = deviations(entry, bands)
        checked.append(entry)
    return checked


def deviations(row, bands):
    result = {}
    for metric, value_key in (("kit", "kit_pct"), ("lmb", "lmb_pct")):
        low, high = bands[metric]
        value = finite_number(row.get(value_key), value_key)
        if value < low:
            result[metric] = low - value
        elif value > high:
            result[metric] = value - high
        else:
            result[metric] = 0.0
    return result


def validate_exceptions(document, stage_keys):
    if document is None:
        return {}
    validate_schema(document, "exceptions")
    if not isinstance(document.get("exceptions"), list):
        raise ValueError("exceptions require an exceptions list")
    result = {}
    for item in document["exceptions"]:
        if not isinstance(item, dict):
            raise ValueError("each exception must be an object")
        era, stage, metric = item.get("era"), item.get("stage"), item.get("metric")
        if not isinstance(era, str) or not era or not isinstance(stage, str) or not stage or not isinstance(metric, str):
            raise ValueError("exception era, stage, and metric must be non-empty strings")
        key = (era, stage)
        if key not in stage_keys or metric not in ("kit", "lmb"):
            raise ValueError(f"exception references unknown stage/metric: {key} {metric}")
        if key + (metric,) in result:
            raise ValueError(f"duplicate exception: {key} {metric}")
        limit = finite_number(item.get("max_deviation"), "exception max_deviation")
        reason = item.get("reason")
        if limit < 0 or not isinstance(reason, str) or not reason.strip():
            raise ValueError("exception requires non-negative max_deviation and a reason")
        result[key + (metric,)] = {"max_deviation": limit, "reason": reason.strip()}
    return result


def assess(rows, bands, mode="explore", baseline=None, strict=False, required_stages=None, exceptions=None):
    """Return explicit per-stage status; baseline violations are unresolved, never approved."""
    bands = validate_bands(bands)
    current = validate_rows(rows, bands)
    requested_stages = required_stages or []
    for stage in requested_stages:
        if not isinstance(stage, (tuple, list)) or len(stage) != 2 or any(not isinstance(value, str) or not value for value in stage):
            raise ValueError("required stages must be (era, stage) string pairs")
    selected = {tuple(stage) for stage in requested_stages}
    identities = {(row["era"], row["stage"]) for row in current}
    unknown = selected - identities
    if unknown:
        raise ValueError(f"required stages missing from report: {sorted(unknown)}")
    exceptions = validate_exceptions(exceptions, identities)
    baseline_rows = {}
    if baseline is not None:
        validate_schema(baseline, "baseline")
        baseline_meta = baseline.get("comparability")
        validate_comparability(baseline_meta)
        if validate_bands(baseline.get("bands")) != bands:
            raise ValueError("baseline incompatible: acceptance bands differ")
        if not isinstance(baseline.get("rows"), list):
            raise ValueError("baseline rows must be a list")
        current_meta = current[0]["comparability"]
        for key in COMPARABILITY_KEYS:
            old_value, new_value = baseline_meta[key], current_meta[key]
            if type(old_value) is not type(new_value) or old_value != new_value:
                raise ValueError(f"baseline incompatible: comparability mismatch for {key}")
        old = validate_rows(baseline["rows"], bands)
        for row in old:
            if not comparability_matches(row["comparability"], baseline_meta):
                raise ValueError("baseline row comparability does not match document metadata")
        baseline_rows = {(row["era"], row["stage"]): row for row in old}
        if set(baseline_rows) != identities:
            raise ValueError("baseline stage identity coverage does not match current report")
    output = []
    failed = False
    for row in current:
        key = (row["era"], row["stage"])
        old = baseline_rows.get(key)
        status = "IN_BAND"
        reasons = []
        for metric, deviation in row["deviations"].items():
            old_deviation = old["deviations"][metric] if old else 0.0
            required = strict or key in selected
            regression = old is not None and deviation > old_deviation + 1e-9
            violated = deviation > 1e-9
            exception = exceptions.get(key + (metric,))
            exception_applies = exception and deviation <= exception["max_deviation"]
            if required and violated and not exception_applies:
                failed = True
                status = "FAILED_REQUIRED"
                reasons.append(f"{metric} outside band")
            elif regression and exception_applies:
                if status == "IN_BAND":
                    status = "EXCEPTION_WITHIN_LIMIT"
                reasons.append(f"{metric} regression within declared limit: {exception['reason']}")
            elif regression:
                failed = True
                status = "FAILED_REGRESSION"
                reasons.append(f"{metric} worsened from {old_deviation:.3f} to {deviation:.3f}")
            elif violated:
                if exception_applies:
                    if status == "IN_BAND":
                        status = "EXCEPTION_WITHIN_LIMIT"
                    reasons.append(f"{metric}: {exception['reason']}")
                else:
                    if not status.startswith("FAILED"):
                        status = "UNRESOLVED_BASELINE" if old is not None else "OUT_OF_BAND"
                    if old is not None:
                        reasons.append(f"{metric} pre-existing deviation {deviation:.3f}")
            elif exception:
                reasons.append(f"{metric}: exception declared ({exception['reason']})")
        row["status"] = status
        row["reasons"] = reasons
        output.append(row)
    return {"passed": not failed, "rows": output}


def make_baseline(report, bands):
    bands = validate_bands(bands)
    if not isinstance(report, dict):
        raise ValueError("report must be an object")
    comparability = report.get("comparability")
    validate_comparability(comparability)
    rows = validate_rows(report.get("rows"), bands)
    if any(row["comparability"] != comparability for row in rows):
        raise ValueError("report row comparability does not match document metadata")
    return {"schema_version": SCHEMA_VERSION, "comparability": comparability, "bands": bands, "rows": rows}
