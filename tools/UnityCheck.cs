// Isolated test player only. This assembly must never be packaged with the mod.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using Game;
using Game.GameData;
using Onyx;
using UnityEngine;

[BepInDependency("gliocchi.tncp.abilitytree", BepInDependency.DependencyFlags.SoftDependency)]
[BepInPlugin("local.tncp.unitytest", "TNCP local validation", "1.0.0")]
public sealed class UnityCheck : BaseUnityPlugin {
    sealed class Sample : IHasCharacterClasses {
        public Dictionary<CharacterClassGameData, CharacterClassLevelData> Classes =
            new Dictionary<CharacterClassGameData, CharacterClassLevelData>();
        public Dictionary<CharacterClassGameData, CharacterClassLevelData> GetAllClassLevelData() { return Classes; }
    }

    static void Load(GameDataManager manager, string path, bool partial) {
        GameDataBundle bundle = GameDataBundle.LoadJson(path, partial ? manager : null);
        if (partial) foreach (var obj in bundle.DataObjects) OfflineCheck.ModIds.Add(obj.ID);
        manager.OverrideGameDataObjects(bundle.DataObjects);
    }

    static void Check(GameDataManager manager, StreamWriter log, bool cap) {
        manager.UpdateAllReferences();
        var data = manager.GetGameDataObjects().ToDictionary(o => o.ID);
        var tables = data.Values.OfType<ClassProgressionTableGameData>()
            .Where(t => t.AbilityUnlocks.Any(r => r.AddAbilityID == new Guid("8ac7958e-d541-42af-9fab-712549730a54"))).ToList();
        if (tables.Count != 11) throw new Exception("Missing class tables");
        foreach (var table in tables) {
            int count = 0;
            foreach (var row in table.AbilityUnlocks) {
                if (row.AddAbility == null || row.AddAbility.ID != row.AddAbilityID)
                    throw new Exception(table.DebugName + " missing " + row.AddAbilityID);
                if (row.AddAbility.DebugName.StartsWith("Proficiency_")) count++;
            }
            if (count != 93) throw new Exception(table.DebugName + ": " + count + " modals");
            log.WriteLine(table.DebugName + " " + table.AbilityUnlocks.Length + " rows " + count + " modals");
        }
        var prog = (CharacterProgressionGameData)data[new Guid("cbefca9f-5fab-44f3-9497-74c3d4114150")];
        var global = (GlobalGameSettingsGameData)data[new Guid("eddfc852-ccb9-4884-b901-e77e8ca31b48")];
        log.WriteLine("Objects " + data.Count + " level cap " + global.BasePlayerLevelCap);
        if (global.BasePlayerLevelCap != (cap ? 33 : 20)) throw new Exception("Unexpected cap");
        var casters = data.Values.OfType<CharacterClassGameData>().Where(c => c.DebugName == "Wizard"
            || c.DebugName == "Druid" || c.DebugName == "Priest").ToList();
        var slots = typeof(SpellMax).GetMethod("SpellCastMaxLookup", BindingFlags.Static | BindingFlags.NonPublic);
        if (casters.Count != 3 || slots == null) throw new Exception("Missing caster or lookup");
        foreach (bool multi in new[]{false, true}) {
            var sample = new Sample();
            foreach (var cls in casters.Take(multi ? 2 : 1))
                sample.Classes.Add(cls, new CharacterClassLevelData(cls));
            foreach (int level in new[]{20,21,30,33}) {
                if (level > global.BasePlayerLevelCap) continue;
                int pl = prog.GetClassPowerLevel(multi, level);
                var status = "level=" + level + " multi=" + multi + " PL=" + pl
                    + " XP=" + CharacterStatsUtility.ExperienceNeededForLevel(level)
                    + " Empower=" + prog.GetNumSuperChargesAllowed(level)
                    + " Proficiencies=" + prog.GetWeaponProficiencyPoints(sample, level);
                foreach (var cls in casters) {
                    int total = 0;
                    for (int i = 1; i <= 9; ++i)
                        total += (int)slots.Invoke(null, new object[]{cls,pl,i});
                    status += " " + cls.DebugName + "=" + total;
                }
                log.WriteLine(status);
            }
        }
    }

