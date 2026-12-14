# The New Class Project 2.1.0 restoration report

**Status on 2026-12-14** — private Windows test build. Five archives were verified, including the separate Workshop companion. The manual core, cap and plugin were installed with BepInEx. The old Workshop subscriptions were removed after the initial profile settings failed to persist. Version 2.1.0 adds the [native settings panel](docs/SETTINGS.md) and includes the 2.0.1 proficiency display fix. See [current state](PROJECT_CONTEXT.md) and [isolated tests](docs/evidence/2.1.0/unity.txt). No upload or merge was performed. Interactive acceptance is pending.

## Inputs and baseline

The active repository is [GliOcchi/The-New-Class-Project](https://github.com/GliOcchi/The-New-Class-Project) on local branch `restoration/2.0`, based on 10507e4. The supplied extracted NEW 1.9 and OG 1.61 trees matched all 264 and 231 files in the corresponding installed Workshop folders byte for byte. Both were kept intact. The input audit was used as a regression reference after independent parsing. The visible [NEW Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=2069852198) records the retired proficiency feature, the old icon workaround and prior permission from Armakoir. The [OG page](https://steamcommunity.com/sharedfiles/filedetails/?id=1523301897), its visible change notes and comments describe offscreen passives, previous Pistol Whip issues and unfinished companion work. Access to the full discussion history and all upstream file archives was incomplete. See [class sources and limitations](docs/CLASSES.md). Keep all outputs private pending review of the original agreements.

| Metric | OG | NEW | Manual core | Core plus cap |
|---|---:|---:|---:|---:|
| Bundles | 158 | 117 | 163 | 164 |
| Complete objects | 1,550 | 1,256 | 1,673 | 1,680 |
| Unique object IDs | 1,542 | 1,239 | 1,673 | 1,680 |
| Repeated ID groups | 8 | 17 | 0 | 0 |
| Bundles with dangling openers | 29 | 29 | 0 | 0 |

OG to NEW had 406 removed, 103 added and 229 changed definitions or paths. Of the 406, 403 belonged to proficiencies. The 1,037 dangling unlocks were 1,023 trainable modals, 11 penalty grants and three obsolete Umbral rows. Both targets now resolve every progression GUID. The coverage counts concern identifiers, not interactive success.

## Implementation decisions

- The importer strips only comments and trailing commas outside strings. It accepts exactly an empty final opener after a complete object, preserves all preceding objects and rejects other truncations. It found twelve identical repeated fields and two conflicting DefendedBy values across two friendly self-invisibility attacks. Both now explicitly use None. Eight obsolete DisplayEvenIfCostZero properties were removed. A missing Griefshifter tag was removed from ten advanced forms while retaining the vanilla Spiritshifted keyword.
- Eight repeated proficiency definitions and Slight_Fast were identical. The three z_arma overrides merge by component type. The PL0 Dwarven Defender preview replaces the redundant display-only duplicate. Shadowing Beyond and Enduring Shadows retain Rogue costs and progression plus the newer affliction arrays. Those arrays already contain the grouped effects. The [identity map](GUID_MIGRATION.md) documents two internal collisions and three official conflicts.
- The 2022 Git change ecaa62d put PT_Paladin into the Fighter path. The builder takes the supplied PT_Fighter and restores matching positive prerequisite links directly. It uses the matching Cipher, Druid and Rogue corrections, retaining the original Adept Evasion replacement to avoid stacking. The retired negative Rogue subclass exclusion had no target. The Protective Companion row now satisfies Stalker's Link. Eder regains his conditional pet blessing. The four Maia tables keep their bird and current base unlocks but begin with Accurate Shot because Wounding Shot moved to PL7.
- Every culture exposes 17 distinct choices across 29 total backgrounds. All 11 tables have the same pair of PL5 grants per background. Each grant uses its original background alternatives and excludes previously eligible classes. This avoids collecting the same grant twice in the multiclass creation pass. The overview links now reflect the supplied choices. See [assets](docs/ASSETS.md).
- [Classes](docs/CLASSES.md) and [other mechanics](docs/CLASS_AUDIT.md) cover the 31 spells, nine talents, nine ring bonuses, subclass paths, seven shadow gates, four pet upgrades, and remaining historical notes. Unfinished concepts were kept separate from confirmed defects.
- [Equipment and UI](docs/PROFICIENCIES.md) explains the restored 93 paid abilities, 31 equipment signals, skip selection, the -15 attack filter, the three modal groups and the optional tree plugin. The first native design moved modals to Subclass. It was rejected because the shared table would still push passives aside. The final rows remain General with matching training and display gates.
- A separate Workshop profile avoids the native atlas path exception. Manual installation retains 57 custom ability keys and 10 item keys. Both profiles have the same gameplay IDs, 1,022 English entries, 42 French and 111 Italian translations. Incomplete translations use English fallback.

## Actual engine evidence

Executable product version 5.1.0.266523, Steam build 27162692, Unity 2019.4.41f1. Assembly-CSharp SHA-256 `f2efcf5fb9651fe61eba85aac6304883be064c35bd76bf473cb935745d470a98`. The official exports provide 30,226 unique objects. The combined dependency inventory contains 22,613 GameData edges, eight contextual external IDs and 327 overlaps with official data. Each external ID has a field and justification in tools/validate.py. Two audio list IDs match official usage but playback is unconfirmed. Three are script context IDs. Three store IDs resolve in the official conversations and scenes. The remaining 33 unreferenced ability/effect candidates are listed in reports/orphan-candidates.json. They include inactive previews, unfinished variants and effects with no established consumer.

The independent PowerShell check invoked the game's GameDataBundle.LoadJson on every output. A full reference update outside Unity failed at Animator.StringToHash, so a disposable player used the actual GameDataManager, OverrideGameDataObjects and UpdateAllReferences. With the manual profile it resolved 31,579 objects. The ability plugin registered through BepInEx 5.4.23.6. The test character data exercised untrained, trained and too-early modal states. Each pass tested 1,023 training rows and 1,914 combinations of 29 backgrounds with 66 class selections. Both normal and raised caps passed. No real character was created.

The Unity probe also exercised the plugin's Fit and Restore methods on synthetic grids with actual node components at 12, 20, 21, 31 and 45 columns, with and without the description divider. The narrowest scale was 0.375. The measured bounds and scale restoration passed. The probes did not render a playable window. The disposable player did not initialize Steam and lacked the full graphics asset bundles. Its startup log contains those warnings. The probe wrote PASS before the runner terminated the isolated process on shutdown. This does not establish a clean exit of a full game, Steam behavior or a graphics test.

### Optional cap

The module retains NEW's seven records. Character power uses level minus one and clamps above its 45-entry arrays. Proficiency points use level minus one and return zero after 33. Empower sums the first 33 entries. The base pool indexes the power level directly and clamps at index 17. Spell lookup clamps caster power minus one into the 20 or 23 rows. A missing spell tier returns zero. These rules do not require arrays of equal length.

| Profile and level | XP | PL single / multi | Proficiency points at level | Empower | Total casts per Druid, Priest or Wizard single / multi |
|---|---:|---|---:|---:|---|
| Normal 20 | 190,000 | 9 / 7 | 1 | 3 | 17 / 13 |
| Raised 20 | 190,000 | 10 / 7 | 0 | 3 | 18 / 13 |
| Raised 21 | 210,000 | 11 / 7 | 1 | 3 | 18 / 13 |
| Raised 30 | 435,000 | 15 / 10 | 0 | 3 | 18 / 18 |
| Raised 33 | 528,000 | 17 / 11 | 1 | 3 | 18 / 18 |

The probe used an unrestricted class sample and queried the nine spell levels at the reported PL. Individual subclass restrictions, equipped bonuses and character state still need verification. The installed proficiency routines reuse the current index when computing some cumulative values. Subclass maximums and character retraining need particular attention. The optional cap preserves the original schedule.

## Reproduction

Use Windows, Python 3.11 or later with Pillow and py7zr, PowerShell 7, .NET SDK 8, the .NET Framework x64 compiler and a licensed game installation. Local tests used Python 3.15, Pillow 13.0.0, py7zr 1.1.4 and ILSpyCmd 9.1.0.7988. Keep the extracted references under `../Mods Originais`, or set TNCP_REFERENCES. Set DEADFIRE_DATA to PillarsOfEternityII_Data and DEADFIRE_CS to the private ILSpy single-file decompilation. Default paths match this workstation. Place the official Windows x64 BepInEx 5.4.23.6 distribution in `../inspection/bepinex`. No proprietary source or loader belongs in the release.

Run from this repository in order.

```powershell
python tools/audit.py
python tools/build.py
python tools/validate.py
pwsh -NoProfile -File tools/Test-GameData.ps1
pwsh -NoProfile -File runtime/Build.ps1
pwsh -NoProfile -File runtime/Test-Layout.ps1
pwsh -NoProfile -File tools/Prepare-UnityCheck.ps1
pwsh -NoProfile -File tools/Run-UnityCheck.ps1
python tools/package.py
```

The optional first audit also runs inside the builder. For a new inspection workspace, run `ilspycmd --disable-updatecheck -o ../inspection/source "$env:DEADFIRE_DATA/Managed/Assembly-CSharp.dll"`. Check the pinned game hash before interpreting results. The bootstrap creates a private build/UnityCheck directory with copied game files. Never install its test plugin or redistribute the directory. The runner only starts that marked copy, in batch mode. Preserve any manual CSV results separately before revalidating. Packaging reads the generated validation evidence and verifies the complete extracted file map against staged SHA-256 values. Use a new version and output name for changed builds.

## Local evidence

- `reports/baseline.json`, `og-graph.json`, `new-graph.json`, `changes.json` and `restored-graph.json` record source hashes, inventory changes, references, strings and icons.
- `reports/progression.json`, `orphan-candidates.json`, `validation.json` and `validation.md` record overrides, repeated targets, background pairs, conditional paths and checks.
- `reports/managed.json`, `loader.txt`, `unity.txt` and `layout.json` record parser and probe output. Compact snapshots are under docs/evidence/ by version. The optional `-ReferenceSaves` parameter of Prepare-UnityCheck.ps1 accepts a private backup directory for read-only level checks.
- `reports/archives.json` and `releases/SHA256SUMS.txt` identify the current archives. `reports/modal-tests.csv` is the 93-row combat checklist. The [interactive matrix](TEST_PLAN.md) remains open.
