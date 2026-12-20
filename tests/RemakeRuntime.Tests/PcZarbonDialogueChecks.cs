using System.Text.Json;
using DbzLotss.RemakeRuntime;
internal static class PcZarbonDialogueChecks
{
    internal static object Run(PcContent content,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior Zarbon dialogue evidence.");Directory.CreateDirectory(output);
        var checks=0;var futures=0;var pages=0;var partials=0;var portraitPixels=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        T Copy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
        void Future(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var other=PcSession.Restore(content,saved);Check(other.Save()==saved,"Zarbon dialogue save is not canonical");action(g);action(other);Check(g.Save()==other.Save(),"Zarbon dialogue saved future differs");futures++;}
        byte[] Frame(PcSession g)=>g.State.Battle is not null
            ?PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]))
            :PcDialogueRenderer.Compose(g,PcFieldRenderer.Render(g,256,239),displayFrame:0);
        void Page(PcSession g,string name)
        {
            var d=g.State.Dialogue!;var page=g.CurrentDialoguePage!;d.Reveal=new(){Cursor=page.Text.Length};var saved=g.Save();
            Check(PcDialogueRenderer.Available(g),"Zarbon text still enters the desktop fallback: "+name);
            var frame=Frame(g);Check(g.Save()==saved,"Zarbon rendering changed gameplay");Check(frame.SequenceEqual(Frame(PcSession.Restore(content,saved))),"Reload changed Zarbon dialogue pixels");
            var modal=PcZarbonDialoguePresentation.Active(g);var full=PcDialogueRenderer.Compose(g,new byte[256*239*4],displayFrame:g.State.Battle is null?0:null);
            var blank=PcDialogueRenderer.ComposePage(g,new byte[256*239*4],page with{Text=""},displayFrame:0,continuation:false);
            var startX=modal?64:page.Family==2?72:32;var startY=modal?183:page.Family==2?151:175;var right=modal?200:232;
            for(var y=0;y<239;y++)for(var x=0;x<256;x++)
            {
                var at=(y*256+x)*4;
                if(!full.AsSpan(at,4).SequenceEqual(blank.AsSpan(at,4)))Check(x>=startX&&x<right&&y>=startY&&y<231,"Zarbon lettering/arrow crossed native border: "+name+$"/{x},{y}");
                if(modal&&g.State.Battle is not null&&y>=175)Check(frame.AsSpan(at,4).SequenceEqual(full.AsSpan(at,4)),"Actual battle renderer omitted native Zarbon caption");
            }
            if(modal&&g.State.Battle is not null)
                Check(frame.SequenceEqual(PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,2,0,0,0,0,[]))),"Battle commands/cursor must be hidden behind Zarbon dialogue");
            if(modal&&page.Portrait is{} id)
            {
                var portrait=content.Data.DialogueArtwork!.Portraits.Single(p=>p.Id==id);var left=id==30?208:16;
                for(var y=0;y<portrait.Height;y++)for(var x=0;x<portrait.Width;x++)
                {
                    var at=(y*portrait.Width+x)*4;if(portrait.Pixels[at+3]==0)continue;
                    Check(frame.AsSpan(((183+y)*256+left+x)*4,4).SequenceEqual(portrait.Pixels.AsSpan(at,4)),"Zarbon/Vegeta portrait position or pixels differ");portraitPixels++;
                }
            }
            File.WriteAllBytes(Path.Combine(output,name+".rgba"),frame);File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);pages++;
            foreach(var cursor in new[]{0,1,page.Text.Length/2,Math.Max(0,page.Text.Length-1),page.Text.Length}.Distinct())
            {
                d.Reveal=new(){Cursor=cursor};var before=g.Save();var part=PcDialogueRenderer.Compose(g,new byte[256*239*4],displayFrame:0);
                Check(part.SequenceEqual(PcDialogueRenderer.Compose(PcSession.Restore(content,before),new byte[256*239*4],displayFrame:0))&&before==g.Save(),"Partial Zarbon text changed after reload/draw");partials++;
            }
            d.Reveal=new(){Cursor=page.Text.Length};Future(g,x=>x.ConfirmDialogue());
        }
        void Dialogue(PcSession g,int script,string prefix)
        {for(var i=0;g.State.Dialogue?.Script==script;i++){if(i>30)throw new InvalidDataException("Zarbon dialogue stalled");Page(g,$"{prefix}-{script}-{g.State.Dialogue.Operation}-{g.State.Dialogue.Page}");}}
        var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=11;g.State.X=856;g.State.Y=984;g.State.WorldPlayerGroup=1;
        g.State.Party=[PcFighter.Create(content.Data,9,1,25),PcFighter.Create(content.Data,10,3,25),PcFighter.Create(content.Data,12,4,25)];g.State.StoredParty=[PcFighter.Create(content.Data,57,0,25)];g.State.StoryFlags.Add("quest:2");g.State.PendingFieldScript=46;g.ContinuePendingStory();
        for(var i=0;g.State.Dialogue is null;i++){if(i>500)throw new InvalidDataException("Zarbon arrival stalled");g.TickStory();}
        Dialogue(g,235,"field");Check(g.State.Story?.Zarbon?.Phase==PcZarbonPhase.FirstIntroduction&&g.State.Battle?.Encounter==56,"Actual arrival did not reach opening battle dialogue");
        var introduction=g.Save();var introRound=g.State.Battle!.Round;Dialogue(g,236,"battle");Check(g.State.Story?.Zarbon?.Phase==PcZarbonPhase.FirstBattle&&g.State.Dialogue is null,"Native opening caption must release first battle commands");
        var firstBattle=g.Save();
        // Controlled inter-battle boundaries keep the real source owner/context.
        var state=Copy(g.State);state.Battle=null;state.Phase=PcPhase.Field;state.Story!.Zarbon!.Phase=PcZarbonPhase.TransformDialogue;state.Story.Zarbon.Victories=1;state.Dialogue=new(){Script=65850,SourceValue=30,SourceKind="actor"};
        var transform=PcSession.Restore(content,JsonSerializer.Serialize(state));Dialogue(transform,65850,"transform");Dialogue(transform,65597,"announcement");
        Check(transform.TransformationActive&&transform.State.Story!.Zarbon!.Phase==PcZarbonPhase.TransformPlayback,"Transformation captions must release the existing movie");
        var after=Copy(state);after.Story!.Zarbon!.Phase=PcZarbonPhase.AfterBattle;after.Story.Zarbon.Victories=2;after.Dialogue=new(){Script=237};var victory=PcSession.Restore(content,JsonSerializer.Serialize(after));Dialogue(victory,237,"after");Check(victory.State.Story!.Zarbon!.Phase==PcZarbonPhase.FlightRequest,"After-battle field dialogue must retain its next story request");
        var fast=PcSession.Restore(content,introduction);fast.State.Dialogue!.Reveal=new();fast.ConfirmDialogue();
        Check(fast.State.Dialogue is{Operation:0,Page:0,Reveal.Fast:true}&&fast.State.Battle!.Round==introRound,"Early confirm must accelerate instead of starting battle");
        for(var speed=0;speed<5;speed++)
        {
            var reading=PcSession.Restore(content,introduction);reading.SetTextSpeed(speed);reading.State.Dialogue!.Reveal=new();
            var ticks=0;while(reading.DialogueTextRevealing){if(++ticks>512)throw new InvalidDataException("Zarbon reveal stalled");Future(reading,x=>x.TickDialogueText());}
            Check(reading.DialogueWaitingForConfirmation&&reading.State.Story!.Zarbon!.Phase==PcZarbonPhase.FirstIntroduction&&reading.State.Battle!.Round==introRound,"Text reveal must not advance battle or story");Future(reading,x=>x.ConfirmDialogue());Check(reading.State.Dialogue!.Operation==1&&reading.CurrentDialoguePage!.Portrait==15,"Zarbon confirmation must reach Vegeta reply");
        }
        var unrelated=PcSession.Restore(content,firstBattle);Check(!PcZarbonDialoguePresentation.Active(unrelated)&&!PcDialogueRenderer.Available(unrelated),"Caption must close during ordinary battle planning");
        var result=new{Passed=true,Checks=checks,Pages=pages,PartialPictures=partials,PortraitPixels=portraitPixels,SavedFutures=futures,TextSpeeds=5,NoDesktopFallback=true,NoPlayerFileWrites=true,NoGameWindow=true,NoAudioDevice=true,AssistedComponentEvidence=true};
        File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