    internal static bool BackgroundRule(OEIFormats.FlowCharts.ConditionalExpression expr) {
        foreach (var c in expr.Components) {
            var nested = c as OEIFormats.FlowCharts.ConditionalExpression;
            var call = c as OEIFormats.FlowCharts.ConditionalCall;
            if ((nested != null && BackgroundRule(nested)) ||
                (call != null && call.Data.FullName.Contains("ProgressionTableIsBackground"))) return true;
        }
        return false;
    }

    static void Progression(GameDataManager manager, StreamWriter log) {
        // Use only this isolated player's manager, before the title scene exists.
        GameState.MainThread = System.Threading.Thread.CurrentThread;
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        typeof(ResourceManager).GetField("s_gameDataManager", flags).SetValue(null, manager);
        typeof(ResourceManager).GetField("s_isGameDataInitialized", flags).SetValue(null, true);
        var data = manager.GetGameDataObjects().ToDictionary(o => o.ID);
        ScriptManager.LoadScripts();
        var tables = data.Values.OfType<ClassProgressionTableGameData>()
            .Where(t => t.AbilityUnlocks.Any(r => r.AddAbility.DebugName == "Unproficient_Weapon")).ToArray();
        var classes = tables.Select(t => t.AbilityUnlocks.First(r => r.AddAbility.DebugName == "Unproficient_Weapon")
            .Prerequisites.PowerLevelRequirement.Class).ToArray();
        var core = new CharacterStats.CoreData { IsPartyMember = true, IsPlayerCharacter = true, CharacterLevel = 20 };
        foreach (var cls in classes) core.AllClassLevelData.Add(cls, new CharacterClassLevelData(cls));
        var backgrounds = data.Values.OfType<CultureGameData>().Where(c => c.CharacterCreationBackgrounds.Count == 17)
            .SelectMany(c => c.CharacterCreationBackgrounds).Distinct().ToArray();
        log.WriteLine("Tester " + classes.Length + " classes " + backgrounds.Length + " backgrounds");
        if (classes.Length != 11 || backgrounds.Length != 29) throw new Exception("Missing classes or backgrounds");
        int trained = 0, grants = 0;
        for (int i = 0; i < classes.Length; i++) {
            core.AllClassLevelData[classes[i]].ClassLevel = 20;
            foreach (var row in tables[i].AbilityUnlocks.Where(r => r.AddAbility.DebugName.StartsWith("Proficiency_"))) {
                core.KnownUnlockables.Clear();
                if (row.RequirementsMet(core) || ScriptManager.EvaluateExpressionForProgressionTable(row.Prerequisites.VisibilityConditional, core))
                    throw new Exception("Untrained " + row.AddAbility.DebugName);
                var input = ((OEIFormats.FlowCharts.ConditionalCall)row.Prerequisites.Conditional.Components[0]).Data.Parameters[0];
                core.KnownUnlockables.Add(data[new Guid(input)]);
                if (!row.RequirementsMet(core) || !ScriptManager.EvaluateExpressionForProgressionTable(row.Prerequisites.VisibilityConditional, core))
                    throw new Exception("Blocked " + row.AddAbility.DebugName);
                core.AllClassLevelData[classes[i]].ClassLevel = 1;
                if (row.RequirementsMet(core)) throw new Exception("Early " + row.AddAbility.DebugName);
                core.AllClassLevelData[classes[i]].ClassLevel = 20;
                trained++;
            }
            core.KnownUnlockables.Clear();
            for (int j = i; j < classes.Length; j++) {
                core.AllClassLevelData[classes[j]].ClassLevel = 20;
                var unlocks = (j == i ? new[]{tables[i]} : new[]{tables[i],tables[j]}).SelectMany(t=>t.AbilityUnlocks).ToList();
                if (unlocks.Count(r => r.AddAbility.DebugName == "Unproficient_Weapon" && r.RequirementsMet(core)) != 1)
                    throw new Exception("Wrong penalty count " + i + "/" + j);
                var candidates = unlocks.Where(r => r.UnlockStyle == ProgressionUnlockStyle.AutoGrant
                    && r.Prerequisites.PowerLevelRequirement.MinimumPowerLevel == 5
                    && BackgroundRule(r.Prerequisites.Conditional)).ToList();
                foreach (var bg in backgrounds) {
                    core.Background = bg;
                    var active = candidates.Where(r => r.RequirementsMet(core)).ToList();
                    if (active.Count != 2 || active[0].AddAbilityID == active[1].AddAbilityID)
                        throw new Exception("Grants " + i + "/" + j + " " + bg.DebugName + " = " +
                            String.Join(",",active.Select(r=>r.AddAbility.DebugName).ToArray()));
                    grants++;
                }
                if (j != i) core.AllClassLevelData[classes[j]].ClassLevel = 0;
            }
            core.AllClassLevelData[classes[i]].ClassLevel = 0;
        }
        log.WriteLine("RequirementsMet: " + trained + " modal rows, " + grants + " background/class combinations.");
        ProficiencyButtons(data.Values.OfType<BaseProgressionTableAppendGameData>()
            .Single(t => t.DebugName == "TNCP_NoProficiency"), log);
    }

