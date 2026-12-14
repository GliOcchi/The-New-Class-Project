# Compatibility and load order

The Windows Steam executable reports 5.1.0.266523. The target manifest uses the three-component product version 5.1.0. [Obsidian's PC update](https://www.obsidian.net/news/pc-controller-support-live) and the [Game Data concepts](https://eternity.obsidian.net/game-data-formats/concepts) provide context. Installed data and managed code define this build's behavior. The test set included all 115 GameData files from the base export and 12 installed expansion/add-on exports. Other DLC subsets and 5.0.0.0040 were not run. Do not widen the manifest range without a second validation set.

## Override boundaries

The core touches 320 official objects. The cap touches seven more. All 11 class AbilityUnlocks arrays replace their original arrays. Each class keeps the matching 5.1 points and category metadata from the game. The Druid and No Proficiency appends are additive. Appends cannot express the changes to costs, replacements, prerequisite conditions or removed entries. The three Eder and four Maia character tables remain sensitive to other companion changes. The Emporium list and 14 tagged firearm item-mod arrays can also collide with other mods.

Use a clean profile first. Where two mods set the same array, the later write controls the entire array. If retaining this project's design, arrange its affected writes last, then apply a deliberately merged patch. Order alone cannot combine two such arrays. Use `reports/progression.json` to compare affected targets and `reports/restored-graph.json` to look up affected GUIDs and source bundles.

| Other content | Evidence and action |
|---|---|
| OG, NEW 1.9 or a second profile of this project | Shared IDs, tables, text and icons. Enable just one profile. |
| Standalone incorporated mods | Already integrated. Separate copies may add the same spells, hooks or subclass grants twice. |
| Other class or proficiency mods | Check all shared AbilityUnlocks, equipment grants, proficiency effects and modal groups. Merge conflicting arrays before combining. |
| [Community Patch](https://www.nexusmods.com/pillarsofeternity2/mods/335) and [Balance Polishing Mod](https://www.nexusmods.com/pillarsofeternity2/mods/438) | Public descriptions indicate overlapping balance and ability work. No local builds were available for a file-level merge or runtime test. Check individual ability, status, keyword and text changes. |
| [Enhanced User Interface](https://www.nexusmods.com/pillarsofeternity2/mods/32) or other UI mods | Text, icons and tree layout may overlap. The plugin expects the installed TreeGrid and header hierarchy. Compare with the plugin off and on. |
| Atlas replacements | Manual sprite keys use ncp2_ to reduce collisions. A second mod can still override an ability's Icon or reuse the same key. Workshop staging avoids custom atlas loading. |
| Other cap mods | Choose one. Character progression settings, global limits and five classes' spell tables overlap. |

No compatibility patch has been published. Controller navigation, radial menus and both combat modes require interactive verification.
