"""Restore OG's trainable weapon modals on the supplied NEW progression tables."""
from collections import Counter, defaultdict
from copy import deepcopy
from itertools import combinations
from uuid import UUID, uuid5

from data import ZERO, merge, objects, rows


OWNER = "011111e9-0000-0000-0000-000000000000"
PENALTY = "8ac7958e-d541-42af-9fab-712549730a54"
PROFICIENCIES = "proficiencies/pt_proficiencies.gamedatabundle"
STATUS_EFFECTS = "proficiencies/statuseffects.gamedatabundle"


def _test(signature, *parameters, negate=False):
    # The game computes missing call hashes. Never reuse a hash for new parameters.
    return {
        "$type": "OEIFormats.FlowCharts.ConditionalCall, OEIFormats",
        "Data": {"FullName": "Boolean " + signature, "Parameters": list(parameters),
                 "FunctionHash": 0, "ParameterHash": 0, "Flags": "", "UnrealCall": ""},
        "Not": negate, "Operator": 0,
    }


def _marker(bundles, template, source, name, weapon_type="None"):
    # An inert infinite effect, matched by object ID. No weapon proficiency is granted.
    effect = deepcopy(template)
    effect["ID"] = str(uuid5(UUID(source), "TNCP/EquipmentMarker"))
    effect["DebugName"] = "TNCP_SE_" + name
    effect["Components"][0].update(KeywordsIDs=[], WeaponTypeValue=weapon_type)
    bundles[STATUS_EFFECTS].append(effect)
    return effect["ID"]


def _restore_guns(restored, vanilla):
    # Rebase just the equipment mod list. OG supplied snapshots of every equipped
    # property, which could replace unrelated fields added by a later game build.
    tags = {}
    for key, obj in restored.items():
        if key not in vanilla or "WeaponGameData," not in obj["$type"]:
            continue
        old = obj["Components"][0]
        current = next(c for c in vanilla[key]["Components"] if c["$type"] == old["$type"])
        tag, = (i for i in old["ItemModsIDs"] if i in restored)
        tags[key] = tag
        obj["Components"] = [{"$type": old["$type"],
                              "ItemModsIDs": [*current["ItemModsIDs"], tag]}]
        # Metadata for selecting the summoned weapon must not affect value or stats.
        restored[tag]["Components"][0].update(Cost=0, HideFromUI="true")
    if len(tags) != 14:
        raise ValueError("Expected seven tagged grades or uniques for each firearm")

    for obj in restored.values():
        part = obj["Components"][0]
        name = obj["DebugName"]
        if name.startswith("Recipe_Repair_"):
            # An OG repair consumed a unique and created a fresh copy, losing
            # player upgrades. ApplyMods adds only the absent marker in place.
            item = part["Output"][0]["ItemID"]
            if part["Ingredients"][0]["ItemID"] != item:
                raise ValueError(f"Unexpected repair ingredients in {name}")
            tag = tags[item]
            part.update(CanModifySpecificItemsIDs=[item], Ingredients=[], Output=[],
                        ItemModsToAddIDs=[tag], CategoryID="7bad3803-0dfd-473a-a857-326f4853a4d6")
            part["VisibilityConditions"]["Components"] = [_test("HasItemMod(Guid)", tag, negate=True)]
            if name == "Recipe_Repair_EcceasBlaster":
                part["DisplayName"] = 40034307
        elif name in {"Pistol_Legendary_CrushWeapon", "Arquebus_Legendary_CrushWeapon"}:
            eq = next(c for c in obj["Components"] if "ItemModsIDs" in c)
            legendary = "8b93c088-542b-46a8-a5a3-df0e74854157"
            eq["ItemModsIDs"] = [legendary if vanilla[i]["DebugName"] == "Superb_Weapon" else i
                                  for i in eq["ItemModsIDs"]]
        elif part.get("StatusEffectType") == "SummonWeaponPrimarySlot":
            part.update(ClearOnCombatEnd="true", ClearOnDeath="true", ClearOnRest="true")
            # Effects are evaluated in order. A successful branch must not be
            # overwritten after the original gun's quality marker disappears.
            part["ApplicationPrerequisites"]["Conditional"]["Components"].append(
                _test("HasSummonedWeapon(Guid)", OWNER, negate=True))


