// Runs only in the disposable Unity player started by Run-UnityCheck.ps1.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using Game;
using Game.GameData;
using Game.UI;
using Onyx;
using TMPro;
using UnityEngine;

internal static class SettingsCheck
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
    const BindingFlags Local = BindingFlags.NonPublic | BindingFlags.Instance;

    internal static void Run(GameDataManager manager, string[] dirs, StreamWriter log)
    {
        var plugin = BepInEx.Bootstrap.Chainloader.PluginInfos["gliocchi.tncp.abilitytree"].Instance;
        var dll = plugin.GetType().Assembly;
        var settings = dll.GetType("TNCP.Settings",true);
        var options = (ConfigEntry<bool>[])settings.GetField("entries", Hidden).GetValue(null);
        if (options.Length != 6 || options[2] != null || options.Count(x => x != null) != 5)
            throw new Exception("Expected five BepInEx switches and a native cap switch");
        if (ModManager.GetAllModData().Count != 0) throw new Exception("Probe requires an isolated mod list");
        Menu(dll,settings,dirs,log);
        Saves(dll,dirs.Length > 3 ? dirs[3] : null, log);
        var objects = manager.GetGameDataObjects().ToArray();
        var backgrounds = objects.OfType<CultureGameData>().Where(c=>c.CharacterCreationBackgrounds.Count==17)
            .SelectMany(c=>c.CharacterCreationBackgrounds).Distinct().ToArray();
        var original = objects.OfType<ClassProgressionTableGameData>()
            .Where(t=>t.AbilityUnlocks.Any(r=>r.AddAbility.DebugName=="Unproficient_Weapon")).ToArray();
        var classIds = original.Select(t=>t.AbilityUnlocks.First(r=>r.AddAbility.DebugName=="Unproficient_Weapon")
            .Prerequisites.PowerLevelRequirement.Class).ToArray();
        var passiveIds = new HashSet<Guid>(original[0].AbilityUnlocks.Where(r=>r.UnlockStyle==ProgressionUnlockStyle.AutoGrant &&
            r.Prerequisites.PowerLevelRequirement.MinimumPowerLevel==5 && UnityCheck.BackgroundRule(r.Prerequisites.Conditional))
            .Select(r=>r.AddAbilityID));
        var tables = original.Select(t=>t.ID).ToArray();
        var paths = Directory.GetFiles(Path.Combine(dirs[1],"classes"),"pt_*.gamedatabundle",SearchOption.AllDirectories)
            .Concat(new[]{Path.Combine(dirs[1],"proficiencies","a_overrides.gamedatabundle")}).ToArray();
        if (passiveIds.Count != 28 || tables.Length != 11) throw new Exception("Incorrect passive inputs");
        try
        {
            for (int mode=0;mode<4;mode++)
            {
                bool restricted=(mode&1)!=0, bonus=(mode&2)!=0;
                bool training=restricted==bonus, accuracy=restricted;
                // Keep the native cap switch absent. Only the disposable BepInEx
                // config is writable in this test. Never call SetEnabled here.
                var changes=new[]{restricted,bonus,false,training,accuracy,bonus};
                settings.GetMethod("Apply",Hidden).Invoke(null,new object[]{changes});
                plugin.Config.Reload();
                if (!changes.SequenceEqual((bool[])settings.GetMethod("Read",Hidden).Invoke(null,null)))
                    throw new Exception("Settings did not round-trip");
                foreach (var path in paths)
                    manager.OverrideGameDataObjects(GameDataBundle.LoadJson(path,manager).DataObjects);
                manager.UpdateAllReferences();
                var effect=(StatusEffectGameData)manager.GetGameDataObject(new Guid("da9a4870-1c9c-4304-bb89-064ddf14b2ef"));
                if (effect.BaseValue != (accuracy?-15:0)) throw new Exception("Accuracy option "+effect.BaseValue);
                var core=new CharacterStats.CoreData{CharacterLevel=20,IsPartyMember=true,IsPlayerCharacter=true};
                foreach(var cls in classIds) core.AllClassLevelData.Add(cls,new CharacterClassLevelData(cls));
                var live=tables.Select(id=>(ClassProgressionTableGameData)manager.GetGameDataObject(id)).ToArray();
                var sets=live.Select(t=>t.GetAbilities().Where(r=>passiveIds.Contains(r.AddAbilityID) &&
                    r.Prerequisites.PowerLevelRequirement.MinimumPowerLevel==5).ToArray()).ToArray();
                int cases=0, modalTests=0;
                for (int i=0;i<live.Length;i++)
                {
                    core.AllClassLevelData[classIds[i]].ClassLevel=20;
                    foreach (var modal in live[i].GetAbilities().Where(r=>r.AddAbility.DebugName.StartsWith("Proficiency_")))
                    {
                        if (modal.RequirementsMet(core)==training || ScriptManager.EvaluateExpressionForProgressionTable(
                            modal.Prerequisites.VisibilityConditional,core)==training) throw new Exception("Training "+modal.AddAbility.DebugName);
                        core.AllClassLevelData[classIds[i]].ClassLevel=1;
                        if (modal.RequirementsMet(core)) throw new Exception("Lost power level requirement");
                        core.AllClassLevelData[classIds[i]].ClassLevel=20;
                        modalTests++;
                    }
                    for (int j=i;j<live.Length;j++)
                    {
                        core.AllClassLevelData[classIds[j]].ClassLevel=20;
                        var candidates=i==j?sets[i]:sets[i].Concat(sets[j]).ToArray();
                        foreach(var bg in backgrounds)
                        {
                            core.Background=bg;
                            var visible=candidates.Where(r=>ScriptManager.EvaluateExpressionForProgressionTable(
                                r.Prerequisites.VisibilityConditional,core)).ToList();
                            var eligible=candidates.Where(r=>r.RequirementsMet(core)).ToList();
                            if (eligible.Count!=(restricted?2:28) || eligible.Distinct().Count()!=eligible.Count ||
                                eligible.Select(r=>r.AddAbilityID).Distinct().Count()!=eligible.Count ||
                                eligible.Count(r=>r.UnlockStyle==ProgressionUnlockStyle.AutoGrant)!=(bonus?2:0) ||
                                !visible.SequenceEqual(eligible))
                                throw new Exception("Mode "+mode+" "+bg.DebugName+" "+i+"/"+j+" rows "+eligible.Count+" visible "+visible.Count);
                            cases++;
                        }
                        if(i!=j) core.AllClassLevelData[classIds[j]].ClassLevel=0;
                    }
                    core.AllClassLevelData[classIds[i]].ClassLevel=0;
                }
                if(cases!=1914 || modalTests!=1023) throw new Exception("Incomplete settings coverage");
                log.WriteLine("Settings mode "+mode+": restrictions="+restricted+" bonuses="+bonus+
                    " training="+training+" accuracy="+accuracy+" | "+cases+" passive cases, "+modalTests+" modal gates.");
            }
        }
        finally
        {
            foreach(var entry in options) if(entry!=null) entry.Value=true;
            plugin.Config.Save();
        }
    }

    static void Saves(Assembly dll,string folder,StreamWriter log)
    {
        var type=dll.GetType("TNCP.SaveLevels",true);
        var parse=type.GetMethod("HighestLevel",Hidden);
        var buffer=new byte[92];
        Array.Copy(BitConverter.GetBytes(1),0,buffer,0,4);
        Array.Copy(BitConverter.GetBytes(1),0,buffer,4,4);
        CharacterClassLevelData.TypeID.ToByteArray().CopyTo(buffer,8);
        BitConverter.GetBytes(2).CopyTo(buffer,24);
        CharacterClassLevelData.TypeID.ToByteArray().CopyTo(buffer,32);
        foreach(int value in new[]{20,21,33})
        {
            BitConverter.GetBytes(value).CopyTo(buffer,84);
            if((int)parse.Invoke(null,new object[]{buffer})!=value) throw new Exception("Level check "+value);
        }
        if((int)parse.Invoke(null,new object[]{new byte[6]})!=-1) throw new Exception("Truncated save");
        int checkedFiles=0;
        if(!String.IsNullOrEmpty(folder))
            foreach(var path in Directory.GetFiles(folder,"*.savegame"))
            {
                if((int)type.GetMethod("Read",Hidden).Invoke(null,new object[]{path})<=0)
                    throw new Exception("Could not read the level of a reference save");
                checkedFiles++;
            }
        log.WriteLine("Level guard parser: 20, 21, 33, truncated input and "+checkedFiles+" read-only reference saves.");
    }

    static Transform Child(Transform parent,string name)
    {
        var obj=new GameObject(name);
        obj.transform.SetParent(parent,false);
        return obj.transform;
    }

    static void Menu(Assembly dll,Type settings,string[] dirs,StreamWriter log)
    {
        var host=new GameObject("OptionsFixture");
        host.SetActive(false);
        var options=host.AddComponent<UIOptionsManager>();
        options.NormalSubWindow=host;
        var root=Child(host.transform,"UnlitContent");
        var manager=Child(root,"ModManager");
        var globals=Child(Child(manager,"UnlitContent"),"GlobalButtons");
        var grid=globals.gameObject.AddComponent<UIGrid>();
        grid.cellWidth=360;
        grid.horizontalAlignment=UIGrid.Alignment.Center;
        grid.hideInactive=true;
        Child(globals,"BUT_ViewDocs").gameObject.AddComponent<UIMultiSpriteImageButton>();
        var refresh=Child(globals,"BUT_Refresh");
        options.RefreshModButton=refresh.gameObject.AddComponent<UIMultiSpriteImageButton>();
        var source=Child(Child(Child(root,"Game"),"GridLayoutCheckboxes"),"00_QuestUpdates");
        foreach(var p in new[]{refresh,source})
        {
            var text=new GameObject("Label",typeof(RectTransform));
            text.SetActive(false);
            text.transform.SetParent(p,false);
            text.AddComponent<TextMeshPro>();
            text.SetActive(true);
        }
        var menuType=dll.GetType("TNCP.OptionsMenu",true);
        menuType.GetMethod("Attach",Hidden).Invoke(null,new object[]{options});
        var menu=manager.GetComponent(menuType);
        if(!menu || !(bool)menuType.GetField("ready",Local).GetValue(menu))throw new Exception("Menu creation failed");
        menuType.GetMethod("Open",Local).Invoke(menu,null);
        var pending=(bool[])menuType.GetField("pending",Local).GetValue(menu);
        for(int i=0;i<6;i++)
        {
            menuType.GetMethod("Toggle",Local).Invoke(menu,new object[]{i});
            if(pending[i])throw new Exception("Toggle "+i);
            var help=(TextMeshPro)menuType.GetField("help",Local).GetValue(menu);
            if(String.IsNullOrEmpty(help.text))throw new Exception("Missing tooltip");
        }
        menuType.GetMethod("Defaults",Local).Invoke(menu,null);
        if(pending.Count(v=>v)!=5 || pending[2])throw new Exception("Expected defaults with cap absent");
        if(options.RefreshModButton.GetComponentInChildren<TextMeshPro>(true).text=="TNCP Settings")
            throw new Exception("Native button was relabeled");
        // Exercise the native lookup and new button order with temporary ModData
        // records. Leave the real mod profile outside this isolated player.
        var list=(List<ModData>)typeof(ModManager).GetField("s_installedMods",Hidden).GetValue(null);
        var core=new ModData(dirs[1], true);
        var cap=new ModData(dirs[2], true);
        try
        {
            list.Add(core);
            list.Add(cap);
            menuType.GetMethod("Close",Local).Invoke(menu,null);
            var entry=(UIMultiSpriteImageButton)menuType.GetField("entry",Local).GetValue(menu);
            if(!entry.gameObject.activeSelf || globals.childCount!=3 || globals.GetChild(1)!=entry.transform ||
                System.Math.Abs(globals.GetChild(0).localPosition.x+311)>0.01 ||
                System.Math.Abs(globals.GetChild(2).localPosition.x-311)>0.01)
                throw new Exception("Mod Manager button spacing or visibility");
            entry.onClick.Trigger(entry.gameObject);
            pending=(bool[])menuType.GetField("pending",Local).GetValue(menu);
            if(!pending[2]) throw new Exception("Installed cap did not appear");
            var buttons=(UIMultiSpriteImageButton[])menuType.GetField("toggles",Local).GetValue(menu);
            buttons[2].onClick.Trigger(buttons[2].gameObject);
            if(pending[2] || !cap.Enabled) throw new Exception("Cap edit was not staged");
            menuType.GetMethod("Close",Local).Invoke(menu,null);
            cap.Enabled=false;
            if(((bool[])settings.GetMethod("Read",Hidden).Invoke(null,null))[2])
                throw new Exception("Native cap state lost");
            core.Enabled=false;
            menuType.GetMethod("ShowEntry",Local).Invoke(menu,null);
            if(entry.gameObject.activeSelf || grid.cellWidth!=360) throw new Exception("Core disabled");
        }
        finally { list.Remove(core); list.Remove(cap); }
        UnityEngine.Object.Destroy(host);
        log.WriteLine("Native Options fixture: six toggles, English help, defaults, back, three-button spacing, staged cap changes, disabled core and absent cap.");
    }
}
