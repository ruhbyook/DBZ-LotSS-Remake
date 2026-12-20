using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcBattleItemChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var recovery=0;var boosts=0;var futures=0;var wins=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Item canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Item saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,int slot,int target)
        {var save=g.Save();try{g.UseBattleItem(slot,target);}catch(ArgumentException){Check(g.Save()==save,"Rejected item must be atomic");return;}throw new InvalidOperationException("Invalid item accepted");}
        PcSession Fixture(int identity=2,int level=20)
        {
            var g=PcSession.New(content,skipOpening:true);var actor=identity switch{0=>0,1=>9,7=>15,_=>1};
            g.State.Party=[PcFighter.Create(data,actor,identity,level)];
            var p=g.State.Party[0];p.MaxHp=60000;p.Hp=123;p.MaxKi=200;p.Ki=5;p.Bp=12345;
            g.State.Hand[0]=new(8,8,5);g.BeginBattle(18);var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Bp=40;e.Ki=0;e.Style=0;e.Attack=1;e.Defense=8;e.Status=255;
            return g;
        }
        void Stock(PcSession g,int item)=>g.State.Inventory=[new(item,0),new(19,128)];
        string Economy(PcSession g)=>JsonSerializer.Serialize(new{g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,g.State.Hand,g.State.Battle,g.State.StoryFlags,g.State.Ticks});
        foreach(var item in new[]{0,1,2,3,4,8})foreach(var close in new[]{false,true})
        {
            var g=Fixture();Stock(g,item);var p=g.State.Party[0];p.Hp=close?p.MaxHp-1:123;p.Ki=close?p.MaxKi-1:5;
            var hp=p.Hp;var ki=p.Ki;var xp=p.Experience;var bp=p.Bp;var level=p.Level;var stable=Economy(g);
            Step(g,x=>x.UseBattleItem(0,0));p=g.State.Party[0];
            var expectedHp=item switch{0 or 8=>60000,1=>Math.Min(60000,hp+50),2=>Math.Min(60000,hp+25),_=>hp};
            var expectedKi=item switch{3 or 8=>200,4=>Math.Min(200,ki+10),_=>ki};
            Check(p.Hp==expectedHp&&p.Ki==expectedKi&&p.Bp==bp&&p.Experience==xp&&p.Level==level,"Actual recovery effects and clamping");
            Check(g.State.Inventory.Count==1&&g.State.Inventory[0].Id==19&&stable==Economy(g),"One card consumed;hand,round,events,RNG,Zeni,flags and ticks unchanged");recovery++;
        }
        foreach(var item in new[]{5,6})foreach(var power in new[]{0,1,3,4,7,12345,0x650000,0x796666,0x97FFFF,0xAFFFFF,0xFFFFFF})
        {
            var g=Fixture();Stock(g,item);var p=g.State.Party[0];p.Bp=power;p.BattlePowerBackup=power;var source=PcItemReference.Boost(item,power);var stable=Economy(g);
            Step(g,x=>x.UseBattleItem(0,0));p=g.State.Party[0];
            Check(p.Bp==source.Power&&p.ToRecord(data).SlotFlags==source.Flags&&p.PowerCard==item&&p.BattlePowerBackup==power,"Source BP boost rounding,high-byte cap,wrap and flags");
            Check(stable==Economy(g),"BP card consumes no battle turn or RNG");Stock(g,11-item);Reject(g,0,0);boosts++;
        }
        foreach(var identity in new[]{0,1,2,7})foreach(var level in new[]{17,data.Combat.LevelCaps[identity]-1,data.Combat.LevelCaps[identity]}.Distinct())
        foreach(var hp in new[]{1,5,6})foreach(var item in new[]{0,8})foreach(var blocked in new[]{false,true})
        {
            var g=Fixture(identity,level);Stock(g,item);var p=g.State.Party[0];p.Hp=hp;if(blocked){p.PowerCard=5;p.Bp=15431;}
            var bp=p.Bp;var backup=p.BattlePowerBackup!.Value;var stable=Economy(g);
            var expected=PcItemReference.Critical(rom,identity,level,(int)bp,hp,p.MaxHp,p.Ki,p.MaxKi,blocked,p.Experience);
            Step(g,x=>x.UseBattleItem(0,0));p=g.State.Party[0];
            Check(p.Hp==expected.Hp&&p.MaxHp==expected.MaxHp&&p.MaxKi==expected.MaxKi&&p.Ki==(item==8?expected.MaxKi:expected.Ki)&&p.Level==expected.Level&&p.Experience==expected.Experience&&p.Bp==expected.Power,"Source critical recovery HP1/5/6,identity,cap,BP-card gate and threshold");
            Check(p.BattlePowerBackup==((backup+(p.Bp-bp))&0xFFFFFF)&&stable==Economy(g),"Permanent gain updates retained base without a turn or RNG draw");recovery++;
        }
        foreach(var giant in new[]{false,true})
        {
            var g=Fixture(giant?1:0);Stock(g,0);var p=g.State.Party[0];p.Hp=5;
            if(giant)p.Id=16;else{p.Id=58;p.Kaioken=new(){BasePower=p.Bp,Active=true,Factor=4};}
            var before=(p.Bp,p.Experience,p.Level,p.MaxHp,p.MaxKi,p.Ki);
            Step(g,x=>x.UseBattleItem(0,0));p=g.State.Party[0];Check(p.Hp==p.MaxHp&&before==(p.Bp,p.Experience,p.Level,p.MaxHp,p.MaxKi,p.Ki),"Giant/active Kaio-Ken blocks critical gain");
        }
        foreach(var item in new[]{1,2})
        {var g=Fixture(0);Stock(g,item);g.State.Party[0].Hp=1;var level=g.State.Party[0].Level;Step(g,x=>x.UseBattleItem(0,0));Check(g.State.Party[0].Level==level,"Partial healing does not trigger critical gain");}
        foreach(var item in new[]{0,1,2,3,4,5,6,8})
        {
            var g=Fixture();Stock(g,item);var original=g.State.Party[0];
            g.State.Party.Add(PcFighter.Create(data,1,2,20));g.State.Party[1].Hp=0;
            g.State.Party.Add(PcFighter.Create(data,1,2,20));g.State.Party[2].Hp=1;g.State.Party[2].Unavailable=true;
            g.State.Party.Add(new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=1,MaxHp=51,Ki=0,MaxKi=6});
            Check(g.BattleItemTargets(0).SequenceEqual(new[]{0}),"Only living,present ordinary allies are item targets");Reject(g,0,1);Reject(g,0,2);Reject(g,0,3);Reject(g,-1,0);Reject(g,99,0);Reject(g,0,-1);
            if(item is not(5 or 6)){original.Hp=original.MaxHp;original.Ki=original.MaxKi;Reject(g,0,0);}
        }
        foreach(var item in new[]{14,19,38}){var g=Fixture();Stock(g,item);Reject(g,0,0);}
        var field=PcSession.New(content,skipOpening:true);Stock(field,0);field.State.Party[0].Hp=1;Reject(field,0,0);
        var busy=Fixture();Stock(busy,0);Step(busy,g=>g.CommitRound([new(0,0,0,0)]));Check(!busy.CanOpenBattleItems,"Item menu cannot interrupt action events");Reject(busy,0,0);
        foreach(var item in new[]{0,8,5,6})
        {
            var g=Fixture(item is 0 or 8?0:2);Stock(g,item);var p=g.State.Party[0];p.Hp=5;
            Step(g,x=>x.UseBattleItem(0,0));p=g.State.Party[0];var retained=p.BattlePowerBackup!.Value;
            if(item is 5 or 6)p.Experience=data.Curves.Single(c=>c.Id==2).Levels.Single(l=>l.Level==21).Experience-data.Actor(6).Experience;
            if(item is 5 or 6){var boosted=p.Bp;Step(g,x=>x.CommitRound([new(0,0,0,0)]));Check(g.State.Party[0].Bp==boosted,"Actual round retains item BP and typed flags");while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
            // Assisted finish isolates permanent/temporary power cleanup from fight difficulty.
            g.State.Party[0].Hp=g.State.Party[0].MaxHp;g.State.Battle!.Enemies[0].Hp=1;
            var guard=0;while(g.State.Phase==PcPhase.Battle)
            {Check(++guard<25,"Item regression battle terminates");Step(g,x=>x.CommitRound([new(0,0,0,0)]));while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
            Check(g.State.Phase==PcPhase.Victory,"Items still allow actual combat victory");
            p=g.State.Party[0];var actor=p.ToRecord(data);actor.BaseBattlePower=retained;var growth=PcReferenceCombat.LevelUp(rom,actor,p.Curve!.Value,p.Experience+data.Actor(6).Experience);
            Step(g,x=>PcBattleDropChecks.FinishVictory(x));p=g.State.Party[0];Check(p.PowerCard is null&&p.BattlePowerBackup is null&&p.Bp==growth.Bp&&p.Level==growth.Level&&p.Experience==growth.Experience,"Victory removes temporary boost,preserves critical gain and applies earned XP");wins++;
        }
        foreach(var noBackup in new[]{false,true})
        {
            var g=Fixture();Stock(g,5);g.UseBattleItem(0,0);var save=JsonSerializer.Deserialize<PcSave>(g.Save())!;
            if(noBackup)save.Party[0].BattlePowerBackup=null;else save.Party[0].PowerCard=7;
            var rejected=false;try{PcSession.Restore(content,JsonSerializer.Serialize(save));}catch(InvalidDataException){rejected=true;}Check(rejected,"Malformed saved BP owner rejected");
        }
        return [$"Independent battle items: {recovery} recovery/critical source cases,{boosts} BP source vectors,{wins} assisted actual victories,{futures} canonical saved futures pass.",
            "Kami/Roshi/Bulma/Popo/Puar/Korin and Kaio/Guru consume one card without a turn or RNG draw;eligibility,atomic refusal,boost persistence/cleanup and permanent near-death growth are checked.",
            "Other items,Vegeta support,field item use,original menu/recovery animation clocks,full presentation/audio and campaign remain unfinished. Synthetic statistics and assisted finishes are component evidence,not an earned campaign."];
    }
}
