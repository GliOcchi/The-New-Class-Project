"""Resolve collisions and bring the NEW progression data forward to 5.1."""
from copy import deepcopy

from data import ROOT, ZERO, index, merge, objects, read, rows

# Split only the custom side of each collision. The GUID on the right never
# replaces the source ID globally. Other classes can still need the old target.
SPLITS = {
    "SE_Weapon_ChanceToApply25": ("6a3ee9c3-d7f0-439e-8b05-fc170ae01ef9",
                                  "6613c18f-0e85-5fc4-a691-d7ece2298fd5",
                                  {"Single_Handed_Effectiveness"}, "StatusEffectsIDs"),
    "Spiritual_Weapon_Ondra_SE_SummonSecondary": ("8a35881f-41e8-443f-a26d-17f25d83179d",
                                                  "c8b8165c-73dc-5665-89af-80f9b651e1a5",
                                                  {"Spiritual_Weapon_Ondra_Melee"}, "StatusEffectsIDs"),
    "Spirit_Tornado_AOE_Luna_Mystic": ("ca1029f2-4d2f-4c6e-8012-cf0ac2366ac4",
                                      "485708e7-cc2d-5109-9e8f-b861e62121f0",
                                      {"Spirit_Tornado_Luna_Mystics"}, "AttackID"),
    "Arma_SE_Confused": ("554e568a-b284-439f-b207-ac50261bbb20",
                         "86fa7dfb-f77c-51bf-9b75-fadc8e6673bd",
                         {"Smoke_Cloud_AOE", "Pernicious_Cloud_AOE"}, "StatusEffectsIDs"),
}
PROTECTIVE = "2b062f2c-58f7-4b9b-920d-0e3b35b84f96"
OLD_ROGUE = "e02851a6-7ff6-4b53-b4e0-edeb1d47283a"
ACCURATE = "9937d8cb-dd72-4caf-8ece-fd300a453eb4"
WOUNDING = "459d92ca-1f5f-44c0-b2a9-da8c30c98786"


def consolidate(bundles, vanilla):
    for name, (old, new, consumers, field) in SPLITS.items():
        matches = [o for _, o in objects(bundles) if o["DebugName"] == name and o["ID"] == old]
        if len(matches) != 1 or new in vanilla:
            raise ValueError(f"Cannot migrate {name}")
        matches[0]["ID"] = new
        changed = []
        for _, obj in objects(bundles):
            if obj["DebugName"] not in consumers:
                continue
            for part in obj["Components"]:
                if part.get(field) == old:
                    part[field] = new
                elif old in part.get(field, []):
                    part[field][part[field].index(old)] = new
                else:
                    continue
                changed.append(obj["DebugName"])
        if sorted(changed) != sorted(consumers):
            raise ValueError(f"Check consumers of {name}: {changed}")

    for guid, group in index(bundles).items():
        if len(group) == 1 or guid == "2b9b487c-01f1-4908-a852-c8dd19e3c0d5":
            continue
        (base_path, base), (patch_path, patch) = group
        name = base["DebugName"]
        if base == patch:
            pass
        elif name == "DwarvenDefender_Display" and patch["DebugName"] == "PrestigeFeats_DwarvenDefender":
            # These have the same text and no effects. Keep the PL0 preview.
            patch_path, patch = base_path, base
        elif (name in {"Ranger_Stances", "Armor_Expertise", "Vicious_Aim"}
              and patch_path.endswith("/z_arma.gamedatabundle")):
            merge(base, patch)
        elif name in {"Shadowing_Beyond", "Enduring_Shadows"} and "extendedSpellCollection" in patch_path:
            # ESC's affliction already contains invisibility, engagement, target
            # and material effects. Combining both arrays would apply them twice.
            merge(base, patch)
        else:
            raise ValueError(f"Unreviewed collision {guid} {name}")
        bundles[patch_path].remove(patch)

    for _, obj in objects(bundles):
        for c in obj["Components"]:
            if "ItemModComponent," in c["$type"]:
                c.pop("DisplayEvenIfCostZero", None)
            if obj["DebugName"].startswith("Spiritshift_") and "StatusEffectKeywordsIDs" in c:
                # Griefshifter's second tag has no definition, even in OG. The
                # installed forms use the surviving Spiritshifted keyword alone.
                orphan = "7d263be8-690e-4531-9918-c60e3f24cbeb"
                if orphan in c["StatusEffectKeywordsIDs"]:
                    c["StatusEffectKeywordsIDs"].remove(orphan)


