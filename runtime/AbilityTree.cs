using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using Game;
using Game.GameData;
using Game.UI;
using HarmonyLib;
using UnityEngine;

[assembly: AssemblyVersion("2.1.0.0")]

namespace TNCP
{
    [BepInPlugin(Id, "The New Class Project - Settings and Ability Tree", "2.1.0")]
    [BepInProcess("PillarsOfEternityII.exe")]
    public sealed class AbilityTree : BaseUnityPlugin
    {
        private const string Id = "gliocchi.tncp.abilitytree";
        // A marker unique to this restoration. Leave unrelated playthroughs alone.
        private static readonly Guid EquippedBattleAxe = new Guid("77e25a38-745b-5464-9abc-5823a2a014ec");
        private static AbilityTree instance;
        private readonly Harmony harmony = new Harmony(Id);
        private readonly List<UICharacterCreationAbilityTreeNode> nodes = new List<UICharacterCreationAbilityTreeNode>();
        private readonly Dictionary<Transform, Vector3> originalScales = new Dictionary<Transform, Vector3>();
        private UITable table;
        private bool queued;
        private bool failed;

        private void Awake()
        {
            instance = this;
            Settings.Start(Config, Logger, harmony);
            var target = AccessTools.DeclaredMethod(typeof(UICharacterAbilityTreeGetter), "ReloadTrees", Type.EmptyTypes);
            if (target == null || target.ReturnType != typeof(void) || target.IsStatic)
            {
                Logger.LogWarning("Unsupported ability tree. Leaving the native layout unchanged.");
                return;
            }
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(AbilityTree), nameof(BeforeReload)),
                         postfix: new HarmonyMethod(typeof(AbilityTree), nameof(AfterReload)));
            Logger.LogInfo("Watching the ability selection window for crowded trees.");

