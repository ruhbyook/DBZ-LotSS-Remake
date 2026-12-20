using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeGame;
internal static class PcCardTransferChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var count=0;var futures=0;var refusals=0;var source=new OriginalEffectData(rom);var reference=new PcCardTransferReference(rom);
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);count++;}
        void Reject(Action a){try{a();}catch(Exception e)when(e is ArgumentException or InvalidDataException or InvalidOperationException){refusals++;return;}throw new InvalidOperationException("Invalid transfer context accepted");}
        void Pin(int address,string hex){var bytes=Convert.FromHexString(hex);for(var i=0;i<bytes.Length;i++)Check(source.ReadByte(address+i)==bytes[i],"Actual forced-selection/Yajirobe exclusion instructions");}
        Pin(0x05847B,"ADED14C981D01DEEED146403A00000B9010B2072B5C90FD0034C608520E296C0200190EB");
        Pin(0x05AD9D,"ADED14C982F00E227C8B1DC0FFFF");
        foreach(var identity in content.Data.Actors.Select(a=>a.Id))foreach(byte latch in new byte[]{0,128,129,130,131})
        {
            var players=new[]{new BattleRecord{CardId=(byte)identity,SlotFlags=0,Control=0},new BattleRecord{CardId=80,SlotFlags=192,Control=128}};
            var native=reference.Forced(players,latch);var chosen=PcCardTransfer.ForcedActor(players,latch,out var nextLatch);
            Check(nextLatch==native.State&&(chosen??-1)==native.Actor,"Forced search uses original base identity even through physical/ready state changes");
        }
        var noForced=PcCardTransfer.ForcedActor(new[]{new BattleRecord{CardId=2}},129,out var noForcedLatch);Check(noForced is null&&noForcedLatch==130,"Missing forced actor still advances source latch and blocks Yajirobe on fallback");
        for(var i=0;i<8;i++)Check(source.ReadByte(0x05AD95+i)==new byte[]{128,129,130,128,129,130,128,129}[i],"Actual source round mode table");
        foreach(byte clock in Enumerable.Range(0,8))foreach(byte latch in new byte[]{0,32,64,96,127,255})foreach(byte previous in new byte[]{0,128,129,130,131})foreach(var variant in Enumerable.Range(0,6))
        {
            var players=Enumerable.Range(0,9).Select(i=>new BattleRecord{SlotFlags=192,CardId=2,OriginalRosterIndex=(byte)i,CurrentHp=100,MaxHp=100,CardAttack=(byte)(i%8+1),CardDefense=3,Mode=2,Control=0}).ToArray();
            players[4].CardId=80;players[4].Control=128;players[4].CardAttack=8;players[4].CardDefense=7;players[4].Mode=5;
            if(variant==1)players[0].Control=128;
            if(variant==2){players[0].SlotFlags=0;players[1].OriginalRosterIndex=12;players[2].SlotFlags=0;}
            if(variant==3)players[4].Control=0;
            if(variant==4)players[4].CardId=74;
            if(variant==5)players[4].SlotFlags=0;
            var original=reference.Prepare(players,clock,latch,previous);var actual=PcCardTransfer.Prepare(players,clock,latch,previous,out var persistent);
            Check(original.Mode==actual.Mode&&original.Persistent==persistent,"Native table/latch initialization preserves all source branches");
            Check(players.Select(p=>p.Control).SequenceEqual(original.Controls)&&players.Select(p=>p.CardAttack).SequenceEqual(original.Attack)&&players.Select(p=>p.CardDefense).SequenceEqual(original.Defense)&&players.Select(p=>p.Mode).SequenceEqual(original.Styles),"Native controls and complete defensive card copy match original physical records");
            if(actual.Recipient>=0)Check(original.CardSlots[actual.Recipient]==actual.Actor&&players[actual.Recipient].Control==240,"Transferred card keeps original assigned hand identity and grants no free attack");
        }
        for(byte clock=0;clock<8;clock++)
        {
            var actor=content.Data.CreateActor(80,7,20);actor.Control=128;
            var mode=source.ReadByte(0x05AD95+clock);var delta=TurnProgression.ResolveDelta(actor,true,0,0,mode,0,0,content.Data.Combat.ProgressDeltas);
            Check(delta==(mode==129?112:64),"Original class15 progression selects one or two actions by round mode");
        }
        PcSession Fixture(byte clock)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Ticks=clock;g.State.Party=[PcFighter.Create(content.Data,2,3,20),PcFighter.Create(content.Data,80,7,20)];
            g.BeginBattle(0);foreach(var p in g.State.Party.Concat(g.State.Battle!.Enemies)){p.Hp=p.MaxHp=60000;p.Bp=1000;}
            for(var i=0;i<5;i++)g.State.Hand[i]=new((byte)(i==0?1:8),(byte)(i==0?2:8),0);return g;
        }
        void Canonical(PcSession g){var save=g.Save();Check(PcSession.Restore(content,save).Save()==save,"Canonical saved transfer/clock future");futures++;}
        var pass=Fixture(0);Canonical(pass);var stock=pass.State.Hand.ToArray();pass.CommitRound([new(1,0,0,0)]);Canonical(pass);
        Check(pass.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.CardTransfer&&e.Actor==1&&e.Target==0)&&!pass.State.Battle.Events.Any(e=>e.Kind==PcBattleEventKind.Damage&&!e.EnemyActor),"Actual native sole assigned Vegeta passes defensive card without a free attack");
        Check(pass.State.Party[0].Attack==1&&pass.State.Party[0].Defense==2&&pass.State.Hand.Take(4).SequenceEqual(stock.Skip(1)),"Actual transfer consumes the assigned hand card once and retains other cards");
        var refusal=Fixture(0);refusal.CommitRound([new(0,1,0,0),new(1,0,0,0)]);Canonical(refusal);
        Check(refusal.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.CardRefused)&&!refusal.State.Battle.Events.Any(e=>!e.EnemyActor&&e.Actor==1&&e.Kind==PcBattleEventKind.Damage),"Two assigned fighters trigger source refusal rather than transfer");
        var forced=Fixture(1);forced.State.Inventory.Add(new(18,128));forced.UseBattleItem(forced.State.Inventory.Count-1,0);forced.CommitRound([new(0,1,0,0),new(1,0,0,0)]);Canonical(forced);
        var events=forced.State.Battle!.Events;var at=events.FindIndex(e=>e.Kind==PcBattleEventKind.ForcedCardTurn);var helper=events.FindIndex(e=>e.Kind==PcBattleEventKind.YajirobeSupport);
        Check(at>=0&&events[at].Actor==1&&(helper<0||helper>at)&&forced.State.Battle.CardTransferState==131,"Forced Vegeta turn precedes ordinary priority and Yajirobe without consuming a priority tie roll");
        var loaded=PcSession.Restore(content,forced.Save());var oldTicks=loaded.State.Ticks;var oldAttack=loaded.State.AttackRandom;for(var i=0;i<9;i++)loaded.TickBattleClock();Canonical(loaded);
        Check(loaded.State.Ticks==oldTicks+9&&loaded.State.AttackRandom==oldAttack,"Saved battle clock advances independently of gameplay RNG and order input");
        foreach(byte invalid in new byte[]{1,127,132,255}){var bad=JsonSerializer.Deserialize<PcSave>(forced.Save())!;bad.Battle!.CardTransferState=invalid;Reject(()=>PcSession.Restore(content,JsonSerializer.Serialize(bad)));}
        var previousCapture=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"music12138-full.json"))).GetProperty("CaptureDirectory").GetString()!;
        var lost=PcSession.Restore(content,File.ReadAllText(Path.Combine(previousCapture,"ginyu-pair-battle.pcsave.json")));lost.State.TestAssisted=true;lost.State.Party[0].Hp=0;
        var resources=JsonSerializer.Serialize(new{lost.State.Hand,lost.State.Inventory,lost.State.AttackRandom,lost.State.DefenseRandom,lost.State.Ticks});lost.CommitRound([]);Canonical(lost);
        Check(lost.State.Phase==PcPhase.Defeat&&lost.State.Battle!.Events.Count==0&&resources==JsonSerializer.Serialize(new{lost.State.Hand,lost.State.Inventory,lost.State.AttackRandom,lost.State.DefenseRandom,lost.State.Ticks}),"Required Gohan KO ends encounter77 before card transfer,hand consumption or RNG");
        var solo=Fixture(0);solo.State.Party.RemoveAt(0);var soloKi=solo.State.Party[0].Ki;solo.CommitRound([new(0,0,0,0)]);Canonical(solo);Check(solo.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.CardRefused)&&solo.State.Party[0].Ki==soloKi,"PC correction finishes no-recipient scan with existing refusal andno Ki debit");var saved=solo.Save();
        var field=PcSession.New(content,skipOpening:true);saved=field.Save();Reject(field.TickBattleClock);Check(field.Save()==saved,"Field/pause owners cannot accidentally advance a battle clock");
        var legacy=Fixture(2);Check(!legacy.Save().Contains("CardTransferState"),"Default-omitted latch preserves older canonical saves");Canonical(legacy);
        File.WriteAllText(PcCapturePaths.State(content,output,"vegeta-card-forced"),forced.Save());File.WriteAllText(PcCapturePaths.State(content,output,"vegeta-card-passed"),pass.Save());
        return [$"Independent Vegeta card transfer:{count} source/native checks,{futures} canonical contexts and{refusals} atomic guards pass. Physical wrapping/recipient gates,refusal,assigned defensive-card transfer,forced priority/Yajirobe exclusion,mode-dependent progression,persistent saves and RNG-free battle clock are connected. Fixtures alter stats;full original animation/timing and earned campaign acceptance remain open."];
    }
}