def progression(bundles, vanilla):
    # ecaa62d wrote a Paladin table into pt_fighter. Compare identities first,
    # then recover matching Git prerequisites without importing its table.
    for cls in ("cipher", "druid", "rogue"):
        path = f"classes/{cls}/pt_{cls}.gamedatabundle"
        git = read(ROOT / path, legacy=True)["GameDataObjects"]
        current = list(rows({path: bundles[path]}))
        for (_, table, row), (_, source, fixed) in zip(current, rows({path: git}), strict=True):
            if table["ID"] != source["ID"] or row["AddAbilityID"] != fixed["AddAbilityID"]:
                raise ValueError(f"Git baseline changed for {cls}")
            required = fixed["Prerequisites"]["RequiresAbilityID"]
            if required != row["Prerequisites"]["RequiresAbilityID"]:
                if not required or required == ZERO or required != row["RemoveAbilityID"]:
                    raise ValueError(f"Review prerequisite for {row.get('Note')}")
                row["Prerequisites"]["RequiresAbilityID"] = required
                # Superior Evasion upgrades Adept. Keep NEW's removal to prevent
                # two tiers of evasion stacking after training.
    for _, table, row in rows(bundles):
        pre = row["Prerequisites"]
        if row["AddAbilityID"] == "bd0e34e1-3978-46af-8b0f-fa33abc80841":
            row["AddAbilityID"] = PROTECTIVE
        if table["DebugName"] == "PT_Rogue":
            # Excluding a nonexistent subclass is a no-op. Do not redirect it
            # to a playable Rogue without evidence for a new restriction.
            for key in ("Conditional", "VisibilityConditional"):
                calls = pre[key]["Components"]
                calls[:] = [c for c in calls if not (
                    c.get("Not") and c.get("Data", {}).get("Parameters") == [OLD_ROGUE]
                    and c["Data"]["FullName"] == "Boolean ProgressionTableIsSubclass(Guid)")]
        if (row["UnlockStyle"] == "Unlock" and row["RemoveAbilityID"] != ZERO
                and pre["RequiresAbilityID"] == ZERO):
            # A missing tree link is safe to repair only when a matching
            # positive ownership condition already gates the purchase.
            calls = pre["Conditional"]["Components"]
            if any(c.get("Data", {}).get("FullName") == "Boolean ProgressionTableHasAbility(Guid)"
                   and not c["Not"] and c["Data"]["Parameters"] == [row["RemoveAbilityID"]]
                   and c["Operator"] == 0 for c in calls) and all(c["Operator"] == 0 for c in calls):
                pre["RequiresAbilityID"] = row["RemoveAbilityID"]

    # Character creation collects the grants of both tables into one list
    # before updating KnownUnlockables. Keep the background OR as one group
    # and let one class supply its grants, even on simultaneous PL5 unlocks.
    earlier = []
    for _, table in sorted(objects(bundles), key=lambda pair: pair[1]["ID"]):
        if "ClassProgressionTableGameData," not in table["$type"]:
            continue
        background = [r["Prerequisites"] for c in table["Components"] for r in c.get("AbilityUnlocks", [])
                      if "ProgressionTableIsBackground" in str(r["Prerequisites"]["Conditional"])]
        if len(background) != 28:
            raise ValueError("Review background rows for " + table["DebugName"])
        cls, = {p["PowerLevelRequirement"]["ClassID"] for p in background}
        for pre in background:
            for field in ("Conditional", "VisibilityConditional"):
                if not earlier:
                    continue
                group = {"$type": "OEIFormats.FlowCharts.ConditionalExpression, OEIFormats",
                         "Operator": 0, "Components": pre[field]["Components"]}
                gates = [{"$type": "OEIFormats.FlowCharts.ConditionalCall, OEIFormats",
                          "Data": {"FullName": "Boolean ProgressionTableIsClass(Guid)", "Parameters": [other]},
                          "Not": True, "Operator": 0} for other in earlier]
                pre[field]["Components"] = [group, *gates]
        earlier.append(cls)

    for _, table in objects(bundles):
        if table["DebugName"].startswith("PT_Eder_"):
            native = vanilla[table["ID"]]
            blessing, = [r for c in native["Components"] for r in c.get("AbilityUnlocks", [])
                         if r["AddAbilityID"] == "52ae9ce9-ab71-476e-a8a1-26458c33dd95"]
            table["Components"][0]["AbilityUnlocks"].append(deepcopy(blessing))

    # Maia's four live templates all start with Wounding Shot. In NEW it is
    # the PL7 upgrade of Hobbling Shot. Start with the corresponding PL1 shot
    # and preserve the native bird, proficiency, AI and later-level grants.
    companions = []
    for obj in vanilla.values():
        if obj["DebugName"] not in {"PT_Maia", "PT_Maia_Ranger", "PT_Maia_Ranger_Rogue", "PT_Maia_Ranger_Wizard"}:
            continue
        component, = [c for c in obj["Components"] if "AbilityUnlocks" in c]
        unlocks = deepcopy(component["AbilityUnlocks"])
        first, = [r for r in unlocks if r["AddAbilityID"] == WOUNDING
                  and r["Prerequisites"]["MinimumCharacterLevel"] == 1]
        first.update(AddAbilityID=ACCURATE, Note="CL 1 - Accurate Shot")
        companions.append({**obj, "Components": [{"$type": component["$type"], "AbilityUnlocks": unlocks}]})
    if len(companions) != 4:
        raise ValueError("Review Maia's companion tables on this game build")
    bundles["general/maia.gamedatabundle"] = companions


def narrow_tables(bundles, vanilla):
    # The game overlays by component. All 11 class headers exactly match 5.1,
    # so only the redesigned unlock arrays need to override the base game.
    for _, table in objects(bundles):
        if "ClassProgressionTableGameData," not in table["$type"]:
            continue
        headers = [c for c in table["Components"] if "AbilityPointUnlocks" in c]
        if len(headers) != 1 or headers[0] not in vanilla[table["ID"]]["Components"]:
            raise ValueError("Review class point metadata for " + table["DebugName"])
        table["Components"].remove(headers[0])
