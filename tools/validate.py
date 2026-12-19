"""Validate staged profiles, offline graphs and current engine checks."""
import csv
import hashlib
import json
import re
import xml.etree.ElementTree as ET
from collections import Counter, defaultdict

from data import BUILD, CS, GAME, GUID, NEW, OG, REPORT, ZERO, index, load, objects, read, refs, rows, walk, write_json
from data import vanilla_data
from build import CAP_DATA, CORE, LEVELS, VERSION, WORKSHOP
from audit import inventory, compare
from restore import SPLITS, WOUNDING, ACCURATE, PROTECTIVE
import assets
import classes
import proficiencies

# Permit only these references in their actual field. ObjectGuid and an
# AudioEventListID used by official data need not be GameData objects.
EXTERNAL = {
    "011111e9-0000-0000-0000-000000000000": ("/Data/Parameters/", "OwnerGuid in the installed script API"),
    "7d150000-0000-0000-0000-000000000000": ("/Data/Parameters/", "ThisGuid in the installed script API"),
    "1a26e100-0000-0000-0000-000000000000": ("/Data/Parameters/", "TargetGuid in the installed script API"),
    "00c8d28b-276e-48ed-aa9d-6cac83b59651": ("/Data/Parameters/0", "OpenStore in 05_cv_fessina and 05_cv_imp_store"),
    "830616c2-d295-4a6e-926b-154892110a31": ("/Data/Parameters/0", "OpenStore in 07_cv_dawnstar_vendor"),
    "9f4f0d65-cc42-4d03-94d8-41a4096c77dc": ("/Data/Parameters/0", "OpenStore in 05_cv_herbalist"),
    "cf2ac5d3-9c2f-4e5e-8933-0b17f9624c5f": ("/AudioEventListID", "Also used in official Wilder_Hunter"),
    "92cc3789-50e7-4322-81a1-0c079a32e862": ("/AudioEventListID", "Also used in official Unbreakable"),
}


def check(ok, msg):
    if not ok:
        raise ValueError(msg)


def schema():
    cs = CS.read_text(encoding="utf-8-sig")
    check("new ProductVersion(5, 1, 0)" in cs and "BUILD_NUMBER = 266523;" in cs, "Review target version")
    # ILSpy class and property declarations provide an independent check
    # against obsolete fields ignored by the native parser.
    components = {}
    for m in re.finditer(r"(?m)^\t\tpublic (?:sealed )?class (\w+Component) : GameDataComponent\b.*?^\t\t\}", cs, re.S):
        components[m[1]] = set(re.findall(r'\.Equals\("(\w+)"\)', m[0]))
        components[m[1]].update(re.findall(r'public [^\n{};=]+ (\w+) \{ get;', m[0]))
    methods = set(re.findall(r"public static [\w<>\[\].]+ (\w+)\(", cs))
    types = set(re.findall(r"\bclass (\w+)\b", cs))
    statuses = set(re.findall(r"\b\w+", re.search(r"enum StatusEffectType\b[^{]*\{([^}]*)", cs)[1]))
    return components, methods, types, statuses


def check_schema(bundles, vanilla, declarations):
    components, methods, types, statuses = declarations
    unknown = set()
    for path, obj in objects(bundles):
        k, name = obj["ID"].lower(), obj["DebugName"]
        check(GUID.fullmatch(k) and k != ZERO, f"Bad ID on {name}")
        check(list(obj) == ["$type", "DebugName", "ID", "Components"], f"Parser order {name}")
        check(obj["$type"].split(",")[0].split(".")[-1] in types, f"Unknown type {name}")
        check(k not in vanilla or obj["$type"] == vanilla[k]["$type"], f"Cross-type collision {k}")
        seen = set()
        for c in obj["Components"]:
            check(next(iter(c)) == "$type", f"Component order {name}")
            kind = c["$type"].split(",")[0].split(".")[-1]
            check(kind not in seen, f"Repeated component {name} {kind}")
            seen.add(kind)
            if kind not in components:
                unknown.add(kind)
            else:
                unknown.update(kind + "." + f for f in c.keys() - components[kind] - {"$type"})
            if "StatusEffectType" in c:
                check(c["StatusEffectType"] in statuses, f"Unknown status type {name}")
        for field, value in walk(obj):
            if field.endswith("ID") and isinstance(value, str):
                check(GUID.fullmatch(value), f"Bad GUID in {name}{field}")
            if field.endswith("/FullName"):
                check(value.split("(")[0].split(" ")[-1] in methods, f"Unknown script {value}")
    check(not unknown, f"Unrecognized component fields {sorted(unknown)}")


