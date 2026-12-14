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
