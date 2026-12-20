using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcFirstMapDefeatChecks
{
    internal static object Run(PcContent content,byte[] rom,string exact1723Checkpoint,string report)
    {
        var bytes=File.ReadAllBytes(exact1723Checkpoint);var inputHash=Convert.ToHexString(SHA256.HashData(bytes));
        var runtimePath=typeof(PcSession).Assembly.Location;var runtimeHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(runtimePath)));
        var source=new OriginalEffectData(rom);var checks=0;var futures=0;var sourceCases=0;var presentationFrames=0;var controls=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        Check(inputHash=="669ED1BD60049E2722772701616952BEFCF94A454245FAB2981EB70F9BA2F400","Exact earned action1723 checkpoint is required");
        Check(Convert.ToHexString(SHA256.HashData(rom))=="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C","Read-only source qualification uses the pinned cartridge");
        Check(source.ReadByte(0x05A15F)==1&&source.ReadWord(0x05A181)==0xA1C7,"First map selects the literal required-Goku/Piccolo handler");
        byte[] handler=Convert.FromHexString("ADA30EC905D007AD000E2940F007A9002046A2D005A9012046A26B");
        Check(handler.Select((b,i)=>source.ReadByte(0x05A1C7+i)==b).All(x=>x),"Exact A1C7 sacrifice exception and sequential survivor checks");
        foreach(var door in Enumerable.Range(0,9))Check(source.ReadByte(0x06F98D+door)==0,"Source first-map interior alias");
        var game=PcSession.Restore(content,File.ReadAllText(exact1723Checkpoint));
        Check(!game.State.TestAssisted&&game.State.LegacyImport is null&&game.Save()==PcSession.Restore(content,game.Save()).Save(),"Earned predecessor stays canonical and unassisted");
        Check(game.State is{Map:56,RoomDoor:4,Phase:PcPhase.Battle,Story.Stage:PcStoryStage.PopoBattle,Dialogue:null,PendingFieldScript:null,Battle:{Encounter:8,Round:4,EventCursor:4,Events.Count:4}},"Exact drained earned Popo round-four boundary");
        Check(game.State.Party is[{Id:0,Curve:0,Hp:5,Ki:0},{Id:1,Curve:2,Hp:66,Ki:12}],"Exact earned living Goku/Piccolo records");
        var stock=game.State.Inventory.ToArray();var flags=game.State.StoryFlags.Order().ToArray();var stored=JsonSerializer.Serialize(game.State.StoredParty);var zeni=game.State.Zeni;
        var root=report+".checkpoints";Directory.CreateDirectory(root);var saves=new List<string>();
        void Save(PcSession g,string name)
        {var path=Path.Combine(root,name+".pcsave.json");if(File.Exists(path))throw new IOException("Choose fresh first-map defeat output.");File.WriteAllText(path,g.Save());saves.Add(path);}
        void Step(PcSession g,Action<PcSession> input,bool clock=false)
        {
            var before=g.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"First-map predecessor saves canonically");
            if(clock){g.TickBattleClock();copy.TickBattleClock();}input(g);input(copy);
            Check(g.Save()==copy.Save(),"First-map public action has the same saved continuation");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"First-map result saves canonically");futures++;
        }
        void Drain(PcSession g)
        {
            while(g.State.Battle is{} b&&(g.BattlePresentationActive||b.EventCursor<b.Events.Count))
            {
                Check(presentationFrames<20000,"Bounded native defeat/Raditz playback");
                if(g.BattlePresentationActive)
                {
                    var count=Math.Min(16,b.Presentation!.Frames-b.Presentation.Frame);
                    Step(g,s=>{for(var i=0;i<count;i++){if(s.State.Phase==PcPhase.Battle)s.TickBattleClock();s.TickBattlePresentation();}});presentationFrames+=count;
                }
                else if(b.RewardReceipt is not null)Step(g,s=>s.AdvanceEvent());
                else Step(g,s=>s.BeginBattlePresentation(),clock:g.State.Phase==PcPhase.Battle);
            }
        }
        object Result(bool passed,string stage,string? failure=null)=>new{Passed=passed,Stage=stage,Failure=failure,Checks=checks,SavedFutures=futures,SourceCases=sourceCases,PresentationFrames=presentationFrames,AssistedControls=controls,
            RuntimePath=runtimePath,RuntimeSha256=runtimeHash,InputFixture=Path.GetFullPath(exact1723Checkpoint),InputSha256=inputHash,Action=1724,State=new{game.State.Phase,game.State.Map,game.State.RoomDoor,Encounter=game.State.Battle?.Encounter,Round=game.State.Battle?.Round,PartyHp=game.State.Party.Select(p=>p.Hp).ToArray()},
            Checkpoints=saves,EarnedRegressionUnedited=true,WholeCampaignAccepted=false,OriginalCpuExecuted=false,OfflineSourceDataRead=true,RuntimeRomRequired=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false};
        Save(game,"earned1723-before-first-Goku-KO");
        PcOrder[] actualOrders=[new(0,4,0,1),new(1,3,0,1)];
        // Exactly the recorded public action1724, including its Host clock.
        // No field position, party, card, flag, resource or random-state edit.
        Step(game,g=>g.CommitRound(actualOrders),clock:true);Save(game,"earned1724-outcome");
        Check(game.State.Party[0].Hp==0&&game.State.Party[1].Hp>0,"Recorded contact really KOs Goku while Piccolo survives");
        if(game.State.Phase!=PcPhase.Defeat)
        {
            Check(File.ReadAllBytes(exact1723Checkpoint).AsSpan().SequenceEqual(bytes),"Old negative preserves its earned input");
            var negative=Result(false,"FirstMapRequiredSurvivor","Earned Goku KO continued first-map combat instead of the source-required defeat");
            File.WriteAllText(report,JsonSerializer.Serialize(negative,new JsonSerializerOptions{WriteIndented=true}));return negative;
        }
        var battle=game.State.Battle!;var ko=battle.Events.FindIndex(e=>e.EnemyActor&&e.Target==0&&e.Ko);
        Check(ko>=0&&!battle.Events.Skip(ko+1).Any(e=>!e.EnemyActor&&e.Actor==1&&e.Kind is PcBattleEventKind.Damage or PcBattleEventKind.FollowUp),"Required Goku KO prevents Piccolo's later turn from earning a false victory");
        Drain(game);Save(game,"earned-defeat-presented");
        var lost=game.Save();try{game.CompleteVictory();throw new Exception("Source defeat accepted victory/reward.");}catch(InvalidOperationException){}
        Check(game.Save()==lost&&game.State.Phase==PcPhase.Defeat&&game.State.Story?.Stage==PcStoryStage.PopoBattle,"Loss is retained and reward confirmation is refused atomically");
        Check(game.State.Inventory.SequenceEqual(stock)&&!game.State.Inventory.Any(i=>i.Id==26)&&game.State.StoryFlags.Order().SequenceEqual(flags)&&JsonSerializer.Serialize(game.State.StoredParty)==stored&&game.State.Zeni==zeni,"No Popo gift, quest, stored-roster or money reward follows the loss");

        // Resolve the new pure rule by name only after the earned old-negative
        // check. The same test binary can characterize the preserved old DLL.
        var rulesType=typeof(PcSession).Assembly.GetType("DbzLotss.RemakeRuntime.PcFirstMapDefeatRules",throwOnError:true)!;
        var rule=rulesType.GetMethod("Defeated",BindingFlags.Static|BindingFlags.Public)!.CreateDelegate<Func<IReadOnlyList<BattleRecord>,IReadOnlyList<BattleRecord>,int,bool>>();
        foreach(var door in Enumerable.Range(-1,10))foreach(var encounter in new[]{0,8,5})foreach(var mask in Enumerable.Range(0,4))foreach(var enemyReady in new[]{false,true})
        {
            var rows=new[]{PcFighter.Create(content.Data,0,0).ToRecord(content.Data),PcFighter.Create(content.Data,1,2).ToRecord(content.Data)};
            for(var i=0;i<rows.Length;i++){rows[i].SlotFlags=(byte)((mask&(1<<i))==0?0xC0:0x80);rows[i].CurrentHp=(mask&(1<<i))==0?rows[i].MaxHp:0;}
            var enemy=PcFighter.Create(content.Data,2).ToRecord(content.Data);enemy.SlotFlags=(byte)(enemyReady?64:0);enemy.CurrentHp=enemyReady?enemy.MaxHp:0;
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,door<0?0:content.Data.Rooms.Single(r=>r.Door==door).Map);m.WriteByte(0x1A1,door<0?0:128);if(door>=0)m.WriteByte(0x1BD,door);m.WriteByte(0xEA3,encounter);m.WriteByte(0xE00,enemy.SlotFlags);
            for(var i=0;i<rows.Length;i++){m.WriteByte(0xB00+i*32,rows[i].SlotFlags);m.WriteByte(0xB01+i*32,rows[i].CardId);}
            var expected=new OriginalBattleRoster(source,m).CheckPlayerDefeat();Check(expected.Handler==0x05A1C7,"Ordinary/interior context selects the actual original handler");
            Check(rule(rows,new[]{enemy},encounter)==!expected.Zero,"Required Goku/Piccolo and Raditz exception match the existing pure-source predicate");sourceCases++;
        }
        foreach(var identities in new[]{Array.Empty<int>(),new[]{0},new[]{1},new[]{10},new[]{57,61}})foreach(var ready in new[]{false,true})foreach(var enemyReady in new[]{false,true})
        {
            var rows=identities.Select(id=>PcFighter.Create(content.Data,id,id is 0 or 57?0:id is 1 or 61?2:3).ToRecord(content.Data)).ToArray();
            foreach(var p in rows){p.SlotFlags=(byte)(ready?192:128);p.CurrentHp=ready?p.MaxHp:0;}
            var enemy=PcFighter.Create(content.Data,2).ToRecord(content.Data);enemy.SlotFlags=(byte)(enemyReady?64:0);enemy.CurrentHp=enemyReady?enemy.MaxHp:0;
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xEA3,5);m.WriteByte(0xE00,enemy.SlotFlags);
            for(var i=0;i<rows.Length;i++){m.WriteByte(0xB00+i*32,rows[i].SlotFlags);m.WriteByte(0xB01+i*32,rows[i].CardId);}
            var expected=new OriginalBattleRoster(source,m).CheckPlayerDefeat();Check(rule(rows,new[]{enemy},5)==!expected.Zero,"Source class aliases and missing-class ready-roster fallback remain literal");sourceCases++;
        }
        // Declared component controls wire both ordinary first-map victims
        // through the real round API. These HP edits are NOT the earned input.
        foreach(var down in new[]{0,1})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.BeginBattle(0);g.State.Party[down].Hp=0;
            var before=g.Save();Step(g,s=>s.CommitRound([new(1-down,0,0,0)]));
            Check(g.State.Phase==PcPhase.Defeat&&g.State.Party[1-down].Hp>0&&g.State.Battle!.Events.Count==0,"Ordinary first-map required-fighter loss wins over a living partner before another action");
            Check(g.State.Hand.SequenceEqual(PcSession.Restore(content,before).State.Hand),"Already-lost entry spends no hand card");controls++;
        }
        // Reuse the established small held-Raditz control: assisted contact,
        // card/enemy-card/stock setup only, then real support/grab/beam APIs.
        var held=PcSession.New(content,skipOpening:true);held.State.TestAssisted=true;var npc=held.VisibleNpcs.Single(n=>n.TriggerScript==1);
        held.State.X=npc.X;held.State.Y=npc.Y+npc.HalfHeight+7;held.Move(0,-1);
        held.State.Battle!.Enemies[0].Attack=2;held.State.Battle.Enemies[0].Defense=2;held.State.Battle.Enemies[0].Style=3;
        held.State.Inventory.Add(new(26,content.Data.Items.Single(i=>i.Id==26).Attributes));held.UseBattleItem(held.State.Inventory.Count-1,-1);
        held.State.Hand[0]=new(8,8,1);held.State.Hand[1]=new(1,1,2);
        Step(held,g=>g.CommitRound([new(0,0,PcSession.GrabSkill,0),new(1,1,0,0)]));Drain(held);
        Check(held.State.Battle!.RaditzStage==PcRaditzStage.Held&&held.State.Party[0].Hp>0,"Actual public grab leaves Goku holding Raditz");
        held.State.Hand[0]=new(8,8,5);var piccoloKi=held.State.Party[1].Ki;
        Step(held,g=>g.CommitRound([new(1,0,4,0)]));
        Check(held.State.Phase==PcPhase.Victory&&held.State.Party[0].Hp==0&&held.State.Party[1].Hp>0&&held.State.Battle!.Enemies[0].Hp==0&&held.State.Party[1].Ki==piccoloKi-10&&held.State.Battle.Events.Any(e=>e.Kind==PcBattleEventKind.Sacrifice),"Detached enemy KO preserves the real held-beam sacrifice victory and10Ki cost");
        Drain(held);var guard=0;
        while(held.State.Battle is not null)
        {Check(++guard<32,"Raditz victory receipt terminates");if(held.State.Battle.EventCursor<held.State.Battle.Events.Count)Drain(held);else Step(held,g=>g.CompleteVictory());}
        Check(held.State.Story?.Stage==PcStoryStage.RaditzAftermath&&held.State.StoryFlags.Contains("raditz:goku-sacrificed"),"Permitted sacrifice still enters native aftermath");controls++;Save(held,"assisted-held-Raditz-exception");
        Check(File.ReadAllBytes(exact1723Checkpoint).AsSpan().SequenceEqual(bytes),"Earned input remains byte-for-byte unchanged");
        var result=Result(true,"FirstMapRequiredSurvivor");File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
