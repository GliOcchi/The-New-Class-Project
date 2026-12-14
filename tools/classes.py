"""Repair the NEW class tables without replacing the class rebuilds."""
from copy import deepcopy

from data import ZERO

# The other priest bonuses already use c0c0-c0c4. Keep the wizard's c0d5.
WIZARD_SIXTH = "2b9b487c-01f1-4908-a852-c8dd19e3c0d5"
PRIEST_SIXTH = "2b9b487c-01f1-4908-a852-c8dd19e3c0c5"
OLD_UMBRAL = {
    "09a9e20a-91b2-11e8-9eb6-529269fb1459",  # Shadow Strike
    "6a7a038e-90e1-11e8-9eb6-529269fb1459",  # old Shadow Walk
    "f5fe0c80-9293-11e8-9eb6-529269fb1459",  # Repulsive Visage
}
PITFALL = "efab4f14-9293-11e8-9eb6-529269fb1459"
UMBRAL_GRANTS = {
    "Umbral_Strike": 1,
    "Shrouded_Blade_of_the_Mystic_Knights": 3,
    "Umbral_Knight_Shadow_Walk": 5,
    "Conjure_Shadow": 7,
    "Form_of_the_Umbral_Warrior": 9,
}
PRIEST_UNLOCKS = {
    "Conviction_1": (5, None),
    "Conviction_2": (7, None),
    "Conviction_3": (9, None),
    "Miraculous_Recovery": (9, None),
    "Spiritual_Weapon_Hylea": (2, "Priest_Hylea"),
    "Incarnate_Hylea": (9, "Priest_Hylea"),
    "Weapons_of_the_White_Forge_abydon": (9, "Priest_Abydon"),
}
# Use the same opposing schools as the installed base Wizard table.
SCHOOLS = {
    "Conjuration": ("Wizard_Illusionist", "Wizard_Evoker"),
    "Enchanting": ("Wizard_Illusionist", "Wizard_Transmuter"),
    "Evocation": ("Wizard_Conjurer", "Wizard_Transmuter"),
    "Illusions": ("Wizard_Conjurer", "Wizard_Enchanter"),
    "Transmutation": ("Wizard_Enchanter", "Wizard_Evoker"),
}
PET_UPGRADES = {
    "Hobbling_Shot": "Accurate_Wounding_Shot",
    "Wounding_Shot": "Hobbling_Shot",
    "Concussive_Tranquilizer": "Concussive_Shot",
    "Into_The_Fray": None,
}


def _rows(bundles, cls):
    table, = bundles[f"classes/{cls}/pt_{cls}.gamedatabundle"]
    return next(c["AbilityUnlocks"] for c in table["Components"] if "AbilityUnlocks" in c)


def _call(name, params, negate=False):
    # ScriptData deserialization resolves the signature and parameters. Never
    # reuse cached hashes from a call with a different subclass or package.
    return {"$type": "OEIFormats.FlowCharts.ConditionalCall, OEIFormats",
            "Data": {"FullName": "Boolean " + name, "Parameters": params},
            "Not": negate, "Operator": 0}


def _subclass(guid, exclude=False):
    return _call("ProgressionTableIsSubclass(Guid)", [guid], exclude)


def _add_requirements(row, calls):
    for key in ("Conditional", "VisibilityConditional"):
        expr = row["Prerequisites"][key]
        if expr["Operator"] != 0 or any(c["Operator"] != 0 for c in expr["Components"]):
            raise ValueError("Review non-AND prerequisites for " + row["Note"])
        expr["Components"].extend(deepcopy(calls))