def restore(bundles, og, vanilla):
    """Mutate only the build inputs. Keep both original snapshots untouched."""
    existing = {o["ID"]: o for _, o in objects(bundles)}
    restored = {}
    for path, original in objects(og):
        if not path.startswith("proficiencies/"):
            continue
        obj = deepcopy(original)
        key = obj["ID"]
        if key in restored:
            raise ValueError(f"Repeated OG proficiency ID {key}")
        if key in existing:
            # NEW keeps the icon overrides for 31 proficiencies and 31 equipment
            # abilities. Merge the matching OG properties into those same objects.
            if path != "proficiencies/a_overrides.gamedatabundle":
                raise ValueError(f"Unexpected NEW overlap in {path}: {key}")
            merge(existing[key], obj)
            obj = existing[key]
        elif obj["DebugName"] == "PT_Proficiencies":
            table = obj
            continue
        else:
            bundles.setdefault(path, []).append(obj)
        if path.endswith("/ecceasPistol.gamedatabundle"):
            obj["DebugName"] = obj["DebugName"].replace("Fine_Pistol", "EcceasBlaster_Pistol")
        restored[key] = obj

    _restore_guns(restored, vanilla)
    marker_template = restored["d643bd94-5b98-47f9-b851-ec97d1148f38"]
    # WeaponProficiencyPopulator looks at the *first effect's* WeaponTypeValue
    # to choose a grid. Keep the OG position without granting Large Shield.
    skip_marker = _marker(bundles, marker_template, table["ID"], "NoProficiency", "LargeShield")
    skip = [r for r in table["Components"][1]["AbilityUnlocks"]
            if restored.get(r["AddAbilityID"], {}).get("DebugName", "").startswith("WeaponProficiency_None")]
    if len(skip) != 3:
        raise ValueError("Missing No Proficiency choices")
    for row in skip:
        restored[row["AddAbilityID"]]["Components"][0]["StatusEffectsIDs"] = [skip_marker]
        # This UI uses RequirementsMet only. The chain can cycle because each
        # new skip replaces the previous selection and grants no stats.
        p = row["Prerequisites"]
        if row["RemoveAbilityID"] == ZERO:
            row["RemoveAbilityID"] = skip[-1]["AddAbilityID"]
            p["VisibilityConditional"]["Components"] = [
                _test("ProgressionTableHasAbility(Guid)", s["AddAbilityID"], negate=True)
                for s in skip[:2]]
        p["Conditional"] = deepcopy(p["VisibilityConditional"])
    bundles[PROFICIENCIES].append({
        "$type": "Game.GameData.BaseProgressionTableAppendGameData, Assembly-CSharp",
        "ID": str(uuid5(UUID(table["ID"]), "TNCP/NoProficiency")),
        "DebugName": "TNCP_NoProficiency",
        "Components": [{"$type": "Game.GameData.BaseProgressionTableAppendComponent, Assembly-CSharp",
                        "BaseTableID": table["ID"], "AbilityUnlocks": skip}],
    })

    # Equippable.ValidateProficiencyAbility grants/removes a native ability for
    # the selected equipment, including the offhand. HasAbility checks permanent
    # sources only, so observe the hidden ability's status instead.
    equipped = defaultdict(Counter)
    for obj in vanilla.values():
        for part in obj["Components"]:
            if part.get("ProficientAbilityID") in restored and part.get("EquipmentType"):
                equipped[part["EquipmentType"]][part["ProficientAbilityID"]] += 1
    markers = {}
    weapon_ids = {}
    for key, obj in restored.items():
        if not obj["DebugName"].startswith("WeaponProficiency_") or key not in vanilla:
            continue
        native = vanilla[key]["Components"][0]["StatusEffectsIDs"][0]
        weapon = vanilla[native]["Components"][0]["WeaponTypeValue"]
        grant = equipped[weapon].most_common(1)[0][0]
        marker = _marker(bundles, marker_template, grant, "Equipped_" + weapon)
        restored[grant]["Components"][0]["StatusEffectsIDs"] = [marker]
        markers[weapon.lower()] = marker
        weapon_ids[weapon.lower()] = key
    if len(set(markers.values())) != 31:
        raise ValueError("Expected a different equipment signal for each of 31 categories")

    modals = {}
    for key, obj in restored.items():
        part = obj["Components"][0]
        if part.get("StatusEffectType") == "RecoveryMultiplier":
            part["StatusEffectType"] = "RecoveryTimeMultiplier"
        if not obj["DebugName"].startswith("Proficiency_"):
            continue
        _, category, tier = obj["DebugName"].split("_")
        weapon = category.lower().replace(" ", "")
        modals[key] = weapon_ids[weapon], int(tier[2:])
        marker = markers[weapon]
        check = _test("HasStatusEffect(Guid, Guid)", OWNER, marker)
        part["ActivationPrerequisites"]["Conditional"]["Components"].append(check)
        application = part["ApplicationPrerequisites"]["Conditional"]["Components"]
        application.append(deepcopy(check))
        deactivate = part["DeactivationPrerequisites"]["Conditional"]["Components"]
        deactivate.append(_test("HasStatusEffect(Guid, Guid)", OWNER, marker, negate=True))
        effects = [restored[i]["Components"][0] for i in part["StatusEffectsIDs"] if i in restored]
        if effects[0]["StatusEffectType"] == "SummonWeaponPrimarySlot":
            # Pistol Whip locks the slot while summoned. Keep the toggle usable
            # when active, refuse nested summons and end reliably after combat.
            part["IsCombatOnly"] = "true"
            primary = effects[0]["ApplicationPrerequisites"]["Conditional"]["Components"]
            for prerequisite in primary:
                if "HasStatusEffectWithKeyword" not in prerequisite["Data"]["FullName"]:
                    part["ActivationPrerequisites"]["Conditional"]["Components"].append(deepcopy(prerequisite))
                    application.append(deepcopy(prerequisite))
            deactivate[:] = [_test("HasSummonedWeapon(Guid)", OWNER, negate=True)]
        for effect in effects:
            # Only outgoing on-hit and on-launch events require a weapon keyword.
            # Defensive effects, shield penalties and the Wand spell bonus do not.
            attack = effect["AttackFilter"]
            if (effect["EventValue"] in ("OnScoringHitOrCriticalHit", "OnLaunchesAttack")
                    and attack["Source"] == "Weapon" and not attack["KeywordsIDs"]):
                keyword, = (k for k, data in vanilla.items() if "KeywordGameData," in data["$type"]
                            and data["DebugName"].lower().replace(" ", "") == weapon)
                attack["KeywordsIDs"] = [keyword]

    tables = defaultdict(list)
    for _, table_obj, row in rows(bundles):
        if row["AddAbilityID"] in modals or row["AddAbilityID"] == PENALTY:
            tables[table_obj["ID"]].append(row)
    if len(tables) != 11 or len(modals) != 93:
        raise ValueError("Incomplete set of proficiency rows")
    prior_classes = []
    for table_id, entries in sorted(tables.items()):
        if len(entries) != 94 or {r["AddAbilityID"] for r in entries} != set(modals) | {PENALTY}:
            raise ValueError(f"Missing or duplicated proficiency row in {table_id}")
        class_id, = {r["Prerequisites"]["PowerLevelRequirement"]["ClassID"] for r in entries}
        for row in entries:
            p = row["Prerequisites"]
            if row["AddAbilityID"] == PENALTY:
                # Character creation collects grants from both class tables
                # before updating KnownUnlockables. Only one class can qualify.
                p["Conditional"]["Components"] = [
                    _test("ProgressionTableIsClass(Guid)", other, negate=True)
                    for other in prior_classes]
                p["VisibilityConditional"]["Components"] = [
                    _test("ProgressionTableIsClass(Guid)", class_id, negate=True)]
                continue
            weapon_id, level = modals[row["AddAbilityID"]]
            if (row["UnlockStyle"] != "Unlock" or row["ActivationObject"] != "Self"
                    or p["PowerLevelRequirement"]["MinimumPowerLevel"] != level
                    or p["RequiresAbilityID"] != ZERO or row["RemoveAbilityID"] != ZERO):
                raise ValueError(f"Unexpected proficiency prerequisites for {row['Note']}")
            # All three trees share the same horizontal table. Moving a modal
            # from Active to Subclass cannot make its occupied width disappear.
            row["Category"] = "General"
            p["Conditional"]["Components"] = [_test("ProgressionTableHasAbility(Guid)", weapon_id)]
            p["VisibilityConditional"] = deepcopy(p["Conditional"])
        prior_classes.append(class_id)


