"""Build Deadfire's localized tables and the two native icon atlases."""

from collections import defaultdict
from pathlib import Path
import re
import shutil
import struct
import xml.etree.ElementTree as ET
from zipfile import ZipFile

from PIL import Image


# The table is determined by the component, not by the field name alone.
TABLES = {
    "Affliction": {"abilities": "DisplayName"},
    "AfflictionType": {"afflictions": "DisplayName"},
    "Background": {"gui": "DisplayName DescriptionText", "cyclopedia": "SummaryText"},
    "CastSpeed": {"gui": "DisplayName"},
    "CharacterStats": {"characters": "DisplayName"},
    "CharacterSubClass": {"gui": "DisplayName DescriptionText DescriptionTextTactical", "cyclopedia": "SummaryText"},
    "Culture": {"gui": "DisplayName DescriptionText", "cyclopedia": "SummaryText"},
    "Deity": {"factions": "DisplayName"},
    "GenericAbility": {"abilities": "DisplayName Description DescriptionTactical"},
    "Item": {"items": "DisplayName DescriptionText DescriptionTextTactical"},
    "ItemMod": {"itemmods": "DisplayName"},
    "Keyword": {"gui": "GuiDisplayString OverridePluralEffect", "abilities": "AbilitiesDisplayString Description"},
    "ModalGroup": {"gui": "DisplayName"},
    "PaladinOrder": {"factions": "DisplayName"},
    "Recipe": {"recipes": "DisplayName"},
    "RecipeCategory": {"recipes": "DisplayName"},
    "StatusEffect": {"statuseffects": "OverrideDescriptionString OverrideDescriptionStringTactical"},
}
NESTED = {
    "GenericAbility": {"UpgradeDescriptions": ("abilities", "String StringTactical")},
    "AttackSummon": {"SummonDisplayStrings": ("characters", "String")},
    "ClassProgressionTable": {
        "CategoryNames": ("gui", "DisplayName"),
        "AbilityPointUnlocks": ("gui", "UnlockDescription"),
    },
}
TACTICAL = {"GenericAbility": "Description", "CharacterSubClass": "DescriptionText",
            "Item": "DescriptionText", "StatusEffect": "OverrideDescriptionString"}
LINK = re.compile(r'gamedata://([^"\s<>]+)', re.I)
MODAL = re.compile(r"Proficiency_(.*)_PL([236])$")
SPRITE_CLASSES = {"GenericAbility", "Affliction", "AfflictionType", "Keyword", "StatusEffect"}

# Each upgrade has its own effect list. Leave timing and scaled amounts to the
# game's stat block so descriptions work in both combat modes.
BERSERKER = ("Gain Tenacious and Hardy, attack faster and convert 30% of melee weapon Hits to Crits. "
             "Deflection decreases by 10.")
BARBARIAN = {
    "Berserker_Frenzy": (406000615, BERSERKER + " You become Confused and take periodic Raw damage."),
    "Berserker_Rage": (406000616, BERSERKER + " You become Confused. Rage removes Frenzy's Raw damage."),
    "Berserker_Fury": (406000617, BERSERKER + " Fury also removes the Confused penalty."),
    "Rams_Sprint": (406000513, "Charge an enemy and pull nearby foes toward you on impact."),
    "Lions_Sprint": (406000618, "Charge an enemy, pulling nearby foes toward you and knocking them Prone. "
                     "Gain +15 Accuracy on your next attack."),
    "Enduring_Frenzy": (406000619, "Frenzy lasts 10% longer."),
    "DrunkenBrute_Staggering_Passive": (406000620, "Your unsteady footing slows movement and attacks."),
    "DrunkenBrute_OccasionalVomiting_Passive": (406000621, "A critical hit makes you vomit at the attacker, "
                                                "inflicting Distracted and leaving a slippery pool."),
    "Brutal_Burp": (406000622, "Sicken enemies in a cone in front of you."),
    "Monstrous_Belch": (406000623, "Sicken and Stun enemies in a cone in front of you."),
    "DrunkenBrute_MoreGrog_Throw": (406000624, "Throw a bottle for Crush damage. Shards deal Pierce or "
                                   "Slash damage to nearby enemies."),
    "Accurate_Carnage": (941, "Gain +10 Accuracy with Carnage."),
    "Extended_Carnage": (406000625, "Increase the area of effect of Carnage by 30%."),
    "Brutal_Carnage": (406000626, "Increase the damage dealt by Carnage by 20%."),
}


