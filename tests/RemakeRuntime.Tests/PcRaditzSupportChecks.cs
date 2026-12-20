using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcRaditzSupportChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new DbzLotss.RemakeGame.OriginalEffectData(rom);var futures=0;var rounds=0;var gates=0;var guards=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Raditz support canonical save");command(g);command(copy);Check(g.Save()==copy.Save(),"Raditz support exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Refuse(PcSession g,Action action)
        {var saved=g.Save();try{action();}catch(Exception e)when(e is ArgumentException or InvalidDataException or InvalidOperationException){Check(g.Save()==saved,"Invalid support command is atomic");guards++;return;}throw new InvalidOperationException("Invalid support accepted");}
        PcSession Fixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            var npc=g.VisibleNpcs.Single(n=>n.TriggerScript==1);g.State.X=npc.X;g.State.Y=npc.Y+npc.HalfHeight+7;g.Move(0,-1);
            foreach(var p in g.State.Party){p.Hp=40000;p.MaxHp=60000;p.Bp=1000;p.Ki=p.MaxKi=100;p.Status=255;}
            var e=g.State.Battle!.Enemies[0];e.Hp=50000;e.MaxHp=60000;e.Bp=100;e.Ki=0;e.Status=255;e.Attack=1;e.Defense=8;e.Style=0;
            g.State.Hand[0]=new(8,8,5);g.State.Hand[1]=new(7,7,0);g.State.Inventory=[new(26,132),new(26,132),new(20,128)];return g;
        }
        // The actual phase18 target returns to selection, bypassing generic
        // result/resource/copyback routines. Pin the original byte body;
        // no original CPU executes in this comparison or the PC game.
        Check(source.ReadWord(0x05834E+0x18*2)==0x9281,"Original Gohan phase18 handler");
        byte[] tail=[0xA9,5,0x85,0xB6,0x64,0xAC,0xA9,1,0x85,0xAB,0x6B];
        Check(Enumerable.Range(0,tail.Length).All(i=>source.ReadByte(0x059299+i)==tail[i]),"Original helper return sets B6/AC/AB only, not damage/Ki/party copyback");
        foreach(var flags in new byte[]{0,32,48})foreach(var moon in new[]{false,true})
        {
            var expected=new PcMoonReference(rom).Gohan(flags,moon);var selected=(flags&48)==32;
            Check(expected.Selected==selected,"Unchanged source helper selection gate");
            if(selected)Check(expected.Flags==48&&expected.MenuFlags==64&&!expected.MoonPending&&expected.Remaining==(moon?1:0)&&expected.ActorId==9&&expected.Action==61&&expected.Hp==1&&expected.Ki==1,"Original helper template and Moon cancellation retain round-entry stock");
            gates++;
        }
        foreach(var moon in new[]{false,true})foreach(var firstMoon in new[]{false,true})
        {
            var g=Fixture();Check(!g.AvailableSkills(0,0).Contains(PcSession.GrabSkill),"Grab requires actual confirmed Gohan support");
            var baseline=PcSession.Restore(content,g.Save());
            var initialParty=JsonSerializer.Serialize(g.State.Party);var round=g.State.Battle!.Round;var attack=g.State.AttackRandom;var defense=g.State.DefenseRandom;
            if(moon&&firstMoon)Step(g,x=>x.UseBattleItem(x.State.Inventory.FindIndex(i=>i.Id==20),-1));
            Step(g,x=>x.UseBattleItem(x.State.Inventory.FindIndex(i=>i.Id==26),-1));
            if(moon&&!firstMoon)Step(g,x=>x.UseBattleItem(x.State.Inventory.FindIndex(i=>i.Id==20),-1));
            Check(g.State.EncounterAvoidance==128&&g.State.Battle.GohanSupportFlags==32&&g.AvailableSkills(0,0).Contains(PcSession.GrabSkill)&&g.State.Party.Count==2&&initialParty==JsonSerializer.Serialize(g.State.Party)&&g.State.Battle.Round==round&&g.State.AttackRandom==attack&&g.State.DefenseRandom==defense&&g.State.Battle.Events.Count==0,"Confirmed request consumes card,unlocks grab,and leaves party/round/RNG untouched");
            if(!moon)File.WriteAllText(PcCapturePaths.State(content,output,$"raditz-support-{firstMoon}-pending"),g.Save());
            Step(g,x=>x.CommitRound([new(0,0,1,0),new(1,1,0,0)]));baseline.CommitRound([new(0,0,1,0),new(1,1,0,0)]);rounds++;
            var events=g.State.Battle.Events;Check(events[^1] is{Kind:PcBattleEventKind.GohanSupport,Actor:-1,Damage:0,Action:61}&&events.Count(e=>e.Kind==PcBattleEventKind.GohanSupport)==1&&g.State.Battle.GohanSupportFlags==48,"One transient helper event after ordinary turns");
            Check(g.State.Party.Count==2&&JsonSerializer.Serialize(g.State.Party)==JsonSerializer.Serialize(baseline.State.Party)&&g.State.Battle.Enemies[0].Hp==baseline.State.Battle!.Enemies[0].Hp&&g.State.AttackRandom==baseline.State.AttackRandom&&g.State.DefenseRandom==baseline.State.DefenseRandom&&g.State.Hand.SequenceEqual(baseline.State.Hand),"Helper adds no damage,Ki,stats,XP,RNG,hand card or fake party member");
            Check(!g.State.Battle.MoonPending&&g.State.Inventory.Count(i=>i.Id==20)==1&&g.State.Inventory.Count(i=>i.Id==26)==1,"Gohan priority clears Moon request but keeps reinserted stock");
            File.WriteAllText(PcCapturePaths.State(content,output,$"raditz-support-{moon}-{firstMoon}-shown"),g.Save());Drain(g);
            Step(g,x=>x.UseBattleItem(x.State.Inventory.FindIndex(i=>i.Id==26),-1));
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
            Check(g.State.Battle.GohanSupportFlags==48&&g.State.Battle.Events.All(e=>e.Kind!=PcBattleEventKind.GohanSupport)&&g.State.Inventory.All(i=>i.Id!=26),"Repeat card consumes once without replaying the helper");Drain(g);
        }
        var queued=Fixture();Step(queued,x=>x.UseBattleItem(0,-1));Step(queued,x=>x.UseBattleItem(0,-1));Step(queued,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
        Check(queued.State.Battle!.Events.Count(e=>e.Kind==PcBattleEventKind.GohanSupport)==1&&queued.State.Inventory.All(i=>i.Id!=26),"Two queued confirmations share the original bit");
        var guard=Fixture();Refuse(guard,()=>guard.UseBattleItem(0,0));Refuse(guard,()=>guard.UseBattleItem(99,-1));
        Check(!PcSession.New(content,skipOpening:true).CanUseGohanSupport(0),"No field support use");
        var other=PcSession.New(content,skipOpening:true);other.State.Inventory=[new(26,37)];other.BeginBattle(18);Refuse(other,()=>other.UseBattleItem(0,-1));
        foreach(var bad in new byte[]{1,16,33,64,255}){var invalid=PcSession.Restore(content,guard.Save());invalid.State.Battle!.GohanSupportFlags=bad;Refuse(invalid,()=>PcSession.Restore(content,invalid.Save()));}
        other.State.Battle!.GohanSupportFlags=32;Refuse(other,()=>PcSession.Restore(content,other.Save()));
        foreach(var ev in new[]{new PcBattleEvent(0,false,0,61,0,false,false,PcBattleEventKind.GohanSupport),new(-1,true,0,61,0,false,false,PcBattleEventKind.GohanSupport),new(-1,false,1,61,0,false,false,PcBattleEventKind.GohanSupport),new(-1,false,0,61,1,false,false,PcBattleEventKind.GohanSupport)})
        {var invalid=PcSession.Restore(content,guard.Save());invalid.State.Battle!.Events=[ev];Refuse(invalid,()=>PcSession.Restore(content,invalid.Save()));}
        // An older native held save omitted the support flag. Preserve its
        // already established hold rather than replaying the card/event.
        var legacy=Fixture();legacy.State.Party[0].Status=0;legacy.State.Party[1].Status=0;Step(legacy,x=>x.UseBattleItem(0,-1));
        Step(legacy,x=>x.CommitRound([new(0,0,PcSession.GrabSkill,0)]));rounds++;
        Check(legacy.State.Battle!.RaditzStage==PcRaditzStage.Held,"Confirmed card enables real native grab");
        legacy.State.Battle.GohanSupportFlags=0;Check(PcSession.Restore(content,legacy.Save()).State.Battle!.RaditzStage==PcRaditzStage.Held,"Older native held save remains loadable");
        return [$"Independent Raditz Gohan card: {gates} unchanged-source support selections, original phase18 return pinned, {rounds} native rounds, {guards} invalid guards and {futures} exact saved futures. Real card unlocks grab;helper does not damage,charge Ki,draw RNG orreplace party. Combined Moon stock retained. Assisted components,not earned campaign or full animation acceptance."];
    }
}