def progression(bundles, vanilla):
    ids = index(bundles)
    classes_data, overlaps, exclusions = {}, {}, {}
    full = {}
    for path, obj in objects(bundles):
        for c in obj["Components"]:
            if "AbilityUnlocks" not in c:
                continue
            key = obj["ID"]
            entries = c["AbilityUnlocks"]
            by_id = defaultdict(list)
            seen = set()
            for row in entries:
                aid = row["AddAbilityID"]
                tag = obj["DebugName"] + " " + aid
                check(aid != ZERO and aid not in classes.OLD_UMBRAL, f"Invalid progression target {tag}")
                check(row.get("RemoveAbilityID") != aid and row["Prerequisites"].get("RequiresAbilityID") != aid,
                      "Self-referencing unlock " + tag)
                signature = json.dumps({x:y for x,y in row.items() if x != "Note"}, sort_keys=True)
                check(signature not in seen, f"Duplicate unlock {tag}")
                seen.add(signature)
                by_id[aid].append(row)
            overlaps[obj["DebugName"]] = {k: group for k, group in by_id.items() if len(group) > 1}
            if key in vanilla:
                native = {r["AddAbilityID"] for part in vanilla[key]["Components"] for r in part.get("AbilityUnlocks", [])}
                full[obj["DebugName"]] = {
                    "id": key, "file": path, "count": len(entries),
                    "omitted_official_targets": {k: vanilla.get(k,{}).get("DebugName") for k in sorted(native - by_id.keys())},
                    "added_targets": sorted(by_id.keys() - native)}
            if obj["DebugName"].startswith("PT_Maia"):
                check(ACCURATE in by_id and WOUNDING not in by_id and "268deb28-224e-4d21-a825-8808f1f4e55a" in by_id,
                      "Maia needs her native bird and PL1 shot")
            if obj["DebugName"].startswith("PT_Eder_"):
                check("bb_can_i_pet_him_anyway" in str(by_id["52ae9ce9-ab71-476e-a8a1-26458c33dd95"]), "Pet blessing")
            if "ClassProgressionTableGameData," not in obj["$type"]:
                continue
            check(vanilla[key]["DebugName"] == obj["DebugName"], "Class table identity mismatch")
            check(all(r["Prerequisites"].get("RequiresAbilityID", ZERO) in by_id.keys() | {ZERO} for r in entries),
                  f"Prerequisite absent from {path}")
            if obj["DebugName"] == "PT_Ranger":
                check(PROTECTIVE in by_id, "Missing Protective Companion")
            mapping = defaultdict(list)
            for row in entries:
                calls = row["Prerequisites"]["Conditional"]
                if "ProgressionTableIsBackground" not in str(calls):
                    continue
                req = row["Prerequisites"]["PowerLevelRequirement"]
                check(req["MinimumPowerLevel"] == 5 and row["UnlockStyle"] == "AutoGrant", "Background grant level")
                for f, k in refs(calls):
                    if k in ids and "BackgroundGameData," in ids[k][0][1]["$type"]:
                        mapping[k].append(row["AddAbilityID"])
                    elif k in vanilla and "CharacterClassGameData," in vanilla[k]["$type"]:
                        exclusions.setdefault(req["ClassID"], set()).add(k)
                exclusions.setdefault(req["ClassID"], set())
            check(len(mapping) == 29 and all(len(x) == len(set(x)) == 2 for x in mapping.values()), f"Backgrounds {path}")
            classes_data[obj["DebugName"]] = {k: sorted(x) for k,x in mapping.items()}
    check(len(classes_data) == 11 and all(x == classes_data["PT_Fighter"] for x in classes_data.values()),
          "Background pairs must agree across all 11 classes")
    check(len(exclusions) == 11 and all((a in exclusions[b]) != (b in exclusions[a])
                                        for a in exclusions for b in exclusions if a != b), "Multiclass grants")
    cultures = {o["DebugName"]: c["CharacterCreationBackgroundsIDs"] for p,o in objects(bundles)
                for c in o["Components"] if "CharacterCreationBackgroundsIDs" in c}
    check(len(cultures) == 7 and all(len(v) == len(set(v)) == 17 and set(v) <= classes_data["PT_Fighter"].keys()
                                     for v in cultures.values()), "Missing culture choice")
    return {"replacements": full, "multiple_paths": overlaps, "cultures": cultures,
            "background_pairs": classes_data["PT_Fighter"]}