def components(bundles):
    for objects in bundles.values():
        for obj in objects:
            for component in obj.get("Components", ()):
                kind = component["$type"].split(",")[0].split(".")[-1].removesuffix("Component")
                yield obj, component, kind


def read_table(xml, table):
    if xml.tag != "StringTableFile" or xml.findtext("Name", "").replace("/", "\\").lower() != "game\\" + table:
        raise ValueError(f"Invalid game table {table}")
    rows = {}
    for entry in xml.find("Entries"):
        key = int(entry.findtext("ID"))
        if key in rows:
            raise ValueError(f"Duplicate string {table}/{key}")
        rows[key] = (entry.findtext("DefaultText", ""), entry.findtext("FemaleText", ""))
    return rows


def english(root):
    return {file.stem: read_table(ET.parse(file).getroot(), file.stem)
            for file in sorted(root.glob("localized/en/text/game/*.stringtable")) if file.stem in TABLE_NAMES}


TABLE_NAMES = {table for targets in TABLES.values() for table in targets}


def write_table(output, language, table, rows):
    path = output / "localized" / language / "text/game" / (table + ".stringtable")
    path.parent.mkdir(exist_ok=True, parents=True)
    xml = ET.Element("StringTableFile")
    ET.SubElement(xml, "Name").text = "game\\" + table
    entries = ET.SubElement(xml, "Entries")
    for number, (text, female) in sorted(rows.items()):
        entry = ET.SubElement(entries, "Entry")
        ET.SubElement(entry, "ID").text = str(number)
        ET.SubElement(entry, "DefaultText").text = text
        ET.SubElement(entry, "FemaleText").text = female
    ET.indent(xml)
    ET.ElementTree(xml).write(path, encoding="utf-8", xml_declaration=True)


def translations(archive, og, tables):
    # Legacy spell packs use 5000..5048. Compare their source text to v4
    # before remapping. Storm Surge (5010) became Arc of Lightning (8010).
    # The Italian Ondra lists skip PL7 and the Channeler bonus describes an
    # older version. French already has the correct nine Ondra spells.
    priest_lists = {("abilities", 15604), ("gui", 15601), ("abilities", 16391),
                    ("gui", 16391), ("abilities", 16506), ("gui", 16501)}
    excluded = {("abilities", 15604), ("gui", 15601), ("abilities", 18003)}
    with ZipFile(archive) as z:
        for filename in sorted(z.namelist()):
            if not filename.endswith(".stringtable"):
                continue
            lang, table = filename.split("/")[0], Path(filename).stem
            source = read_table(ET.fromstring(z.read(filename)), table)
            translated = {}
            if lang not in {"fr", "it"}:
                continue
            for old_key, pair in source.items():
                legacy_spell = table == "abilities" and 5000 <= old_key <= 5048
                key = old_key + 3000 if legacy_spell else old_key
                og_key = old_key + 4100000 if legacy_spell else old_key
                if (lang == "it" and (table, key) in excluded) or key not in tables[table] or og_key not in og[table]:
                    continue
                before = og[table][og_key][0].strip()
                after = tables[table][key][0].strip()
                if (table, key) in priest_lists:
                    if re.findall(r"^\s*(\d)\.", pair[0], re.M) != list("123456789"):
                        continue
                elif before != after:
                    continue
                if not pair[0].strip() or pair[0].strip() == after:
                    continue
                if sorted(LINK.findall(pair[0])) != sorted(LINK.findall(after)):
                    continue
                if key in translated:
                    raise ValueError(f"Duplicate translated string {lang}/{table}/{key}")
                translated[key] = pair
            if translated:
                # StringTableManager falls back at the file level, not per ID.
                yield lang, table, tables[table] | translated


