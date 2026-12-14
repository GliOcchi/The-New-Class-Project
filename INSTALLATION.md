# Installing the private Windows test build

Use a new test character first. Copy your saved game folder and record the enabled mods and their order before testing. Keep the original saves outside cloud synchronization. Do not overwrite them. See [migration](GUID_MIGRATION.md).

## Data

1. Exit Deadfire. Disable both old Workshop projects, items 1523301897 and 2069852198, along with any previous manual copy and competing class/proficiency overhauls. Keep the original files for rollback.
2. Extract **TNCP-2.1.0-Manual.7z** into the game's `PillarsOfEternityII_Data/override/` directory. Create that directory if absent. Check for `override/The New Class Project/manifest.json` with no extra parent folder.
3. To raise the cap, extract **TNCP-2.0.0-Level-Cap-33.7z** into the same override directory. Its folder is a sibling of the main mod. Leave it out for the normal level cap. Do not use another progression cap mod at the same time.
4. Open Options, Mod Manager. Enable the core, then the optional cap if installed. Confirm a single active copy of the overhaul, apply changes and restart. Test the [first checks](TEST_PLAN.md) before using a campaign.

The Workshop-Staging archive is a private alternative for future Workshop testing. It preserves item 2069852198 and uses native small icons to avoid the engine path issue. Do not extract it on top of the manual profile. It has not been uploaded. No Workshop files need to be moved.

## Optional settings and ability tree plugin

Use this for wide trees. The main override alone has no loader dependency. Obtain [BepInEx 5.4.23.6, Windows x64 Mono](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) separately. Follow the [loader guide](https://docs.bepinex.dev/articles/user_guide/installation/index.html) and check any existing loader before adding files. Never overwrite an existing proxy DLL blindly.

Extract **TNCP-2.1.0-Settings-and-Ability-Tree.7z** beside `PillarsOfEternityII.exe`. Replace the earlier DLL at `BepInEx/plugins/TNCP.AbilityTree/TNCP.AbilityTree.dll` if present. Keep one copy in the plugin directory. Check `BepInEx/LogOutput.log` for The New Class Project - Settings and Ability Tree 2.1.0. Open **Options → Mod Manager → TNCP Settings** from the title screen. See the [six switches and save precautions](docs/SETTINGS.md).

## Workshop distribution plan

The Workshop 2.1.0 core is staged privately. The older published item cannot supply this version yet. After a future authorized release, subscribe to the updated core and leave out the manual core. The core alone needs no loader. For settings, install the official BepInEx Windows x64 loader in the game root once, then extract **TNCP-2.1.0-Workshop-Companion.7z** into that same root. This companion contains the plugin and optional Level Cap 33 folder. It contains no loader or duplicate core. Use the plugin-only package instead if you do not want the cap installed.

Steam manages files in the [subscribed item's directory](https://partner.steamgames.com/doc/api/ISteamUGC#GetItemInstallInfo). Install and update the companion separately. The [BepInEx plugin loader](https://docs.bepinex.dev/articles/dev_guide/plugin_tutorial/2_plugin_start.html) expects the DLL under the game's BepInEx/plugins folder. Unsubscribing does not uninstall those local files.

## Remove or roll back

Exit the game. Move the two override folders and the TNCP.AbilityTree plugin folder outside the game directory. Retain shared BepInEx files if any other mod uses them. Restore the previous mod list and its order, then load the untouched pre-test save. Never remove the cap from a campaign above level 20 and continue saving without a tested migration.

`releases/SHA256SUMS.txt` records the delivered archive hashes. The archive contents have been re-extracted and verified against staged files.
