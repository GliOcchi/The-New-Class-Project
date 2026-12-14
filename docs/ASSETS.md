# Icons and localization

## Which profile to use

The manual override includes NEW's two custom atlas textures and all 67 sprite definitions. The separate Workshop build uses stock small sprites and retains custom large item textures. It is a staging profile for a possible future Workshop update. Never enable both profiles together. Neither profile needs OG or the previous Workshop item enabled.

The installed Windows assembly (5.1.0.266523) explains a problem with the old Workshop layout.

- ModManager gets the Workshop directory directly from Steam. UIAtlasManager.ReloadModAtlasesRoutine searches each enabled directory for the two root atlas pairs. The engine ignores nested Luna and Sol atlas folders.
- TryLoadDynamicAtlas checks for a PNG and TXT pair, then constructs a GameObject name with a substring starting at the length of the local override directory. This happens outside the parsing exception handler. The string being shortened is the full atlas path **without the extension**.
- In this installation the override directory length is 92. The installed item's SpellAbilityIcons and ItemIcons paths have lengths 89 and 81. Both substring starts exceed the string length. This is a reproducible path-length failure in the inspected code. No live Steam session was used to reproduce the symptom.
- GenericAbilityGameData.GetSpriteIcon and ItemGameData.GetSpriteIcon use the file stem as a key. A direct PNG path cannot bypass the small-sprite atlas. GetBaseAtlasForSprite checks loaded extension atlases in reverse order before the built-in atlas. UIAtlas uses a case-insensitive dictionary. Large item textures have a separate ResourceManager path.

An atlas-free Workshop profile avoids this failing call for the project without asking players to move files. The game still has the same bug for other Workshop items with atlas pairs. Full custom small icons on short Workshop paths would require an engine fix or a separately verified loader solution. Workshop distribution, manual in-game rendering, other OS paths, radial menus and controller clipping remain untested. See [Obsidian's original icon tutorial](https://forums.obsidian.net/topic/104091-tutorial-adding-new-icons-v200/) for the underlying atlas format.

## Sprite checks

The override prefixes keys with ncp2_ and matches the case of loose paths. The Umbral Pitfall source is under Paladin. The build also fixes the missing Silver Mace extension, the Torn Dress and Heart of Resentment path mismatches and several ability references that previously had only atlas-source copies. A utility icon replaces the unavailable game-system sprite in seven culture previews. The dormant Saboteur essence placeholder uses a stock soul sprite because its previous small sprite only existed in the item atlas. The active extraction abilities already use valid Fighter sprites. The historical Hearth and Home note gives no evidence of a missing sprite.

| Atlas | Source size | NEW keys | Native keys inspected | Custom sprites with nonopaque pixels |
| --- | --- | ---: | ---: | ---: |
| SpellAbilityIcons | 473 x 257 | 57 | 884 | 12 |
| ItemIcons | 346 x 201 | 10 | 1,683 | 10 |

All 20 OG ability keys and 10 OG item keys are represented in NEW. The tool copies the texture files without editing them. The 31 blue equipment sprites cover the proficiency selectors and all 93 trainable modals. Validation reads the two native sprite lists in sharedassets2.assets, verifies their serialized counts, and checks every relevant sprite key. It checks atlas dimensions, bounds, duplicate keys, native collisions, overlap, alpha and RGBA equality against each loose PNG. Other loose game-system and large item paths are checked against installed GameData references or exact output paths. This does not decode every Unity texture or test on-screen visibility.

## Strings and translations

The ten English files are the baseline. Upgrade links now resolve the intended three modal IDs per proficiency. The group note and equipment requirement appear alongside the engine's effect summary. Pistol Whip text states the combat, hand and weapon-switch conditions. Updated ability text covers the three Berserker upgrades, both Rush abilities, the Carnage passives and Drunken Brute abilities. The build corrects Inquisitor, Marked for Death, Dusk Stalker and ghost hawk table references. Sparse overrides preserve matching native tactical strings. New upgrade descriptions set StringTactical explicitly because the parser constructs fresh entries and zero can select an unintended string. A value of -1 uses the regular description.

Culture previews use the actual background lists, including Pilgrim for Aedyr and the Craftsman display name for the historical Apprentice ID. The background previews identify the two Power Level 5 passives. The three added priests' spell lists use their actual AutoGrant rows. The English Ondra list previously gave the wrong spell at Power Levels 3, 6, 7, 8 and 9. Seven culture introductions that duplicated English base text are left to the game's localization.

Both legacy localization archives have identical contents. The tool inspects all 50 XML files. German, Spanish, Korean, Polish, Portuguese, Russian and Chinese entries match historical English. The build retains 42 French and 111 Italian entries. These are **partial translations**. French already includes the revised Ondra list. Italian omits level 7 and gives obsolete spell names, so it receives the corrected English text. Italian Channeler bonus text claims a different mechanic and is excluded. Legacy spell IDs 5000–5048 are considered only if their OG English text matches NEW at IDs 8000–8048. This excludes replaced and revised spells.

StringTableManager.LoadOverrideStringTables falls back to the default language per missing file. Every supplied translated file therefore contains a full set of IDs with English for remaining rows. The legacy ZIP is excluded. The validator checks duplicate XML IDs, direct and nested component strings, game-data links, supported text tags and the exact proficiency link mapping. Translation accuracy beyond the comparisons described above, dynamically formatted values and both combat modes still need in-game review.

## Reproduction

Run the project build and validation commands with Pillow installed. The validation report includes string IDs, links, native overrides, source references and atlas counts. In temporary test outputs the validator rejected an overlapping rectangle, a duplicate XML ID, a broken proficiency link, the old Wizard path for Umbral Pitfall and an atlas accidentally included in the Workshop build. No original, installed or Workshop files were edited by these checks.
