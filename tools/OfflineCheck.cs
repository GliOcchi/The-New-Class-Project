// Native rules in the private headless player. No campaign, party or scene is loaded.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game;
using Game.GameData;
using Onyx;
using OEIFormats.FlowCharts;

internal static class OfflineCheck
{
    internal static readonly HashSet<Guid> ModIds = new HashSet<Guid>();
    const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;

    internal static string VerifyIsolation(string root)
    {
        var path = (string)typeof(ModManager).GetProperty("ModConfigurationPath",Hidden).GetValue(null,null);
        if (path != Path.Combine(root,"test-modconfig.json") || SaveLoadUtils.SaveGamePath != Path.Combine(root,"test-saves"))
            throw new Exception("Test profile redirection absent. Refusing to apply settings.");
        return path;
    }

    internal static void Run(GameDataManager manager, StreamWriter log, bool cap)
    {
        var data = manager.GetGameDataObjects().ToDictionary(o=>o.ID);
        var tables = data.Values.OfType<ClassProgressionTableGameData>()
            .Where(t=>t.AbilityUnlocks.Any(r=>r.AddAbility.DebugName=="Unproficient_Weapon")).ToArray();
        var classes = tables.Select(t=>t.AbilityUnlocks.First(r=>r.AddAbility.DebugName=="Unproficient_Weapon")
            .Prerequisites.PowerLevelRequirement.Class).ToArray();
        var subs = data.Values.OfType<CharacterSubClassGameData>()
            .Where(s=>!s.HideInCharacterCreation && classes.Contains(s.ForClass)).ToArray();
        var hexer = subs.Single(s=>s.DebugName=="Wizard_Hexer");
        int max = cap ? 33 : 20;
        if (GlobalGameSettingsGameData.Instance.BasePlayerLevelCap != max) throw new Exception("Stale cap");
        var prog = CharacterProgressionGameData.Instance;
        var core = new CharacterStats.CoreData {IsPartyMember=true, IsPlayerCharacter=true};
        foreach (var cls in classes) core.AllClassLevelData.Add(cls,new CharacterClassLevelData(cls));
        var wizard = core.AllClassLevelData[hexer.ForClass];
        var second = core.AllClassLevelData[classes.First(c=>c.DebugName=="Fighter")];
        var lookup = typeof(SpellMax).GetMethod("SpellCastMaxLookup",Hidden);
        var casters = classes.Where(c=>new[]{"Wizard","Priest","Druid"}.Contains(c.DebugName)).ToArray();
        int slots = 0, records = 0;
        foreach (bool multi in new[]{false,true})
        {
            int total = 0;
            var previous = new int[casters.Length,9];
            for (int level=1;level<=max;level++)
            {
                core.CharacterLevel = wizard.ClassLevel = level;
                wizard.CharacterSubClass = hexer;
                second.ClassLevel = multi ? level : 0;
                int expected = multi ? (level+2)/3 : (cap || level<14 ? (level+1)/2 : (level+8)/3);
                int pl = core.GetClassPowerLevel(hexer.ForClass);
                int points = prog.GetWeaponProficiencyPoints(core,level);
                int target = cap ? level%2 : (level==1 ? 2 : (level%4==0 ? 1 : 0));
                if (pl!=expected || points!=target || prog.GetNumSuperChargesAllowed(level)!=(level==1?0:3)
                    || CharacterStatsUtility.ExperienceNeededForLevel(level)!=500*level*(level-1))
                    throw new Exception("Progression level="+level+" multi="+multi+" PL="+pl+" points="+points+
                        " XP="+CharacterStatsUtility.ExperienceNeededForLevel(level)+" Empower="+prog.GetNumSuperChargesAllowed(level));
                total += points;
                for (int c=0;c<casters.Length;c++)
                    for (int tier=1;tier<=9;tier++)
                    {
                        int n = (int)lookup.Invoke(null,new object[]{casters[c],pl,tier});
                        if (n<previous[c,tier-1] || (n>0)!=(tier<=pl))
                            throw new Exception("Spell slots "+casters[c].DebugName+" PL="+pl+" tier="+tier+" n="+n);
                        previous[c,tier-1] = n;
                        slots++;
                    }
            }
            if (total!=(cap?17:7)) throw new Exception("Proficiency total "+total);
            log.WriteLine("Hexer 1-"+max+" multi="+multi+" XP, PL, Empower and proficiency schedule OK. Starting points="+
                prog.GetWeaponProficiencyPoints(core,1)+" earned="+total);
        }
        foreach (var sub in subs)
            foreach (int level in (cap?new[]{1,20,21,30,33}:new[]{1,20}))
            {
                var record = new CharacterClassLevelData(sub.ForClass){CharacterSubClass=sub,ClassLevel=level};
                for (int pass=0;pass<2;pass++)
                {
                    using (var buffer = new MemoryStream())
                    {
                        record.Save(new BinaryWriter(buffer));
                        buffer.Position=0;
                        record=new CharacterClassLevelData();
                        record.Load(new BinaryReader(buffer),CharacterClassLevelData.SaveVersion);
                        record.PostLoad();
                        if (record.CharacterClass!=sub.ForClass || record.CharacterSubClass!=sub ||
                            record.ClassLevel!=level || buffer.Position!=buffer.Length)
                            throw new Exception("Class record mismatch "+sub.DebugName+" level "+level);
                        records++;
                    }
                }
            }
        log.WriteLine("Spell slot lookups="+slots+"; "+subs.Length+" visible subclasses, "+records+" native class record round trips.");
        wizard.CharacterSubClass=CharacterSubClassGameData.Empty;
        wizard.ClassLevel=second.ClassLevel=0;
        var backgrounds=data.Values.OfType<CultureGameData>().Where(c=>c.CharacterCreationBackgrounds.Count==17)
            .SelectMany(c=>c.CharacterCreationBackgrounds).Distinct().ToArray();
        var grants=tables.Select(t=>t.AbilityUnlocks.Where(r=>r.UnlockStyle==ProgressionUnlockStyle.AutoGrant &&
            r.Prerequisites.PowerLevelRequirement.MinimumPowerLevel==5 && UnityCheck.BackgroundRule(r.Prerequisites.Conditional)).ToArray()).ToArray();
        int gates=0, pairs=0;
        var skip=data.Values.OfType<BaseProgressionTableAppendGameData>().Single(t=>t.DebugName=="TNCP_NoProficiency");
        for(int i=0;i<classes.Length;i++)
        {
            var first=core.AllClassLevelData[classes[i]];
            for(int j=i;j<classes.Length;j++)
            {
                bool multi=i!=j;
                var other=core.AllClassLevelData[classes[j]];
                var candidates=multi?grants[i].Concat(grants[j]).ToArray():grants[i];
                foreach (int pl in new[]{4,5})
                {
                    core.CharacterLevel=first.ClassLevel=other.ClassLevel=(multi?3:2)*4+(pl==5?1:0);
                    foreach (var bg in backgrounds)
                    {
                        core.Background=bg;
                        var active=candidates.Where(r=>r.RequirementsMet(core)).Select(r=>r.AddAbilityID).ToArray();
                        if(active.Length!=(pl==4?0:2) || active.Distinct().Count()!=active.Length)
                            throw new Exception("Grant boundary "+bg.DebugName+" PL="+pl+" for "+i+"/"+j);
                        pairs++;
                    }
                }
                foreach (var row in tables[i].AbilityUnlocks.Where(r=>r.AddAbility.DebugName.StartsWith("Proficiency_")))
                {
                    int pl=row.Prerequisites.PowerLevelRequirement.MinimumPowerLevel;
                    var id=new Guid(((ConditionalCall)row.Prerequisites.Conditional.Components[0]).Data.Parameters[0]);
                    int level=(pl-1)*(multi?3:2)+1;
                    core.CharacterLevel=first.ClassLevel=other.ClassLevel=level;
                    core.KnownUnlockables.Add(skip.AbilityUnlocks[gates%3].AddAbility);
                    if(row.RequirementsMet(core)) throw new Exception("Skip granted "+row.AddAbility.DebugName);
                    core.KnownUnlockables.Clear();
                    core.KnownUnlockables.Add(data[id]);
                    if(!row.RequirementsMet(core)) throw new Exception("Blocked "+row.AddAbility.DebugName+" @"+level);
                    core.CharacterLevel=first.ClassLevel=other.ClassLevel=level-1;
                    if(row.RequirementsMet(core)) throw new Exception("Early "+row.AddAbility.DebugName);
                    core.KnownUnlockables.Clear();
                    gates++;
                }
                first.ClassLevel=other.ClassLevel=0;
            }
        }
        if (gates!=6138 || pairs!=3828) throw new Exception("Incomplete transition coverage");
        log.WriteLine("PL4/5 background checks="+pairs+"; modal unlock boundaries including skip="+gates);
        var modals=tables[0].AbilityUnlocks.Where(r=>r.AddAbility.DebugName.StartsWith("Proficiency_"))
            .Select(r=>(GenericAbilityGameData)r.AddAbility).Distinct().ToArray();
        CheckModes(manager,modals,skip,log);
    }

