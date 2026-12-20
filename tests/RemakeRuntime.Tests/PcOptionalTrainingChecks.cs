using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
internal static class PcOptionalTrainingChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var root=PcCapturePaths.Root(content,output);var futures=0;var guards=0;var rounds=0;var victories=0;var defeatCases=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical optional training save");action(g);action(copy);Check(copy.Save()==g.Save(),"Exact optional training saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Bad(PcSession g,Action<PcSave> mutate)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;mutate(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed training accepted");}
        void Refuse(PcSession g,Action<PcSession> action)
        {var before=g.Save();try{action(g);}catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or InvalidDataException){Check(g.Save()==before,"Training refusal is atomic");guards++;return;}throw new InvalidOperationException("Busy training command accepted");}
        void Drain(PcSession g)
        {for(var i=0;g.State.Dialogue is not null&&g.State.Dialogue.Choice is null&&i<64;i++)Step(g,x=>x.AdvanceDialogue());}
        PcSession At(int door=52,int money=100,int level=29,int remaining=10)
        {
            var room=data.Rooms.Single(r=>r.Door==door);var npc=room.Npcs.Single(n=>n.Id is 15 or 26 or 30);var g=PcSession.New(content,skipOpening:true);
            g.State.TestAssisted=true;g.State.StoryFlags.Clear();g.State.Map=room.ExteriorMap;g.State.WorldPlayerGroup=1;g.State.Zeni=money;
            g.State.Party=[PcFighter.Create(data,1,2,level)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=5000000;
            var map=room.ExteriorMap switch{23=>22,25=>24,_=>room.ExteriorMap};g.State.TrainingAllowance=new(){Map=map,Remaining=remaining};g.EnterRoom(door);
            // Assisted position in the actual exported room; Talk still resolves
            // its native overlap and service setup. This is not earned travel.
            g.State.X=npc.X;g.State.Y=npc.Y+8;g.State.Facing=1;return g;
        }
        void Root(PcSession g)
        {Step(g,x=>x.Talk());Check(g.State.Story?.OptionalTraining is not null,"Actual mapped trainer owns conversation");Drain(g);Check(g.State.Dialogue?.Choice==6,$"Original offer choice6:door{g.State.RoomDoor}/pool{g.State.TrainingAllowance!.Remaining}/phase{g.State.Story?.OptionalTraining?.Phase}");Step(g,x=>x.ChooseDialogue(0));Check(g.OptionalTrainingMenuActive,"Trainer root owns input");}
        void Admit(PcSession g)
        {Root(g);Step(g,x=>x.ChooseOptionalTraining(0));Drain(g);Check(g.State.Dialogue?.Choice==7,"Original reserve/fee confirmation");Step(g,x=>x.ChooseDialogue(0));Check(g.InBountyCourse&&g.State.Phase==PcPhase.Battle,"Paid course enters normal native battle");}
        void Win(PcSession g)
        {
            for(var i=0;g.State.Phase==PcPhase.Battle&&i<80;i++)
            {
                while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());
                Step(g,x=>x.ChooseOptionalTraining(0));var target=g.State.Battle.Enemies.FindIndex(p=>p.Hp>0&&!p.Unavailable);
                Step(g,x=>x.CommitRound([new(0,0,0,target)]));rounds++;
                Check(g.State.Battle!.NativeSkills?.Values.All(request=>request.Environment.BountyCourse)??true,"Course attack requests retain paid source mode");
                while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());
            }
            Check(g.State.Phase==PcPhase.Victory,"Actual course combat reaches victory");Step(g,x=>x.CompleteVictory());victories++;
        }
        for(var map=0;map<32;map++)Check(PcOptionalTrainingRules.Allowance(map)==source.ReadByte(0x03F04F+map),"Original scene-six shared allowance table");
        foreach(var level in new[]{1,10,11,20,21,30,31,40,41,99})
        {
            var ready=new BattleRecord{SlotFlags=192,Level=(byte)level};var koRecord=new BattleRecord{SlotFlags=128,Level=99};
            var tier=level<11?0:level<21?1:level<31?2:level<41?3:4;
            Check(PcOptionalTrainingRules.Fee([ready,koRecord])==source.ReadByte(0x03A631+tier),"Fee uses highest ready physical level, ignoring occupied KO");
        }
        foreach(var door in PcOptionalTrainingRules.Venues)for(var roll=0;roll<8;roll++)
        {
            var category=12;for(var i=0;i<12;i++)if(source.ReadByte(0x02D8B5+i*6)==door){category=i;break;}
            Check(PcOptionalTrainingRules.Encounter(door,roll)==source.ReadByte(0x02D915+category*8+roll),"Actual venue selector and all eight source clock encounters");
        }
        foreach(var door in PcOptionalTrainingRules.Venues)foreach(var gohan in new[]{-1,0,1})foreach(var goku in new[]{-1,0,1})foreach(var piccolo in new[]{-1,0,1})foreach(var ally in new[]{0,1})
        {
            var players=new List<BattleRecord>();
            foreach(var pair in new[]{(9,gohan),(0,goku),(1,piccolo),(10,ally)})if(pair.Item2>=0)players.Add(new(){CardId=(byte)pair.Item1,SlotFlags=(byte)(pair.Item2==0?128:192),CurrentHp=pair.Item2,Control=128});
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A1,128);m.WriteByte(0x1BD,door);m.WriteByte(0x1D6,64);m.WriteByte(0xEA3,0);
            for(var i=0;i<players.Count;i++){m.WriteByte(0xB00+i*32,players[i].SlotFlags);m.WriteByte(0xB01+i*32,players[i].CardId);m.WriteByte(0xB18+i*32,players[i].Control);}
            var expected=new OriginalBattleRoster(source,m).CheckPlayerDefeat();Check(PcOptionalTrainingRules.Defeated(data.Rooms.Single(r=>r.Door==door).ExteriorMap,players)==!expected.Zero,$"Original interior parent/chapter required-survivor predicate door{door}/Gohan{gohan}/Goku{goku}/Piccolo{piccolo}/ally{ally}/handler{expected.Handler:X6}");defeatCases++;
        }
        foreach(var door in PcOptionalTrainingRules.Venues)
        {
            var map=data.Rooms.Single(r=>r.Door==door).ExteriorMap;var g=At(door,remaining:PcOptionalTrainingRules.Allowance(map switch{23=>22,25=>24,_=>map}));var before=(g.State.Zeni,g.State.TrainingAllowance!.Remaining,g.State.Party[0].Experience);
            Root(g);Step(g,x=>x.ChooseOptionalTraining(1));Step(g,x=>x.LeaveOptionalTraining());Step(g,x=>x.LeaveOptionalTraining());Drain(g);
            Check(g.State.Story is null&&before==(g.State.Zeni,g.State.TrainingAllowance.Remaining,g.State.Party[0].Experience),"Root/Ki selector cancellation has no cost or reward");
        }
        var feePage=At();Root(feePage);Step(feePage,x=>x.ChooseOptionalTraining(0));Drain(feePage);
        Check(feePage.State.Dialogue is{Choice:7,Reveal:not null}&&feePage.DialogueTextRevealing,"Original fee choice shares a typed page");
        var unpaid=(feePage.State.Zeni,feePage.State.TrainingAllowance!.Remaining,feePage.State.AttackRandom,feePage.State.DefenseRandom);
        Step(feePage,x=>x.ConfirmDialogue());File.WriteAllText(Path.Combine(root,"training-fee-reading.pcsave.json"),feePage.Save());
        for(var i=0;feePage.DialogueTextRevealing&&i<4096;i++)Step(feePage,x=>x.TickDialogueText());
        Check(!feePage.DialogueTextRevealing&&feePage.State.Dialogue?.Choice==7&&unpaid==(feePage.State.Zeni,feePage.State.TrainingAllowance.Remaining,feePage.State.AttackRandom,feePage.State.DefenseRandom),"Reading/accelerating the fee never pays or consumes a session");
        Refuse(feePage,x=>x.ConfirmDialogue());Step(feePage,x=>x.ChooseDialogue(0));Check(feePage.State.Zeni==70&&feePage.State.TrainingAllowance.Remaining==9,"Only the later explicit choice pays once");Step(feePage,x=>x.TryRun());
        foreach(var entry in new[]{(1,10),(11,20),(21,30),(31,40),(41,50)})
        {
            var refused=At(money:entry.Item2*2-1,level:entry.Item1);Root(refused);Step(refused,x=>x.ChooseOptionalTraining(0));Drain(refused);Check(refused.State.Story is null&&refused.State.Zeni==entry.Item2*2-1&&refused.State.TrainingAllowance!.Remaining==10,"Every fee tier refuses just below twice-fee reserve");
            var admitted=At(money:entry.Item2*2,level:entry.Item1);Admit(admitted);Check(admitted.State.Story!.OptionalTraining!.Fee==entry.Item2&&admitted.State.Zeni==entry.Item2,"Actual admission uses ready-level fee tier");Step(admitted,x=>x.TryRun());Check(admitted.State.Zeni==0&&admitted.State.TrainingAllowance!.Remaining==9,"Each fee tier has the distinct Flee penalty");
        }
        var lost=At();Admit(lost);var required=PcFighter.Create(data,9,1,29);required.Hp=0;required.BodyFlags=128;lost.State.Party.Add(required);Step(lost,x=>x.ChooseOptionalTraining(0));Step(lost,x=>x.CommitRound([]));
        Check(lost.State.Phase==PcPhase.Defeat&&lost.State.Party[0].Hp>0&&lost.State.Zeni==70&&lost.State.TrainingAllowance!.Remaining==9,"Western trainer still requires Gohan: no free heal/refund when he is KO");Refuse(lost,x=>x.CompleteVictory());File.WriteAllText(Path.Combine(root,"training-defeat.pcsave.json"),lost.Save());
        var survivor=At(110,remaining:12);Admit(survivor);var ko=PcFighter.Create(data,10,3,29);ko.Hp=0;ko.BodyFlags=128;survivor.State.Party.Add(ko);Win(survivor);Check(survivor.State.Party.Count==1&&survivor.State.StoredParty.Any(p=>p.Id==10&&p.Unavailable),"Map16 course stores a non-required KO survivor and stores occupied KO on field reconstruction");Drain(survivor);Step(survivor,x=>x.ChooseDialogue(1));Drain(survivor);
        var decline=At();Step(decline,x=>x.Talk());Drain(decline);Step(decline,x=>x.ChooseDialogue(1));Drain(decline);Check(decline.State.Story is null&&decline.State.Zeni==100&&decline.State.TrainingAllowance!.Remaining==10,"Offer NO leaves uncharged");
        var empty=At(remaining:0);Step(empty,x=>x.Talk());Check(empty.State.Dialogue?.Script==334,"Empty pool refuses before offer");Drain(empty);Check(empty.State.Story is null&&empty.State.Zeni==100,"Unavailable service changes no resources");
        var poor=At(128,77,41,15);Root(poor);Step(poor,x=>x.ChooseOptionalTraining(0));Drain(poor);Check(poor.State.Story is null&&poor.State.Zeni==77&&poor.State.TrainingAllowance!.Remaining==15,"Fee50 requires reserve100;77 refuses without cost");
        var no=At();Root(no);Step(no,x=>x.ChooseOptionalTraining(0));Drain(no);Step(no,x=>x.ChooseDialogue(1));Drain(no);Check(no.State.Story is null&&no.State.Zeni==100&&no.State.TrainingAllowance!.Remaining==10,"Fee NO preserves money/pool");
        var editing=At();Admit(editing);Check(editing.CanOpenCharacterTools&&!editing.CanOpenBattleItems,"External Characters tools are separate from original course item restrictions");
        var inspectSave=editing.Save();var partyView=editing.PartyStatus;Check(editing.CanOpenPartyStatus&&editing.Save()==inspectSave&&partyView[0].Bp==editing.State.Party[0].Bp&&partyView[0].Experience==editing.State.Party[0].Experience,"Normal party inspection is read-only and available without enabling course items");
        var ep=editing.State.Party[0];var power=ep.Bp;var et=(editing.State.Zeni,editing.State.TrainingAllowance!.Remaining,editing.State.Ticks,editing.State.AttackRandom,editing.State.DefenseRandom,editing.State.Battle!.Round);var eh=editing.State.Hand.ToArray();var near=editing.CharacterTestInfo[0].NextLevelExperience!.Value-1;
        Step(editing,x=>x.EditCharactersForTesting([new(0,5,0,near)]));Check(editing.State.Party[0] is{Hp:5,Ki:0}&&editing.State.Party[0].Experience==near&&editing.State.TestAssisted,"Course editor supports critical HP,Ki and XP-before-level testing");
        Step(editing,x=>x.EditCharactersForTesting([new(0,x.State.Party[0].MaxHp,x.State.Party[0].MaxKi,near)]));Check(editing.State.Party[0].Bp==power&&et==(editing.State.Zeni,editing.State.TrainingAllowance!.Remaining,editing.State.Ticks,editing.State.AttackRandom,editing.State.DefenseRandom,editing.State.Battle!.Round)&&editing.State.Hand.SequenceEqual(eh),"Raw test heal grants no BP,growth,fee/session/card/RNG/time or round changes");
        Step(editing,x=>x.ChooseOptionalTraining(0));Step(editing,x=>x.CommitRound([new(0,0,0,0)]));Check(!editing.CanOpenCharacterTools,"Course combat presentation still excludes character edits");Refuse(editing,x=>x.EditCharactersForTesting([new(0,5,0,near)]));
        while(editing.State.Battle!.EventCursor<editing.State.Battle.Events.Count)Step(editing,x=>x.AdvanceEvent());if(editing.State.Phase==PcPhase.Battle)Check(editing.CanOpenCharacterTools&&!editing.CanOpenBattleItems,"Course tools return at the next stable planning boundary");
        var flee=At(money:60);Admit(flee);Check(flee.State.Zeni==30&&flee.State.TrainingAllowance!.Remaining==9,"Exact twice-fee reserve admits, debits once and one shared session");
        File.WriteAllText(Path.Combine(root,"training-battle.pcsave.json"),flee.Save());Bad(flee,s=>s.Story!.OptionalTraining!.AdmissionRemaining++);Bad(flee,s=>s.Story!.OptionalTraining!.Encounter++);Bad(flee,s=>s.Story!.OptionalTraining!.Roll=8);Bad(flee,s=>s.Story!.OptionalTraining!.Facing=4);Bad(flee,s=>s.Story!.OptionalTraining!.Fee=0);Bad(flee,s=>s.TrainingAllowance!.Remaining++);
        Refuse(flee,x=>x.CommitRound([new(0,0,0,0)]));Check(!flee.CanOpenBattleItems,"Course omits ordinary item menu");
        var streams=(flee.State.AttackRandom,flee.State.DefenseRandom);var xp=flee.State.Party[0].Experience;Step(flee,x=>x.ChooseOptionalTraining(2));Check(flee.State.Story!.OptionalTraining!.Information,"Course Menu displays party status");Step(flee,x=>x.LeaveOptionalTraining());Step(flee,x=>x.ChooseOptionalTraining(1));
        Check(flee.State.Zeni==0&&flee.State.Story is null&&flee.State.Battle is null&&flee.State.Party[0].Experience==xp&&streams==(flee.State.AttackRandom,flee.State.DefenseRandom),"Course Flee guarantees return, charges extra fee, grants no XP and draws no RNG");
        var room52=data.Rooms.Single(r=>r.Door==52);Check((flee.State.X,flee.State.Y)==(room52.SpawnX,room52.SpawnY),"Field reconstruction returns to actual room spawn");
        Step(flee,x=>x.ExitRoom());Step(flee,x=>x.EnterRoom(52));Check(flee.State.TrainingAllowance!.Remaining==9,"Reentering venue does not reset shared pool");
        var old=At();old.State.TrainingAllowance=null;Step(old,x=>x.Talk());Check(old.State.TrainingAllowance is{Map:11,Remaining:10},"Older native saves seed previously inaccessible unspent chapter pool");
        foreach(var start in new[]{60,990})
        {
            var g=At(money:start);var experience=g.State.Party[0].Experience;var bag=g.State.Inventory.Select(i=>i.Id).ToArray();Admit(g);Win(g);Check(g.State.Story!.OptionalTraining!.Phase==PcOptionalTrainingPhase.Continue&&g.State.Zeni==start-30,"Victory pauses before elective payout");
            Check(experience==g.State.Party[0].Experience&&bag.SequenceEqual(g.State.Inventory.Select(i=>i.Id)),"Actual victory skips normal XP and drops");
            Drain(g);Step(g,x=>x.ChooseDialogue(1));Check(g.State.Zeni==Math.Min(start+15,999)&&g.State.Dialogue?.Money==45,"One-win receipt pays45 once with999 cap");
            File.WriteAllText(Path.Combine(root,"training-payout.pcsave.json"),g.Save());Bad(g,s=>s.Dialogue!.Money++);Bad(g,s=>s.Story!.OptionalTraining!.Wave=10);Drain(g);Check(g.State.Story is null,"Payout acknowledgement leaves course");
        }
        var ten=At(money:100);var tenXp=ten.State.Party[0].Experience;Admit(ten);
        for(var wave=1;wave<=10;wave++)
        {
            if(wave==2){for(var i=0;i<5;i++)Step(ten,x=>x.TickBattleClock());Check(ten.State.Story!.OptionalTraining!.Wave==2,"Native battle clock continues independently");}
            Win(ten);Check(ten.State.Party[0].Experience==tenXp&&ten.State.TrainingAllowance!.Remaining==9,"Each actual wave retains XP and consumes no extra session");
            if(wave<10){Drain(ten);Step(ten,x=>x.ChooseDialogue(0));Check(ten.State.Story!.OptionalTraining!.Wave==wave+1,"Continue YES advances counter without fee");}
        }
        Check(ten.State.Dialogue is{Script:332,Money:180}&&ten.State.Zeni==250,"Ten actual victories automatically pay180 before final receipt");
        File.WriteAllText(Path.Combine(root,"training-ten.pcsave.json"),ten.Save());Drain(ten);Check(ten.State.Story is null,"Ten-wave course returns field control");
        foreach(var name in new[]{"battle","payout","ten","defeat"})DbzLotss.RemakePc.PcInstallVerification.Saved(content,Path.Combine(root,$"training-{name}.pcsave.json"),Path.Combine(root,$"training-{name}-host.json"));
        return [$"Native optional BP course:17 mapped venue cancellations,32 source allowance entries,136 original encounter selections,{defeatCases} original survivor predicates,fee/reserve/NO/empty/flee/cap and external Characters editing cases,{victories} actual assisted combat victories/{rounds} rounds,{futures} exact saved futures,{guards} guards andfour read-only saved-host continuations. No human sessions/player files/CPU. Ki exercise has separate checks; full course presentation/campaign acceptance remain unfinished."];
    }
}
