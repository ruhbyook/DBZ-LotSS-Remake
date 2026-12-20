using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcFrameClockChecks
{
    internal static string[] Baseline(PcContent content,byte[] rom)
    {
        var s=PcSession.New(content,skipOpening:true);s.State.Ticks=5;s.State.Inventory.Add(new(13,128));
        var zero=PcCompactHandReference.Draw(rom,s.State.AttackRandom,s.State.DefenseRandom,0);
        var clock=PcCompactHandReference.Draw(rom,s.State.AttackRandom,s.State.DefenseRandom,5);
        s.UseFieldUtility(s.State.Inventory.Count-1);
        bool Same(PcCompactHandReference.Hand hand)=>s.State.Hand.Select(c=>(c.Attack,c.Defense,c.Style)).SequenceEqual(hand.Cards.Select(c=>(c.Attack,c.Defense,c.Style)));
        if(!Same(zero)||Same(clock))throw new InvalidOperationException("Fixed-zero card clock baseline wasnot reproduced");
        return ["Baseline reproduced Oolong using fixed zero instead of the active frame counter. Not fix acceptance."];
    }
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var checks=0;var futures=0;var source=0;var refusals=0;var rerolls=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession s,Action<PcSession> command)
        {var save=s.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical frame-clock save");command(s);command(copy);Check(s.Save()==copy.Save(),"Exact clock saved future");_=PcSession.Restore(content,s.Save());futures++;}
        void Refuse(PcSession s,Action command)
        {var before=s.Save();try{command();}catch(InvalidOperationException){Check(s.Save()==before,"Invalid clock owner isatomic");refusals++;return;}throw new InvalidOperationException("Invalid frame-clock command accepted");}
        void Hand(PcSession s,PcCompactHandReference.Hand expected)
        {Check(s.State.Hand.Select(c=>(c.Attack,c.Defense,c.Style)).SequenceEqual(expected.Cards.Select(c=>(c.Attack,c.Defense,c.Style)))&&s.State.AttackRandom==expected.AttackRandom&&s.State.DefenseRandom==expected.DefenseRandom,"Original hand values,style rejection andboth final RNG streams");}
        foreach(ushort seed in new ushort[]{0,1,0x1234,0xABCD,65535})foreach(var count in new[]{1,5})foreach(ushort clock in Enumerable.Range(0,256))
        {
            var random=new OriginalRandomState(seed,(ushort)(seed^0xA537));var expected=PcCompactHandReference.Draw(rom,random.Attack,random.Defense,clock,count);
            var actual=Enumerable.Range(0,count).Select(_=>random.GenerateCompactCard(content.Data.HandProfile,(byte)clock)).Select(c=>(c.Attack,c.Defense,c.Mode)).ToArray();
            Check(actual.SequenceEqual(expected.Cards.Select(c=>(c.Attack,c.Defense,c.Style)))&&random.Attack==expected.AttackRandom&&random.Defense==expected.DefenseRandom,"All low timer bytes andRNG carry/rejection states match source");source++;
        }
        var fresh=PcSession.New(content,skipOpening:true);var initial=PcCompactHandReference.Draw(rom,0x1234,(ushort)(0x1234^0xA537),0);Hand(fresh,initial);
        foreach(var battle in new[]{false,true})foreach(var elapsed in new[]{0,1,6,7,254,255,256,65535})
        {
            var s=PcSession.New(content,skipOpening:true);s.State.TestAssisted=true;s.State.Ticks=0x12FE;
            var originalRng=(s.State.AttackRandom,s.State.DefenseRandom);var ticks=s.State.Ticks;
            Step(s,x=>x.BeginFieldMenuClock());Check(s.FrameCounter==0x1201&&s.State.Ticks==ticks&&originalRng==(s.State.AttackRandom,s.State.DefenseRandom),"Field menu resets only low timer byte without time/RNG debit");
            // Long waits exercise word wrapping without thousands of redundant save copies.
            for(var i=0;i<elapsed;i++)s.TickFieldMenuClock();
            Check(s.FrameCounter==unchecked((ushort)(0x1201+elapsed))&&s.State.Ticks==ticks+elapsed,"Native framecounter preserves high byte andwraps at16bits");
            if(battle)s.BeginBattle(0);
            var extra=new PcInventoryItem(13,128);s.State.Inventory.Add(extra);var slot=s.State.Inventory.Count-1;
            var expected=PcCompactHandReference.Draw(rom,s.State.AttackRandom,s.State.DefenseRandom,s.FrameCounter);var clock=s.FrameCounter;var time=s.State.Ticks;var inventory=JsonSerializer.Serialize(s.State.Inventory.Take(slot));
            Step(s,x=>{if(battle)x.UseBattleItem(slot,-1);else x.UseFieldUtility(slot);});Hand(s,expected);rerolls++;
            Check(s.FrameCounter==clock&&s.State.Ticks==time&&JsonSerializer.Serialize(s.State.Inventory)==inventory,"Reroll consumes only Oolong anddoesnot advance frameclock");
            if(battle){Refuse(s,s.BeginFieldMenuClock);Refuse(s,s.TickFieldMenuClock);var previousClock=s.FrameCounter;Step(s,x=>x.TickBattleClock());Check(s.FrameCounter==unchecked((ushort)(previousClock+1)),"Battle elapsed clock also advances saved resettable timer");}
        }
        var old=JsonNode.Parse(fresh.Save())!;old.AsObject().Remove("FrameCounterOffset");old["Ticks"]=1234;
        var migrated=PcSession.Restore(content,old.ToJsonString());Check(migrated.FrameCounter==1234&&migrated.State.Ticks==1234,"Old native clock uses retained elapsed timestamp without grants");Step(migrated,x=>x.Move(0,0));
        old=JsonNode.Parse(fresh.Save())!;old.AsObject().Remove("FrameCounterOffset");old["Map"]=24;old["X"]=896;old["Y"]=2008;old["WorldPlayerGroup"]=1;old["ChaseField"]=JsonSerializer.SerializeToNode(new PcNamekChaseField{Counter=0xFEF0});
        var later=PcSession.Restore(content,old.ToJsonString());Check(later.FrameCounter==0xFEF0,"Old map24 clock preserves its actual retained resettable counter");Step(later,x=>x.Move(0,0));Check(later.State.ChaseField!.Counter==later.FrameCounter&&later.FrameCounter==0xFEF1,"Map24 field gate uses the same advanced timer ascard style");
        // Region refresh remains on the unreset clock; encounter parity,
        // rate threshold andgroup index belong to the resettable clock.
        var region=content.Data.Map(fresh.State.Map).Regions.First(r=>r.Region!=0&&r.Groups.Length==8).Region;
        var direction=(X:0,Y:0);
        foreach(var delta in new[]{(X:1,Y:0),(X:-1,Y:0),(X:0,Y:1),(X:0,Y:-1)})
        {var probe=PcSession.New(content,skipOpening:true);probe.State.Flying=true;if(probe.Move(delta.X,delta.Y)){direction=delta;break;}}
        Check(direction!=(0,0),"Encounter clock fixture has actual walkable field movement");
        var fieldSource=new OriginalFieldEncounterData(new OriginalEffectData(rom));
        for(var phase=0;phase<16;phase++)
        {
            var s=PcSession.New(content,skipOpening:true);s.State.TestAssisted=true;s.State.Flying=true;s.State.Ticks=1000;s.State.FrameCounterOffset=unchecked((ushort)(phase-1000));s.State.Region=region;s.State.EncounterDelay=0;s.State.EncounterRate=15;
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,s.State.Map);m.WriteByte(0x1BC,1);m.WriteByte(0xD8B,region);m.WriteByte(0xD8A,15);m.WriteByte(0xAA,0);m.WriteWord(0x4F,1001);m.WriteWord(0x51,phase+1);
            var expected=new OriginalFieldEncounters(fieldSource,m).ExecuteTick();
            Step(s,x=>Check(x.Move(direction.X,direction.Y),"Real clock-gated field movement"));
            Check(s.State.EncounterDelay==m.ReadByte(0xAA)&&s.State.EncounterRate==m.ReadByte(0xD8A)&&s.State.Battle?.Encounter==expected.Group,"Encounter parity/rate/group use original resettable timer independently ofregion clock");
        }
        foreach(var bad in new[]{-1,65536}){var node=JsonNode.Parse(fresh.Save())!;node["FrameCounterOffset"]=bad;try{PcSession.Restore(content,node.ToJsonString());}catch(JsonException){refusals++;continue;}throw new InvalidOperationException("Out-of-range clock offset accepted");}
        File.WriteAllText(PcCapturePaths.State(content,output,"native-frame-clock-after"),later.Save());
        return [$"Native frame-clock/card style:{checks} checks,{source} raw-source draw cases,{rerolls} connected field/battle Oolong rerolls,{futures} exact saved futures,{refusals} owner/range refusals. Native legacy migration andword-wrap qualify;complete global animation/input/menu cadence remains open."];
    }
}