def update_text(bundles, vanilla, tables, og, base):
    abilities = tables["abilities"]
    gui = tables["gui"]
    # These seven descriptions are identical to the installed English text.
    # Keeping them would replace translated base-game culture introductions.
    for number in (507, 508, 509, 510, 511, 513, 514):
        if gui[number][0].strip() == base["gui"][number][0].strip():
            del gui[number]

    abilities[406000580] = (
        "Train the following modal abilities separately at Power Levels 2, 3 and 6. "
        "Activate one modal per group at a time.\n\n"
        "<b>By default, attacking without the matching proficiency incurs -15 Accuracy.</b>", "")
    abilities[406000587] = ("Forgo this proficiency point without learning a weapon proficiency.", "")
    abilities[2192] = ("<b>Bonus</b>\nFrenzy grants Tenacious and Hardy and converts 30% of melee weapon "
                       "Hits to Crits.\n\n<b>Penalty</b>\nFrenzy inflicts Confused and periodic Raw damage. "
                       "Berserker Rage removes the Raw damage. Berserker Fury also removes Confused.", "")
    gui[35017] = (gui[35014][0].replace("Recovery decreases", "Initiative decreases")
                  .replace("Recovery is slower", "Initiative is penalized"), "")
    # Match the PL0 Drunken Brute grant instead of linking to vanilla grog.
    gui[406002461] = (gui[406002461][0].replace("bdcecd8b-25b1-4045-a9c2-21571dd8f858",
                                              "03eeea9b-6414-405e-84e9-6a4e5b9c089c"), gui[406002461][1])
    for number, weapon in ((35210, "arquebus"), (35211, "pistol")):
        offhand = " An off-hand ranged weapon prevents activation." if weapon == "pistol" else ""
        tables["statuseffects"][number] = (
            f"In combat, use your main-hand {weapon} as a melee weapon that deals Crush damage.{offhand} "
            "Dismiss other summoned weapons first. Turn off Pistol Whip before switching weapons.\n\n"
            "The Pistol Whip Keyword selects the matching quality or unique version. Without it, "
            "the basic version appears. Check Enchanting for a repair option on supported unique weapons.", "")
    gui[35006] = ("This unfinished subclass is unavailable during character creation.", "")
    tables["cyclopedia"][35103] = ("Cutpurse is an unfinished rogue subclass.", "")
    tables["cyclopedia"][35105] = ("An Agent relies on impersonation and gives up Backstab.", "")
    for group, number in zip(("Primary", "Secondary", "Ranged"), (406000596, 406000597, 406000598)):
        abilities[number] = (f"<i>Only one {group} weapon modal can be active at a time.</i>", "")

    # Replace obsolete vanilla modal descriptions with links to the actual
    # restored abilities. No string from an older spell pack is imported here.
    modals = defaultdict(dict)
    previews, backgrounds, cultures = {}, {}, {}
    for obj, component, kind in components(bundles):
        name = obj["DebugName"]
        native = vanilla.get(obj["ID"].lower(), {})
        source = next((c for c in native.get("Components", ()) if c["$type"] == component["$type"]), {})
        if kind in TACTICAL:
            field = TACTICAL[kind]
            if not source or (field in component and component[field] != source.get(field)):
                # A new int defaults to zero, a valid tactical string index.
                # -1 tells GetFullDescription to use the normal description.
                component.setdefault(field + "Tactical", -1)
        if kind == "Background":
            backgrounds[obj["ID"]] = (name, component)
        elif kind == "Culture":
            cultures[name] = component
        elif kind == "AfflictionType" and name == "AFType_Marked_for_Death":
            component["DisplayName"] = 35303
        elif kind == "CharacterSubClass" and name == "Rogue_Streetfighter":
            component["DescriptionTextTactical"] = 35017
        elif kind == "AttackSummon":
            # SummonDisplayStrings looks in characters, not abilities.
            if name == "Summon_DuskStalker_Shadow_Companion":
                component["SummonDisplayStrings"][0]["String"] = 406003416
            elif name == "C_Ghost_Companion_Bird_Summon":
                component["SummonDisplayStrings"][0]["String"] = 1316  # Hawk
        elif kind == "GenericAbility":
            if name == "Unproficient_Weapon":
                component["Description"] = 406000627
                abilities[406000627] = ("By default, attacking without the matching proficiency incurs -15 Accuracy.", "")
            if name == "Paladin_Inquisitor":
                component.update(DisplayName=22760000, Description=37380000,
                                 UpgradeDescriptions=[{"String": 22770000}])
            if name in BARBARIAN:
                number, text = BARBARIAN[name]
                component["Description"] = number
                abilities[number] = (text, "")
            # Arrays replace their vanilla counterparts wholesale. Keep the
            # matching initiative-aware text for Crushing Blow and five schools.
            tactical = {e["String"]: e.get("StringTactical", -1)
                        for e in source.get("UpgradeDescriptions", ())}
            for upgrade in component.get("UpgradeDescriptions", []):
                upgrade.setdefault("StringTactical", tactical.get(upgrade["String"], -1))
            if match := MODAL.fullmatch(name):
                key = match[1].replace(" ", "").lower()
                modals[key][int(match[2])] = (obj, component)
            if name.startswith(("CulturePassives_", "BackgroundPassives_")):
                previews[name] = (obj, component)

    # Both old English Ondra lists describe a previous version. Build the order
    # from AutoGrant rows rather than relying on outdated progression notes.
    objects = {o["ID"]: o for group in bundles.values() for o in group}
    priests = {o["ID"]: o["DebugName"].split("_")[1] for o in objects.values()
               if o["DebugName"] in {"Priest_Ondra", "Priest_Abydon", "Priest_Hylea"}}
    grants = defaultdict(dict)
    for obj, component, kind in components(bundles):
        if obj["DebugName"] != "PT_Priest" or kind != "BaseProgressionTable":
            continue
        for row in component["AbilityUnlocks"]:
            pre = row["Prerequisites"]
            level = pre["PowerLevelRequirement"]["MinimumPowerLevel"]
            if row["UnlockStyle"] != "AutoGrant" or not level:
                continue
            for call in pre["Conditional"]["Components"]:
                rule = call.get("Data", {})
                if call.get("Not") or rule.get("FullName") != "Boolean ProgressionTableIsSubclass(Guid)":
                    continue
                priest = priests.get(rule["Parameters"][0])
                if not priest:
                    continue
                guid = row["AddAbilityID"]
                spell = objects.get(guid, vanilla.get(guid))
                title = next(c["DisplayName"] for c in spell["Components"] if "DisplayName" in c)
                if level in grants[priest]:
                    raise ValueError(f"Multiple {priest} grants at PL{level}")
                grants[priest][level] = abilities.get(title, base["abilities"].get(title))[0].strip()
    for priest, number, gui_id in (("Ondra", 15604, 15601), ("Abydon", 16391, 16391), ("Hylea", 16506, 16501)):
        lines = [f"{level}. {grants[priest][level]}" for level in range(1, 10)]
        abilities[number] = gui[gui_id] = (
            f"Priests of {priest} learn one spell automatically at each Power Level.\n" + "\n".join(lines), "")

    for obj, component, kind in components(bundles):
        name = obj["DebugName"]
        if kind != "GenericAbility" or not name.startswith("WeaponProficiency_") or not component.get("UpgradeDescriptions"):
            continue
        original = vanilla[obj["ID"].lower()]
        title = next(c["DisplayName"] for c in original["Components"] if "DisplayName" in c)
        abilities[title] = og["abilities"][title]
        category = name.removeprefix("WeaponProficiency_").lower()
        links = []
        for level in (2, 3, 6):
            modal, data = modals[category][level]
            label = abilities[data["DisplayName"]][0].strip()
            links.append(f'<link="gamedata://{modal["ID"]}">Power Level {level} - {label}</link>')
            # Repeated names such as Savage Strikes are intentional. The tooltip
            # identifies the equipment, while stat blocks supply current values.
            description_id = 406200000 + title * 10 + level
            if description_id in abilities or description_id in base["abilities"]:
                raise ValueError(f"New modal description collision {description_id}")
            group_note = abilities[data["Description"]][0]
            if label == "Pistol Whip":
                group_note = ("Use the main-hand weapon in melee during combat. Turn off Pistol Whip before "
                              "switching weapons. Dismiss other summoned weapons first.\n" + group_note)
                if category == "pistol":
                    group_note = "Requires an empty off hand or a melee off-hand weapon.\n" + group_note
            abilities[description_id] = (f'Requires {abilities[title][0].strip()}.\n{group_note}', "")
            data["Description"] = description_id
        upgrade_id = component["UpgradeDescriptions"][0]["String"]
        abilities[upgrade_id] = ("\n".join(links), "")

    # Preview links point to the preview abilities, not the background objects.
    for name, c in backgrounds.values():
        _, preview = previews["BackgroundPassives_" + name]
        label = gui.get(c["DisplayName"], base["gui"].get(c["DisplayName"]))[0].strip()
        abilities[preview["DisplayName"]] = (f"Background: {label}", "")
        number = preview["Description"]
        old = abilities[number][0]
        links = old[old.index("<link="):].strip()
        abilities[number] = ("By default, this background grants both passives at Power Level 5. "
                             "With Background Bonus Passives off, each costs an ability point.\n\n" + links, "")
        gui_id = c["DescriptionText"]
        gui[gui_id] = (gui[gui_id][0].replace("This character background autogrants these passives:",
                                              "By default, this background grants both passives at Power Level 5."), "")
    aliases = {"DeadfireArchipelago": "Deadfire", "IxamitlPlains": "Ixamitl",
               "TheLivingLands": "LivingLands", "TheWhiteThatWends": "WhiteThatWends"}
    for name, c in cultures.items():
        _, preview = previews["CulturePassives_" + aliases.get(name, name)]
        links = []
        for guid in c["CharacterCreationBackgroundsIDs"]:
            entry, data = previews["BackgroundPassives_" + backgrounds[guid][0]]
            label = abilities[data["DisplayName"]][0].removeprefix("Background: ")
            links.append(f'<link="gamedata://{entry["ID"]}">{label}</link>')
        abilities[preview["Description"]] = (
            "Choose a background to preview its two Power Level 5 passives.\n\n" + "\n".join(links), "")


