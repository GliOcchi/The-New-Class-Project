"""Create only reviewed runtime payloads. Reopen each archive and verify every file."""
from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory
from uuid import uuid4

from data import BUILD, REPORT, ROOT, read, write_json
from build import CORE, WORKSHOP, CAP
from validate import check, validate
import py7zr

RELEASE = ROOT / "releases"
PLUGIN = Path("BepInEx/plugins/TNCP.AbilityTree/TNCP.AbilityTree.dll")


def digest(file):
    return sha256(file.read_bytes()).hexdigest()


def profile(folder):
    result = {}
    destination = CAP if folder == CAP else CORE
    root = BUILD / folder
    for path in sorted(root.rglob("*")):
        if not path.is_file():
            continue
        relative = path.relative_to(root)
        key = relative.as_posix()
        allowed = (path.suffix == ".gamedatabundle" or key == "manifest.json"
                   or key.startswith("localized/") and path.suffix == ".stringtable"
                   or key.startswith("gui/icons/") and path.suffix == ".png"
                   or key in {"atlases/ItemIcons.txt", "atlases/ItemIcons.png",
                              "atlases/SpellAbilityIcons.txt", "atlases/SpellAbilityIcons.png"})
        check(allowed and path.resolve().is_relative_to(root.resolve()), f"Unexpected payload {key}")
        result[f"{destination}/{key}"] = path
    return result


def package():
    stats = validate()
    parser = read(REPORT / "managed.json")
    check(not parser["Errors"] and parser["AssemblySHA256"].lower() == stats["assembly_sha256"],
          "Repeat Test-GameData.ps1 on this game")
    dll = BUILD/"runtime"/PLUGIN
    check(digest(dll) == read(REPORT/"layout.json")["PluginSHA256"].lower(), "Repeat runtime/Test-Layout.ps1")
    evidence = (REPORT/"unity.txt").read_text("utf-8").strip()
    check(evidence.endswith("PASS") and evidence.count("Settings mode ") == 4
          and "Native Options fixture" in evidence and digest(dll) in evidence, "Repeat isolated Unity check")
    # The companion installs beside the executable. Workshop owns the core
    # separately, and the official BepInEx distribution remains a prerequisite.
    cap = profile(CAP)
    companion = {f"PillarsOfEternityII_Data/override/{name}": path for name,path in cap.items()}
    companion[PLUGIN.as_posix()] = dll
    manifests = {
        "Manual": profile(CORE), "Workshop-Staging":profile(WORKSHOP),
        "Level-Cap-33":cap, "Settings-and-Ability-Tree":{PLUGIN.as_posix():dll},
        "Workshop-Companion":companion}
    RELEASE.mkdir(exist_ok=True)
    report = {}
    for label, files in manifests.items():
        version = "2.0.0" if label == "Level-Cap-33" else "2.1.0"
        filename = RELEASE / f"TNCP-{version}-{label}.7z"
        stage = RELEASE / (uuid4().hex + ".7z")
        expected = {name:digest(path) for name,path in files.items()}
        with py7zr.SevenZipFile(stage, mode="x") as archive:
            for name, path in files.items():
                archive.write(path, arcname=name)
        with TemporaryDirectory(dir=BUILD) as temp:
            with py7zr.SevenZipFile(stage) as archive:
                check(sorted(archive.getnames()) == sorted(expected), "Unexpected paths in archive")
                archive.extractall(path=temp)
            got = {f.relative_to(temp).as_posix():digest(f) for f in Path(temp).rglob("*") if f.is_file()}
            check(expected == got, "Archive round-trip differs")
        if filename.exists():
            previous = read(REPORT/"archives.json")[filename.name]
            check(previous["sha256"] == digest(filename), "Release modified outside packaging")
            if expected == previous["files"]:
                stage.unlink()
            else:
                raise ValueError(f"New payload needs a new release name. Verified candidate at {stage}")
        else:
            stage.rename(filename)
        report[filename.name] = {"sha256":digest(filename), "bytes":filename.stat().st_size, "files":expected}
        print(filename.name, len(expected), "files verified")
    write_json(REPORT/"archives.json", report)
    (RELEASE/"SHA256SUMS.txt").write_text("".join(d["sha256"]+"  "+name+"\n" for name,d in report.items()),
                                          encoding="ascii")


if __name__ == "__main__":
    package()