    static void CheckModes(GameDataManager manager,GenericAbilityGameData[] modals,
                           BaseProgressionTableAppendGameData skip,StreamWriter log)
    {
        var data=manager.GetGameDataObjects().ToDictionary(o=>o.ID);
        var objects=data.Values.Where(o=>ModIds.Contains(o.ID)).ToArray();
        var effects=objects.OfType<StatusEffectGameData>().Concat(modals.SelectMany(a=>a.StatusEffects)).Distinct().ToArray();
        var items=data.Values.OfType<EquippableGameData>().Where(w=>w.ProficientAbility.StatusEffects.Count==1 &&
            w.ProficientAbility.StatusEffects[0].DebugName.StartsWith("TNCP_SE_Equipped_")).ToArray();
        var signals=items.Select(w=>w.ProficientAbility.StatusEffects[0]).Distinct().ToArray();
        if(signals.Length!=31) throw new Exception("Incomplete equipment signals "+signals.Length);
        var weapons=items.OfType<WeaponGameData>().ToArray();
        var proficiencies=skip.BaseTable.GetAbilities().Select(r=>(GenericAbilityGameData)r.AddAbility)
            .SelectMany(a=>a.StatusEffects).Where(e=>e.StatusEffectType==StatusEffectType.WeaponProficiency)
            .ToDictionary(e=>e.WeaponTypeValue);
        var unarmed=data.Values.OfType<ClassProgressionTableGameData>().Single(t=>t.DebugName=="PT_Racial")
            .AbilityUnlocks.Single(r=>r.UnlockStyle==ProgressionUnlockStyle.AutoGrant &&
                r.AddAbility.DebugName=="WeaponProficiency_Unarmed");
        var player=new CharacterStats.CoreData {IsPlayerCharacter=true,IsPartyMember=true,CharacterLevel=1};
        foreach(var race in CharacterProgressionGameData.Instance.CharacterCreationValidRaces)
        {
            player.Race=race;
            if(!unarmed.RequirementsMet(player)) throw new Exception("Missing unarmed grant "+race.DebugName);
        }
        log.WriteLine("Level-one unarmed grant: "+CharacterProgressionGameData.Instance.CharacterCreationValidRaces.Count+" creation races.");
        proficiencies.Add(WeaponType.Unarmed,((GenericAbilityGameData)unarmed.AddAbility).StatusEffects
            .Single(e=>e.StatusEffectType==StatusEffectType.WeaponProficiency && e.WeaponTypeValue==WeaponType.Unarmed));
        var penalty=(StatusEffectGameData)manager.GetGameDataObject(new Guid("da9a4870-1c9c-4304-bb89-064ddf14b2ef"));
        var original=GameState.Option.TacticalMode;
        var baseline=new Dictionary<Guid,float[]>();
        try
        {
            foreach (var mode in new[]{TacticalMode.Disabled,TacticalMode.RoundBased,TacticalMode.Disabled})
            {
                GameState.Option.TacticalMode=mode;
                bool tb=mode==TacticalMode.RoundBased;
                if(TacticalModeManager.IsTacticalModeEnabled!=tb || modals.Length!=93 ||
                   modals.Any(a=>!a.IsModal || a.ModalGroup.ID==Guid.Empty || a.StatusEffects.Count==0))
                    throw new Exception("Missing mode or modal data "+mode);
                var whip=modals.Where(a=>a.DebugName=="Proficiency_Pistol_PL2" || a.DebugName=="Proficiency_Arquebus_PL3").ToArray();
                if(whip.Length!=2 || whip.Any(a=>a.StatusEffects.Count!=8 || a.StatusEffects.Any(e=>
                    e.StatusEffectType!=StatusEffectType.SummonWeaponPrimarySlot || e.ItemValue.ID==Guid.Empty)))
                    throw new Exception("Pistol Whip links");
                var actions=modals.GroupBy(a=>a.GetActionType(null)).ToArray();
                if(actions.Length!=1 || actions[0].Key!=TacticalActionType.Free) throw new Exception("Unexpected modal action cost");
                ModalRules(signals,modals,weapons,log);
                Accuracy(penalty,proficiencies,weapons,log);
                int changed=0, ticks=0, timing=0, magnitude=0;
                foreach (var effect in effects)
                {
                    bool ticking=effect.ApplicationType==StatusEffectApplyType.ApplyOnTick;
                    var values=new[]{effect.CalculateValue(null,null,false).Value,
                        effect.CalculateDuration(null,null,1f,false,1f).Value,ticking?effect.EffectiveIntervalRate:0f};
                    if(values.Any(float.IsNaN)||float.IsInfinity(values[0]) || float.IsInfinity(values[2]))
                        throw new Exception("Invalid effect value "+effect.DebugName);
                    if (ticking)
                    {
                        if (values[2]<=0 || (tb && !effect.AlwaysTickInRealTime && values[2]!=TacticalModeManager.EffectTimePerRound))
                            throw new Exception("Invalid tick "+effect.DebugName);
                        ticks++;
                    }
                    if(!baseline.ContainsKey(effect.ID)) baseline.Add(effect.ID,values);
                    var real=baseline[effect.ID];
                    if(tb)
                    {
                        float expected=real[0]*(effect.IsDamageDealing?1.35f:1f);
                        if(ticking) expected*=values[2]/real[2];
                        if(System.Math.Abs(expected-values[0])>0.001f)
                            throw new Exception("Turn-Based "+effect.DebugName+" value "+values[0]+" expected "+expected);
                    }
                    if(!values.SequenceEqual(real))
                    {
                        if(!tb) throw new Exception("Mode change leaked into RTwP for "+effect.DebugName);
                        changed++;
                        if(real[0]!=values[0]) magnitude++;
                        if(real[2]!=values[2]) timing++;
                        log.WriteLine("  "+effect.DebugName+" value "+real[0]+" -> "+values[0]+
                            (ticking?" interval "+real[2]+" -> "+values[2]:""));
                    }
                }
                log.WriteLine((tb?"Turn-Based":"RTwP")+": actions="+String.Join(",",actions.Select(g=>g.Key+" "+g.Count()).ToArray())+
                    " Pistol Whip links=16 effects="+effects.Length+" ticking="+ticks+" changed from RTwP="+changed+
                    " magnitude="+magnitude+" tick interval="+timing);
            }
        }
        finally { GameState.Option.TacticalMode=original; }
    }