# Workshop's fixed atlas path is too short for TryLoadDynamicAtlas on typical
# Steam layouts. These are existing SpellAbilityIcons entries in sharedassets2.
WORKSHOP_ABILITIES = {
    "blister_bomb_s": "ability_passive_corrode", "cinder_bomb_s": "fireball",
    "concussion_bomb_s": "thunder_rolled", "flash_bomb_s": "stun",
    "frost_bomb_s": "blast_of_frost", "gunpowder_bomb_s": "smoke_bomb",
    "immolator_s": "pillar_of_holy_fire", "implosion_charge_s": "wave_of_force",
    "lightning_bomb_s": "chain_lightning", "dwarvendef": "defender_stance",
    "class_barb_belch": "echoing_shout", "class_barb_blue": "spirit_frenzy",
    "class_barb_drunkenbrute": "brute_force", "class_barb_throwngrog": "darts_poison",
    "subclass_griefshifter": "flesh_communion", "formofumbral": "shadowing_beyond",
    "silvermaceofthemysticknights": "weaponmodal_mace", "sol_charge": "exalted_charge",
    "splinters_of_the_godhammer": "the_shield_cracks", "sprites_of_sunlight": "sunbeam",
    "summonshadows": "summon_phantom", "umbralblade": "weaponmodal_sword",
    "umbralpitfall": "sawblade_trap", "umbralshadowwalk": "shadow_step",
    "umbralstrike": "dance_of_shadows",
}
WORKSHOP_ITEMS = {
    "silvermaceofthemysticknights_s": "weapons/mace/mace_s",
    "splinter_of_the_godhammer_s": "weapons/spear/spear_s",
    "splinter_of_the_godhammer_shield_s": "weapons/shield_large/shield_large_s",
    "heartofresentment_s": "weapons/sceptre/sceptre_s",
    "torndress_s": "armor/cloth/robe_armor_ragged_s",
}


