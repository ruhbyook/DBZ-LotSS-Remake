using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcDragonItemChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var hands=0;var growth=0;var recovery=0;var goals=0;var guards=0;var futures=0;var rounds=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command)
        {var saved=g.Save();var clone=PcSession.Restore(content,saved);Check(clone.Save()==saved,"Dragon canonical save");command(g);command(clone);Check(g.Save()==clone.Save(),"Dragon exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action command)
        {var saved=g.Save();try{command();}catch(Exception e)when(e is ArgumentException or InvalidDataException or InvalidOperationException){Check(g.Save()==saved,"Dragon atomic refusal");guards++;return;}throw new InvalidOperationException("Invalid dragon command accepted");}
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        PcSession Fixture(int identity=2,int level=20)
        {
            var id=identity switch{0=>0,1=>9,2=>1,7=>15,_=>throw new ArgumentOutOfRangeException(nameof(identity))};
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(data,id,identity,level)];
            g.State.Party[0].Hp=5;g.State.Party[0].Ki=1;g.BeginBattle(18);
            foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=2000;e.Ki=0;e.Status=255;e.Attack=e.Defense=1;}
            g.State.Inventory=[new(0,200),new(15,202),new(15,202),new(20,128)];g.State.Hand[0]=new(8,8,0);return g;
        }
        string Stable(PcSession g,params string[] partyFields)
        {var n=JsonNode.Parse(g.Save())!.AsObject();n.Remove("Inventory");foreach(var p in n["Party"]!.AsArray())foreach(var key in partyFields)p!.AsObject().Remove(key);return n.ToJsonString();}
        PcDragonReference.Check(rom);
        foreach(var battle in new[]{false,true})foreach(var seed in new ushort[]{0,1,4,257,65535})
        {
            var g=Fixture();if(!battle){g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Inventory=[new(0,200),new(15,202),new(15,202),new(20,128)];}
            g.State.AttackRandom=seed;var before=JsonNode.Parse(g.Save())!;before.AsObject().Remove("Hand");before.AsObject().Remove("Inventory");
            Step(g,x=>{if(battle)x.UsePorunga(1,PcPorungaWish.Hand);else x.UseFieldUtility(1);});
            var after=JsonNode.Parse(g.Save())!;after.AsObject().Remove("Hand");after.AsObject().Remove("Inventory");
            Check(before.ToJsonString()==after.ToJsonString()&&g.State.Hand.All(c=>c==PcDragonReference.Hand(rom))&&g.State.Inventory.Select(i=>i.Id).SequenceEqual(battle?new[]{0,15,15,20}:new[]{0,15,20}),"Porunga all five original 8/8/Ki stores; only selected stock and hand change in field/battle");
            if(battle){Check(g.State.Inventory[1].Porunga==new PcPorungaStock(100,128),"First wish retains two unused wishes");Refuse(g,()=>g.UsePorunga(1,PcPorungaWish.Hand));}
            Step(g,x=>{if(battle)x.UsePorunga(2,PcPorungaWish.Hand);else x.UseFieldUtility(1);});Check(g.State.Hand.All(c=>c==new PcCard(8,8,5))&&g.State.Inventory.Count==(battle?4:2),"A separate Porunga can repeat a complete hand; each battle card retains its remaining wishes");hands++;
        }
        foreach(var identity in new[]{0,1,2,7})foreach(var level in new[]{identity==7?17:1,20,data.Combat.LevelCaps[identity]-1,data.Combat.LevelCaps[identity]}.Distinct())foreach(byte flag in new byte[]{192,196,208,224,194,128,64})
        {
            var g=Fixture(identity,level);var p=g.State.Party[0];p.BodyFlags=flag;
            var expected=PcDragonReference.Eligible(rom,identity,level,p.ToRecord(data).SlotFlags,false);
            Check(g.PorungaLevelTargets(1).Contains(0)==expected,"Original ready/cap/form/power level-wish eligibility");
            if(!expected)Refuse(g,()=>g.UsePorunga(1,PcPorungaWish.Level,0));
            else
            {
                var stable=Stable(g,"Level","Experience","Bp","MaxHp","MaxKi","BattleRage","BattlePowerBackup");
                var result=PcDragonReference.Level(rom,identity,p.Level,p.Bp,p.MaxKi,p.BattlePowerBackup!.Value);Step(g,x=>x.UsePorunga(1,PcPorungaWish.Level,0));p=g.State.Party[0];
                Check((p.Level,p.Experience,p.Bp,p.MaxHp,p.MaxKi,p.BattleRage,p.BattlePowerBackup)==(result.Level,result.Experience,result.Bp,result.MaxHp,result.MaxKi,(byte?)result.Rage,(long?)result.Backup)&&Stable(g,"Level","Experience","Bp","MaxHp","MaxKi","BattleRage","BattlePowerBackup")==stable,"Original forced level/Vegeta floor,row XP/additive BP/Ki/HP/Rage,permanent base and unchanged current HP/Ki/time/RNG/others");
            }
            growth++;
        }
        var wrapped=Fixture(2);wrapped.State.Party[0].Bp=0xFFFFFF;wrapped.State.Party[0].BattlePowerBackup=0xFFFFFF;var wrap=PcDragonReference.Level(rom,2,20,0xFFFFFF,wrapped.State.Party[0].MaxKi,0xFFFFFF);Step(wrapped,x=>x.UsePorunga(1,PcPorungaWish.Level,0));Check(wrapped.State.Party[0].Bp==wrap.Bp&&wrapped.State.Party[0].BattlePowerBackup==wrap.Backup,"Original 24-bit growth wrap also updates retained base");
        var boosted=Fixture(0);boosted.State.Party[0].Id=58;boosted.State.Party[0].Kaioken=new(){Active=true,BasePower=boosted.State.Party[0].Bp,Factor=4};Refuse(boosted,()=>boosted.UsePorunga(1,PcPorungaWish.Level,0));
        foreach(var hp in Enumerable.Range(0,18).Concat(new[]{255,256,257,32767,65535}))foreach(byte flags in new byte[]{0,64,128,192})
        {
            var g=Fixture();var foe=g.State.Battle!.Enemies[0];foe.Hp=hp;foe.MaxHp=65535;foe.BodyFlags=flags;var physical=foe.ToRecord(data).SlotFlags;var party=JsonSerializer.Serialize(g.State.Party);var rng=(g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks,g.State.Battle.Round);
            Step(g,x=>x.UsePorunga(1,PcPorungaWish.EnemyHp));foe=g.State.Battle.Enemies[0];
            Check(foe.Hp==PcDragonReference.EnemyGoal(rom,hp)&&foe.ToRecord(data).SlotFlags==physical&&party==JsonSerializer.Serialize(g.State.Party)&&rng==(g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks,g.State.Battle.Round)&&g.State.Battle.Events.Count==0,"Original per-physical-lane half-HP goal including odd/zero/tiny/empty/occupied records,without hit/KO/XP/status/RNG effects");goals++;
        }
        foreach(var identity in new[]{0,1,2,7})foreach(var hp in new[]{1,5,6})foreach(var blocked in new[]{false,true})
        {
            var g=Fixture(identity);g.State.Inventory[1]=new(14,202);var p=g.State.Party[0];p.BattleRage=249;p.Hp=hp;p.Bp=2000;p.BattlePowerBackup=2000;if(blocked)p.BodyFlags=224;
            var expected=PcItemReference.Critical(rom,identity,p.Level,(int)p.Bp,p.Hp,p.MaxHp,p.Ki,p.MaxKi,blocked,p.Experience);
            Step(g,x=>x.UseBattleItem(1,-1));p=g.State.Party[0];Check((p.Level,p.Experience,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp)==(expected.Level,expected.Experience,expected.MaxHp,expected.MaxHp,expected.MaxKi,expected.MaxKi,(long)expected.Power),"Shenron battle whole-party restore and original eligible Saiyan critical growth");
            var rage=expected.Level>20?PcDragonReference.Level(rom,identity,20,2000,1,2000).Rage:249;Check(p.BattleRage==rage,"Source critical recovery overwrites the retained physical Rage byte only on growth");recovery++;
        }
        var group=Fixture(0);group.State.Inventory[1]=new(14,202);group.State.Party.Add(PcFighter.Create(data,9,1,20));group.State.Party.Add(PcFighter.Create(data,15,7,20));group.State.Party.Add(PcFighter.Create(data,1,2,20));group.State.Party.Add(new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=1,MaxHp=51,Ki=0,MaxKi=6});
        foreach(var p in group.State.Party){p.Hp=5;p.Ki=0;}group.State.Party[3].Hp=0;group.State.Party[4].Unavailable=true;
        var flagsBefore=group.State.Party.Select(p=>p.ToRecord(data).SlotFlags).ToArray();var levelsBefore=group.State.Party.Select(p=>p.Level).ToArray();var stored=JsonSerializer.Serialize(group.State.StoredParty);
        var inactiveBefore=JsonSerializer.Serialize(group.State.Party.Skip(3));
        Step(group,x=>x.UseBattleItem(1,-1));Check(group.State.Party.Take(3).All(p=>p.Hp==p.MaxHp&&p.Ki==p.MaxKi)&&JsonSerializer.Serialize(group.State.Party.Skip(3))==inactiveBefore&&group.State.Party.Select(p=>p.ToRecord(data).SlotFlags).SequenceEqual(flagsBefore)&&group.State.Party.Take(3).Select((p,i)=>p.Level==levelsBefore[i]+1).All(x=>x)&&!group.PlanningPlayers.Contains(3)&&!group.PlanningPlayers.Contains(4)&&stored==JsonSerializer.Serialize(group.State.StoredParty),"Shenron heals present living lanes,all three ready Saiyans grow,KO and unavailable resources and stored roster remain unchanged");
        File.WriteAllText(PcCapturePaths.State(content,output,"dragon-shenron-party"),group.Save());
        var koXp=group.State.Party[3].Experience;group.State.Battle!.Enemies[0].Hp=1;group.State.Battle.Enemies[0].Bp=1;group.State.Hand[0]=new(8,8,0);
        Step(group,x=>x.CommitRound([new(0,0,0,0)]));rounds++;Drain(group);Check(group.State.Phase==PcPhase.Victory,"Actual victory after multi-Saiyan Shenron recovery");Step(group,x=>PcBattleDropChecks.FinishVictory(x));
        Check(group.State.Party[3].Experience==koXp&&!group.State.Party[3].BattlePresent,"Retained KO body neither fights nor earns XP on actual victory");
        File.WriteAllText(PcCapturePaths.State(content,output,"dragon-shenron-outcome"),group.Save());
        var physicalBoost=Fixture(0);physicalBoost.State.Inventory[1]=new(0,200);physicalBoost.State.Party[0].BodyFlags=224;var noGrowth=physicalBoost.State.Party[0].Level;
        Step(physicalBoost,x=>x.UseBattleItem(1,0));Check(physicalBoost.State.Party[0].Level==noGrowth,"Ordinary critical healing also honors a physical BP flag after body exchange without a logical PowerCard");

        foreach(var wish in Enum.GetValues<PcPorungaWish>())
        {
            var g=Fixture();g.State.Party[0].Bp=2000;g.State.Party[0].BattlePowerBackup=2000;var beforeLevel=g.State.Party[0].Level;
            Step(g,x=>x.UsePorunga(1,wish,wish==PcPorungaWish.Level?0:-1));File.WriteAllText(PcCapturePaths.State(content,output,$"dragon-wish-{wish}-ready"),g.Save());
            var skill=wish==PcPorungaWish.Hand?1:0;var fee=g.SkillCost(0,0,skill);var ki=g.State.Party[0].Ki;if(skill!=0){g.State.Party[0].MaxKi=Math.Max(g.State.Party[0].MaxKi,fee);g.State.Party[0].Ki=g.State.Party[0].MaxKi;}ki=g.State.Party[0].Ki;
            Check(g.AvailableSkills(0,0).Contains(skill),$"Actual {wish} fixture funds selected cast: Ki {ki},cost {fee}");
            Step(g,x=>x.CommitRound([new(0,0,skill,0)]));rounds++;Check(g.State.Battle!.Events.Any(e=>!e.EnemyActor)&&g.State.Party[0].Ki==ki-fee,"Actual battle planning executes the wished card/level/HP state and charges one cast");Drain(g);
            File.WriteAllText(PcCapturePaths.State(content,output,$"dragon-wish-{wish}-round"),g.Save());
            g.State.Battle.Enemies[0].Hp=1;g.State.Battle.Enemies[0].Bp=1;g.State.Hand[0]=new(8,8,0);
            for(var n=0;g.State.Phase==PcPhase.Battle;n++){Check(n<10,"Dragon real victory bound");Step(g,x=>x.CommitRound([new(0,0,0,0)]));rounds++;Drain(g);}
            Check(g.State.Phase==PcPhase.Victory,"Dragon actual victory");Step(g,x=>PcBattleDropChecks.FinishVictory(x));Check(g.State.Battle is null&&g.State.Party[0].BattlePowerBackup is null&&g.State.Party[0].Level>=beforeLevel+(wish==PcPorungaWish.Level?1:0),"Earned native reward/exit keeps permanent wish growth");
            File.WriteAllText(PcCapturePaths.State(content,output,$"dragon-wish-{wish}-outcome"),g.Save());
        }
        var invalid=Fixture();Refuse(invalid,()=>invalid.UsePorunga(1,(PcPorungaWish)99));Refuse(invalid,()=>invalid.UsePorunga(-1,PcPorungaWish.Hand));Refuse(invalid,()=>invalid.UsePorunga(0,PcPorungaWish.Hand));Refuse(invalid,()=>invalid.UsePorunga(1,PcPorungaWish.Level,99));Refuse(invalid,()=>invalid.UsePorunga(1,PcPorungaWish.Hand,0));Refuse(invalid,()=>invalid.UseBattleItem(1,-1));
        invalid.State.Battle!.Events.Add(new(0,true,0,0,0,false,false));Refuse(invalid,()=>invalid.UsePorunga(1,PcPorungaWish.Hand));invalid.State.Inventory[1]=new(14,202);Refuse(invalid,()=>invalid.UseBattleItem(1,-1));
        var field=PcSession.New(content,skipOpening:true);field.State.Inventory=[new(15,202),new(14,202)];Refuse(field,()=>field.UsePorunga(0,PcPorungaWish.Level,0));Refuse(field,()=>field.UsePorunga(0,PcPorungaWish.EnemyHp));Refuse(field,()=>field.UseBattleItem(1,-1));
        return [$"Independent dragon cards: {hands} field/battle hand components,{growth} original level eligibility/growth cases,{recovery} Saiyan recovery cases,{goals} original enemy HP goals,{rounds} real native rounds,{guards} atomic guards and{futures} exact saved futures. All three Porunga wishes and battle Shenron connected; original animation waits/audio and earned full-campaign acceptance remain open."];
    }
}
