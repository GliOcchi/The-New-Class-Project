# The New Class Project 2.1.0

Private Windows test build for Pillars of Eternity II: Deadfire 5.1.0.266523. Occhi's restoration of Armakoir's class overhaul expands character creation, spells, prestige paths, backgrounds and equipment training.

**Install the built override from the manual archive.** The repository root preserves historical inputs, including malformed legacy files and an incorrect Fighter table. The builder uses the separate verified NEW snapshot. Never install the root or the tools folder.

- [Installation and removal](INSTALLATION.md) · [Compatibility](COMPATIBILITY.md) · [Save migration](GUID_MIGRATION.md)
- [Restoration report](RESTORATION_REPORT.md) · [Changes](CHANGELOG.md) · [Known issues](KNOWN_ISSUES.md) · [Test plan](TEST_PLAN.md)
- [Proficiencies and UI](docs/PROFICIENCIES.md) · [Spell and subclass integration](docs/CLASSES.md) · [Class audit](docs/CLASS_AUDIT.md) · [Localization and icons](docs/ASSETS.md)
- [1.9 README](docs/README-1.9.md) and [historical notes](Notes.txt)

## Settings

Open **Options → Mod Manager → TNCP Settings** at the title screen with the optional plugin installed. Read the [settings guide](docs/SETTINGS.md) for passive choices, weapon rules, the level cap and tree scaling. The core works independently with its default rules.

## Default character progression

Choose from 17 backgrounds per culture. Each grants two passives at Power Level 5. Fighter stances and Barbarian frenzies retain their separate training paths. Dwarven Defender and Griefshifter retain their prerequisites. The expanded subclasses include Channeler, the three Mystic orders, Church Inquisitor, priests of Abydon, Hylea and Ondra, Guardian, Dusk Stalker, Saboteur, Acrobat, Swiftblade, Drunken Brute, Martialist, Demolitionist, Spellslinger and Hexer.

The 31 weapon and shield proficiencies unlock three trainable modals each. Spend normal ability points at PL2, PL3 and PL6. Each of the Primary, Secondary and Ranged groups permits one active modal. Nonproficient weapon attacks have a -15 Accuracy penalty. No Proficiency skips a selection. Dismiss Pistol Whip before changing equipment.

The optional level cap reaches 33. The Settings and Ability Tree plugin reduces clipping on crowded screens. The isolated Unity checks include selection rules, four settings combinations and a simulated menu. Interactive verification of the new settings screen, saves and combat is pending.

## Credits and distribution

Armakoir created [The Class Project](https://steamcommunity.com/sharedfiles/filedetails/?id=1523301897), the class redesigns, Rogue and Ranger changes and the proficiency system. Occhi maintains [The New Class Project](https://steamcommunity.com/sharedfiles/filedetails/?id=2069852198) and specified this restoration. SiliconMage created Extended Spell Collection and New Wizard Subclasses. NocturnalTrance created More Priest Subclasses and More Paladin Subclasses. GravitonGamer created Channeler. Checoden contributed Deadfire Tweaks. 2house2fly / Housefly created Level Cap Raised to 33. The repository preserves the earlier contributions and credits. OpenAI Codex assisted with the 2.0 implementation, source investigation, test tools and documentation. No player verification is attributed to the maintainer.

Keep this build private. Historical incorporation credits do not establish new redistribution rights. Confirm each contributor's permission before any upload. No game assemblies or third-party loader are included.