def rectangles(path):
    result = {}
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        if not line:
            continue
        name, coords = line.split("=")
        key = name.strip().lower()
        if not key or key in result:
            raise ValueError(f"Empty or duplicate atlas key {key!r} in {path.name}")
        # Match the engine's single-space splitter. Extra spaces are significant.
        x, y, w, h = map(int, coords.strip().split(" "))
        result[key] = (x, y, w, h)
    return result


def restore(bundles, og, vanilla, new_root, og_root, output, game_data_root, workshop=False):
    tables = english(new_root)
    original = english(og_root)
    update_text(bundles, vanilla, tables, original, english(game_data_root / "exported"))
    for table, rows in tables.items():
        write_table(output, "en", table, rows)
    for lang, table, rows in translations(new_root / "localized/localized.zip", original, tables):
        write_table(output, lang, table, rows)

    sources = {}
    for path in sorted((new_root / "gui/icons").rglob("*.png")):
        key = path.stem.lower()
        if key in sources and path.read_bytes() != sources[key].read_bytes():
            raise ValueError(f"Inconsistent copies of sprite {key}")
        if key not in sources or "for_ability_atlas" not in path.parts:
            sources[key] = path
    paths = {}
    for atlas in ("SpellAbilityIcons", "ItemIcons"):
        config = new_root / "atlases" / (atlas + ".txt")
        lines = []
        for key, rect in rectangles(config).items():
            src = sources[key]
            folder = src.parent.relative_to(new_root).as_posix().lower()
            if folder.endswith("/for_ability_atlas"):
                folder = "gui/icons/abilities/" + ("talents" if key.endswith("_blue_s") else "passives")
            target = f"{folder}/ncp2_{key}.png"
            paths[key] = target
            if not workshop or (atlas == "ItemIcons" and key.endswith("_l")):
                (output / target).parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(src, output / target)
            lines.append(f"ncp2_{key} = " + " ".join(map(str, rect)))
        if not workshop:
            (output / "atlases").mkdir(exist_ok=True)
            shutil.copyfile(config.with_suffix(".png"), output / "atlases" / (atlas + ".png"))
            (output / "atlases" / config.name).write_text("\n".join(lines) + "\n", encoding="ascii")

    for obj, c, kind in components(bundles):
        if kind == "GenericAbility":
            key = Path(c.get("Icon", "")).stem.lower()
            # The supplied soul essence icon belongs to ItemIcons. The culture
            # textures belong to the game systems UI, not SpellAbilityIcons.
            if key == "unstable_soul_essence_s":
                c["Icon"] = "gui/icons/abilities/cipher/soul_shock.png"
            elif key == "culture_aedyr_l":
                c["Icon"] = "gui/icons/abilities/talents/ability_passive_utility.png"
            elif match := MODAL.fullmatch(obj["DebugName"]):
                if not workshop:
                    category = match[1].lower().replace(" ", "").replace("sceptre", "scepter")
                    c["Icon"] = paths[category + "_blue_s"]
            elif key in paths:
                if not workshop:
                    c["Icon"] = paths[key]
                elif key.endswith("_blue_s"):
                    original = vanilla[obj["ID"].lower()]
                    c["Icon"] = next(entry["Icon"] for entry in original["Components"] if entry.get("Icon"))
                else:
                    c["Icon"] = WORKSHOP_ABILITIES[key] + ".png"
        elif kind == "Item":
            for field in ("IconTextureSmall", "IconTextureLarge"):
                key = Path(c.get(field, "")).stem.lower()
                if key in paths:
                    if workshop and field == "IconTextureSmall":
                        c[field] = "gui/icons/items/" + WORKSHOP_ITEMS[key] + ".png"
                    else:
                        c[field] = paths[key]