def validate(bundles, vanilla):
    """Check the emitted rows and equipment graph. This does not run combat."""
    data = {o["ID"]: o for _, o in objects(bundles)}
    markers = {o["DebugName"].removeprefix("TNCP_SE_Equipped_").lower(): k
               for k, o in data.items() if o["DebugName"].startswith("TNCP_SE_Equipped_")}
    choices = {o["DebugName"].removeprefix("WeaponProficiency_").lower(): k
               for k, o in data.items() if k in vanilla and o["DebugName"].startswith("WeaponProficiency_")}
    if len(markers) != 31 or set(markers) != set(choices):
        raise ValueError("Incomplete weapon proficiency or signal set")
    signals = defaultdict(set)
    for obj in vanilla.values():
        for eq in obj["Components"]:
            grant = data.get(eq.get("ProficientAbilityID"))
            if grant and eq.get("EquipmentType"):
                ability = grant["Components"][0]
                if ability.get("IsPassive") == "true" and ability.get("HideFromUI") == "true":
                    signals[eq["EquipmentType"].lower()].update(ability["StatusEffectsIDs"])
    for weapon, marker in markers.items():
        if marker not in signals[weapon] or data[marker]["Components"][0]["StatusEffectType"] != "None":
            raise ValueError(f"Broken equipment signal for {weapon}")

    penalty_effect, = data[PENALTY]["Components"][0]["StatusEffectsIDs"]
    accuracy = data[penalty_effect]["Components"][0]
    if (accuracy["StatusEffectType"], accuracy["BaseValue"], accuracy["AttackFilter"]["Source"]) != (
            "AllAccuracy", -15, "NonproficientWeapon"):
        raise ValueError("Missing or unfiltered nonproficiency penalty")
    exclusions = {}
    unlocks = defaultdict(set)
    groups = Counter()
    whip = set()
    for key, obj in data.items():
        if not obj["DebugName"].startswith("Proficiency_"):
            continue
        _, category, pl = obj["DebugName"].split("_")
        weapon = category.lower().replace(" ", "")
        part = obj["Components"][0]
        if (part["IsModal"], part["IsPassive"], part["AbilityLevel"]) != ("true", "false", int(pl[2:])):
            raise ValueError(f"Invalid modal {obj['DebugName']}")
        groups[data[part["ModalGroupID"]]["DebugName"]] += 1
        check = _test("HasStatusEffect(Guid, Guid)", OWNER, markers[weapon])
        for field in ("ActivationPrerequisites", "ApplicationPrerequisites"):
            if check not in part[field]["Conditional"]["Components"]:
                raise ValueError(f"Unrestricted {field} in {obj['DebugName']}")
        release = part["DeactivationPrerequisites"]["Conditional"]["Components"]
        if obj["DebugName"] in {"Proficiency_Pistol_PL2", "Proficiency_Arquebus_PL3"}:
            whip.add(weapon)
            guard = _test("HasSummonedWeapon(Guid)", OWNER, negate=True)
            if release != [guard] or part["IsCombatOnly"] != "true" or len(part["StatusEffectsIDs"]) != 8:
                raise ValueError("Unsafe Pistol Whip activation or deactivation")
            for effect in part["StatusEffectsIDs"]:
                se = data[effect]["Components"][0]
                if (se["StatusEffectType"] != "SummonWeaponPrimarySlot"
                        or guard not in se["ApplicationPrerequisites"]["Conditional"]["Components"]
                        or any(se[f] != "true" for f in ("ClearOnDeath", "ClearOnRest", "ClearOnCombatEnd"))):
                    raise ValueError(f"Unsafe slot replacement in {effect}")
        elif release != [{**check, "Not": True}]:
            raise ValueError(f"Missing equipment cleanup for {obj['DebugName']}")
    if groups != {"MG_Melee": 42, "MG_Secondary": 21, "MG_Ranged": 30} or len(whip) != 2:
        raise ValueError("Incorrect modal groups or missing Pistol Whip")

    for _, table, row in rows(bundles):
        key = row["AddAbilityID"]
        name = data.get(key, {}).get("DebugName", "")
        if key != PENALTY and not name.startswith("Proficiency_"):
            continue
        prereq = row["Prerequisites"]
        cls = prereq["PowerLevelRequirement"]["ClassID"]
        level = prereq["PowerLevelRequirement"]["MinimumPowerLevel"]
        if key == PENALTY:
            calls = prereq["Conditional"]["Components"]
            if (row["UnlockStyle"] != "AutoGrant" or level != 0 or cls in exclusions
                    or any(c != _test("ProgressionTableIsClass(Guid)", c["Data"]["Parameters"][0], negate=True)
                           for c in calls)):
                raise ValueError(f"Invalid penalty grant in {table['DebugName']}")
            exclusions[cls] = {c["Data"]["Parameters"][0] for c in calls}
            continue
        weapon = name.split("_")[1].replace(" ", "").lower()
        expected = _test("ProgressionTableHasAbility(Guid)", choices[weapon])
        if (row["Category"] != "General" or row["UnlockStyle"] != "Unlock" or key in unlocks[cls]
                or int(name[-1]) != level or prereq["RequiresAbilityID"] != ZERO
                or any(prereq[field]["Components"] != [expected] for field in ("Conditional", "VisibilityConditional"))):
            raise ValueError(f"Invalid {name} training in {table['DebugName']}")
        unlocks[cls].add(key)
    if len(exclusions) != 11 or set(unlocks) != set(exclusions) or any(len(s) != 93 for s in unlocks.values()):
        raise ValueError("Incomplete training coverage")
    for count in (1, 2):
        for classes in combinations(exclusions, count):
            if sum(exclusions[c].isdisjoint(classes) for c in classes) != 1:
                raise ValueError(f"Expected one penalty for {classes}")

    repairs = [o["Components"][0] for o in data.values() if o["DebugName"].startswith("Recipe_Repair_")]
    if len(repairs) != 6:
        raise ValueError("Missing unique repair recipes")
    for recipe in repairs:
        item, = recipe["CanModifySpecificItemsIDs"]
        tag, = recipe["ItemModsToAddIDs"]
        native = next(c for c in vanilla[item]["Components"] if "ItemModsIDs" in c)
        if (recipe["Output"] or recipe["Ingredients"] or recipe["ItemModsToRemoveIDs"]
                or data[item]["Components"][0]["ItemModsIDs"] != [*native["ItemModsIDs"], tag]):
            raise ValueError(f"Repair would destroy or replace enchantments on {item}")
    skip = [r for _, obj, r in rows(bundles) if obj["DebugName"] == "TNCP_NoProficiency"]
    known = set()
    for _ in range(6):
        available = [r for r in skip if all(
            (c["Data"]["Parameters"][0] in known) != c["Not"]
            for c in r["Prerequisites"]["Conditional"]["Components"])]
        if len(available) != 1:
            raise ValueError("No Proficiency must expose exactly one choice")
        row = available[0]
        known.discard(row["RemoveAbilityID"])
        known.add(row["AddAbilityID"])
        marker, = data[row["AddAbilityID"]]["Components"][0]["StatusEffectsIDs"]
        se = data[marker]["Components"][0]
        if len(known) != 1 or (se["StatusEffectType"], se["WeaponTypeValue"]) != ("None", "LargeShield"):
            raise ValueError("No Proficiency changed combat stats or cannot be displayed")
    return {"groups": dict(groups), "training_rows": sum(map(len, unlocks.values())),
            "class_combinations": 66, "equipment_markers": len(markers),
            "whip_variants": 16, "repair_recipes": len(repairs), "skip_sequence": 6}
