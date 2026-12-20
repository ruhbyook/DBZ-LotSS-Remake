using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyVegetaStory(PcContent content,string fixture,string output)
    {
        Directory.CreateDirectory(output);var saves=0;var pictures=0;var ticks=0;var caption40=false;var caption26=false;
        void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
        void Save(PcSession game,string tag,bool picture=false)
        {
            var json=game.Save();var copy=PcSession.Restore(content,json);
            Check(copy.Save()==json,"Noncanonical Vegeta story save: "+tag);saves++;
            File.WriteAllText(Path.Combine(output,tag+".json"),json);
            if(!picture)return;
            var image=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
            Check(image.SequenceEqual(PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Playback,0,0,0,0,0,[]))),"Vegeta playback changed pixels on reload.");
            File.WriteAllBytes(Path.Combine(output,tag+".rgba"),image);pictures++;
        }
        void Playback(PcSession game,string tag,PcBattleEventKind wanted)
        {
            var b=game.State.Battle!;var found=false;
            while(b.EventCursor<b.Events.Count)
            {
                var at=b.EventCursor;var current=b.Events[at];game.BeginBattlePresentation();var clock=0;var native=false;
                while(game.BattlePresentationActive&&clock<4000)
                {
                    if(current.Kind==wanted)
                    {
                        if(b.Presentation!.NativeSkill is not null||b.Presentation.NativeGraphics is not null)native=true;
                        if(clock%80==0)Save(game,$"{tag}-{at}-{clock}",true);
                        if(b.Presentation.NativeResult is{} result)
                        {
                            var memory=new EffectVmMemory(result.Current.Memory);
                            if(memory.ReadWord(0x14E4)==0x40)caption40=true;
                            if(memory.ReadWord(0x14E4)==0x26)
                            {
                                Check(memory.ReadByte(0xB6)==4&&memory.ReadByte(0x1527)==8&&memory.ReadByte(0x1441)==17&&memory.ReadLong(0x1447)==12000,"Transformation result lost source actor/form/BP/flags.");
                                caption26=true;
                            }
                        }
                    }
                    if(game.NativeSelectionGate is {Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})game.ConfirmNativeSelection();
                    game.TickBattlePresentation();clock++;ticks++;
                }
                Check(!game.BattlePresentationActive,"Vegeta presentation stuck: "+tag+" / "+game.NativeGraphicsUnavailableReason);
                if(current.Kind==wanted){Check(native,"Missing native "+tag+" presentation: "+game.NativeGraphicsUnavailableReason);found=true;}
            }
            Check(found,"Missing "+tag+" event.");
        }
        // Isolated result edges include a calculated miss: command67 and A52E
        // restore the giant before the original hit/rank/damage dispatch.
        var edges=0;
        foreach(var id in new[]{16,17,77})foreach(var hit in new[]{0,1,255})foreach(var rank in new[]{0,1,3})
        {
            var target=new BattleRecord{CardId=(byte)id,QueuedCardId=(byte)id,SlotFlags=66,CurrentHp=123,MaxHp=500,CurrentKi=31,MaxKi=50,BaseBattlePower=12345};
            PcYajirobeSupport.ApplyResult(target,new BattleResultState(hit,rank,10000),21);
            Check(target.CardId==PcGiantForms.NormalIdentity(id)&&target.QueuedCardId==target.CardId&&target.BaseBattlePower==1234&&target.CurrentHp==123&&target.CurrentKi==31&&(target.SlotFlags&2)==0,"Tail restoration altered HP/Ki or retained giant BP.");edges++;
        }
        var g=PcSession.Restore(content,File.ReadAllText(fixture));g.State.TestAssisted=true;
        Check(g.State.SaiyanField?.Phase==PcSaiyanPhase.VegetaRejoinField,"Expected connected Nappa survivor fixture.");
        var npc=g.VisibleNpcs.First();g.State.X=npc.X;g.State.Y=npc.Y+1;g.Move(0,-1);
        Check(g.State.Story?.Saiyan?.Phase==PcSaiyanPhase.VegetaRejoinedBattle&&g.State.Party.All(p=>p.Curve!=2),"Connected Vegeta rejoin failed or revived Piccolo.");
        // This prior logic-only fixture deliberately advanced without drawing.
        // Start a fresh source graphics entry; this is assisted graphics setup,
        // not evidence that its synthetic preceding round was rendered.
        g.State.Battle!.NativeGraphicsResidency=null;
        g.State.Battle.NativeGraphicsResidencyUnavailable=null;
        foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=100;p.Ki=p.MaxKi=200;p.Status=255;}
        var enemy=g.State.Battle!.Enemies[0];enemy.Hp=enemy.MaxHp=50000;enemy.Bp=1200;enemy.Ki=25;enemy.MaxKi=100;enemy.Style=5;enemy.Attack=8;enemy.Defense=8;enemy.Status=0;
        g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(1,8,0)).ToList();
        g.State.Inventory=[new(18,128),new(20,128),new(20,129)];Save(g,"before-transform");
        g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]);enemy=g.State.Battle!.Enemies[0];
        Check(enemy.Id==17&&enemy.Bp==12000&&enemy.Hp==50000&&enemy.Ki==0,"Actual Vegeta AI did not transform with source BP/Ki/no-heal rules.");
        Check(g.State.Battle.NativeSkills?.Values.Any(r=>r.EnemyAttacks&&r.Action==30&&r.Effect==0x3D)==true,"Transformation lost its native source request.");
        Save(g,"transform-pending");Playback(g,"transform",PcBattleEventKind.Transformation);Check(caption26,"Transformation omitted original result caption26.");Save(g,"transformed");
        enemy=g.State.Battle.Enemies[0];enemy.Status=0;enemy.Attack=1;enemy.Ki=4;enemy.Style=5;
        g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(1,8,0)).ToList();
        g.UseBattleItem(g.State.Inventory.FindIndex(i=>i.Id==18),0);Save(g,"tail-queued");
        g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]);enemy=g.State.Battle!.Enemies[0];
        var helper=g.State.Battle.Events.Single(e=>e.Kind==PcBattleEventKind.YajirobeSupport);
        Check(enemy.Id==15&&enemy.Bp==1200&&enemy.Hp==50000&&enemy.Ki==0&&helper.Damage==0&&!helper.Ko,"Actual Yajirobe card did not restore Vegeta without damage.");
        Check(g.State.Battle.Events.Any(e=>e.EnemyActor&&e.Action==2)&&g.State.Battle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.YajirobeSupport)<g.State.Battle.Events.FindIndex(e=>e.EnemyActor&&e.Action==2),"Tail cut changed or skipped Vegeta's already-queued giant Energy Beam.");
        Check(g.State.Inventory.Count(i=>i.Id==18)==0&&g.State.Party.All(p=>p.Id!=83),"Tail helper consumed incorrectly or became a party member.");
        Save(g,"tail-pending");Playback(g,"tail",PcBattleEventKind.YajirobeSupport);
        Check(caption40,"Tail cut omitted original form-restoration caption40.");Save(g,"tail-finished");
        // Finish this same joined fight with explicitly assisted stats. No
        // manufactured victory boundary or new Nappa/Piccolo roster is used.
        foreach(var p in g.State.Party){p.Status=0;p.Bp=2000000;}
        enemy.Hp=1;enemy.Attack=1;enemy.Status=255;g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,0)).ToList();
        g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]);enemy=g.State.Battle!.Enemies[0];Check(g.State.Phase==PcPhase.Victory,"Connected Vegeta fight did not finish.");
        Check(g.State.Battle.Events.All(e=>e.Kind!=PcBattleEventKind.YajirobeSupport),"Consumed Yajirobe card repeated in the next round.");
        while(g.State.Battle.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
        g.CompleteVictory();while(g.State.Battle?.RewardReceipt is not null)g.AdvanceEvent();Save(g,"victory");
        Check(g.State.Story?.Saiyan?.Phase==PcSaiyanPhase.VegetaVictoryBoundary,"Rewards lost Vegeta departure.");
        var pages=new HashSet<int>();var storyTicks=0;var stages=new HashSet<string>();
        for(;storyTicks<3000&&g.State.Story?.Stage!=PcStoryStage.NamekJourney;storyTicks++)
        {
            var stage=$"{g.State.Story?.Saiyan?.Phase}-{g.State.Story?.Scene?.Step}";
            if(stages.Add(stage))Save(g,"departure-"+stages.Count);
            if(g.State.Dialogue is{} dialogue){pages.Add(dialogue.Script);g.AdvanceDialogue();}
            else if(g.StoryNeedsTicks)g.TickStory();
            else throw new InvalidDataException("Vegeta departure stalled: "+stage);
        }
        Check(g.State.Story?.Stage==PcStoryStage.NamekJourney,"Vegeta departure failed to enter the Namek journey.");
        Check(new[]{77,78,79,124}.All(pages.Contains),"Vegeta pod/King Kai/chapter dialogue missing.");
        Check(g.State.Inventory.Count(i=>i.Id==20)==1&&g.State.Party.All(p=>p.Curve!=2),"Departure consumed extra Moon card or revived Piccolo.");
        Save(g,"namek-journey");
        g.TickStory();Check(g.AnimatesDialogueStory&&g.State.Dialogue is not null,"Namek ship departure lost its animated dialogue.");
        for(var wait=0;wait<10020;wait++)g.TickStory();
        Save(g,"namek-dialogue-long-wait");
        var journeyTicks=0;
        for(;g.State.Story is not null&&journeyTicks<5000;journeyTicks++)
        {
            var stage=$"{g.State.Story?.Scene?.Kind}-{g.State.Story?.Scene?.Step}";
            if(stages.Add(stage))Save(g,"journey-"+stages.Count);
            if(g.State.Dialogue is not null)g.AdvanceDialogue();
            else if(g.StoryNeedsTicks)g.TickStory();
            else throw new InvalidDataException("Namek journey stalled: "+stage);
        }
        Check(g.State.Story is null&&g.State.Map==9&&g.State.Phase==PcPhase.Field&&g.State.Party.All(p=>p.Curve is not(0 or 2))&&g.State.Inventory.Any(i=>i.Id==23),"Connected Namek arrival failed to restore ordinary control, party or Scouter.");
        Save(g,"namek-field");
        return new{Passed=true,ConnectedRejoin=true,GreatApe=true,YajirobeTailCut=true,RestorationCaption=caption40,TransformationCaption=caption26,QueuedBeamPreservedAfterTailCut=true,HelperNotRepeated=true,ResultEdges=edges,Saves=saves,Pictures=pictures,PresentationTicks=ticks,DepartureTicks=storyTicks,DepartureScripts=pages.Order().ToArray(),NamekJourney=true,NamekField=true,LongDialogueWaitTicks=10020,JourneyTicks=journeyTicks,AssistedSetup=true,NoPlayerSaveWrites=true};
    }
}