    static bool Evaluate(PrerequisiteData conditions,UnityEngine.GameObject owner)
    {
        return ScriptManager.EvaluateExpression(conditions.Conditional,owner,null,null,ExceptionMode.Rethrow);
    }

    // Seed the status list explicitly. The game's own conditional scripts then
    // evaluate actual instances, without equipping an inventory or starting AI.
    static void ModalRules(StatusEffectGameData[] signals,GenericAbilityGameData[] modals,WeaponGameData[] weapons,StreamWriter log)
    {
        const BindingFlags local = BindingFlags.Instance|BindingFlags.NonPublic;
        var owner=new UnityEngine.GameObject("Offline modal conditions");
        owner.SetActive(false);
        try
        {
            var effects=owner.AddComponent<StatusEffectManager>();
            var active=(List<StatusEffectInstance>)typeof(StatusEffectManager).GetProperty("m_statusEffects",local)
                .GetValue(effects,null);
            var stats=owner.AddComponent<CharacterStats>();
            typeof(CharacterStats).GetField("m_statusEffectManager",local).SetValue(stats,effects);
            var equipment=owner.AddComponent<Equipment>();
            var set=new Game.WeaponSet(equipment);
            equipment.EquippedItems.WeaponSets=new[]{set};
            typeof(Equipment).GetProperty("HasInstantiatedSet",local).SetValue(equipment,true,null);
            var tested=new HashSet<Guid>();
            int incorrect=0;
            foreach(var a in modals)
            {
                string expectedMarker="TNCP_SE_Equipped_"+a.DebugName.Split('_')[1].Replace(" ","");
                var marker=signals.Single(s=>String.Equals(s.DebugName,expectedMarker,StringComparison.OrdinalIgnoreCase));
                foreach(var wrong in signals.Where(s=>s!=marker))
                {
                    active.Clear();
                    active.Add(new StatusEffectInstance {GameData=wrong,IsApplied=true});
                    if(Evaluate(a.ActivationPrerequisites,owner) || Evaluate(a.ApplicationPrerequisites,owner))
                        throw new Exception("Wrong marker "+wrong.DebugName+" for "+a.DebugName);
                    incorrect++;
                }
                active.Clear();
                if(Evaluate(a.ActivationPrerequisites,owner) || Evaluate(a.ApplicationPrerequisites,owner))
                    throw new Exception("Allowed without marker "+a.DebugName);
                active.Add(new StatusEffectInstance {GameData=marker,IsApplied=true});
                if(a.DebugName!="Proficiency_Pistol_PL2" && a.DebugName!="Proficiency_Arquebus_PL3")
                {
                    if(!Evaluate(a.ActivationPrerequisites,owner) || !Evaluate(a.ApplicationPrerequisites,owner) ||
                        Evaluate(a.DeactivationPrerequisites,owner)) throw new Exception("Matching marker "+a.DebugName);
                    active.Clear();
                    if(!Evaluate(a.DeactivationPrerequisites,owner)) throw new Exception("Lost marker "+a.DebugName);
                    continue;
                }
                var type=a.DebugName=="Proficiency_Pistol_PL2"?WeaponType.Pistol:WeaponType.Arquebus;
                var items=weapons.Where(w=>w.EquipmentType==type && (w.DebugName==type.ToString() ||
                    w.ItemMods.Any(m=>m.DebugName.StartsWith("Mod_ApplyKeyword_")))).ToArray();
                if(items.Length!=8) throw new Exception("Expected eight "+type+" variants, got "+String.Join(",",items.Select(w=>w.DebugName).ToArray()));
                foreach(var item in items)
                {
                    active.RemoveRange(1,active.Count-1);
                    var primary=new Weapon {ItemData=item};
                    set.PrimaryWeapon=primary;
                    foreach(var effect in item.ItemMods.Where(m=>m.DebugName.StartsWith("Mod_ApplyKeyword_"))
                        .SelectMany(m=>m.StatusEffectsOnEquip))
                    {
                        var tag=new StatusEffectInstance {GameData=effect,IsApplied=true};
                        typeof(StatusEffectInstance).GetMethod("CacheKeywords",local).Invoke(tag,null);
                        active.Add(tag);
                    }
                    if(!Evaluate(a.ActivationPrerequisites,owner) || !Evaluate(a.ApplicationPrerequisites,owner))
                        throw new Exception("Cannot start "+item.DebugName);
                    var match=a.StatusEffects.Where(e=>Evaluate(e.ApplicationPrerequisites,owner)).ToArray();
                    if(match.Length!=1 || !tested.Add(match[0].ItemValueID))
                        throw new Exception("Pistol Whip variant "+item.DebugName+" matched "+match.Length);
                    if(type==WeaponType.Pistol)
                    {
                        var offhand=new Weapon {ItemData=item};
                        typeof(Weapon).GetField("m_attackBase",local).SetValue(offhand,new AttackRanged());
                        set.SecondaryWeapon=offhand;
                        if(Evaluate(a.ActivationPrerequisites,owner) || Evaluate(a.ApplicationPrerequisites,owner))
                            throw new Exception("Ranged offhand allowed "+item.DebugName);
                        set.SecondaryWeapon=null;
                    }
                    primary.SummoningEffect=new StatusEffectInstance {GameData=match[0],IsApplied=true};
                    if(Evaluate(a.ActivationPrerequisites,owner) || Evaluate(a.ApplicationPrerequisites,owner) ||
                        Evaluate(a.DeactivationPrerequisites,owner) || a.StatusEffects.Any(e=>Evaluate(e.ApplicationPrerequisites,owner)))
                        throw new Exception("Nested summon or early release "+item.DebugName);
                    primary.SummoningEffect=null;
                    if(!Evaluate(a.DeactivationPrerequisites,owner)) throw new Exception("Release "+item.DebugName);
                    set.PrimaryWeapon=null;
                }
            }
            if(tested.Count!=16 || incorrect!=2790) throw new Exception("Incomplete marker coverage");
            log.WriteLine("Equipment scripts: 31 markers, 93 activation/application/release rules, 2790 wrong markers rejected, 16 distinct Pistol Whip variants, nested summon and ranged offhand gates.");
        }
        finally { UnityEngine.Object.Destroy(owner); }
    }

