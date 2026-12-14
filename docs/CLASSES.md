# Class integration

The builder starts from NEW. It preserves the class rebuilds and applies targeted changes in `tools/classes.py`. All findings below are static. Upstream descriptions and version notes were available, but the standalone 4.0 archives were unavailable for a byte comparison. No claim of exact reconstruction of truncated tails is made.

## Casting classes

- [Extended Spell Collection 4.0](https://www.nexusmods.com/pillarsofeternity2/mods/30) and [SiliconMage's notes](https://forums.obsidian.net/topic/100425-mod-extended-spell-collection/page/2/) support Conviction at PL5/7/9 and Miraculous Recovery at PL9. They are trainable. The three talents remain independent like Nature's Bond and Arcane Training. Each grants one cast at each of two lower spell levels.
- Conviction III now owns `2b9b487c-01f1-4908-a852-c8dd19e3c0c5` for its Priest sixth-level cast. The suffix follows the Priest c0c0–c0c4 series. Arcane Training III retains `2b9b487c-01f1-4908-a852-c8dd19e3c0d5` for Wizard. No migration of serialized effects has been tested.
- Seven equal Druid unlocks remain only in the main table. The append retains Peak Condition, Lunar Radiance, three Nature's Bond talents and three paid spells. Watershapers instead receive Ondra's Whip, Ocean Burst and Watery Double automatically at PL1/5/6. The custom Rejuvenation and Beasts/Fire spells follow the corresponding Fury and Watershaper exclusions in the installed Druid table.
- Arcane Disintegrate tested the Druid Fury subclass. It now checks Enchanter and Evoker like the other Transmutation spells. Specialist eligibility and visibility now agree for the added Wizard school spells. Five hidden vanilla grimoire rows duplicated trainable versions of Concelhaut's Draining Missiles and Crushing Doom, Ninagauth's Death Ray and Shadowflame, and Llengrath's Superior Elemental Bulwark. Each now has one trainable path. The two LAX03 additions also check the package. The existing Blood Mage restriction on Arcane Training remains.
- The Ascended Archmage grimoire has 18 spell references and two school Power Level bonuses. The Emporium loot override retained all 12 installed entries and added the grimoire. It can still conflict with other full shop overrides. Verify specialist stacking in combat.

## Ring distribution

The three `ModScriptHookGameData` objects keep their IDs and use `RunOnlyOnce=false` and `SucceedOnlyOnce=true`. In the inspected assembly, `ModScriptHookManager.OnFinalizeLevelLoaded` records successful IDs when the scene condition passes, before script execution. `PostLoad` restores those IDs. A failed inventory action after a successful condition therefore cannot retry automatically. Existing saves may already contain duplicate items or recorded successes. Do not purge either.

The following IDs occur in the Unity scenes and as the argument of `OpenStore` under `exported/design/conversations`. They identify inventories. Each hook uses its corresponding inventory for both the scene check and loot generation.

| Ring set | Inventory | Conversation files | Scene |
| --- | --- | --- | --- |
| Wizardry | `00c8d28b-276e-48ed-aa9d-6cac83b59651` | 05_cv_fessina, 05_cv_imp_store | level51 |
| Divinity | `830616c2-d295-4a6e-926b-154892110a31` | 07_cv_dawnstar_vendor | level132 |
| Nature | `9f4f0d65-cc42-4d03-94d8-41a4096c77dc` | 05_cv_herbalist | level57 |

On a fresh save, visit each store twice, buy one ring, leave, reload and return. Confirm there is no duplicate delivery and each equipped ring grants one matching PL7, 8 or 9 cast. Repeat from a save that already visited the store before installing this build.

## Paladins and priests

[More Paladin Subclasses 4.0](https://www.nexusmods.com/pillarsofeternity2/mods/169?tab=description) describes five odd-tier grants for each Mystic. In the Umbral description the first skill retains the older Shadow Strike name. The supplied 4.0 ability levels, effects and English names identify the replacement sequence.

| PL | Umbral ability | Change |
| --- | --- | --- |
| 1 | Umbral Strike | Move the existing PL4 grant here. Retire `09a9e20a-91b2-11e8-9eb6-529269fb1459`. |
| 3 | Shrouded Blade | Move from PL2. The blade grants Pitfall via Trap for the Hunted. |
| 5 | Shadow Walk | Move the newer grant from PL6. Retire `6a7a038e-90e1-11e8-9eb6-529269fb1459` and the obsolete Repulsive Visage `f5fe0c80-9293-11e8-9eb6-529269fb1459`. |
| 7 | Conjure Shadow | Move from PL8. The old grant labelled Enervating Terror gave equipment-only Pitfall permanently. |
| 9 | Form of the Umbral Warrior | Retain the grant. The armor supplies Pitfall while equipped. |

No obsolete abilities were recreated. OG characters with the old IDs and NEW characters with permanent Pitfall require testing on backed-up saves. No automatic save conversion is included.

The supplied orders and deities resolve to their documented dispositions. The restored ordinary Paladin exclusions use the [upstream drawbacks](https://www.nexusmods.com/pillarsofeternity2/mods/169?tab=description) and NEW tooltips as guidance. Sol and Umbral exclude Flames of Devotion and Sacred Immolation. Umbral also excludes Lay on Hands, Healing Chain, Glorious Beacon and Light of Pure Zeal. Luna excludes Abjuration. These exclusions include direct upgrades. This mapping is an interpretation of broad descriptions and needs a player review. The [Church Inquisitor](https://forums.obsidian.net/topic/103774-announcement-poe2-deadfire-tweaks/) retains Cleanse Enemy and both upgrades with the 20-second beneficial-effect suspension. Its parallel ordinary Sworn Enemy chain is excluded. The unused GenericAbility named Paladin_Inquisitor points to a Troubadour status effect and is never granted.

[More Priest Subclasses 4.0](https://www.nexusmods.com/pillarsofeternity2/mods/159?tab=description) lists additional spells beyond the nine automatic grants. Hylea's Spiritual Weapon at PL2 and Incarnate at PL9, plus Abydon's Weapons of the White Forge at PL9, now use paid, deity-gated unlocks following Ondra's existing PL2 and PL9 alternatives. The 27 automatic grants remain. Check spell costs, summons, replacement gear, transforms and removal after expiration, combat, retraining and reload.

## Additional table repairs

Fighter's Body Control, Fearless and Unstoppable required Ranger PL6. They now use Fighter PL6. Paladin retains its earliest valid access to Clear Head, Iron Gut and Mental Fortress at PL4 and Prestige at PL7. Later copies were redundant or tested an unrelated class. The Saboteur Essence Bomb prototype is marked unused in English entry 35139 and currently targets a Stun Bomb attack. An explicit false condition preserves its disabled state without contradictory subclass tests.

`classes.validate` verifies spell access, the Druid append, spell resource classes, all nine talent pairs and nine ring chains, the new Priest paths, the five Umbral grants and key regression conditions. These tests do not establish casting, final interface layout, persistence or combat behavior. See [the remaining class audit](CLASS_AUDIT.md).

The three Nexus 4.0 pages specify restricted modification and redistribution terms. The historical project credits report prior permission. Obtain confirmation of the scope of those permissions before any new distribution.