def restore(bundles, og, vanilla):
    objects = [o for group in bundles.values() for o in group]
    abilities = {o["DebugName"]: o for o in objects if "AbilityGameData," in o["$type"]}
    subclasses = {o["DebugName"]: o["ID"] for o in [*vanilla.values(), *objects]
                  if "SubClassGameData," in o["$type"]}
    official = {guid: o["DebugName"] for guid, o in vanilla.items()}

    priest_effect, = [o for o in objects if o["DebugName"] == "conviction_3_se_bonus6thspell"]
    if (priest_effect["ID"] != WIZARD_SIXTH or PRIEST_SIXTH in vanilla
            or any(o["ID"] == PRIEST_SIXTH for o in objects)):
        raise ValueError("Unexpected spell bonus GUIDs")
    priest_effect["ID"] = PRIEST_SIXTH
    effects = abilities["Conviction_3"]["Components"][0]["StatusEffectsIDs"]
    effects[effects.index(WIZARD_SIXTH)] = PRIEST_SIXTH

    # The other deity's second PL2/9 spells are purchases. Keep the original
    # nine automatic grants for each god and the class-wide talents independent.
    priest = _rows(bundles, "priest")
    template, = [r for r in priest if r["AddAbilityID"] == abilities["Superior_Spell_Resistance"]["ID"]]
    for name, (level, deity) in PRIEST_UNLOCKS.items():
        new = deepcopy(template)
        new["AddAbilityID"] = abilities[name]["ID"]
        new["Note"] = f"PL {level} Unlock - {name.replace('_', ' ')}"
        new["Prerequisites"]["PowerLevelRequirement"]["MinimumPowerLevel"] = level
        if deity:
            _add_requirements(new, [_subclass(subclasses[deity])])
        priest.append(new)

    druid = _rows(bundles, "druid")
    append, = [o for o in objects if o["DebugName"] == "Druid_NewSpells"]
    extra = append["Components"][0]["AbilityUnlocks"]
    # Seven exact duplicates. Three other matches share the ability ID only.
    # Keep the Watershaper grant and training for every other Druid.
    repeated = [r for r in druid if r in extra]
    if len(repeated) != 7:
        raise ValueError("The Druid append changed, review its overlaps")
    extra[:] = [r for r in extra if r not in repeated]
    watershaper = subclasses["Druid_Watershaper"]
    overlaps = [r for r in extra if any(t["AddAbilityID"] == r["AddAbilityID"] for t in druid)]
    if len(overlaps) != 3:
        raise ValueError("Unexpected Watershaper spell count")
    for row in overlaps:
        _add_requirements(row, [_subclass(watershaper, True)])
    by_id = {o["ID"]: o for o in objects}
    for row in repeated + [r for r in extra if r not in overlaps]:
        spell = by_id[row["AddAbilityID"]]
        keywords = {official.get(k) for k in spell["Components"][0]["KeywordsIDs"]}
        if keywords & {"Beasts", "Fire"}:
            _add_requirements(row, [_subclass(watershaper, True)])
        if "Rejuvenation" in keywords:
            _add_requirements(row, [_subclass(subclasses["Druid_Fury"], True)])

    # School restrictions in some NEW rows only disabled selection, while
    # others were omitted or checked an unrelated Druid subclass.
    wizard = _rows(bundles, "wizard")
    spell_ids = {o["ID"] for path, group in bundles.items() if path.endswith("_newWizardSpells.gamedatabundle")
                 for o in group if "AbilityGameData," in o["$type"]}
    base_wizard = vanilla[bundles["classes/wizard/pt_wizard.gamedatabundle"][0]["ID"]]
    native = {r["AddAbilityID"] for c in base_wizard["Components"] for r in c.get("AbilityUnlocks", [])}
    # Five grimoire spells have both a blocked vanilla row and a trainable
    # Extended Spell Collection row. Keep one trainable path per spell.
    for row in wizard.copy():
        aid = row["AddAbilityID"]
        if aid not in native or row["UnlockStyle"] != "Unlock":
            continue
        calls = row["Prerequisites"]["Conditional"]["Components"]
        if (any(c.get("Data", {}).get("FullName") == "Boolean AlwaysFalse()" for c in calls)
                and sum(other["AddAbilityID"] == aid for other in wizard) == 2):
            wizard.remove(row)
            native.remove(aid)
    for row in wizard:
        aid = row["AddAbilityID"]
        if aid in spell_ids:
            spell = by_id[aid]
        elif aid in vanilla and aid not in native and row["UnlockStyle"] == "Unlock":
            spell = vanilla[aid]
        else:
            continue
        ability = spell["Components"][0]
        if ability.get("UsageType") != "Spell":
            continue
        school = next((official.get(k) for k in ability["KeywordsIDs"] if official.get(k) in SCHOOLS), None)
        if school:
            for field in ("Conditional", "VisibilityConditional"):
                expr = row["Prerequisites"][field]
                if any(c["Data"]["FullName"] != "Boolean ProgressionTableIsSubclass(Guid)"
                       or not c["Not"] for c in expr["Components"]):
                    raise ValueError("Review wizard requirements for " + row["Note"])
                expr["Components"] = [_subclass(subclasses[s], True) for s in SCHOOLS[school]]
        elif spell["DebugName"] == "LAX03_Bekarnas_Midnight_Daydream_Ability":
            # NEW supplies its own specialist restrictions for this untagged spell.
            row["Prerequisites"]["VisibilityConditional"] = deepcopy(row["Prerequisites"]["Conditional"])
        if spell["DebugName"].startswith("LAX03_"):
            _add_requirements(row, [_call("HasPackage(ProductPackage)", ["LAX3"])])

    paladin = _rows(bundles, "paladin")
    # The replacement strikes and walk are already present at the wrong PL.
    # Trap_for_the_hunted grants Pitfall while the sword or armor is equipped.
    paladin[:] = [r for r in paladin if r["AddAbilityID"] not in OLD_UMBRAL | {PITFALL}]
    for name, level in UMBRAL_GRANTS.items():
        ability = abilities[name]
        row, = [r for r in paladin if r["AddAbilityID"] == ability["ID"]]
        row["Prerequisites"]["PowerLevelRequirement"]["MinimumPowerLevel"] = level
        row["Note"] = f"PL {level} Auto Grant - {name.replace('_', ' ')}"

    # Scope the orders' exclusions to the ordinary Paladin paths. Their
    # replacement abilities and other multiclass spells remain accessible.
    locks = {
        "Paladin_Sol_Mystic": {"Flames_of_Devotion", "Sacred_Immolation"},
        "Paladin_Umbral_Mystic": {"Flames_of_Devotion", "Sacred_Immolation", "Lay_on_Hands",
                                 "Glorious_Beacon", "Light_Of_Pure_Zeal", "Healing_Chain"},
        "Paladin_Luna_Mystic": {"Abjuration"},
        "Paladin_Inquisitor": {"Sworn_Enemy"},
    }
    for row in paladin:
        if row["UnlockStyle"] != "Unlock":
            continue
        names = {official.get(row["AddAbilityID"]), official.get(row["Prerequisites"]["RequiresAbilityID"])}
        for order, roots in locks.items():
            if names & roots:
                _add_requirements(row, [_subclass(subclasses[order], True)])

    # Keep the earliest ordinary Paladin access, including the mod's PL7
    # Prestige. Later copies required unrelated classes or duplicated PL4.
    resistances = {"Clear_Head", "Iron_Gut", "Mental_Fortress"}
    for row in paladin.copy():
        requirement = row["Prerequisites"]["PowerLevelRequirement"]
        name = official.get(row["AddAbilityID"])
        if ((name in resistances and requirement["MinimumPowerLevel"] == 6)
                or (name == "Prestige" and official[requirement["ClassID"]] == "Fighter")):
            paladin.remove(row)
    fighter, = [guid for guid, o in vanilla.items() if o["DebugName"] == "Fighter"
                and "CharacterClassGameData," in o["$type"]]
    for row in _rows(bundles, "fighter"):
        if official.get(row["AddAbilityID"]) in {"Body_Control", "Fearless", "Unstoppable"}:
            requirement = row["Prerequisites"]["PowerLevelRequirement"]
            if official.get(requirement["ClassID"]) == "Ranger":
                requirement["ClassID"] = fighter

    # Explicitly unused in both sources (string 35139). Its placeholder
    # fires a stun bomb. Keep the dormant object and do not offer it as a skill.
    essence, = [r for r in _rows(bundles, "rogue")
                if r["AddAbilityID"] == abilities["Saboteur_Attach_EssenceBomb"]["ID"]]
    for field in ("Conditional", "VisibilityConditional"):
        essence["Prerequisites"][field]["Components"] = [_call("AlwaysFalse()", [])]

    # The row and subclass tooltip promise Staggering. Its previous target
    # grants the unrelated consumable effects of vanilla grog.
    stagger, = [r for r in _rows(bundles, "barbarian")
                if official.get(r["AddAbilityID"]) == "Food_grog_Ability"]
    stagger["AddAbilityID"] = abilities["DrunkenBrute_Staggering_Passive"]["ID"]

    # AutoGrant checks the Ranger's current known abilities before updating
    # the pet. An upgraded owner may have already lost the previous ability.
    ranger = _rows(bundles, "ranger")
    for row in ranger:
        if row["ActivationObject"] != "AnimalCompanion" or row["UnlockStyle"] != "AutoGrant":
            continue
        aid = row["AddAbilityID"]
        pre = row["Prerequisites"]
        if aid in by_id and by_id[aid]["DebugName"].startswith("DuskStalker_"):
            pre["Conditional"]["Components"].append(_subclass(subclasses["Ranger_DuskStalker"]))
        if official.get(aid) == "Strengthened_Bond":
            # Preserve the engine's shared passive IDs and the 5.1 ownership test.
            pre["Conditional"]["Components"] = [_call("ProgressionTableHasAbility(Guid)", [aid])]
    for name, previous in PET_UPGRADES.items():
        owner = abilities[name]["ID"]
        pet = abilities[name + "_Companion"]
        row, = [r for r in ranger if r["AddAbilityID"] == pet["ID"]]
        pre = row["Prerequisites"]
        pre["Conditional"]["Components"] = [_call("ProgressionTableHasAbility(Guid)", [owner])]
        pre["VisibilityConditional"]["Components"] = [_call("AlwaysFalse()", [])]
        pre["RequiresAbilityID"] = owner
        if previous:
            prior = abilities[previous + "_Companion"]["ID"]
            row["RemoveAbilityID"] = prior
            pet["Components"][0]["UpgradedFromID"] = prior
    abilities["Accurate_Wounding_Shot_Companion"]["Components"][0]["UpgradedFromID"] = ZERO

    # RunOnlyOnce would consume the hook in the first unrelated scene. The
    # engine persists successful hook IDs as soon as IsInActiveScene passes.
    for obj in objects:
        if obj["DebugName"] in {"Wizardry_Rings_ItemAdd", "Divinity_Rings_ItemAdd", "Nature_Rings_ItemAdd"}:
            hook = obj["Components"][0]
            hook["RunOnlyOnce"] = "false"
            hook["SucceedOnlyOnce"] = "true"


