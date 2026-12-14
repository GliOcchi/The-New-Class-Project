using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using Game;
using Game.GameData;
using Game.UI;
using HarmonyLib;
using Newtonsoft.Json;
using OEIFormats.FlowCharts;
using Onyx;
using UnityEngine;

namespace TNCP
{
    internal static class Settings
    {
        internal const int Restrictions = 0, Bonuses = 1, Cap = 2, Training = 3, Accuracy = 4, Scale = 5;
        internal static readonly string[] Titles = {
            "Background Passive Restrictions", "Background Bonus Passives", "Level Cap 33",
            "Weapon Proficiency Restrictions", "Unproficient Weapon Accuracy Penalty", "Ability Tree Auto Scaling"
        };
        internal static readonly string[] Help = {
            "On: your background determines which passives you can learn. Off: spend ability points on other background passives at Power Level 5.",
            "On: gain your two background passives for free at Power Level 5. Off: they cost normal ability points. Previously learned passives are kept.",
            "Switch between the standard level 20 progression and Level Cap 33. This also changes proficiency points, class power, Empower and spell slots.",
            "On: you need the matching proficiency to train weapon abilities. Off: you can train them without it. Equipment, power levels and point costs still apply.",
            "Apply a -15 Accuracy penalty to eligible attacks made without the matching proficiency. This is independent of weapon ability training.",
            "Fit crowded ability trees into the selection window. Turn this off to use the native scale. Wide trees may clip at the right edge."
        };
        internal const string CapFolder = "The New Class Project - Level Cap 33";
        private static readonly Guid Penalty = new Guid("8ac7958e-d541-42af-9fab-712549730a54");
        private static readonly Guid AccuracyEffect = new Guid("da9a4870-1c9c-4304-bb89-064ddf14b2ef");
        private static readonly Guid Marker = new Guid("1accc1df-3a42-508d-9afa-f5439086e0b7");
        private static readonly System.Reflection.FieldInfo CachedRows =
            AccessTools.DeclaredField(typeof(BaseProgressionTableGameData), "m_abilityUnlocks");
        private static readonly ConfigEntry<bool>[] entries = new ConfigEntry<bool>[Titles.Length];
        private static ConfigFile config;
        internal static ManualLogSource Log;
        private static Action<Equippable, GameObject> grant;
        internal static bool AutoScale => entries[Scale].Value;
        private static bool allowUntrained;
        internal static ModData CapMod => ModManager.TryGetModByFolderName(CapFolder, out var mod) && mod.Exists ? mod : null;

