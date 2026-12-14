# TNCP Settings 2.1.0

Open **Options → Mod Manager → TNCP Settings** from the title screen. The button sits between the documentation and refresh buttons when the 2.x core is enabled. The menu uses Deadfire's options panel, labels, buttons and navigation. Point at a setting to read its English help. The controls are global across campaigns.

Use **Apply** to save, **Back** to discard pending changes, or **Restore Defaults** followed by **Apply** to reset. Restart Deadfire after changing progression, before starting or loading a campaign. The scale option applies to the next tree rebuild.

## Passive options

All four combinations use Power Level 5. The pool contains 28 distinct background passives. Existing class, subclass and prestige prerequisites elsewhere are unaffected.

| Background Passive Restrictions | Background Bonus Passives | Free | Available for normal ability points |
|---|---|---|---|
| On | On | The background pair | None of the other 26 |
| On | Off | None | The background pair |
| Off | On | The background pair | The other 26 |
| Off | Off | None | All 28 |

The plugin leaves already learned abilities alone. Changing these switches does not refund points or guarantee retroactive grants. Back up your saves and test a new character or a separate save first.

## Other options

- **Level Cap 33** controls the existing optional override in Deadfire's mod list. Without its files the control reads **Not installed**. With the module enabled the base schedule awards one proficiency at odd levels through 33. The standard schedule gives two at creation and one at levels 4, 8, 12, 16 and 20. Subclass adjustments still apply. Class power, Empower and spell tables also change.
- **Weapon Proficiency Restrictions** controls training access to the 93 modals. Turning it off leaves the matching equipment requirement, ability point cost and Power Level 2, 3 and 6 gates intact. It does not award permanent proficiencies.
- **Unproficient Weapon Accuracy Penalty** controls the independent -15 Accuracy effect on eligible attacks. A trained modal alone does not remove that penalty.
- **Ability Tree Auto Scaling** fits wide trees to the window. Turning it off keeps the No Proficiency button and label fixes.

All settings default to On when the cap is installed. The plugin respects the cap's current enabled state when opened. The five plugin values are stored in `BepInEx/config/gliocchi.tncp.abilitytree.cfg`. The cap uses the game's mod configuration.

## Lowering the cap

Applying a change from 33 to 20 through TNCP Settings scans local .savegame archives for version 2 CharacterClassLevelData records in crosssceneobjects.lvl. The check reads one archive per frame without extracting or rewriting it. A detected level above 20 blocks the change. Otherwise, confirm before saving. Unknown formats, cloud-only saves, other profiles and later imports cannot be certified. The standard Mod Manager and manual file removal bypass this check.

Never load a party above level 20 without the cap. Changing the setting does not downgrade saves. Re-enable the cap and restart before loading such a campaign.