def combat_matrix(bundles, vanilla):
    labels = assets.english(BUILD / CORE)["abilities"]
    data = vanilla | {o["ID"].lower():o for _,o in objects(bundles)}
    with (REPORT/"modal-tests.csv").open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.writer(stream)
        writer.writerow(["Equipment", "Power Level", "Ability", "Group", "GUID", "Direct effects and raw BaseValue",
                         "RTwP", "Turn-Based", "Swap and cleanup", "Notes"])
        for _, o in objects(bundles):
            if not o["DebugName"].startswith("Proficiency_"):
                continue
            _, category, pl = o["DebugName"].split("_")
            c = o["Components"][0]
            effects = []
            for guid in c["StatusEffectsIDs"]:
                effect = data[guid]["Components"][0]
                kind = effect.get("StatusEffectType", data[guid]["DebugName"])
                effects.append(f"{kind} ({effect.get('BaseValue', '-')})")
            writer.writerow([category, pl, labels[c["DisplayName"]][0].strip(), data[c["ModalGroupID"]]["DebugName"],
                             o["ID"], " / ".join(effects), "Pending", "Pending", "Pending", ""])


def validate():
    vanilla, exports = vanilla_data()
    decl = schema()
    old, new = load(OG, legacy=True), load(NEW, legacy=True)
    summary = {"official_ids":len(vanilla), "official_files":len(list(GAME.glob("*exported/design/gamedata/*.gamedatabundle"))),
               "assembly_sha256":hashlib.sha256((GAME/"Managed/Assembly-CSharp.dll").read_bytes()).hexdigest(),
               "profiles":{}}
    check(summary["assembly_sha256"] == "f2efcf5fb9651fe61eba85aac6304883be064c35bd76bf473cb935745d470a98",
          "Assembly changed. Check product version, schema and runtime methods.")
    for profile in (CORE, WORKSHOP):
        target = BUILD / profile
        manifest = read(target / "manifest.json")
        check(manifest["ModVersion"] == VERSION and manifest["SteamItemID"] == 2069852198, "Metadata")
        optional = {CAP_DATA:read(target / CAP_DATA)["GameDataObjects"]}
        check(optional[CAP_DATA] == new[LEVELS] and len(optional[CAP_DATA]) == 7, "Integrated cap drift")
        bundles = load(target)
        both = bundles | optional
        check(LEVELS not in bundles, "Cap must not be loaded by the native bundle scan")
        check_schema(both, vanilla, decl)
        ids = index(both)
        check(all(len(x) == 1 for x in ids.values()), "Duplicate GUID in combined build")
        check(set(index(new)) - set(ids) == {v[0] for v in SPLITS.values()} - {"6a3ee9c3-d7f0-439e-8b05-fc170ae01ef9"},
              "Lost NEW definitions")
        for name, (_, dest, uses, field) in SPLITS.items():
            check(ids[dest][0][1]["DebugName"] == name, "Migration mismatch " + name)
            check({o["DebugName"] for p,o in objects(bundles) for c in o["Components"]
                   if dest in c.get(field, [])} == uses, "Migration consumers " + name)
        graph = inventory(both, exports)
        for guid, edges in graph["external_or_missing"].items():
            check(guid in EXTERNAL and all(EXTERNAL[guid][0] in f for p,n,f in edges), f"Unknown {guid} {edges[:2]}")
        for file in target.rglob("*.stringtable"):
            ET.parse(file)
        art = assets.validate(bundles, vanilla, target, GAME, workshop=profile == WORKSHOP)
        check(not art["errors"], str(art["errors"][:3]))
        graph["allowlist"] = EXTERNAL
        for key in ("string_references", "links", "icon_references"):
            graph[key] = art.pop(key)
        linked = {k.lower() for _,_,k in graph["links"]}
        candidates = [k for k in graph["no_incoming_mod_reference"] if k not in linked]
        no_incoming = [{"id":k, **graph["objects"][k][0]} for k in candidates
                       if "AbilityGameData" in ids[k][0][1]["$type"] or "StatusEffectGameData" in ids[k][0][1]["$type"]]
        stats = {"core_files":len(bundles), "core_objects":sum(map(len,bundles.values())),
                 "optional_objects":sum(map(len,optional.values())), "combined_ids":len(ids),
                 "rows":sum(1 for _ in rows(both)), "external_ids":len(graph["external_or_missing"]),
                 "graph_edges":len(graph["edges"]), "overrides":len(graph["overrides"]),
                 "proficiencies":proficiencies.validate(bundles, vanilla),
                 "classes":classes.validate(bundles, vanilla), "assets":art,
                 "unexplained_references":0, "duplicate_guids":0, "orphan_candidates":len(no_incoming)}
        summary["profiles"][profile] = stats
        tables = progression(bundles, vanilla)
        if profile == CORE:
            write_json(REPORT / "restored-graph.json", graph, compact=True)
            combat_matrix(bundles, vanilla)
            write_json(REPORT / "progression.json", tables)
            write_json(REPORT / "orphan-candidates.json", no_incoming)
            write_json(REPORT / "changes.json", {"from_og":compare(old,both), "from_new":compare(new,both)})
        else:
            check(list(index(load(BUILD/CORE))) == list(index(bundles)), "Workshop profile identity drift")
    write_json(REPORT / "validation.json", summary)
    lines = ["# Staged data checks", "", f"Official exports {summary['official_files']} files, {len(vanilla)} IDs.",
             "", "| Profile | Core bundles | Core objects | With cap | Unlock rows | Duplicate IDs | Unexplained GUIDs |",
             "|---|---:|---:|---:|---:|---:|---:|"]
    for label, row in summary["profiles"].items():
        lines.append(f"| {label} | {row['core_files']} | {row['core_objects']} | {row['combined_ids']} | {row['rows']} | 0 | 0 |")
    lines += ["", f"Review {len(no_incoming)} ability or effect candidates with no direct incoming mod or localized link.",
              "These include preview and unfinished definitions. An absent incoming edge alone does not establish a bug.",
              "", "See validation.json, restored-graph.json, changes.json, progression.json and orphan-candidates.json.",
              "The separate managed and Unity probes cover parsing and selected game code. No rendering, combat or save result is inferred."]
    (REPORT/"validation.md").write_text("\n".join(lines)+"\n", encoding="utf-8")
    print("\n".join(lines[:8]))
    return summary


if __name__ == "__main__":
    validate()