def validate(bundles, vanilla):
    """Test reconstructed chains against the built override, including append rows."""
    obj = {o["ID"]: o for group in bundles.values() for o in group}
    named = {o["DebugName"]: o for o in obj.values() if "WeaponGameData," not in o["$type"]}
    by_class = {cls: list(_rows(bundles, cls)) for cls in ("wizard", "priest", "druid", "paladin", "fighter", "barbarian")}
    append = named["Druid_NewSpells"]["Components"][0]

    def check(ok, message):
        if not ok:
            raise ValueError("Class integration: " + message)

    def one(cls, guid, style, level):
        matches = [r for r in by_class[cls] if r["AddAbilityID"] == guid]
        check(len(matches) == 1 and matches[0]["UnlockStyle"] == style
              and matches[0]["Prerequisites"]["PowerLevelRequirement"]["MinimumPowerLevel"] == level,
              f"{cls} {guid} expected a single PL{level} {style}")
        return matches[0]

    check(append["BaseTableID"] == named["PT_Druid"]["ID"] and len(append["AbilityUnlocks"]) == 8,
          "Druid append must carry eight rows")
    for row in append["AbilityUnlocks"]:
        if row["AddAbilityID"] in obj:
            continue
        grant = one("druid", row["AddAbilityID"], "AutoGrant",
                    row["Prerequisites"]["PowerLevelRequirement"]["MinimumPowerLevel"])
        for entry, negate in ((grant, False), (row, True)):
            for key in ("Conditional", "VisibilityConditional"):
                call, = entry["Prerequisites"][key]["Components"]
                check(call["Data"]["Parameters"] == [named["Druid_Watershaper"]["ID"]]
                      and call["Not"] == negate, "Druid Watershaper exclusivity")
    by_class["druid"].extend(append["AbilityUnlocks"])

    for name, (level, deity) in PRIEST_UNLOCKS.items():
        row = one("priest", named[name]["ID"], "Unlock", level)
        for key in ("Conditional", "VisibilityConditional"):
            calls = row["Prerequisites"][key]["Components"]
            expected = [_subclass(named[deity]["ID"])] if deity else []
            check(calls == expected, "Priest eligibility for " + name)
    for name, level in UMBRAL_GRANTS.items():
        row = one("paladin", named[name]["ID"], "AutoGrant", level)
        for key in ("Conditional", "VisibilityConditional"):
            call, = row["Prerequisites"][key]["Components"]
            check(call["Data"]["Parameters"] == [named["Paladin_Umbral_Mystic"]["ID"]]
                  and not call["Not"], "Umbral eligibility for " + name)
    check(not any(r["AddAbilityID"] in OLD_UMBRAL | {PITFALL} for r in by_class["paladin"])
          and named["Trap_for_the_hunted"]["Components"][0]["AbilitiesOnEquipIDs"] == [PITFALL],
          "Umbral Pitfall must be equipment-bound")
    for cls in ("fighter", "paladin"):
        for row in by_class[cls]:
            pl = row["Prerequisites"]["PowerLevelRequirement"]
            if pl["MinimumPowerLevel"] > 0:
                check(vanilla[pl["ClassID"]]["DebugName"].lower() == cls,
                      cls + " wrong PL owner for " + row["Note"])

    stagger = one("barbarian", named["DrunkenBrute_Staggering_Passive"]["ID"], "AutoGrant", 0)
    gate, = stagger["Prerequisites"]["Conditional"]["Components"]
    check(gate["Data"]["Parameters"] == [named["Barbarian_DrunkenBrute"]["ID"]]
          and not gate["Not"], "Drunken Brute Staggering")

    ranger = _rows(bundles, "ranger")
    shadow = [r for r in ranger if r["ActivationObject"] == "AnimalCompanion"
              and obj.get(r["AddAbilityID"], {}).get("DebugName", "").startswith("DuskStalker_")]
    check(len(shadow) == 7 and all(_subclass(named["Ranger_DuskStalker"]["ID"]) in
          r["Prerequisites"]["Conditional"]["Components"] for r in shadow), "Shadow companion restrictions")
    for name, previous in PET_UPGRADES.items():
        pet = named[name + "_Companion"]
        row, = [r for r in ranger if r["AddAbilityID"] == pet["ID"]]
        owner = named[name]["ID"]
        pre = row["Prerequisites"]
        check(row["ActivationObject"] == "AnimalCompanion" and row["UnlockStyle"] == "AutoGrant"
              and pre["RequiresAbilityID"] == owner and pre["Conditional"]["Components"] == [
                  _call("ProgressionTableHasAbility(Guid)", [owner])], "Pet access for " + name)
        if previous:
            check(row["RemoveAbilityID"] == pet["Components"][0]["UpgradedFromID"]
                  == named[previous + "_Companion"]["ID"], "Pet upgrade for " + name)
    bond, = [r for r in ranger if r["ActivationObject"] == "AnimalCompanion"
             and vanilla.get(r["AddAbilityID"], {}).get("DebugName") == "Strengthened_Bond"]
    check(bond["Prerequisites"]["Conditional"]["Components"] == [
          _call("ProgressionTableHasAbility(Guid)", [bond["AddAbilityID"]])], "Strengthened Bond grant")

    spells = 0
    for path, group in bundles.items():
        if "extendedSpellCollection_new" not in path or not path.endswith("Spells.gamedatabundle"):
            continue
        cls = path.split("/")[1]
        for spell in group:
            if "AbilityGameData," not in spell["$type"]:
                continue
            comp = spell["Components"][0]
            one(cls, spell["ID"], "Unlock", comp["AbilityLevel"])
            check(comp["UsageType"] == "Spell" and vanilla[comp["AbilityClassID"]]["DebugName"].lower() == cls,
                  "Spell resource mismatch for " + spell["DebugName"])
            spells += 1
    check(spells == 31, "Missing Extended Spell Collection spells")
    disintegrate = one("wizard", named["Arcane_Disintegrate"]["ID"], "Unlock", 7)
    for key in ("Conditional", "VisibilityConditional"):
        calls = disintegrate["Prerequisites"][key]["Components"]
        check({vanilla[c["Data"]["Parameters"][0]]["DebugName"] for c in calls if c["Not"]}
              == set(SCHOOLS["Transmutation"]), "Disintegrate school restrictions")

    for cls, talent, ring, store in (("wizard", "Arcane_Training", "Wizardry", "Wizardry"),
                                    ("priest", "Conviction", "Divinity", "Divinity"),
                                    ("druid", "Natures_Bond", "Shamanry", "Nature")):
        effects = []
        for n, level in enumerate((5, 7, 9), 1):
            ability = named[f"{talent}_{n}"]
            one(cls, ability["ID"], "Unlock", level)
            effects.extend(ability["Components"][0]["StatusEffectsIDs"])
        hook = named[f"{store}_Rings_ItemAdd"]["Components"][0]
        check(str(hook["RunOnlyOnce"]).lower() == "false"
              and str(hook["SucceedOnlyOnce"]).lower() == "true", store + " hook repeat policy")
        script = hook["Script"]
        inventory, loot_id = script["Scripts"][0]["Data"]["Parameters"]
        check(script["Conditional"]["Components"][0]["Data"]["Parameters"] == [inventory]
              and loot_id == named[f"LL_{store}_Rings"]["ID"], store + " hook target")
        items = obj[loot_id]["Components"][0]["Items"]
        check(len(items) == 3 and len(effects) == 6, store + " missing slots")
        for n, item in enumerate(items, 7):
            data = obj[item["ItemID"]]
            check(data["DebugName"] == f"Ring_of_{ring}_{n}" and item["MinCount"] == item["MaxCount"] == 1,
                  store + " loot list")
            gear = next(c for c in data["Components"] if "ItemModsIDs" in c)
            check([vanilla[k]["DebugName"].lower() for k in gear["RestrictedToClassIDs"]] == [cls],
                  store + " ring class")
            mod, = gear["ItemModsIDs"]
            effect, = obj[mod]["Components"][0]["StatusEffectsOnEquipIDs"]
            effects.append(effect)
        for slot, guid in enumerate(effects, 1):
            effect = obj[guid]["Components"][0]
            check(effect["StatusEffectType"] == "SpellCastBonus" and effect["BaseValue"] == 1
                  and effect["ExtraValue"] == slot and vanilla[effect["ClassValueID"]]["DebugName"].lower() == cls,
                  f"{cls} PL{slot} spell bonus")
    return {"esc_spells": spells, "talents": 9, "item_hooks": 3, "ring_bonuses": 9,
            "shadow_grants": len(shadow), "companion_upgrades": len(PET_UPGRADES),
            "new_priest_unlocks": len(PRIEST_UNLOCKS), "umbral_pl1_to_9_grants": len(UMBRAL_GRANTS)}