            var clone = AccessTools.DeclaredMethod(typeof(UICharacterCreationWeaponProficiencyPopulator),
                                                   "CreateClone", new[] { typeof(UnlockableAbility) });
            var refresh = AccessTools.DeclaredMethod(typeof(UICharacterProficiencyLine), "Refresh", Type.EmptyTypes);
            if (clone == null || clone.IsStatic || clone.ReturnType != typeof(void) ||
                refresh == null || refresh.IsStatic || refresh.ReturnType != typeof(void))
            {
                Logger.LogWarning("Unsupported proficiency window. Keeping its native buttons and labels.");
                return;
            }
            harmony.Patch(clone, prefix: new HarmonyMethod(typeof(AbilityTree), nameof(BeforeProficiencyButton)));
            harmony.Patch(refresh, postfix: new HarmonyMethod(typeof(AbilityTree), nameof(AfterProficiencyLabel)));
            Logger.LogInfo("Filtering inactive No Proficiency buttons and correcting the selection summary.");
        }

        // Only the three skip rows in the restored tables use this inert effect.
        // Large Shield itself and other mods' proficiency effects must stay native.
        private static readonly Guid SkipMarker = new Guid("1accc1df-3a42-508d-9afa-f5439086e0b7");

        private static GenericAbilityGameData SkipAbility(UnlockableAbility row)
        {
            var ability = row?.AddAbility as GenericAbilityGameData;
            var effects = ability?.StatusEffects;
            return effects != null && effects.Count == 1 && effects[0]?.ID == SkipMarker ? ability : null;
        }

        private static bool BeforeProficiencyButton(UICharacterCreationWeaponProficiencyPopulator __instance,
                                                    UnlockableAbility __0)
        {
            // Style.All creates even disabled buttons. Filter before grid navigation
            // is built, using the same eligibility check as the native button.
            if (__instance.Style != UICharacterCreationUnlockCategoryPopulator.Style.All ||
                SkipAbility(__0) == null) return true;
            var manager = UICharacterCreationManager.Instance;
            var core = manager ? manager.ActiveCharacter?.CoreData : null;
            return core == null || (!core.KnownUnlockables.Contains(__0.AddAbility) && __0.RequirementsMet(core));
        }

        private static void AfterProficiencyLabel(UICharacterProficiencyLine __instance)
        {
            // Native Refresh uses the shield grid key as the summary text.
            var skip = SkipAbility(__instance.SelectedObject);
            if (skip != null && __instance.Name) __instance.Name.text = skip.GetDisplayName();
        }

        private static void BeforeReload(UICharacterAbilityTreeGetter __instance)
        {
            // ReloadTrees destroys the old clones. Drop references before they
            // disappear and let the stock layout calculate unscaled bounds.
            if (!instance || instance.failed || __instance.ParentTable != instance.table) return;
            try { instance.Restore(); }
            catch (Exception e) { instance.StopFitting(e); }
        }

        private static void AfterReload(UICharacterAbilityTreeGetter __instance)
        {
            if (!instance || instance.failed || !Settings.AutoScale) return;
            try
            {
                var next = __instance.ParentTable;
                if (!next || next.transform.name != "TreeGrid") return;
                if (instance.table != next)
                {
                    instance.Detach();
                    if (ResourceManager.GetGameDataObject(EquippedBattleAxe) == null) return;
                    instance.table = next;
                    next.onReposition += instance.QueueFit;
                }
                instance.QueueFit();
            }
            catch (Exception e) { instance.StopFitting(e); }
        }

        private void QueueFit()
        {
            // A class change can rebuild three trees and reposition the table
            // several times. Observe their final bounds once without rebuilding.
            if (queued || failed || !Settings.AutoScale || !isActiveAndEnabled || !table || !table.isActiveAndEnabled) return;
            queued = true;
            StartCoroutine(AfterLayout());
        }

        private IEnumerator AfterLayout()
        {
            yield return new WaitForEndOfFrame();
            queued = false;
            if (!table || !table.isActiveAndEnabled || !Settings.AutoScale) yield break;
            try { Fit(); }
            catch (Exception e) { StopFitting(e); }
            finally { nodes.Clear(); }
        }

        private void Fit()
        {
            var grid = table.transform;
            var divider = grid.parent.Find("UIDivider_Description");
            var header = grid.parent.parent.Find("UISubHeader/SubHeaderBackground");
            if (!header) return;
            // The stock description divider starts disabled. The centered
            // header spans the rows. Reserve room for the rightmost PL lock.
            float edge = grid.parent.InverseTransformPoint(header.TransformPoint(new Vector3(.5f, 0f, 0f))).x - 60f;
            if (divider && divider.gameObject.activeInHierarchy)
                edge = Mathf.Min(edge, divider.localPosition.x);
            // Measure the real, currently visible clones, including disabled
            // choices and upgrades parented under lower-tier abilities.
            grid.GetComponentsInChildren(false, nodes);
            float right = 0f;
            foreach (var node in nodes)
            {
                var center = grid.InverseTransformPoint(node.transform.position);
                right = Mathf.Max(right, center.x + 35f); // 70-unit stock frame
            }
            if (!originalScales.TryGetValue(grid, out var nativeScale))
                nativeScale = grid.localScale;
            float width = edge - grid.localPosition.x;
            float ratio = Layout.FitRatio(width, right * nativeScale.x);
            if (ratio == 1f)
            {
                Restore();
                return;
            }

            // Scale X on the common parent so native hit targets, child links
            // and nodes move together. Leave Y alone to preserve Power Level
            // alignment. Only compensate the icon frames to keep them square.
            Scale(grid, ratio, 1f);
            foreach (var node in nodes)
            {
                var frame = node.transform.Find("IconFrame_Square");
                if (!frame) frame = node.transform.Find("IconFrame_Circle");
                if (frame) Scale(frame, 1f, ratio);
            }
        }

        private void Scale(Transform target, float x, float y)
        {
            if (!originalScales.TryGetValue(target, out var scale))
            {
                scale = target.localScale;
                originalScales.Add(target, scale);
            }
            var adjusted = new Vector3(scale.x * x, scale.y * y, scale.z);
            if (target.localScale != adjusted) target.localScale = adjusted;
        }

        private void Restore()
        {
            foreach (var entry in originalScales)
                if (entry.Key) entry.Key.localScale = entry.Value;
            originalScales.Clear();
        }

        private void Detach()
        {
            if (table) table.onReposition -= QueueFit;
            table = null;
            Restore();
        }

        private void StopFitting(Exception error)
        {
            failed = true;
            Detach();
            Logger.LogWarning("Restored the native ability tree after a layout error. " + error);
        }

        private void OnDestroy()
        {
            StopAllCoroutines();
            Detach();
            harmony.UnpatchSelf();
            instance = null;
        }
    }

    internal static class Layout
    {
        internal static float FitRatio(float width, float right)
        {
            const float dividerMargin = 14f;
            if (width <= dividerMargin || right <= width - dividerMargin) return 1f;
            return (width - dividerMargin) / right;
        }
    }
}
