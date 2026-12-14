"""Reproduce the legacy inventory independently before building anything."""
from collections import defaultdict
from hashlib import sha256
from data import NEW, OG, REF, REPORT, index, load, objects, read, refs, rows, vanilla_data, write_json


def describe(group):
    return [{"file": p, "name": o["DebugName"], "type": o["$type"].split(",")[0]} for p, o in group]


def compare(first, second):
    left, right = index(first), index(second)
    changes = {}
    for key in sorted(left.keys() | right.keys()):
        if left.get(key) == right.get(key):
            continue
        kind = "added" if key not in left else "removed" if key not in right else "modified"
        changes[key] = {"change": kind, "before": describe(left.get(key, [])),
                        "after": describe(right.get(key, []))}
    return changes


def inventory(bundles, exports):
    ids = index(bundles)
    edges, incoming, unresolved = [], set(), defaultdict(list)
    for path, obj in objects(bundles):
        key = obj["ID"].lower()
        for field, target in refs(obj):
            origin = "mod" if target in ids else "official" if target in exports else "external_or_missing"
            if origin == "external_or_missing":
                unresolved[target].append([path, obj["DebugName"], field])
            if key != target:
                incoming.add(target)
            edges.append([key, field, target, origin])
    return {
        "objects": {k: describe(g) for k, g in ids.items()},
        "duplicates": {k: {"definitions": describe(g), "equal": all(t[1] == g[0][1] for t in g)}
                       for k, g in ids.items() if len(g) > 1},
        "overrides": {k: exports[k] for k in ids if k in exports},
        "edges": edges,
        "external_or_missing": unresolved,
        "no_incoming_mod_reference": [k for k in ids if k not in incoming and k not in exports],
    }


def audit(exports):
    preliminary = read(REF / "New_Class_Project_Static_Audit.json")
    counts, details, inputs = {}, {}, {}
    for tag, root in [("og", OG), ("new", NEW)]:
        syntax = defaultdict(list)
        inputs[tag] = bundles = load(root, legacy=True, evidence=syntax)
        hashes = {f.relative_to(root).as_posix(): sha256(f.read_bytes()).hexdigest()
                  for f in sorted(root.rglob("*")) if f.is_file()}
        counts.update({tag + "_files": len(hashes), tag + "_bundles": len(bundles),
                       tag + "_objects": sum(map(len, bundles.values())), tag + "_unique_ids": len(index(bundles))})
        graph = inventory(bundles, exports)
        if len(syntax["recovered"]) != 29 or len(graph["duplicates"]) != (8 if tag == "og" else 17):
            raise ValueError("Source recovery or duplicate count changed")
        details[tag] = {"syntax": syntax, "sha256": hashes, "duplicates": graph["duplicates"]}
        write_json(REPORT / (tag + "-graph.json"), graph, compact=True)
    og, new = inputs["og"], inputs["new"]
    changes = compare(og, new)
    removed = {k for k, change in changes.items() if change["change"] == "removed"}
    dangling = [[p, o["DebugName"], r["AddAbilityID"], r.get("Note")] for p, o, r in rows(new)
                if r["AddAbilityID"].lower() in removed]
    counts.update(removed_ids=len(removed), added_ids=sum(x["change"] == "added" for x in changes.values()),
                  progression_rows_targeting_removed_ids=len(dangling))
    if counts != preliminary["counts"] or len(details["new"]["syntax"]["conflicts"]) != 2:
        raise ValueError(f"Reference set differs from the supplied audit: {counts}")
    write_json(REPORT / "baseline.json", {"counts": counts, "inputs": details, "changes": changes,
                                         "removed_unlocks": dangling})
    print(counts)
    return og, new


if __name__ == "__main__":
    audit(vanilla_data()[1])