    static void ProficiencyButtons(BaseProgressionTableAppendGameData skip, StreamWriter log) {
        // Exercise the installed UI types without loading a scene or a player save.
        var plugin = BepInEx.Bootstrap.Chainloader.PluginInfos["gliocchi.tncp.abilitytree"].Instance.GetType();
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        var filter = plugin.GetMethod("BeforeProficiencyButton", flags);
        var marker = plugin.GetMethod("SkipAbility", flags);
        var host = new GameObject("ProficiencyTest");
        host.SetActive(false);
        var grid = host.AddComponent<Game.UI.UICharacterCreationWeaponProficiencyPopulator>();
        var manager = host.AddComponent<Game.UI.UICharacterCreationManager>();
        var singleton = typeof(Game.UI.UICharacterCreationManager).BaseType.GetField("s_instance", flags);
        var previous = singleton.GetValue(null);
        try {
            singleton.SetValue(null, manager);
            var core = new CharacterStats.CoreData { CharacterLevel = 1, IsPartyMember = true, IsPlayerCharacter = true };
            manager.ActiveCharacter = new Game.UI.CharacterCreationCharacter { CoreData = core };
            grid.Style = Game.UI.UICharacterCreationUnlockCategoryPopulator.Style.All;
            var rows = skip.BaseTable.GetAbilities();
            var normal = rows.Where(r => !r.AddAbility.DebugName.StartsWith("WeaponProficiency_None")).ToArray();
            if (normal.Length != 31 || rows.Count != 34) throw new Exception("Proficiency row count " + rows.Count);
            foreach (var row in normal) {
                if (!(bool)filter.Invoke(null,new object[]{grid,row}) || marker.Invoke(null,new object[]{row}) != null)
                    throw new Exception("Native proficiency changed: " + row.AddAbility.DebugName);
            }
            for (int i = 0; i < 6; i++) {
                var shown = skip.AbilityUnlocks.Where(r => (bool)filter.Invoke(null,new object[]{grid,r})).Single();
                if (shown.AddAbilityID != skip.AbilityUnlocks[i % 3].AddAbilityID ||
                    !object.ReferenceEquals(marker.Invoke(null,new object[]{shown}), shown.AddAbility))
                    throw new Exception("Wrong skip button or label source at " + i);
                core.KnownUnlockables.RemoveAll(a => a.ID == shown.RemoveAbilityID);
                core.KnownUnlockables.Add(shown.AddAbility);
            }
            log.WriteLine("Proficiency grid: 31 native buttons unchanged, one eligible skip and correct label source over 6 choices.");
        } finally {
            singleton.SetValue(null,previous);
            UnityEngine.Object.Destroy(host);
        }
    }

    static Transform Child(Transform parent, string name, float x) {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = new Vector3(x, 0, 0);
        return t;
    }

