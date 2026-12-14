using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using Game;
using Game.UI;
using HarmonyLib;
using UnityEngine;

[assembly: AssemblyVersion("2.0.0.0")]

namespace TNCP
{
    [BepInPlugin(Id, "The New Class Project - Ability Tree", "2.0.0")]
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
            var target = AccessTools.DeclaredMethod(typeof(UICharacterAbilityTreeGetter), "ReloadTrees", Type.EmptyTypes);
            if (target == null || target.ReturnType != typeof(void) || target.IsStatic)
            {
                Logger.LogWarning("Unsupported ability tree. Leaving the native layout unchanged.");
                return;
            }
            instance = this;
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(AbilityTree), nameof(BeforeReload)),
                         postfix: new HarmonyMethod(typeof(AbilityTree), nameof(AfterReload)));
            Logger.LogInfo("Watching the ability selection window for crowded trees.");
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
            if (!instance || instance.failed) return;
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
            if (queued || failed || !isActiveAndEnabled || !table || !table.isActiveAndEnabled) return;
            queued = true;
            StartCoroutine(AfterLayout());
        }

        private IEnumerator AfterLayout()
        {
            yield return new WaitForEndOfFrame();
            queued = false;
            if (!table || !table.isActiveAndEnabled) yield break;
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