def native_sprites(data, anchor):
    """Read the installed NGUI sprite-name array without exporting textures."""
    # UIAtlas.Sprite serializes a padded UTF-8 name, two Rects, a padded bool
    # and four padding floats. Verify the list header instead of trusting a
    # substring hit in an arbitrary texture, a path or a different atlas.
    def sprite(pos):
        length, = struct.unpack_from("<I", data, pos)
        if 0 < length <= 160:
            name = data[pos + 4:pos + 4 + length].decode("ascii", "replace")
            if name.isprintable():
                return name, pos + 4 + ((length + 3) & ~3) + 52
        return None

    start = data.index(anchor) - 4
    while True:
        previous = next((p for p in range(start - 216, start - 52, 4)
                         if (entry := sprite(p)) and entry[1] == start), None)
        if previous is None:
            break
        start = previous
    count, = struct.unpack_from("<I", data, start - 4)
    keys = []
    while row := sprite(start):
        name, start = row
        keys.append(name.lower())
    if count != len(keys) or anchor.decode().lower() not in keys:
        raise ValueError(f"Cannot identify the current native atlas for {anchor!r}")
    return set(keys)


def validate_atlases(output, game_data_root, workshop, report):
    fatal = report["errors"]
    native = (game_data_root / "sharedassets2.assets").read_bytes()
    keys = {}
    files = list((output / "gui").rglob("*.png"))
    loose = {p.stem.lower(): p for p in files}
    if len(loose) != len(files):
        fatal.append("Duplicate loose sprite names")
    for file in loose.values():
        with Image.open(file) as picture:
            picture.verify()
    for atlas, anchor, expected in (("SpellAbilityIcons", b"WeaponModal_Pistol", 57),
                                    ("ItemIcons", b"Blister_Bomb_S", 10)):
        names = native_sprites(native, anchor)
        keys[atlas] = names
        counts = report["atlases"][atlas] = {"native_keys": len(names), "custom_keys": 0}
        txt = output / "atlases" / (atlas + ".txt")
        if workshop:
            if txt.exists() or txt.with_suffix(".png").exists():
                fatal.append(f"Unsafe Workshop atlas {atlas}")
            continue
        coords = rectangles(txt)
        counts.update(custom_keys=len(coords), transparent_sprites=0)
        if len(coords) != expected or names.intersection(coords):
            fatal.append(f"{atlas} has missing sprites or overlaps native names")
        names.update(coords)
        with Image.open(txt.with_suffix(".png")) as picture:
            counts["dimensions"] = list(picture.size)
            if picture.mode != "RGBA":
                fatal.append(f"{atlas} is not RGBA")
                continue
            boxes = []
            for name, (x, y, w, h) in coords.items():
                if not name.startswith("ncp2_") or name not in loose:
                    fatal.append(f"Missing custom sprite source {name}")
                    continue
                if min(x, y) < 0 or min(w, h) < 1 or x + w > picture.width or y + h > picture.height:
                    fatal.append(f"Invalid atlas bounds for {name}")
                    continue
                if any(x < r and y < b and x + w > l and y + h > t for l, t, r, b in boxes):
                    fatal.append(f"Overlapping sprite {name}")
                box = x, y, x + w, y + h
                boxes.append(box)
                region = picture.crop(box)
                lo, hi = region.getchannel("A").getextrema()
                if hi == 0:
                    fatal.append(f"Invisible sprite {name}")
                if lo < 255:
                    counts["transparent_sprites"] += 1
                with Image.open(loose[name]) as source:
                    if source.size != (w, h) or region.tobytes() != source.convert("RGBA").tobytes():
                        fatal.append(f"{name} does not match its atlas rectangle")
    return keys


