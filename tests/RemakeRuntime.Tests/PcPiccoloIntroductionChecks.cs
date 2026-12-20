namespace DbzLotss.RemakeRuntime.Tests;

public static class PcPiccoloIntroductionChecks
{
    public static object Run(PcContent content,string output)
    {
        Directory.CreateDirectory(output);var checks=0;var pictures=0;var futures=0;var backgroundPixels=0;var bodyPixels=0;var borderPixels=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);checks++;}
        var art=content.Data.BattleUi!;var profile=art.PlanningBackgrounds!.Frames[1];
        var view=new PcBattleUiSelection(PcBattleUiMode.TrainingCommands,0,0,0,0,0,[]);
        foreach(var stage in Enumerable.Range(0,3))
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=61;g.State.RoomDoor=158;g.State.X=128;g.State.Y=142;g.State.Facing=1;g.State.WorldPlayerGroup=0;g.State.KingKaiStage=3;
            g.State.Party=[PcFighter.Create(content.Data,57,0,27)];g.State.StoredParty=[PcFighter.Create(content.Data,9,1,20),PcFighter.Create(content.Data,1,2,6)];
            g.State.StoredParty[1].Hp=0;g.State.StoredParty[1].Ki=1;g.State.StoredParty[1].Unavailable=true;
            foreach(var curve in Enumerable.Range(3,4))g.State.StoredParty.Add(PcFighter.Create(content.Data,new[]{3,5,6,7}[curve-3],curve,12));
            g.State.GokuShipField=new(){NamekOrder=[1,3,4,5,6]};g.State.GokuShipField.GravityWins[0]=5;
            g.State.StoryFlags.UnionWith(["quest:0","quest:8","quest:29","quest:64","quest:128","quest:130","quest:197"]);
            g.State.Story=new(){Stage=PcStoryStage.NamekGravitySetup,Gravity=new(){Phase=PcGravityPhase.PiccoloMapRequest,SceneRequested=true,StartDay=4,Won=true}};
            g=PcSession.Restore(content,g.Save());for(var i=0;i<81;i++)g.TickStory();
            Check(g.State.PiccoloField is not null&&g.State.Map==1,"Public fifth-day handoff enters Piccolo's actual interlude.");
            g.State.PiccoloField!.TrainingStage=stage;g.State.X=117;g.State.Y=78;g.State.Facing=3;g.Talk();
            for(var i=0;g.State.Dialogue is not null&&i<20;i++)g.AdvanceDialogue();
            for(var i=0;i<66;i++)g.TickStory();
            Check(g.PiccoloTrainingIntroductionActive&&!g.InPiccoloTraining&&g.State.Dialogue is{Script:301},"Instructions own training visuals before command input becomes available.");
            Check(g.PiccoloCardLimit==new[]{10,6,3}[stage]&&g.State.Dialogue!.Money==g.PiccoloCardLimit,"Source card-limit value belongs to the correct training stage.");
            Check(!g.CanOpenCharacterTools&&!g.CanOpenBattleItems,"Instruction dialogue remains an input boundary.");
            try{g.ChoosePiccoloTrainingCommand(0);throw new InvalidDataException("Jump opened before instructions finished.");}catch(InvalidOperationException){}
            foreach(var ticks in new[]{0,8,60})
            {
                for(var i=0;i<ticks;i++)g.TickDialogueText(false);
                var saved=g.Save();var actual=PcBattleUiRenderer.Render(g,view);Check(g.Save()==saved,"Introduction rendering is read only.");
                Check(PcDialogueRenderer.Available(g),"The host uses the native dialogue window instead of its generic overlay.");
                var page=g.VisibleDialoguePage!;var window=content.Data.DialogueArtwork!.Windows.Single(w=>w.Family==(page.Family==2||page.Family is null&&page.Portrait is not null?2:3));
                for(var y=80;y<140;y++)foreach(var x in new[]{0,8,232,240,248,255})
                {
                    var at=(y*256+x)*4;if(window.Pixels[at+3]!=0)continue;var rgb=profile.Palette[profile.Indices[y*256+x]];
                    for(var c=0;c<3;c++){var n=rgb>>(c*5)&31;Check(actual[at+c]==(byte)(n<<3|n>>2),"Exposed intro backdrop matches indexed King Kai planning profile1.");}backgroundPixels++;
                }
                var sprite=art.PlanningActors[1];var center=PcPlanningFormation.BodyPosition(art,1,0)!.Value;var count=0;
                for(var y=0;y<sprite.Height;y++)for(var x=0;x<sprite.Width;x++)
                {var at=(y*sprite.Width+x)*4;var dx=center.X+x;var dy=center.Y+y;var dst=(dy*256+dx)*4;if(sprite.Pixels[at+3]==0||dy<80||dy>=167||window.Pixels[dst+3]!=0)continue;Check(actual.AsSpan(dst,4).SequenceEqual(sprite.Pixels.AsSpan(at,4)),"Piccolo's exposed source planning sprite is visible.");count++;bodyPixels++;}
                Check(count>100,"The instructions retain a visible Piccolo body.");
                var opaque=Enumerable.Range(0,256*239).Where(i=>window.Pixels[i*4+3]!=0).ToArray();var left=opaque.Min(i=>i%256);var right=opaque.Max(i=>i%256);var top=opaque.Min(i=>i/256);var bottom=opaque.Max(i=>i/256);
                foreach(var pixel in opaque.Where(i=>i%256<left+3||i%256>right-3||i/256<top+3||i/256>bottom-3))
                {Check(actual.AsSpan(pixel*4,4).SequenceEqual(window.Pixels.AsSpan(pixel*4,4)),"Native instruction border matches the retained source window.");borderPixels++;}
                var label=$"stage-{stage}-text-{ticks}";File.WriteAllBytes(Path.Combine(output,label+".rgba"),actual);File.WriteAllText(Path.Combine(output,label+".pcsave.json"),saved);pictures++;
                var copy=PcSession.Restore(content,saved);Check(PcBattleUiRenderer.Render(copy,view).SequenceEqual(actual),"Saved introduction picture matches.");g.TickDialogueText(false);copy.TickDialogueText(false);Check(g.Save()==copy.Save(),"Saved typewriter future matches.");futures++;
            }
            for(var i=0;g.State.Dialogue is not null&&i<20;i++)g.AdvanceDialogue();
            Check(g.InPiccoloTraining&&!g.PiccoloTrainingIntroductionActive&&g.State.Dialogue is null,"Acknowledging instructions releases the real training commands.");
            var commands=PcBattleUiRenderer.Render(g,view);File.WriteAllBytes(Path.Combine(output,$"stage-{stage}-commands.rgba"),commands);File.WriteAllText(Path.Combine(output,$"stage-{stage}-commands.pcsave.json"),g.Save());pictures++;
            g.ChoosePiccoloTrainingCommand(1);g.ConfirmPiccoloTrainingStop(true);for(var i=0;i<42;i++)g.TickStory();
            Check(g.State.Story is null&&g.State.Map==1&&g.State.Party[0].Id==1,"Stop returns Piccolo normally after the corrected instructions.");
        }
        return new{Passed=true,Checks=checks,Stages=3,Pictures=pictures,SavedFutures=futures,SourceBackgroundPixels=backgroundPixels,SourceBodyPixels=bodyPixels,SourceBorderPixels=borderPixels,TestAssisted=true,EarnedCampaignEvidence=false,NoGameWindow=true,NoAudioDevice=true,PlayerFilesTouched=false};
    }
}