    static void Accuracy(StatusEffectGameData penalty,Dictionary<WeaponType,StatusEffectGameData> proficiencies,
                         WeaponGameData[] weapons,StreamWriter log)
    {
        const BindingFlags local=BindingFlags.NonPublic|BindingFlags.Instance;
        var owner=new UnityEngine.GameObject("Offline accuracy filter");
        owner.SetActive(false);
        var singleton=typeof(PartyManager).BaseType.GetField("s_instance",Hidden);
        var original=singleton.GetValue(null);
        try
        {
            var effects=owner.AddComponent<StatusEffectManager>();
            var active=(List<StatusEffectInstance>)typeof(StatusEffectManager).GetProperty("m_statusEffects",local)
                .GetValue(effects,null);
            var party=owner.AddComponent<PartyManager>();
            singleton.SetValue(null,party);
            var members=(List<UnityEngine.GameObject>)typeof(PartyManager).GetField("m_activePartyMembersObjects",local).GetValue(party);
            var samples=weapons.Where(w=>!w.IsUniversalType && proficiencies.ContainsKey(w.EquipmentType) &&
                (w.Attack is AttackMeleeGameData || w.Attack is AttackRangedGameData)).ToArray();
            int unarmed=0;
            foreach (var item in samples)
            {
                // Tuotilo's Palm is a small shield with an unarmed attack.
                var melee=item.Attack as AttackMeleeGameData;
                bool fist=melee!=null && melee.IsUnarmed;
                WeaponType type=fist?WeaponType.Unarmed:item.EquipmentType;
                if(fist) unarmed++;
                AttackBase attack=item.Attack is AttackMeleeGameData?(AttackBase)new AttackMelee():new AttackRanged();
                attack.AttackData=item.Attack;
                attack.Origin=new Weapon {ItemData=item};
                var sample=new GameDataOrInstance<AttackBase,AttackBaseGameData>(attack);
                members.Clear();
                active.Clear();
                if(StatusEffectUtility.DoesStatusEffectAttackFilterMatch(penalty,null,owner,ref sample))
                    throw new Exception("Penalty outside party "+item.DebugName);
                members.Add(owner);
                if(!StatusEffectUtility.DoesStatusEffectAttackFilterMatch(penalty,null,owner,ref sample) ||
                    penalty.CalculateValue(null,null,false).Value!=-15f)
                    throw new Exception("Untrained accuracy "+item.DebugName);
                var wrong=fist?proficiencies[item.EquipmentType]:proficiencies[WeaponType.Unarmed];
                active.Add(new StatusEffectInstance {GameData=wrong,IsApplied=true});
                if(!StatusEffectUtility.DoesStatusEffectAttackFilterMatch(penalty,null,owner,ref sample))
                    throw new Exception("Wrong proficiency blocked penalty "+item.DebugName);
                active.Add(new StatusEffectInstance {GameData=proficiencies[type],IsApplied=true});
                if(StatusEffectUtility.DoesStatusEffectAttackFilterMatch(penalty,null,owner,ref sample))
                    throw new Exception("Trained attack penalized "+item.DebugName);
            }
            int types=samples.Select(w=>w.EquipmentType).Distinct().Count();
            if(types!=30 || unarmed!=1) throw new Exception("Unexpected accuracy coverage "+types+" types, unarmed="+unarmed);
            log.WriteLine("Accuracy filter: "+samples.Length+" items in "+types+" categories, outside party, untrained -15, wrong and matching proficiency, Tuotilo's Palm as unarmed.");
        }
        finally
        {
            singleton.SetValue(null,original);
            UnityEngine.Object.Destroy(owner);
        }
    }
}