def string_references(kind, c):
    for table, fields in TABLES.get(kind, {}).items():
        for field in fields.split():
            if field in c:
                yield table, int(c[field]), field
    for name, (table, fields) in NESTED.get(kind, {}).items():
        for entry in c.get(name, []):
            for field in fields.split():
                if field in entry:
                    yield table, int(entry[field]), name + "." + field


def validate(bundles, vanilla, output, game_data_root, workshop=False):
    report = {"errors": [], "warnings": [], "atlases": {}, "strings": {}, "translations": {},
              "vanilla_overrides": {}, "string_references": [], "links": [], "icon_references": []}
    fatal = report["errors"]
    try:
        sprites = validate_atlases(output, game_data_root, workshop, report)
        base = defaultdict(dict)
        for folder in sorted(game_data_root.glob("*exported")):
            for table, rows in english(folder).items():
                base[table].update(rows)
        eng = english(output)
        if set(eng) != TABLE_NAMES:
            fatal.append("Incomplete English stringtable set")
        valid_ids = set(vanilla) | {o["ID"].lower() for objects in bundles.values() for o in objects}
        for path in sorted(output.rglob("*.stringtable")):
            lang, table = path.parents[2].name, path.stem
            rows = read_table(ET.parse(path).getroot(), table)
            if rows.keys() != eng[table].keys():
                fatal.append(f"Incomplete translated table {lang}/{table}")
            if lang == "en":
                report["strings"][table] = len(rows)
                report["vanilla_overrides"][table] = sorted(base[table].keys() & rows.keys())
            else:
                report["translations"].setdefault(lang, {})[table] = sum(
                    pair != eng[table].get(k) for k, pair in rows.items())
            for key, texts in rows.items():
                for text in texts:
                    for tag in ("b", "i", "link"):
                        if text.count("<" + tag + ("=" if tag == "link" else ">")) != text.count(f"</{tag}>"):
                            fatal.append(f"Unbalanced {tag} markup in {lang}/{table}/{key}")
                    for guid in LINK.findall(text):
                        if guid.lower() not in valid_ids:
                            fatal.append(f"Unresolved {lang}/{table}/{key} link to {guid}")
                        if lang == "en":
                            report["links"].append([table, key, guid])

        textures = {c[k] for obj in vanilla.values() for c in obj["Components"]
                    for k in ("Icon", "IconTextureLarge") if c.get(k)}
        files = {p.relative_to(output).as_posix() for p in (output / "gui").rglob("*.png")}
        modal_ids, linked = {}, {}
        for obj, c, kind in components(bundles):
            name = obj["DebugName"]
            guid = obj["ID"].lower()
            for table, key, field in string_references(kind, c):
                if key == -1:
                    continue
                report["string_references"].append([guid, field, table, key])
                entry = eng[table].get(key, base[table].get(key))
                if entry is None or not entry[0].strip() or "TBD" in entry[0] or entry[0].strip() == "Testing":
                    fatal.append(f"{name}.{field} has no usable {table} string {key}")
            if kind in TACTICAL and guid not in vanilla and TACTICAL[kind] + "Tactical" not in c:
                fatal.append(f"Missing tactical text fallback on {name}")
            if kind == "GenericAbility":
                if any("StringTactical" not in e for e in c.get("UpgradeDescriptions", [])):
                    fatal.append(f"Missing tactical upgrade fallback on {name}")
                if match := MODAL.fullmatch(name):
                    category = match[1].lower().replace(" ", "")
                    modal_ids[guid] = (category, int(match[2]))
                    expected = "ncp2_" + category.replace("sceptre", "scepter") + "_blue_s"
                    if not workshop and Path(c.get("Icon", "")).stem != expected:
                        fatal.append(f"Missing or incorrect custom proficiency icon on {name}")
                if name.startswith("WeaponProficiency_") and c.get("UpgradeDescriptions"):
                    key = c["UpgradeDescriptions"][0]["String"]
                    refs = LINK.findall(eng["abilities"][key][0])
                    if len(refs) != 3 or len(set(refs)) != 3:
                        fatal.append(f"Expected three linked modals for {name}")
                    category = name.removeprefix("WeaponProficiency_").lower()
                    for ref, level in zip(refs, (2, 3, 6)):
                        linked[ref] = (category, level)
                if name == "Pitfall_Umbral_Knight" and not workshop:
                    if c["Icon"] != "gui/icons/abilities/paladin/ncp2_umbralpitfall.png":
                        fatal.append("Incorrect Umbral Pitfall icon path")
                if name in BARBARIAN and c["Description"] != BARBARIAN[name][0]:
                    fatal.append(f"Stale Barbarian description on {name}")
            fields = ("IconTextureSmall", "IconTextureLarge") if kind == "Item" else ("Icon",)
            for field in fields:
                path = c.get(field)
                if not path:
                    continue
                report["icon_references"].append([guid, field, path])
                sprite = Path(path).stem.lower()
                if sprite.startswith("ncp2_") and path not in files:
                    fatal.append(f"Invalid case or missing loose file {path}")
                if kind in SPRITE_CLASSES or field == "IconTextureSmall":
                    atlas = "ItemIcons" if field == "IconTextureSmall" else "SpellAbilityIcons"
                    if sprite not in sprites[atlas]:
                        fatal.append(f"{name} requires missing {atlas} sprite {sprite}")
                elif path not in textures and path not in files:
                    fatal.append(f"{name} requires unknown texture {path}")
        if len(modal_ids) != 93 or linked != modal_ids:
            fatal.append("Expected all 93 proficiency links to match the equipment and Power Level")
    except (ET.ParseError, KeyError, ValueError, OSError, struct.error) as exc:
        fatal.append(f"Invalid asset or localization file: {exc}")
    return report
