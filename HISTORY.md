# Restoration history

## 2026-12-14
- Inspected the extracted originals, preliminary audit, original README and Notes, Workshop locations and the public repository. Branch restoration/2.0 starts at 10507e4. Commit ecaa62d reports prerequisite changes for Cipher, Druid, Fighter and Rogue. Reconcile those against NEW in the build instead of silently changing the baseline.
- Keep generated overrides separate from the legacy input so recovery and validation remain repeatable.

## 2026-12-14 — restoration and private verification

- Verified that the supplied directories are byte-identical to both local Workshop copies. Reproduced the audit counts and 29 empty openers per source. Duplicate-key inspection isolated two conflicting friendly self-attack defenses. The build resolves them to None and rejects unreviewed conflicts.
- Semantic comparison showed that upstream ecaa62d put a Paladin table into the Fighter file. Retained the NEW Fighter identity and incorporated verified upgrade links. Found extra official collisions affecting Ondra, Luna and Smoke Cloud, plus an invalid Ranger unlock. The persistent identity map records the redirects. The installed official data confirmed the 11 class point headers are identical, so the new overrides omit them.
- Inspection of the level2 tree hierarchy disproved the proposed Subclass workaround. That column comes before Passive as well. Kept General costs and implemented a removable layout plugin. Inspection also found unsafe substring arithmetic in the Workshop atlas loader. Kept a separate native-icon profile for staging.
- The native JSON reader accepted all staged data in PowerShell. A standalone reference update could not run UnityEngine.Animator.StringToHash. A disposable Unity player resolved that dependency. The first attempt could read the official exports but the private Python temporary directory permissions persisted through a Windows rename and blocked the staged profile. New staging directories inherit the workspace permissions. The test runner now stops only the probe process if shutdown stalls after completion.
- Two passes in the isolated player verified all class modal purchases and background grants before and after loading Level Cap 33. Ten simulated native grids passed. No gameplay or display was recorded. Steam initialization failed in the isolated copy, which omitted art bundles. These results do not establish Workshop or visual behavior.
- The four private archives passed file-by-file round trips. Compact test output is under docs/evidence/2.0.0. Publication, legacy 5.0 testing, upstream permission scope and interactive regression work are outstanding. See RESTORATION_REPORT.md and TEST_PLAN.md.

## 2026-12-14 — authorized Steam installation for player testing

- Before deployment the game was closed, the mod configuration had no entries, and neither a local override nor a loader was present. Backed up the existing configuration and all 14 files in the saved game folder, including seven campaign saves, outside Git.
- Installed the verified manual core and optional cap under override, plus the Windows x64 loader and only the TNCP ability tree plugin. The game's ModConfiguration type read back both local entries enabled and the two Steam IDs disabled. No Workshop folder or subscription was changed.
- Rechecked 279 installed hashes, 495 Workshop files and the original saves. GameDataBundle.LoadJson read 1,673 core objects and seven optional overrides at their final paths. Removed only the temporary staging tree. The live Steam launch, rendered interface and gameplay remain for the maintainer's test.

## 2026-12-14 — first Steam launches and Workshop conflict

- The first launch raised a Steamworks initialization exception while resolving a stored Workshop path. The game rediscovered both subscriptions and rewrote the profile with all four mods enabled. The old 1.61 Stiletto bundle failed on RecoveryMultiplier. This session cannot establish either combat mode's compatibility.
- The maintainer disabled the old mods manually. Subscriptions then dropped from two to zero. All 495 files in the supplied original folders matched their pre-install Workshop hashes, and all 279 deployed files still matched the payload.
- On a fresh launch, Player.log reported zero subscribed items and two enabled mods. The profile listed only the local core and Level Cap 33. BepInEx reported TNCP.AbilityTree starting. The previous bundle error did not recur during startup. Actual UI rendering and combat remain unverified.

## 2026-12-14 — No Proficiency display in character creation

- The maintainer passed the initial Wizard, tree, background and multiclass checks. The 1920×1032 screenshot showed a Human Hexer, Aedyr, Scholar, zero points left, three skip icons and Large Shield in the summary. The maintainer confirmed that two buttons could not be deselected. The initial interpretation of the two green marks as purchases was wrong. Hexer adds zero points to the cap's one starting point.
- The original test verified eligibility only. The native All grid also creates disabled clones. The summary uses the first effect's weapon category even for the inert skip marker. Plugin 2.0.1 filters ineligible skip clones before navigation is built and uses the ability name for skip summaries. It preserves the rotating IDs, input handling and point schedule.
- Compiled against the installed UI assemblies and ran the isolated Unity checks with and without the cap. The filter retained 31 ordinary buttons and exposed one skip for six successive choices. The test checked the label source only. All current archives passed round-trip verification. Replaced only the plugin on disk with a verified backup and rechecked 279 files. The running session still had 2.0.0 loaded. A fresh launch and rendered confirmation are pending.

## 2026-12-14 — 2.1.0 settings and local deployment

- The maintainer requested six configurable rules under the native Options screen and English tooltips. The 5.1 options manager uses fixed page indices. The plugin reuses the Mod Manager panel and its existing button style. The original documentation and refresh actions remain available. The native mod profile owns the cap switch.
- The first settings probe passed the initial combination but failed the Battle Axe PL2 check on the next reload. OverrideContents keeps the object and its cached GetAbilities list. Clearing the previous lists for TNCP class tables before reference resolution fixed the repeated-load test. Paid rows preserve multiclass ordering and exclude matching free grants.
- Tested the options fixture, 31 native proficiencies and skip sequence, settings persistence in the disposable loader, 7,656 background cases and 4,092 modal cases across four settings combinations. The level reader recognized seven reference saves, synthetic levels 20, 21 and 33, and a truncated input. Missing art bundles in the isolated player preclude a rendered UI test. This probe never wrote the active mod profile.
- Rebuilt and verified five archives. With the game closed, backed up and replaced the plugin, core manifest and six string tables. Verified 279 deployment hashes and an unchanged profile. The optional cap and BepInEx were retained. A live 2.1.0 launch, cap change, controller and combat test are pending.
