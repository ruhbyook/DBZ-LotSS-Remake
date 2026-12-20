using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyDodoriaShip(PcContent content,string input,string output)
    {
        Directory.CreateDirectory(output);var checks=0;var futures=0;var pictures=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)));var loaded=PcSession.LoadSave(content,File.ReadAllText(input));
        PcSession Fixture(int x,int y)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.X=x;g.State.Y=y;
            g.State.Party=JsonSerializer.Deserialize<List<PcFighter>>(JsonSerializer.Serialize(loaded.State.Party))!;
            g.State.StoryFlags.UnionWith(["quest:0","quest:3","quest:7","quest:27","quest:29"]);return g;
        }
        void Replay(PcSession g,Action<PcSession> action)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical ship save.");action(g);action(copy);Check(g.Save()==copy.Save(),"Deterministic ship saved future.");futures++;}
        foreach(var point in new[]{(272,896),(400,896),(336,832),(336,960),(384,944),(336,896)})
        {
            var approach=Fixture(point.Item1,point.Item2);Replay(approach,g=>g.Move(0,0));
            Check(approach.State.Story?.Stage==PcStoryStage.NamekDodoria&&approach.QuestFlag(24),"Ship approach begins encounter without hunting for the original tiny square.");
        }
        var far=Fixture(401,961);for(var t=0;t<128;t++)far.Move(0,0);Check(far.State.Dialogue?.Script==0xD1&&far.State.Story is null,"Distant reminder remains active.");
        var flight=Fixture(336,896);flight.State.Flying=true;flight.Move(0,0);Check(!flight.QuestFlag(24)&&flight.State.Story is null,"Flying still requires landing.");
        foreach(var frame in Enumerable.Range(0,4))Check(content.Pixels($"field/dodoria-explosion/{frame}").Where((_,i)=>(i&3)==3).Any(a=>a!=0),"All four original explosion frames contain visible pixels.");
        var game=Fixture(384,944);game.Move(0,0);var stage=0;var lastPhase=PcNamekDodoriaPhase.EntryFade;
        while(game.State.Story!.Dodoria!.Phase!=PcNamekDodoriaPhase.Dialogue)
        {
            Check(game.VisibleObjects.Any(o=>o.Id==216),"Ship remains until its destruction completes.");
            var d=game.State.Story.Dodoria;
            if(d.Phase!=lastPhase||stage%32==0){Replay(game,g=>g.TickStory());lastPhase=d.Phase;}else game.TickStory();
            if(d.Phase==PcNamekDodoriaPhase.Explosions&&d.Timer==32)
            {
                var image=PcEarlyStoryRenderer.Render(game);File.WriteAllBytes(Path.Combine(output,"explosions.rgba"),image);File.WriteAllText(Path.Combine(output,"explosions.pcsave.json"),game.Save());pictures++;
                Check(image.SequenceEqual(PcEarlyStoryRenderer.Render(PcSession.Restore(content,game.Save()))),"Saved explosion picture.");
                d.Phase=PcNamekDodoriaPhase.FieldFade;var unblasted=PcFieldRenderer.Render(game);d.Phase=PcNamekDodoriaPhase.Explosions;Check(!image.SequenceEqual(unblasted),"Explosion sprites visibly change the ship frame.");
            }
            Check(++stage<=400,"Ship explosion completes.");
        }
        Check(!game.VisibleObjects.Any(o=>o.Id==216)&&game.NamekShipDestroyed,"Blasted ship is removed as in the original.");
        var corrected=0;
        while(game.State.Story?.Dodoria?.Phase==PcNamekDodoriaPhase.Dialogue)
        {
            if(game.CurrentDialoguePage is{} page&&page.Text.Contains("I'm Dodoria"))
            {
                Check(page.Portrait==14&&game.ResolveFieldDialoguePortrait(page.Portrait)==27,"Patched-ROM Nappa token resolves to Dodoria in this scene.");
                while(game.DialogueTextRevealing)game.TickDialogueText();
                File.WriteAllBytes(Path.Combine(output,"dodoria-portrait.rgba"),PcDialogueRenderer.Compose(game,PcEarlyStoryRenderer.Render(game)));File.WriteAllText(Path.Combine(output,"dodoria-portrait.pcsave.json"),game.Save());pictures++;corrected++;
            }
            Replay(game,g=>g.AdvanceDialogue());
        }
        Check(corrected==1&&game.State.Battle?.Encounter==37,"Corrected dialogue reaches original Dodoria battle.");
        var old=Fixture(800,1400);old.State.StoryFlags.Add("quest:24");
        Check(!PcSession.Restore(content,old.Save()).VisibleObjects.Any(o=>o.Id==216),"Older post-blast saves recover destroyed ship state.");
        Check(game.ResolveFieldDialoguePortrait(14)==14,"Nappa remains unchanged outside Dodoria dialogue.");
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)))==digest,"Player save remains untouched.");
        return new{Passed=true,Checks=checks,SavedFutures=futures,Pictures=pictures,Approaches=6,ShipRemoved=true,DodoriaPortrait=true,AssistedFixture=true,NoPlayerFilesChanged=true,NoGameWindow=true,NoAudioDevice=true};
    }
}