    static void Layout(StreamWriter log) {
        // No prefabs or game state are required. Instantiate the real component
        // types with their UI listeners disabled and exercise the plugin on
        // synthetic transforms matching the installed grid and header units.
        var info = BepInEx.Bootstrap.Chainloader.PluginInfos["gliocchi.tncp.abilitytree"];
        var plugin = info.Instance;
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var type = plugin.GetType();
        var panel = new GameObject("TestPanel").transform;
        var title = Child(Child(panel,"UISubHeader",0),"SubHeaderBackground",0);
        title.localScale = new Vector3(1671f, 60f, 1);
        var body = Child(panel,"Body",0);
        var divider = Child(body,"UIDivider_Description",506f);
        var grid = Child(body,"TreeGrid",-770.8f);
        var table = grid.gameObject.AddComponent<UITable>();
        type.GetField("table",flags).SetValue(plugin, table);
        var fit = type.GetMethod("Fit",flags);
        var restore = type.GetMethod("Restore",flags);
        int count = 0;
        foreach (int total in new[]{12,20,21,31,45}) {
            while (count < total) {
                var node = Child(grid, "Ability", 35f + 75f * count);
                node.gameObject.SetActive(false);
                node.gameObject.AddComponent<Game.UI.UICharacterCreationAbilityTreeNode>().enabled = false;
                Child(node, count % 2 == 0 ? "IconFrame_Circle" : "IconFrame_Square", 0);
                node.gameObject.SetActive(true);
                count++;
            }
            foreach (bool hasDivider in new[]{false,true}) {
                divider.gameObject.SetActive(hasDivider);
                fit.Invoke(plugin,null);
                float scale = grid.localScale.x;
                float edge = hasDivider ? 506f : 775.5f;
                float actual = grid.localPosition.x + (75f * count - 5f) * scale;
                if (actual > edge - 13.99f || grid.localScale.y != 1f || scale > 1f || scale <= 0f)
                    throw new Exception("Overflow in layout: " + count + " edge " + actual);
                if (System.Math.Abs(grid.GetChild(count-1).GetChild(0).localScale.y - scale) > 0.001f)
                    throw new Exception("Icon aspect mismatch");
                restore.Invoke(plugin,null);
                if (grid.localScale != Vector3.one || grid.GetChild(0).GetChild(0).localScale != Vector3.one)
                    throw new Exception("Failed to restore native grid");
                log.WriteLine("Synthetic Unity grid " + total + " divider=" + hasDivider + " ratio=" + scale);
            }
        }
    }

    void Awake() {
        string root = Paths.GameRootPath;
        string marker = Path.Combine(root, "tncp-test.txt");
        if (!Application.isBatchMode || !File.Exists(marker) ||
            !Environment.GetCommandLineArgs().Contains("-tncp-isolated-check")) return;
        int code = 1;
        using (var log = new StreamWriter(Path.Combine(root, "result.txt"))) {
            log.AutoFlush = true;
            try {
                string[] dirs = File.ReadAllLines(marker);
                OfflineCheck.VerifyIsolation(root);
                var args=Environment.GetCommandLineArgs();
                bool cap=!args.Contains("-tncp-level20");
                bool final=args.Contains("-tncp-level33");
                if(cap && !final) SettingsCheck.RestoreProbeDefaults(root,log);
                log.WriteLine("Core folder: " + Path.GetFileName(dirs[1]));
                var manager = new GameDataManager();
                var files = Directory.GetDirectories(dirs[0], "*exported").OrderBy(s => s)
                    .SelectMany(d => Directory.GetFiles(Path.Combine(d,"design/gamedata"),"*.gamedatabundle")).ToArray();
                foreach (string path in files) Load(manager, path, false);
                manager.UpdateAllReferences();
                log.WriteLine("Unity " + Application.unityVersion + " official files " + files.Length
                    + " objects " + manager.GetGameDataObjects().Count());
                if(manager.GetGameDataObjects().OfType<GlobalGameSettingsGameData>().Single().BasePlayerLevelCap!=20)
                    throw new Exception("Plugin raised the cap without the TNCP core");
                var core=ModManager.GetAllModData().Single();
                if(!core.Exists || !core.Enabled || !String.Equals(Path.GetFullPath(core.AbsoluteDirectory),
                    Path.GetFullPath(dirs[1]),StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Deadfire did not discover the staged TNCP core");
                log.WriteLine("Native mod discovery: one enabled core, version "+core.Manifest.ModVersion);
                foreach (string path in Directory.GetFiles(dirs[1],"*.gamedatabundle",SearchOption.AllDirectories).OrderBy(s=>s))
                    Load(manager, path, true);
                Check(manager,log,cap);
                log.WriteLine("Single installed core, startup level "+(cap?33:20));
                if(!final) {
                    Progression(manager, log);
                    OfflineCheck.Run(manager, log, cap);
                    if(cap) Layout(log);
                    SettingsCheck.Run(manager, dirs, log, core, cap);
                }
                log.WriteLine("PASS");
                code = 0;
            } catch (Exception error) { log.WriteLine(error); log.WriteLine("FAIL"); }
        }
        // End only the disposable command-line player before any campaign loads.
        Environment.Exit(code);
    }
}
