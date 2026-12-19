"""Build both removable profiles. No files in the installation are edited."""
import shutil
from copy import deepcopy
from uuid import uuid4

from data import BUILD, GAME, NEW, OG, REPORT, ROOT, objects, read, vanilla_data, write_json
from audit import audit
import assets
import classes
import proficiencies
import restore

CORE = "The New Class Project"
WORKSHOP = "Workshop"
VERSION = "2.2.0"
CAP_DATA = "general/tncp_level_33.json"
LEVELS = "general/levelcapraise.gamedatabundle"


def emit(target, bundles, manifest):
    for path, group in bundles.items():
        if not group:
            continue
        # GameDataBundle.LoadJson reads the ID and type before Components.
        normalized = [{field: obj[field] for field in ("$type", "DebugName", "ID", "Components")} for obj in group]
        write_json(target / path, {"GameDataObjects": normalized})
    write_json(target / "manifest.json", manifest)


def build():
    vanilla, exports = vanilla_data()
    og, main = audit(exports)
    restore.consolidate(main, vanilla)
    restore.progression(main, vanilla)
    classes.restore(main, og, vanilla)
    proficiencies.restore(main, og, vanilla)
    restore.narrow_tables(main, vanilla)
    # Deadfire discovers every *.gamedatabundle recursively. The plugin loads
    # the same seven partial overrides explicitly when the setting is on.
    cap = main.pop(LEVELS)
    manifest = read(NEW / "manifest.json")
    manifest.update(ModVersion=VERSION, SupportedGameVersion={"Min": "5.1.0", "Max": "5.1.0"},
                    Url="https://github.com/GliOcchi/The-New-Class-Project",
                    Description={"en": "Expanded classes, backgrounds, spells and proficiencies. The BepInEx plugin adds automatic tree scaling and TNCP Settings, including Level Cap 33."})
    BUILD.mkdir(exist_ok=True)
    # Python 3.13+ private temp ACLs survive rename on Windows and can prevent
    # the player running under another account from reading a staged override.
    stage = BUILD / ("stage-" + uuid4().hex)
    stage.mkdir()
    try:
        for profile in (CORE, WORKSHOP):
            bundles = deepcopy(main)
            target = stage / profile
            assets.restore(bundles, og, vanilla, NEW, OG, target, GAME, workshop=profile == WORKSHOP)
            emit(target, {**bundles, CAP_DATA: cap}, manifest)
            print(profile, sum(bool(g) for g in bundles.values()), "bundles,", sum(map(len, bundles.values())), "objects")
        # Replace only named, generated outputs under this checkout.
        for profile in (CORE, WORKSHOP):
            target = BUILD / profile
            if target.exists():
                if target.resolve() != ROOT / "build" / profile or not (target / "manifest.json").is_file():
                    raise ValueError(f"Unexpected output directory: {target}")
                if not (BUILD / ".tncp-generated").is_file():
                    raise ValueError("Build folder contains unmarked files")
                shutil.rmtree(target)
            (stage / profile).rename(target)
        (BUILD / ".tncp-generated").write_text("Outputs of tools/build.py\n", encoding="utf-8")
    finally:
        if stage.resolve().parent == BUILD.resolve() and stage.name.startswith("stage-"):
            shutil.rmtree(stage)


if __name__ == "__main__":
    build()
