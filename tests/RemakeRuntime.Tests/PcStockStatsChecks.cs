using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Content.Effects;
internal static class PcStockStatsChecks
{
    internal static object Run(PcContent c,PcContent old,byte[] rom,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior HP/Ki/EXP evidence.");Directory.CreateDirectory(output);
        var checks=0;var futures=0;var encounters=0;var captions=0;var images=0;var actualRounds=0;var receipts=0;var header=rom.Length%32768;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        int Read(int pc,int n)=>n==2?rom[header+pc]|rom[header+pc+1]<<8:rom[header+pc]|rom[header+pc+1]<<8|rom[header+pc+2]<<16;
        string Json(object o)=>JsonSerializer.Serialize(o);
        void Canonical(PcSession g){var saved=g.Save();Check(PcSession.Restore(c,saved).Save()==saved,"Saved stat/reward continuation is canonical.");futures++;}
        var actorXp=new Dictionary<int,int>();var actorChanges=0;
        foreach(var a in c.Data.Actors)
        {
            var pc=0x13214+a.Id*14;Check(a.Hp==Read(pc+2,2)&&a.Ki==Read(pc+7,2)&&a.Experience==Read(pc+11,3),$"Original HP/Ki/EXP actor record:{a.Id}");actorXp[a.Id]=Read(pc+11,3);
            var previous=old.Data.Actor(a.Id);if(a.Experience!=previous.Experience)actorChanges++;Check(Json(previous with{Experience=a.Experience})==Json(a),"Only identified actor EXP fields changed; HP,Ki,BP and other fields are retained.");
        }
        int[] offsets=[0x14155,0x14365,0x14575,0x14785,0x14995,0x14BA5,0x14DB5,0x14FC5,0x135F0,0x135FE,0x1360C,0x151D5];var rows=0;
        foreach(var curve in c.Data.Curves)foreach(var row in curve.Levels)
        {var at=offsets[curve.Id]+(row.Level-1)*11;Check(row.Hp==Read(at+6,2)&&row.Ki==Read(at+8,2)&&row.Experience==Read(at+3,3),"Every HP/Ki/EXP growth row matches source.");Check(Json(row)==Json(old.Data.Curves.Single(x=>x.Id==curve.Id).Levels.Single(x=>x.Level==row.Level)),"Growth data is retained exactly.");rows++;}
        var source=new OriginalEffectData(rom);var start=0x10000+source.ReadWord(0x02C13B)-0x8000;
        for(var level=0;level<48;level++)Check(c.Data.GravityRewardExperience[level]==Read(start+(level+1)*11+3,3),"Every gravity-training EXP threshold matches original source.");
        foreach(var (fighter,curve,requested) in new[]{(c.Data.Zarbon.Vegeta!,7,25),(c.Data.Guru.Nail!,8,36)})
        {var p=PcGuruReference.Construct(rom,curve,requested);Check((fighter.Hp,fighter.MaxHp,fighter.Ki,fighter.MaxKi,fighter.Experience,fighter.Level)==(p.Hp,p.Hp,p.Ki,p.Ki,p.Xp,p.Level),"Embedded story player HP/Ki/EXP follows original requested-level construction.");}
        PcSession Battle(PcContent content,int encounter,bool full=true)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.X=336;g.State.Y=896;g.State.WorldPlayerGroup=1;g.State.Party=[PcFighter.Create(content.Data,66,1,25)];
            if(full)g.State.Inventory=Enumerable.Range(0,24).Select(_=>new PcInventoryItem(28,0)).ToList();g.BeginBattle(encounter);return g;
        }
        void Defeat(PcSession g){foreach(var e in g.State.Battle!.Enemies)e.Hp=0;g.State.Phase=PcPhase.Victory;}
        void Finish(PcSession g)
        {
            var ticks=0;while(g.VictoryPresentationActive)
            {Check(++ticks<5000,"Native EXP and level captions finish.");if(g.VictoryCaptionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmVictoryPresentation();g.TickVictoryPresentation();if(ticks%192==0)Canonical(g);}
            while(g.State.Battle?.RewardReceipt is not null){g.AdvanceEvent();receipts++;}Canonical(g);
        }
        foreach(var group in c.Data.Encounters.Where(e=>e.Slots.Any(i=>i.HasValue)))
        {
            if(group.Slots.Where(i=>i.HasValue).Any(i=>c.Data.Actor(i!.Value).Hp<1||c.Data.Actor(i!.Value).Bp<1))continue;
            var g=Battle(c,group.Id);foreach(var e in g.State.Battle!.Enemies)Check((e.Hp,e.MaxHp,e.Ki,e.MaxKi)==(c.Data.Actor(e.Id).Hp,c.Data.Actor(e.Id).Hp,c.Data.Actor(e.Id).Ki,c.Data.Actor(e.Id).Ki),"New encounter uses original HP and Ki.");
            var before=g.State.Party[0].Experience;var reward=g.State.Battle.Enemies.Sum(e=>actorXp[g.State.EnemyCardIdentities[e.FormationSlot]]);Defeat(g);g.CompleteVictory();while(g.State.Battle?.RewardReceipt is not null)g.AdvanceEvent();
            Check(g.State.Phase==PcPhase.Field&&g.State.Party[0].Experience==before+reward,$"Original EXP reward paid once:{group.Id}");Canonical(g);encounters++;
        }
        foreach(var encounter in new[]{20,36,37})
        {
            var g=Battle(c,encounter);g.State.Party[0].Hp=g.State.Party[0].MaxHp=60000;g.State.Party[0].Bp=1000000;foreach(var e in g.State.Battle!.Enemies){e.Hp=1;e.Bp=1;e.Ki=0;e.Attack=e.Defense=1;e.Style=0;}
            var before=g.State.Party[0].Experience;var reward=g.State.Battle.Enemies.Sum(e=>actorXp[e.Id]);
            for(var round=0;g.State.Phase==PcPhase.Battle;round++)
            {Check(round<8,"Public orders defeat the controlled foe.");g.State.Hand[0]=new(8,8,0);g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]);actualRounds++;while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();}
            Check(g.BeginVictoryPresentation()&&g.State.VictoryPresentation!.Experience==reward,"New native caption shows the original EXP reward.");
            for(var tick=0;g.VictoryCaptionGate is not{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation};tick++){Check(tick<512,"New EXP page reaches its input gate.");g.TickVictoryPresentation();}
            var name=$"new-{encounter}";File.WriteAllText(Path.Combine(output,name+".pcsave.json"),g.Save());File.WriteAllBytes(Path.Combine(output,name+".rgba"),g.RenderVictoryPresentation()!);images++;captions++;Canonical(g);Finish(g);Check(g.State.Party[0].Experience==before+reward,"Shown original EXP is the exact award.");
            var earned=g.State.Party[0].Experience;Canonical(g);Check(g.State.Party[0].Experience==earned,"Previously earned EXP is never subtracted on reload.");
        }
        foreach(var encounter in new[]{20,37,77})
        {
            var g=Battle(old,encounter);var before=g.State.Party[0].Experience;var oldXp=g.State.Battle!.Enemies.Sum(e=>old.Data.Actor(e.Id).Experience);Defeat(g);Check(g.BeginVictoryPresentation(),"Old ordinary reward caption begins.");
            for(var tick=0;g.VictoryCaptionGate is not{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation};tick++){Check(tick<512,"Old EXP page reaches its gate.");g.TickVictoryPresentation();}
            var saved=g.Save();var picture=g.RenderVictoryPresentation()!;var restored=PcSession.Restore(c,saved);Check(restored.State.Battle!.LegacyRewardExperience==oldXp,"Already shown old reward is explicitly retained.");Check(restored.RenderVictoryPresentation()!.SequenceEqual(picture),"Old pending EXP caption keeps its exact saved pixels.");
            var name=$"old-shown-{encounter}";File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,name+".rgba"),picture);images++;captions++;Canonical(restored);
            var bad=JsonSerializer.Deserialize<PcSave>(restored.Save())!;bad.Battle!.LegacyRewardExperience++;try{PcSession.Restore(c,Json(bad));throw new InvalidDataException("Invalid legacy reward accepted.");}catch(InvalidDataException ex)when(ex.Message!="Invalid legacy reward accepted."){checks++;}
            Finish(restored);Check(restored.State.Party[0].Experience==before+oldXp,"Already shown old reward is paid once, without rewriting earned stats.");
        }
        var receiptGroup=c.Data.Encounters.First(e=>e.Slots.Any(i=>i is 14 or 15 or 24 or 27 or 30 or 37 or 49)&&c.Data.BattleDropChoices[e.Id].Any(x=>x.Length>0));
        var receipt=Battle(old,receiptGroup.Id,false);receipt.State.Inventory=[];receipt.State.AttackRandom=(ushort)Enumerable.Range(0,16).First(i=>old.Data.BattleDropChoices[receiptGroup.Id][i].Length>0);var receiptBefore=receipt.State.Party[0].Experience;var receiptXp=receipt.State.Battle!.Enemies.Sum(e=>old.Data.Actor(e.Id).Experience);Defeat(receipt);receipt.CompleteVictory();Check(receipt.State.Battle!.RewardReceipt is not null,"Old EXP item receipt is captured.");
        var receiptSave=receipt.Save();var continued=PcSession.Restore(c,receiptSave);Check(continued.State.Battle!.LegacyRewardExperience==receiptXp,"Old item receipt retains its captured reward.");File.WriteAllText(Path.Combine(output,"old-receipt.pcsave.json"),receiptSave);while(continued.State.Battle?.RewardReceipt is not null){continued.AdvanceEvent();receipts++;Canonical(continued);}Check(continued.State.Party[0].Experience==receiptBefore+receiptXp,"Old receipt grants EXP once after its items.");
        var unseen=Battle(old,20);Defeat(unseen);var unshown=PcSession.Restore(c,unseen.Save());Check(unshown.State.Battle!.LegacyRewardExperience is null&&unshown.BeginVictoryPresentation()&&unshown.State.VictoryPresentation!.Experience==750,"An old victory with no captured caption uses the original reward.");Finish(unshown);
        var escaped=Battle(c,77);escaped.State.Battle!.Enemies[1].Unavailable=true;Defeat(escaped);var escapedBefore=escaped.State.Party[0].Experience;escaped.CompleteVictory();while(escaped.State.Battle?.RewardReceipt is not null)escaped.AdvanceEvent();Check(escaped.State.Party[0].Experience==escapedBefore+actorXp[40],"Withdrawn opponent grants no EXP.");
        var result=new{Passed=true,Checks=checks,Actors=c.Data.Actors.Count,ActorHpKiFields=210,ActorExperienceFields=105,CorrectedExperienceRewards=actorChanges,GrowthRows=rows,GrowthFields=rows*3,GravityRewardRows=48,EmbeddedStoryPlayers=2,StaticEncounters=encounters,SavedFutures=futures,PublicRounds=actualRounds,NativeCaptions=captions,Pictures=images,RetainedItemReceipts=receipts,HpKiChanged=false,GrowthThresholdsChanged=false,PlayerFilesChanged=false,NoGameWindow=true,NoAudioDevice=true,AssistedComponentEvidence=true};File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
