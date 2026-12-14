# Identity map and save precautions

The builder only redirects the consumers listed below. This is a build-time map, never a global search-and-replace in a save. The original IDs remain meaningful to other objects.

| Original GUID | New GUID | Consumer and retained identity |
|---|---|---|
| 6a3ee9c3-d7f0-439e-8b05-fc170ae01ef9 | 6613c18f-0e85-5fc4-a691-d7ece2298fd5 | Single_Handed_Effectiveness keeps its progression ID. Its StatusEffectsIDs now points to SE_Weapon_ChanceToApply25. |
| 2b9b487c-01f1-4908-a852-c8dd19e3c0d5 | 2b9b487c-01f1-4908-a852-c8dd19e3c0c5 | Wizard keeps the former ID. Conviction III now targets the Priest PL6 spell bonus. |
| 8a35881f-41e8-443f-a26d-17f25d83179d | c8b8165c-73dc-5665-89af-80f9b651e1a5 | Ondra's secondary summon effect is separate from the official Long Pain melee attack. |
| ca1029f2-4d2f-4c6e-8012-cf0ac2366ac4 | 485708e7-cc2d-5109-9e8f-b861e62121f0 | Luna's raw-damage Spirit Tornado attack no longer overwrites the Barbarian's freeze attack. |
| 554e568a-b284-439f-b207-ac50261bbb20 | 86fa7dfb-f77c-51bf-9b75-fadc8e6673bd | The 15-second Smoke Cloud and Pernicious Cloud Confused effect is separate from the official 30-second Sap effect. |
| bd0e34e1-3978-46af-8b0f-fa33abc80841 | 2b062f2c-58f7-4b9b-920d-0e3b35b84f96 | The invalid Ranger row now unlocks Protective Companion, required for Stalker's Link. |

The four independent custom splits in `tools/restore.py` use recorded UUIDs. The Priest bonus uses the vacant slot in its existing series. The new equipment marker IDs derive from the corresponding ability via UUIDv5. `3e8d6210-b687-57e6-808f-0637051a351c` appends the three existing skips to the native proficiency table. No real Large Shield proficiency is granted for a skip.

## Retired Umbral rows

- `09a9e20a-91b2-11e8-9eb6-529269fb1459` gives way to Umbral Strike `4c065e66-91b3-11e8-9eb6-529269fb1459`.
- `6a7a038e-90e1-11e8-9eb6-529269fb1459` gives way to Shadow Walk `1b5eff4a-90e4-11e8-bada-529269fb1459`.
- `f5fe0c80-9293-11e8-9eb6-529269fb1459` has no one-to-one replacement. The revised progression uses Shrouded Blade, Conjure Shadow and Form of the Umbral Warrior. Pitfall comes from equipment.

## Existing characters

Prefer a new character. Back up the entire campaign before testing an upgrade. With the old mod still enabled, dismiss summoned equipment, leave combat, disable modals and make a separate save. If an item is already locked, retain the old setup and use an earlier clean save. Do not force an unequip or edit the save. Switch profiles with the game closed.

Use a disposable copy for each of vanilla, OG and 1.9. Check the class tree before retraining, after retraining and after a second reload. Earlier learned grants may remain, PL0 penalties might never have been granted, and old equipment may lack tags. Test the six in-place recipes only on copies. Check pre-existing Umbral powers, specialist restrictions, spell slots, companion choices and ring inventories. Roll back if anything disappears, duplicates or locks. Reinstall the old setup before loading its untouched save. There is no automatic conversion or promise of safe downgrade.
