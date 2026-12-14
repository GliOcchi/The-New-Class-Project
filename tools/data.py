"""Deadfire inputs. Only the two historical trees permit legacy JSON syntax."""
import json
import os
import re
import sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REF = Path(os.environ.get("TNCP_REFERENCES", ROOT.parent / "Mods Originais"))
OG = REF / "The Class Project"
NEW = REF / "The New Class Project"
GAME = Path(os.environ.get("DEADFIRE_DATA", r"E:\Programas\Steam\steamapps\common\Pillars of Eternity II\PillarsOfEternityII_Data"))
CS = Path(os.environ.get("DEADFIRE_CS", ROOT.parent / "inspection/source/Assembly-CSharp.decompiled.cs"))
BUILD = ROOT / "build"
REPORT = ROOT / "reports"
LOCAL_LIBS = ROOT.parent / "inspection/python"
if LOCAL_LIBS.is_dir():
    sys.path.insert(0, str(LOCAL_LIBS))
ZERO = "00000000-0000-0000-0000-000000000000"
GUID = re.compile(r"[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}")
TOKEN = re.compile(r'"(?:[^"\\]|\\.)*"|//[^\r\n]*|/\*.*?\*/', re.S)
COMMA = re.compile(r'"(?:[^"\\]|\\.)*"|,\s*(?=[}\]])', re.S)


def write_json(path, obj, *, compact=False):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(obj, ensure_ascii=False, indent=None if compact else 2,
                               allow_nan=False) + "\n", encoding="utf-8", newline="\n")


def reject_nan(value):
    raise ValueError("Nonfinite JSON value " + value)


def read(path, *, legacy=False, evidence=None):
    text = path.read_text(encoding="utf-8-sig")
    if legacy:
        text = TOKEN.sub(lambda m: m[0] if m[0][0] == '"' else " ", text)
        text = COMMA.sub(lambda m: m[0] if m[0][0] == '"' else "", text)
        # Only a comma followed by a completely empty object opener is recoverable.
        end = re.search(r",\s*\{\s*\Z", text)
        if end:
            text = text[:end.start()] + "]}"
            if evidence is not None:
                evidence["recovered"].append(path.as_posix().split("Project/")[-1])

    def pairs(items):
        result = {}
        for key, value in items:
            if key in result:
                # Both self-only, friendly Invisibility spells have a duplicated attack
                # block. Resolve the copied Deflect roll explicitly to an unopposed buff.
                if (legacy and path.name == "extendedSpellCollection_newWizardSpells.gamedatabundle"
                        and key == "DefendedBy" and (result[key], value) == ("Deflect", "None")
                        and result.get("ForcedTarget") == "Self"
                        and result.get("StatusEffectsIDs") in (["999c4ee2-bf70-49a0-812c-c1ed6a11af24"],
                                                               ["999c4ee2-bf70-49a0-812c-c1ed6a11af35"])):
                    if evidence is not None:
                        evidence["conflicts"].append([path.name, key, result[key], value, result["StatusEffectsIDs"]])
                    result[key] = "None"
                    continue
                if not legacy or result[key] != value or type(result[key]) is not type(value):
                    raise ValueError(f"{path}: duplicate key {key}: {result[key]!r} / {value!r}")
                if evidence is not None:
                    evidence["equal_keys"].append([path.name, key, value])
            result[key] = value
        return result

    try:
        return json.loads(text, object_pairs_hook=pairs, parse_constant=reject_nan)
    except ValueError as exc:
        raise ValueError(f"{path}: {exc}") from exc


def load(root, *, legacy=False, evidence=None):
    bundles = {}
    for path in sorted(root.rglob("*.gamedatabundle")):
        data = read(path, legacy=legacy, evidence=evidence)
        if set(data) != {"GameDataObjects"} or not isinstance(data["GameDataObjects"], list):
            raise ValueError(f"Unexpected bundle structure in {path}")
        bundles[path.relative_to(root).as_posix()] = data["GameDataObjects"]
    return bundles


def objects(bundles):
    return ((path, obj) for path, group in bundles.items() for obj in group)


def index(bundles):
    ids = defaultdict(list)
    for path, obj in objects(bundles):
        ids[obj["ID"].lower()].append((path, obj))
    return ids


def vanilla_data():
    # Some official DLC string values contain unescaped control characters.
    data, sources = {}, defaultdict(list)
    for path in sorted(GAME.glob("*exported/design/gamedata/*.gamedatabundle")):
        for obj in json.loads(path.read_bytes(), strict=False)["GameDataObjects"]:
            key = obj["ID"].lower()
            sources[key].append(path.name)
            if key not in data:
                data[key] = obj
            else:
                merge(data[key], obj)
    if not data:
        raise FileNotFoundError(f"No official exports under {GAME}")
    return data, sources


def merge(base, patch):
    """Overlay supplied properties by component type. Arrays remain atomic."""
    for part in patch["Components"]:
        match = next((c for c in base["Components"] if c["$type"] == part["$type"]), None)
        if match is None:
            base["Components"].append(part)
        else:
            match.update(part)


def walk(value, path=""):
    if isinstance(value, (dict, list)):
        for key, child in (value.items() if isinstance(value, dict) else enumerate(value)):
            yield from walk(child, f"{path}/{key}")
    else:
        yield path, value


def refs(obj):
    for field, value in walk(obj):
        if field != "/ID" and isinstance(value, str) and value != ZERO:
            for match in GUID.finditer(value):
                yield field, match[0].lower()


def rows(bundles):
    for path, obj in objects(bundles):
        for component in obj["Components"]:
            for row in component.get("AbilityUnlocks", []):
                yield path, obj, row
