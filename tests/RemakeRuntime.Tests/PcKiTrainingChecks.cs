using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeDataCompiler;
internal static class PcKiTrainingChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var root=PcCapturePaths.Root(content,output);var futures=0;var guards=0;var arithmetic=0;var exercises=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical Ki save");action(g);action(copy);Check(copy.Save()==g.Save(),"Exact Ki saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Bad(PcSession g,Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Ki save accepted");}
        void Refuse(PcSession g,Action<PcSession> action)
        {var saved=g.Save();try{action(g);}catch(Exception ex)when(ex is InvalidOperationException or ArgumentException){Check(g.Save()==saved,"Ki command refusal is atomic");guards++;return;}throw new InvalidOperationException("Busy Ki command accepted");}
        void Pin(int address,byte[] bytes){for(var i=0;i<bytes.Length;i++)Check(source.ReadByte(address+i)==bytes[i],$"Original Ki source pin {address+i:X6}");}
        Pin(0x03A4D0,[0xB9,0,11,0x29,64,0xF0,44,0xB9,28,11,0xC9,8]);
        Pin(0x05CC0E,[0xC2,32,0xAD,12,11,0x4A,0xCD,5,11,0xE2,32,0xF0,2,0xB0,5]);
        Pin(0x05CC78,[0xC2,32,0xEE,0xCD,20,0xAD,0xCD,20,0xC9,44,1]);
        Pin(0x05932F,[0xCE,0xE4,1,32,0x4B,0x93,0xBF,0x66,0x93,5,0x18,0x6D,12,11]);
        Check(source.ReadWord(0x1E8000+124*2)==0xBEB8,"Original effect7C pointer");
        Pin(0x1EBF22,[0x4F,0xBD,0,0x5F,0x4F,0xCA,0,0x5F,0]);
        foreach(var maximum in new[]{0,1,9,10,99,154,255,256,65530,65535})for(var meter=0;meter<256;meter++)
        {
            var expected=PcKiTrainingReference.Result(rom,maximum,maximum,(byte)meter);
            Check(expected.Gain==PcKiTrainingRules.Gain((byte)meter)&&expected.Cost==PcKiTrainingRules.Cost(maximum,(byte)meter)&&expected.Current==maximum-expected.Cost,$"Unchanged original gain/payment max{maximum}/meter{meter}/expected{expected}");arithmetic++;
        }
        foreach(byte flags in new byte[]{0,64,128,192,208})for(var roster=0;roster<13;roster++)Check(PcKiTrainingRules.Eligible(new(){SlotFlags=flags,OriginalRosterIndex=(byte)roster})==((flags&64)!=0&&roster<8),"Living physical/base-roster eligibility");
        PcSession At(int maximum=154,int current=154,int door=128)
        {
            var room=data.Rooms.Single(r=>r.Door==door);var npc=room.Npcs.Single(n=>n.Id is 15 or 26 or 30);var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.StoryFlags.Clear();g.State.Map=room.ExteriorMap;
            g.State.Party=[PcFighter.Create(data,0,0,29),PcFighter.Create(data,1,2,29),PcFighter.Create(data,9,1,29)];g.State.Party[2].MaxKi=maximum;g.State.Party[2].Ki=current;g.State.Zeni=77;
            var map=room.ExteriorMap switch{23=>22,25=>24,_=>room.ExteriorMap};g.State.TrainingAllowance=new(){Map=map,Remaining=PcOptionalTrainingRules.Allowance(map)};g.EnterRoom(door);g.State.X=npc.X;g.State.Y=npc.Y+8;g.State.Facing=1;
            Step(g,x=>x.Talk());for(var i=0;g.State.Dialogue?.Choice is null&&i<64;i++)Step(g,x=>x.AdvanceDialogue());Step(g,x=>x.ChooseDialogue(0));Step(g,x=>x.ChooseOptionalTraining(1));return g;
        }
        void Begin(PcSession g,bool held=false)
        {Step(g,x=>x.ChooseKiActor(2));Check(g.State.Story!.OptionalTraining!.KiExercise!.Phase==PcKiExercisePhase.Instructions,"Admitted actor gets instructions before meter");for(var i=0;i<5;i++)Step(g,x=>x.ConfirmKiTraining(held));Check(g.KiExerciseNeedsTicks,"Fifth instruction starts source300-tick meter");}
        string Allies(PcSession g)=>JsonSerializer.Serialize(g.State.Party.Take(2));
        var low=At(current:76);var lowAllies=Allies(low);var allowance=low.State.TrainingAllowance!.Remaining;Step(low,x=>x.ChooseKiActor(2));Check(low.State.Story!.OptionalTraining!.KiExercise!.Phase==PcKiExercisePhase.Refused,"Below floor(maxKi/2) refuses");Refuse(low,x=>x.TickKiTraining());File.WriteAllText(Path.Combine(root,"ki-refused.pcsave.json"),low.Save());Step(low,x=>x.ConfirmKiTraining());Check(low.State.Story is null&&low.State.Party[2].Ki==76&&low.State.TrainingAllowance!.Remaining==allowance&&Allies(low)==lowAllies,"Low-Ki refusal consumes no session or Ki and preserves other characters");
        foreach(var hits in new[]{0,8,9,20,21,34,35,48,49,255,256,300})
        {
            var g=At();var allies=Allies(g);var hp=g.State.Party[2].Hp;var xp=g.State.Party[2].Experience;var bp=g.State.Party[2].Bp;var random=(g.State.AttackRandom,g.State.DefenseRandom);var initial=g.State.TrainingAllowance!.Remaining;Begin(g);
            Refuse(g,x=>x.ConfirmKiTraining());Refuse(g,x=>x.LeaveOptionalTraining());Check(!g.Move(1,0)&&!g.CanOpenFieldItems&&!g.CanOpenCharacterTools,"Exercise owns field input");
            for(var tick=0;tick<300;tick++)
            {
                var a=tick<hits&&(tick&1)==0;var b=tick<hits&&(tick&1)!=0;
                if(tick%17==0||tick==299)Step(g,x=>x.TickKiTraining(a,b));else g.TickKiTraining(a,b);
                if(hits==49&&tick==119)File.WriteAllText(Path.Combine(root,"ki-meter.pcsave.json"),g.Save());
            }
            var k=g.State.Story!.OptionalTraining!.KiExercise!;Check(k.Meter==unchecked((byte)hits)&&k.Phase==PcKiExercisePhase.Reward&&g.State.Party[2].Ki==154&&g.State.Party[2].MaxKi==154&&g.State.TrainingAllowance.Remaining==initial,"Meter byte wrap, source300 ticks and delayed payment/growth/session debit");
            var expected=PcKiTrainingReference.Result(rom,154,154,k.Meter);if(hits==49){File.WriteAllText(Path.Combine(root,"ki-reward.pcsave.json"),g.Save());Bad(g,s=>s.Story!.OptionalTraining!.KiExercise!.Ticks=299);Bad(g,s=>s.Party[2].MaxKi++);Bad(g,s=>s.Story!.OptionalTraining!.KiExercise!.Actor=1);}
            Step(g,x=>x.ConfirmKiTraining());Check(g.State.Party[2].Ki==expected.Current&&g.State.Party[2].MaxKi==154&&g.State.TrainingAllowance.Remaining==initial,"Cost receipt deducts exactly once before maxKi/pool commit");
            if(hits==49){File.WriteAllText(Path.Combine(root,"ki-cost.pcsave.json"),g.Save());Bad(g,s=>s.Party[2].Ki++);Bad(g,s=>s.TrainingAllowance!.Remaining--);Bad(g,s=>s.Story!.OptionalTraining!.KiExercise!.Identity=0);}
            Step(g,x=>x.ConfirmKiTraining());Check(g.State.Story is null&&g.State.Party[2].MaxKi==154+expected.Gain&&g.State.Party[2].Ki==expected.Current&&g.State.TrainingAllowance.Remaining==initial-1&&g.State.Zeni==77&&Allies(g)==allies&&g.State.Party[2].Hp==hp&&g.State.Party[2].Experience==xp&&g.State.Party[2].Bp==bp&&random==(g.State.AttackRandom,g.State.DefenseRandom),"Paid Ki outcome changes only selected Ki/maxKi and one session, without XP/BP/HP/RNG/money/ally edits");exercises++;
        }
        foreach(var door in new[]{8,27,52,90,110,128,146})
        {var venue=At(current:76,door:door);var before=venue.State.TrainingAllowance!.Remaining;Step(venue,x=>x.ChooseKiActor(2));Step(venue,x=>x.ConfirmKiTraining());Check(venue.State.Story is null&&venue.State.TrainingAllowance.Remaining==before,"Ki refusal returns across chapter/interior variants without charging pool");}
        var shared=At();Begin(shared);for(var i=0;i<300;i++)shared.TickKiTraining();Step(shared,x=>x.ConfirmKiTraining());Step(shared,x=>x.ConfirmKiTraining());Refuse(shared,x=>x.ConfirmKiTraining());
        var selected=shared.State.Party[2];Check(shared.State.StoredParty.Single(p=>p.Curve==selected.Curve).Ki==selected.Ki,"Selected paid record is stored before source field reconstruction");
        var room=data.Rooms.Single(r=>r.Door==128);var trainer=room.Npcs.Single(n=>n.Id is 15 or 26 or 30);shared.State.X=trainer.X;shared.State.Y=trainer.Y+8;shared.State.Facing=1;Step(shared,x=>x.Talk());while(shared.State.Dialogue?.Choice is null)Step(shared,x=>x.AdvanceDialogue());Step(shared,x=>x.ChooseDialogue(0));Step(shared,x=>x.ChooseOptionalTraining(0));while(shared.State.Dialogue?.Choice is null)Step(shared,x=>x.AdvanceDialogue());Step(shared,x=>x.ChooseDialogue(0));Check(shared.State.TrainingAllowance!.Remaining==13,"Ki and paid course consume the same15-session chapter pool");Step(shared,x=>x.TryRun());Check(shared.State.Zeni==17&&shared.State.TrainingAllowance.Remaining==13,"Course Flee stays separate from the preceding Ki payment");
        var heldGame=At(current:77);Begin(heldGame,true);for(var i=0;i<300;i++)heldGame.TickKiTraining(true);Check(heldGame.State.Story!.OptionalTraining!.KiExercise!.Meter==0,"Holding the confirming button through meter creates no repeated press");Step(heldGame,x=>x.ConfirmKiTraining());Step(heldGame,x=>x.ConfirmKiTraining());Check(heldGame.State.Party[2].Ki==62,"Exact half-Ki admits and zero charge costs floor154/10");
        var chord=At();Begin(chord);Step(chord,x=>x.TickKiTraining(true,true,true,true));Step(chord,x=>x.TickKiTraining(true,true,true,true));Check(chord.State.Story!.OptionalTraining!.KiExercise!.Meter==1,"Four simultaneous buttons count once; held chord does not repeat");Step(chord,x=>x.TickKiTraining());Step(chord,x=>x.TickKiTraining(false,false,true));Step(chord,x=>x.TickKiTraining(false,false,true,true));Check(chord.State.Story!.OptionalTraining!.KiExercise!.Meter==3,"X/Y new edges independently contribute while another button remains held");Bad(chord,s=>s.Story!.OptionalTraining!.KiExercise!.Meter=255);Bad(chord,s=>s.Story!.OptionalTraining!.KiExercise!.Page=1);
        var overflow=At(65535,65535);Begin(overflow);for(var i=0;i<300;i++)overflow.TickKiTraining(i<49&&(i&1)==0,i<49&&(i&1)!=0);Step(overflow,x=>x.ConfirmKiTraining());Step(overflow,x=>x.ConfirmKiTraining());Check(overflow.State.Party[2] is{MaxKi:4,Ki:32768},"Original word growth wraps without inventing a cap or discarding retained current Ki");_=PcSession.Restore(content,overflow.Save());Bad(overflow,s=>s.Party[2].Ki=65536);Bad(overflow,s=>s.Party[2].MaxKi=-1);
        var busy=At();busy.State.Party[0].Hp=0;Refuse(busy,x=>x.ChooseKiActor(0));busy.State.Party[0].Hp=1;busy.State.Party[0].RosterIdentity=8;Refuse(busy,x=>x.ChooseKiActor(0));
        foreach(var name in new[]{"refused","meter","reward","cost"})DbzLotss.RemakePc.PcInstallVerification.Saved(content,Path.Combine(root,$"ki-{name}.pcsave.json"),Path.Combine(root,$"ki-{name}-host.json"));
        return [$"Native Ki exercise:{arithmetic} unchanged original gain/cost arithmetic cases,{exercises} assisted full meter/results,300-tick four-button edge/hold/chord/wrap cases,{futures} exact saved futures,{guards} guards andfour read-only saved-host continuations. Low-Ki refusal,ordered one-time cost/growth/session debit and word overflow pass. Original artwork/text/audio/global timing and earned full-game acceptance remain open; no human session/player files/CPU used."];
    }
}