        internal static void Start(ConfigFile file, ManualLogSource logger, Harmony harmony)
        {
            config = file;
            Log = logger;
            for (int i = 0; i < Titles.Length; i++)
                if (i != Cap) entries[i] = file.Bind("Settings", Titles[i], true, Help[i]);
            // Level Cap 33 is already persisted by Deadfire. Never keep two conflicting switches.
            grant = AccessTools.MethodDelegate<Action<Equippable, GameObject>>(
                AccessTools.DeclaredMethod(typeof(Equippable), "GrantProficiencyAbility", new[]{typeof(GameObject)}));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(GameDataManager), "UpdateAllReferences", Type.EmptyTypes),
                prefix: new HarmonyMethod(typeof(Settings), nameof(BeforeReferences)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(Equippable), "ValidateProficiencyAbility", new[]{typeof(GameObject)}),
                prefix: new HarmonyMethod(typeof(Settings), nameof(BeforeEquipmentCheck)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(CharacterStats), "UpdateUnarmedProficiency", Type.EmptyTypes),
                prefix: new HarmonyMethod(typeof(Settings), nameof(BeforeUnarmedCheck)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(UIOptionsManager), "OnyxStart", Type.EmptyTypes),
                postfix: new HarmonyMethod(typeof(OptionsMenu), nameof(OptionsMenu.Attach)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(UIOptionsManager), "RefreshModManagerNavigation", new[]{typeof(bool)}),
                postfix: new HarmonyMethod(typeof(OptionsMenu), nameof(OptionsMenu.NavigationReady)));
            Log.LogInfo("TNCP Settings registered in Options > Mod Manager.");
        }

        internal static bool[] Read()
        {
            var result = new bool[Titles.Length];
            for (int i = 0; i < result.Length; i++)
                result[i] = i == Cap ? CapMod?.Enabled == true : entries[i].Value;
            return result;
        }

        internal static void Apply(bool[] desired)
        {
            if (GameState.IsInGameSession) throw new InvalidOperationException("Return to the main menu.");
            var previous = Read();
            var cap = CapMod;
            bool auto = config.SaveOnConfigSet;
            try
            {
                config.SaveOnConfigSet = false;
                for (int i = 0; i < desired.Length; i++)
                    if (i != Cap) entries[i].Value = desired[i];
                config.Save();
                if (desired[Cap] != previous[Cap])
                {
                    if (cap == null) throw new InvalidOperationException("Level Cap 33 is missing.");
                    ModManager.SetEnabled(cap.FolderName, desired[Cap]);
                    if (!ModManager.SaveConfiguration()) throw new IOException("Deadfire could not save the mod list.");
                }
                if (Enumerable.Range(0, Scale).Any(i => desired[i] != previous[i])) ModManager.ReloadMods();
                Log.LogInfo("Settings saved. Restart Deadfire before loading a campaign after progression changes.");
            }
            catch
            {
                for (int i = 0; i < previous.Length; i++)
                    if (i != Cap) entries[i].Value = previous[i];
                if (cap != null && cap.Enabled != previous[Cap]) ModManager.SetEnabled(cap.FolderName, previous[Cap]);
                config.Save();
                throw;
            }
            finally { config.SaveOnConfigSet = auto; }
        }

        private static void BeforeReferences(GameDataManager __instance)
        {
            // At this boundary the override bundles are merged. The game resolves
            // all new rows in its normal pass.
            if (__instance.GetGameDataObject(Marker) == null) return;
            try
            {
                Configure(__instance, entries[Restrictions].Value, entries[Bonuses].Value,
                          entries[Training].Value, entries[Accuracy].Value);
            }
            catch (Exception ex) { Log.LogError("Could not apply TNCP progression settings. " + ex); }
        }

        private static IEnumerable<ConditionalCall> Calls(ConditionalExpression expression)
        {
            foreach (var clause in expression.Components)
                if (clause is ConditionalCall call) yield return call;
                else if (clause is ConditionalExpression group)
                    foreach (var child in Calls(group)) yield return child;
        }

        private static UnlockableAbility Paid(UnlockableAbility original, bool restricted, bool bonus)
        {
            var pre = original.Prerequisites;
            var tests = new List<object>();
            if (!restricted)
            {
                // Preserve the existing multiclass ordering. The complement of the
                // background OR is an AND of negated tests. Never sell a free grant.
                foreach (var call in Calls(pre.Conditional))
                {
                    bool background = call.Data.FullName == "Boolean ProgressionTableIsBackground(Guid)";
                    if (background && !bonus) continue;
                    tests.Add(new Dictionary<string, object> {
                        {"$type","OEIFormats.FlowCharts.ConditionalCall, OEIFormats"},
                        {"Operator",0}, {"Not",background || call.Not},
                        {"Data",new {call.Data.FullName,call.Data.Parameters}}
                    });
                }
            }
            var cond = new { Operator = 0, Components = tests };
            var json = JsonConvert.SerializeObject(new {
                Note = "TNCP paid background passive", Category = "General", UnlockStyle = "Unlock",
                ActivationObject = "Self", original.AddAbilityID, RemoveAbilityID = Guid.Empty,
                Prerequisites = new { pre.MinimumCharacterLevel, RequiresAbilityID = Guid.Empty,
                    PowerLevelRequirement = new {pre.PowerLevelRequirement.ClassID,MinimumPowerLevel = 5},
                    Conditional = cond, VisibilityConditional = cond, IsMutuallyExclusiveUpgrade = "true" }
            });
            var row = new UnlockableAbility();
            using (var reader = new JsonTextReader(new StringReader(json)))
            {
                reader.Read();
                row.Parse(reader);
            }
            if (restricted) row.Prerequisites = pre;
            return row;
        }

        internal static void Configure(GameDataManager manager, bool restricted, bool bonus, bool training, bool accuracy)
        {
            var penalty = manager.GetGameDataObject(AccuracyEffect)?.GetComponent<StatusEffectComponent>();
            if (penalty == null) throw new InvalidDataException("Missing TNCP accuracy effect.");
            bool defaults = restricted && bonus && training && accuracy;
            if (defaults) allowUntrained = false;
            var prepared = new Dictionary<BaseProgressionTableComponent, UnlockableAbility[]>();
            foreach (var table in manager.GetGameDataObjects().OfType<ClassProgressionTableGameData>())
            {
                var component = table.GetComponent<BaseProgressionTableComponent>();
                var rows = component?.AbilityUnlocks;
                if (rows == null || !rows.Any(r => r.AddAbilityID == Penalty)) continue;
                // OverrideContents preserves the table instance and its previous
                // GetAbilities() cache. Invalidate only the eleven TNCP class lists.
                CachedRows?.SetValue(table, null);
                if (defaults) continue;
                if (rows.Any(r => r.Note == "TNCP paid background passive")) continue;
                var changed = new List<UnlockableAbility>(rows.Length + 28);
                int passives = 0, modals = 0;
                foreach (var row in rows)
                {
                    var pre = row.Prerequisites;
                    if (row.UnlockStyle == ProgressionUnlockStyle.AutoGrant &&
                        pre.PowerLevelRequirement.MinimumPowerLevel == 5 &&
                        Calls(pre.Conditional).Any(c => c.Data.FullName == "Boolean ProgressionTableIsBackground(Guid)"))
                    {
                        if (bonus) changed.Add(row);
                        if (!restricted || !bonus) changed.Add(Paid(row, restricted, bonus));
                        passives++;
                        continue;
                    }
                    if (manager.GetGameDataObject(row.AddAbilityID)?.DebugName.StartsWith("Proficiency_",StringComparison.Ordinal) == true)
                        modals++;
                    changed.Add(row);
                }
                if (passives != 28 || modals != 93) throw new InvalidDataException("Other progression overrides in " + table.DebugName);
                prepared.Add(component, changed.ToArray());
            }
            if (prepared.Count == 0) return;
            if (prepared.Count != 11) throw new InvalidDataException("Expected all 11 TNCP class tables.");
            if (!accuracy)
            {
                using (var reader = new JsonTextReader(new StringReader("{\"BaseValue\":0}")))
                {
                    reader.Read();
                    penalty.Parse(reader);
                }
            }
            foreach (var pair in prepared)
            {
                if (!training)
                    foreach (var row in pair.Value)
                        if (manager.GetGameDataObject(row.AddAbilityID)?.DebugName.StartsWith("Proficiency_",StringComparison.Ordinal) == true)
                        {
                            row.Prerequisites.Conditional.Components.Clear();
                            row.Prerequisites.VisibilityConditional.Components.Clear();
                        }
                pair.Key.AbilityUnlocks = pair.Value;
            }
            allowUntrained = !training;
            Log.LogInfo("Applied TNCP progression settings to " + prepared.Count + " class tables.");
        }

        private static bool IsEquipmentMarker(GenericAbilityGameData ability)
        {
            var effects = ability?.StatusEffects;
            return effects != null && effects.Count == 1 &&
                effects[0]?.DebugName.StartsWith("TNCP_SE_Equipped_",StringComparison.Ordinal) == true;
        }

        private static bool BeforeEquipmentCheck(Equippable __instance, GameObject __0)
        {
            if (!allowUntrained || !__0 || !IsEquipmentMarker(__instance.EquippableGameData?.ProficientAbility)) return true;
            // Grant only the temporary marker. The actual proficiency and the
            // independent NonproficientWeapon accuracy check remain unchanged.
            grant(__instance, __0);
            return false;
        }

        private static bool BeforeUnarmedCheck(CharacterStats __instance)
        {
            if (!allowUntrained || __instance.PrimaryUnarmedAttack == null ||
                __instance.PrimaryAttack != __instance.PrimaryUnarmedAttack) return true;
            var marker = GlobalReferencesGameData.Instance.UnarmedProficiencyAbility;
            if (!IsEquipmentMarker(marker)) return true;
            if (__instance.FindAbilityInstance(marker) == null)
                __instance.AbilityList.AddAbility(marker, AbilitySource.WeaponOrShield);
            return false;
        }
    }
}
