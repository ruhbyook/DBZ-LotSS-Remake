using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcTrainingHandChecks
{
    internal static void FinishCaption(PcSession g,Action<PcSession>? beforeTick=null,Action<PcSession>? afterTick=null)
    {
        for(var i=0;g.State.Battle?.Presentation?.TrainingCaption is not null;i++) {
            if(i>=2048)throw new InvalidDataException("Source training caption did not complete.");
            beforeTick?.Invoke(g);var before=g.Save();var copy=PcSession.Restore(g.Content,before);
            foreach(var next in new[]{g,copy}){if(next.NativeSelectionGate is{Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation})next.ConfirmNativeSelection();next.TickBattlePresentation();}
            afterTick?.Invoke(g);
            if(g.Save()!=copy.Save())throw new InvalidDataException("Training message saved next action differs.");
        }
    }
    internal static object Run(PcContent content,byte[] rom,string output)
    {
        var checks=0;var captions=0;var handCases=0;var futures=0;var sourceTicks=0;var resultVectors=0;var refusals=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        void Step(PcSession g,Action<PcSession> action){var text=g.Save();var copy=PcSession.Restore(content,text);Check(copy.Save()==text,"Canonical saved training hand.");action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved training hand future.");futures++;}
        foreach(var enemy in new[]{false,true})foreach(var rank in Enumerable.Range(0,5))foreach(var missed in new[]{false,true})foreach(var damage in new[]{0,7}){
            var ev=new PcBattleEvent(0,enemy,0,0,damage,missed,false);
            var message=missed?4:rank==0?7:rank==1||damage==0?3:1;
            Check(PcSession.TrainingResultScript(ev,rank)==PcTrainingHandReference.ResultScript(rom,message,enemy,rank),"Training result agrees with original A3C8/A410 routine, including rank4.");resultVectors++;
        }
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=7;game.State.X=128;game.State.Y=95;game.State.Facing=1;
        var hero=PcFighter.Create(content.Data,0,0,8);hero.Hp=hero.MaxHp=60000;hero.Bp=100;game.State.Party=[hero];game.State.StoryFlags.Add("chapter:king-kai");
        game.Talk();while(game.State.Dialogue is not null)game.AdvanceDialogue();
        Check(game.InKingKaiTraining,"Actual King Kai training contact.");
        var originals=new[]{new PcCard(1,1,0),new PcCard(2,2,1),new PcCard(3,3,2),new PcCard(4,4,3),new PcCard(5,5,4)};game.State.Hand=originals.ToList();var expected=originals;
        var originalPictures=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.TrainingCommands,0,0,0,0,0,[]));
        PcCompactHandReference.Hand? commandRefill=null;
        void ObserveCommandRefill(PcSession g)
        {
            var b=g.State.Battle!;
            if(b.UsedCards.Count==5&&b.EventCursor==b.Events.Count-1)
                commandRefill=PcCompactHandReference.Draw(rom,g.State.AttackRandom,g.State.DefenseRandom,(ushort)g.FrameCounter);
        }
        var used=new HashSet<int>();
        for(var turn=0;turn<5;turn++) {
            var available=Enumerable.Range(0,5).Where(i=>!used.Contains(i)).ToArray();var selection=turn==0?0:turn==1?available.Length-1:0;var card=available[selection];
            var source=PcTrainingHandReference.Compact(rom,expected,selection);expected=source;
            Step(game,g=>g.ChooseKingKaiCommand(0));Step(game,g=>g.CommitKingKaiCard(card));used.Add(card);
            while(game.State.Battle!.EventCursor<game.State.Battle.Events.Count){
                var b=game.State.Battle;if(b.SkillVisuals?.GetValueOrDefault(b.EventCursor)?.Scene!=PcJumpTrainingContext.Scene){game.AdvanceEvent();continue;}
                game.BeginBattlePresentation();
                while(b.Presentation is{} p){
                    if(p.TrainingCaption is{} c){
                        captions++;var before=game.Save();var pixels=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));Check(game.Save()==before,"Training caption draw is read-only.");
                        File.WriteAllBytes(Path.Combine(output,$"caption-{captions:D2}.rgba"),pixels);
                        if(captions==1){
                            File.WriteAllText(Path.Combine(output,"live-training-caption.pcsave.json"),game.Save());
                            foreach(var mutate in new Action<PcSave>[] {s=>s.Battle!.Presentation!.TrainingCaption=s.Battle.Presentation.TrainingCaption! with{Script=1},s=>s.Battle!.Presentation!.TrainingCaption=s.Battle.Presentation.TrainingCaption! with{Memory=new byte[8]},s=>s.Battle!.Presentation!.TrainingCaption=s.Battle.Presentation.TrainingCaption! with{Result=true}}){
                                var invalid=JsonSerializer.Deserialize<PcSave>(game.Save())!;mutate(invalid);var rejected=false;try{PcSession.Restore(content,JsonSerializer.Serialize(invalid));}catch(InvalidDataException){rejected=true;}Check(rejected,"Malformed training caption is refused.");refusals++;
                            }
                        }
                        byte[]? expectedMessage=null;var capturedVisible=false;
                        FinishCaption(game,beforeTick:g=>{
                            var cap=g.State.Battle!.Presentation!.TrainingCaption!;
                            ObserveCommandRefill(g);
                            var gate=g.NativeSelectionGate;var confirm=gate is{Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation}?(byte)128:(byte)0;
                            expectedMessage=PcTrainingHandReference.AdvanceMessage(rom,cap.Memory,confirm,0);
                            if(!capturedVisible&&(cap.Memory[0x71B]&15) is 3 or 6){File.WriteAllBytes(Path.Combine(output,$"visible-caption-{captions:D2}.rgba"),PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[])));capturedVisible=true;}
                        },afterTick:g=>{if(g.State.Battle?.Presentation?.TrainingCaption is{} cap){Check(cap.Memory.AsSpan().SequenceEqual(expectedMessage),"Every message tick matches the original runner's complete128KiB state.");sourceTicks++;}});
                        Check(game.Save()==PcSession.Restore(content,game.Save()).Save(),"Caption returns to canonical training movie.");continue;
                    }
                    ObserveCommandRefill(game);game.TickBattlePresentation();
                }
            }
            Check(game.State.Phase==PcPhase.Battle,"Low-power component stays in the same training attempt.");
            var remaining=game.State.Hand.Where((_,i)=>!used.Contains(i)).ToArray();Check(remaining.SequenceEqual(expected),"Remaining hand agrees with original six-byte compaction.");
            var picture=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.TrainingCommands,0,0,0,0,0,[]));
            for(var i=0;i<expected.Length;i++){
                var original=Array.IndexOf(originals,expected[i]);for(var y=184;y<232;y++)Check(picture.AsSpan((y*256+80+i*32)*4,32*4).SequenceEqual(originalPictures.AsSpan((y*256+80+original*32)*4,32*4)),"Every survivor is drawn in its source compact slot.");
            }
            File.WriteAllBytes(Path.Combine(output,$"hand-{turn+1}.rgba"),picture);handCases++;
            if(turn==1)File.WriteAllText(Path.Combine(output,"compact-training-hand.pcsave.json"),game.Save());
            Check(game.Save()==PcSession.Restore(content,game.Save()).Save(),"Compact hand restores without changing stable card IDs.");
        }
        // The retained menu-return fix refills on the Commands screen, before Jump.
        // Observe the source draw inputs before that boundary, not after it has paid.
        Check(commandRefill is not null&&game.State.Battle!.UsedCards.Count==0,"Exhausted training cards refill before choosing Jump.");
        var sourceRefill=commandRefill!;
        bool SourceHand()=>game.State.Hand.Select(p=>(p.Attack,p.Defense,p.Style)).SequenceEqual(sourceRefill.Cards.Select(p=>(p.Attack,p.Defense,p.Style)))&&game.State.AttackRandom==sourceRefill.AttackRandom&&game.State.DefenseRandom==sourceRefill.DefenseRandom;
        Check(SourceHand(),"Menu-return refill and RNG agree with original draw routine.");
        Step(game,g=>g.ChooseKingKaiCommand(0));Check(SourceHand(),"Choosing Jump does not refill or draw RNG again.");
        Step(game,g=>g.BackFromKingKaiMenu());Step(game,g=>g.ChooseKingKaiCommand(1));Step(game,g=>g.ConfirmKingKaiStop(true));Check(game.State.Phase==PcPhase.Field&&game.State.Story is null,"Stop returns to King Kai field.");
        return new{Passed=true,Checks=checks,CanonicalSavedFutures=futures,OriginalCompactionCases=handCases,TrainingCaptionPhases=captions,OriginalMessageTickMatches=sourceTicks,SourceResultVectors=resultVectors,MalformedCaptionRefusals=refusals,SourceRefillAndRandomMatch=true,NoPlayerFiles=true,NoGameWindow=true,NoAudioDevice=true,AssistedComponent=true,UnassistedCampaignClaimed=false};
    }
}
