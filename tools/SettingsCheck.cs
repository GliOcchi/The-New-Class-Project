// Runs only in the disposable Unity player started by Run-UnityCheck.ps1.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using GripDigital.Poe2;
using GripDigital.Poe2.UI;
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

    internal static void RestoreProbeDefaults(string root,StreamWriter log)
    {
        // An interrupted settings matrix may have persisted non-default rules.
        var plugin=BepInEx.Bootstrap.Chainloader.PluginInfos["gliocchi.tncp.abilitytree"].Instance;
        var expected=Path.Combine(root,"BepInEx","config","gliocchi.tncp.abilitytree.cfg");
        if(!String.Equals(Path.GetFullPath(plugin.Config.ConfigFilePath),expected,StringComparison.OrdinalIgnoreCase))
            throw new Exception("Expected isolated BepInEx settings");
        var settings=plugin.GetType().Assembly.GetType("TNCP.Settings",true);
        var entries=(ConfigEntry<bool>[])settings.GetField("entries",Hidden).GetValue(null);
        foreach(var entry in entries.Where(e=>e!=null && !e.Value))
        {
            log.WriteLine("Reset previous test setting: "+entry.Definition.Key);
            entry.Value=true;
        }
    }

    internal static void Run(GameDataManager manager, string[] dirs, StreamWriter log,ModData coreMod,bool raised)
    {
        var plugin = BepInEx.Bootstrap.Chainloader.PluginInfos["gliocchi.tncp.abilitytree"].Instance;
        var dll = plugin.GetType().Assembly;
        var settings = dll.GetType("TNCP.Settings",true);
        var options = (ConfigEntry<bool>[])settings.GetField("entries", Hidden).GetValue(null);
        if (options.Length != 5 || options.Any(x=>x==null) || options[2].Definition.Key!="Level Cap 33")
            throw new Exception("Expected five settings including the integrated Level Cap 33");
        if (ModManager.GetAllModData().Count!=1 || options[2].Value!=raised)
            throw new Exception("Expected only TNCP and the saved cap setting");
        if(!raised)
        {
            Menu(dll,options[2],coreMod,log);
            return;
        }
        Saves(dll,dirs.Length>2?dirs[2]:null,log);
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
                var changes=new[]{restricted,bonus,true,training,accuracy};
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
                            int before=i==j?8:12;
                            core.CharacterLevel=core.AllClassLevelData[classIds[i]].ClassLevel=core.AllClassLevelData[classIds[j]].ClassLevel=before;
                            if(candidates.Any(r=>r.RequirementsMet(core))) throw new Exception("Early passive in mode "+mode);
                            core.CharacterLevel=core.AllClassLevelData[classIds[i]].ClassLevel=core.AllClassLevelData[classIds[j]].ClassLevel=before+1;
                            if(!candidates.Where(r=>r.RequirementsMet(core)).SequenceEqual(eligible))
                                throw new Exception("PL5 passive mismatch in mode "+mode);
                            core.CharacterLevel=core.AllClassLevelData[classIds[i]].ClassLevel=core.AllClassLevelData[classIds[j]].ClassLevel=20;
                            cases++;
                        }
                        if(i!=j) core.AllClassLevelData[classIds[j]].ClassLevel=0;
                    }
                    core.AllClassLevelData[classIds[i]].ClassLevel=0;
                }
                if(cases!=1914 || modalTests!=1023) throw new Exception("Incomplete settings coverage");
                log.WriteLine("Settings mode "+mode+": restrictions="+restricted+" bonuses="+bonus+
                    " training="+training+" accuracy="+accuracy+" | "+cases+" passive cases at PL4, PL5 and level 20, "+modalTests+" modal gates.");
            }
        }
        finally
        {
            foreach(var entry in options) if(entry!=null) entry.Value=true;
            plugin.Config.Save();
        }
        Menu(dll,options[2],coreMod,log);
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

    // Synthetic scene envelope with records serialized by the game. Only the
    // save guard reads it. This is deliberately not a playable campaign.
    static void PartyFile(string path, params int[] levels)
    {
        using (var stream=new MemoryStream())
        using (var writer=new BinaryWriter(stream))
        using (var archive=new Ionic.Zip.ZipFile())
        {
            writer.Write(1);
            writer.Write(1);
            writer.Write(CharacterClassLevelData.TypeID.ToByteArray());
            writer.Write(CharacterClassLevelData.SaveVersion);
            writer.Write(levels.Length);
            foreach (int level in levels)
            {
                writer.Write(CharacterClassLevelData.TypeID.ToByteArray());
                new CharacterClassLevelData {ClassLevel=level}.Save(writer);
            }
            archive.AddEntry("crosssceneobjects.lvl",stream.ToArray());
            archive.Save(path);
        }
    }

    static void CapMenu(Component menu,ConfigEntry<bool> cap,StreamWriter log)
    {
        string profile=OfflineCheck.VerifyIsolation(BepInEx.Paths.GameRootPath);
        string saves=SaveLoadUtils.SaveGamePath;
        Directory.CreateDirectory(saves);
        if (Directory.GetFiles(saves,"*.savegame").Length!=0) throw new Exception("Unexpected test saves");
        string party=Path.Combine(saves,"party.savegame");
        string extra=Path.Combine(saves,"second.savegame");
        var type=menu.GetType();
        var status=(TextMeshPro)type.GetField("status",Local).GetValue(menu);
        var confirm=type.GetField("confirming",Local);
        var apply=(UIMultiSpriteImageButton)type.GetField("apply",Local).GetValue(menu);
        var toggle=((UIMultiSpriteImageButton[])type.GetField("toggles",Local).GetValue(menu))[2];
        var scan=type.GetMethod("CheckSaves",Local);
        var before=File.Exists(profile)?File.ReadAllText(profile):null;
        try
        {
            bool enabled=!cap.Value;
            PartyFile(party,1,20,7);
            if(!enabled) foreach (int level in new[]{21,33,0,20})
            {
                if(level==0) PartyFile(extra);
                else PartyFile(extra,2,level,5);
                // An inactive UI fixture has no coroutine scheduler.
                var routine=(System.Collections.IEnumerator)scan.Invoke(menu,null);
                while(routine.MoveNext()) {}
                if((bool)confirm.GetValue(menu)!=(level<=20) || !cap.Value ||
                    (level>20 && !status.text.Contains("still on")) ||
                    status.text.Contains("could not be checked")!=(level==0) ||
                    (File.Exists(profile)?File.ReadAllText(profile):null)!=before)
                    throw new Exception("Save guard "+level+" "+status.text);
                if(level==0)
                {
                    toggle.onClick.Trigger(toggle.gameObject);
                    toggle.onClick.Trigger(toggle.gameObject);
                    if((bool)confirm.GetValue(menu)) throw new Exception("Stale confirmation");
                }
                File.Delete(extra);
            }
            if(!enabled) log.WriteLine("Integrated cap guard: 21/33 blocked, unknown warned, 20 confirmed.");
            apply.onClick.Trigger(apply.gameObject);
            cap.ConfigFile.Reload();
            if(!status.text.Contains("Restart Deadfire") || cap.Value!=enabled)
                throw new Exception("Apply cap "+enabled+" "+status.text);
            if(ModManager.GetAllModData().Count!=1 || !ModManager.GetAllModData()[0].Enabled ||
                (File.Exists(profile)?File.ReadAllText(profile):null)!=before)
                throw new Exception("The cap switch changed Deadfire's mod list");
            type.GetMethod("Close",Local).Invoke(menu,null);
            type.GetMethod("Open",Local).Invoke(menu,null);
            if(((bool[])type.GetField("pending",Local).GetValue(menu))[2]!=enabled)
                throw new Exception("Reopened settings lost cap");
        }
        finally { File.Delete(party); File.Delete(extra); }
        log.WriteLine("Integrated cap Apply="+cap.Value+"; one unchanged native mod, config reload and menu reopen OK.");
    }

    static void Menu(Assembly dll,ConfigEntry<bool> cap,ModData core,StreamWriter log)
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
        var buttons=(UIMultiSpriteImageButton[])menuType.GetField("toggles",Local).GetValue(menu);
        if(buttons.Length!=5 || buttons[2].name!="TNCP Level Cap 33" ||
            buttons.Any(b=>b.name.Contains("Scaling"))) throw new Exception("Unexpected TNCP settings controls");
        for(int i=0;i<buttons.Length;i++)
        {
            if(i>0 && buttons[i-1].transform.localPosition.y-buttons[i].transform.localPosition.y<50)
                throw new Exception("Crowded settings rows");
            var selected=pending[i];
            buttons[i].onClick.Trigger(buttons[i].gameObject);
            if(pending[i]==selected)throw new Exception("Toggle "+i);
            var next=i+1<buttons.Length?buttons[i+1]:(UIMultiSpriteImageButton)menuType.GetField("apply",Local).GetValue(menu);
            if(NavigationFactory.Get<MultiSpriteButtonNavigation>(buttons[i]).NavDown!=NavigationFactory.Get<MultiSpriteButtonNavigation>(next))
                throw new Exception("Controller navigation "+i);
            var help=(TextMeshPro)menuType.GetField("help",Local).GetValue(menu);
            if(String.IsNullOrEmpty(help.text))throw new Exception("Missing tooltip");
        }
        menuType.GetMethod("Defaults",Local).Invoke(menu,null);
        if(pending.Count(v=>v)!=5)throw new Exception("Expected all settings on");
        if(options.RefreshModButton.GetComponentInChildren<TextMeshPro>(true).text=="TNCP Settings")
            throw new Exception("Native button was relabeled");
        try
        {
            menuType.GetMethod("Close",Local).Invoke(menu,null);
            var entry=(UIMultiSpriteImageButton)menuType.GetField("entry",Local).GetValue(menu);
            if(!entry.gameObject.activeSelf || globals.childCount!=3 || globals.GetChild(1)!=entry.transform ||
                System.Math.Abs(globals.GetChild(0).localPosition.x+311)>0.01 ||
                System.Math.Abs(globals.GetChild(2).localPosition.x-311)>0.01)
                throw new Exception("Mod Manager button spacing or visibility");
            entry.onClick.Trigger(entry.gameObject);
            pending=(bool[])menuType.GetField("pending",Local).GetValue(menu);
            if(pending[2]!=cap.Value) throw new Exception("Saved cap did not appear");
            buttons[2].onClick.Trigger(buttons[2].gameObject);
            if(pending[2]==cap.Value) throw new Exception("Cap edit was not staged");
            menuType.GetMethod("Close",Local).Invoke(menu,null);
            entry.onClick.Trigger(entry.gameObject);
            if(((bool[])menuType.GetField("pending",Local).GetValue(menu))[2]!=cap.Value)
                throw new Exception("Back retained pending edit");
            buttons[2].onClick.Trigger(buttons[2].gameObject);
            CapMenu(menu,cap,log);
            menuType.GetMethod("Close",Local).Invoke(menu,null);
            core.Enabled=false;
            menuType.GetMethod("ShowEntry",Local).Invoke(menu,null);
            if(entry.gameObject.activeSelf || grid.cellWidth!=360) throw new Exception("Core disabled");
        }
        finally { core.Enabled=true; }
        UnityEngine.Object.Destroy(host);
        log.WriteLine("Native Options fixture: five toggles, English help, defaults, back, spacing, staged cap changes and disabled core.");
    }
}
