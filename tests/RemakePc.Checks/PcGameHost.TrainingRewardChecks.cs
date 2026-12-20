using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyTrainingRewards(PcContent content,string fixture,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh reward evidence.");Directory.CreateDirectory(output);
        var checks=0;var savedPages=0;var cases=new List<object>();var sourceSha=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)));
        void Check(bool ok,string message){checks++;if(!ok)throw new InvalidDataException(message);}
        // First finish the supplied, unedited live-training checkpoint using
        // ordinary cards. The other cases explicitly isolate terminal outcomes.
        var live=PcSession.LoadSave(content,File.ReadAllText(fixture));
        if(live.State.KingKaiMenu!=PcKingKaiMenu.Commands)live.BackFromKingKaiMenu();
        for(var round=0;live.State.Phase==PcPhase.Battle&&round<10;round++){
            live.ChooseKingKaiCommand(0);live.CommitKingKaiCard(Enumerable.Range(0,5).First(i=>!live.State.Battle!.UsedCards.Contains(i)));
            while(live.State.Battle!.EventCursor<live.State.Battle.Events.Count)live.AdvanceEvent();
        }
        Check(live.CanCompleteKingKaiAttempt,"Live checkpoint reaches a real card result.");
        Verify("live-king-kai",live,0,false);
        for(var kind=0;kind<3;kind++){
            var path=CreateTrainingMenuFixture(content,kind,output);var ready=File.ReadAllText(path);
            foreach(var phase in kind==1?new[]{PcPhase.Victory,PcPhase.Defeat}:new[]{PcPhase.Victory,PcPhase.Defeat,PcPhase.TrainingTimeout}){
                var game=PcSession.LoadSave(content,ready);game.State.TestAssisted=true;
                game.State.Phase=phase;
                if(phase==PcPhase.Victory)game.State.Battle!.Enemies[0].Hp=0;
                else if(phase==PcPhase.Defeat)game.State.Party[0].Hp=0;
                Verify($"component-{kind}-{phase}",game,kind,true);
            }
        }
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)))==sourceSha,"Input checkpoint unchanged.");
        return new{Passed=true,Checks=checks,SavedPages=savedPages,Cases=cases,SourceSaveSha256=sourceSha,
            Scope="One unedited training checkpoint finishes through ordinary cards; remaining terminal outcomes are explicit assisted component fixtures, not campaign evidence.",
            PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false};

        string RewardState(PcSession game){var node=System.Text.Json.Nodes.JsonNode.Parse(game.Save())!;node.AsObject().Remove("NativeEffectAudioHistory");return node.ToJsonString();}
        void Verify(string name,PcSession game,int kind,bool assisted)
        {
            var before=game.Save();var expected=PcSession.Restore(content,before);
            if(kind==0)expected.CompleteKingKaiAttempt();else if(kind==1)expected.CompleteGravityAttempt();else expected.CompletePiccoloTraining();
            using var host=new PcGameHost(content,string.Empty);host.title=false;host.session=game;host.ResetOrders();
            var xp=game.State.Party[0].Experience;var level=game.State.Party[0].Level;
            host.AcknowledgeTrainingOutcome(); // The exact H/Enter branch used in play.
            var afterStart=game.Save();if(game.VictoryPresentationActive){host.AcknowledgeTrainingOutcome();Check(game.Save()==afterStart,"Repeated outcome acknowledgement does not restart or pay again.");}
            var pages=new List<string>();var frames=new List<object>();var ticks=0;
            if(kind==1&&game.VictoryPresentationActive)Check(game.State.VictoryPresentation!.Page==PcVictoryPage.Level,"Ship success starts directly on source level-up.");
            while(game.VictoryPresentationActive&&ticks++<2500){
                var p=game.State.VictoryPresentation!;var key=p.Page.ToString();
                if(!pages.Contains(key)){
                    pages.Add(key);var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,name+" reward save roundtrip");savedPages++;
                    Check(p.Caption.Current.Memory[0xD01]==game.State.Party[0].Id,"Each reward page uses the actual training character, including Piccolo.");
                    foreach(var malformed in new Action<PcSave>[]{v=>v.VictoryPresentation!.Experience++,v=>v.VictoryPresentation!.TrainingBeforeExperience=null,v=>v.VictoryPresentation!.Training=null}){
                        var bad=JsonSerializer.Deserialize<PcSave>(saved)!;malformed(bad);var rejected=false;try{PcSession.Restore(content,JsonSerializer.Serialize(bad));}catch(InvalidDataException){rejected=true;}Check(rejected,"Malformed training reward rejected.");
                    }
                    var picture=game.RenderVictoryPresentation()!;Check(game.Save()==saved,"Drawing must not mutate rewards.");
                    Check(picture.SequenceEqual(copy.RenderVictoryPresentation()!),"Restored reward pixels match.");
                    File.WriteAllText(Path.Combine(output,name+"-"+key+".pcsave.json"),saved);
                    // Render again after letters have appeared, not at the blank entry tick.
                    for(var i=0;i<70&&game.State.VictoryPresentation?.Page==p.Page;i++){game.TickVictoryPresentation();copy.TickVictoryPresentation();}
                    Check(game.Save()==copy.Save(),"Saved reward future is deterministic.");
                    if(game.State.VictoryPresentation?.Page==p.Page){var pixels=game.RenderVictoryPresentation()!;File.WriteAllBytes(Path.Combine(output,name+"-"+key+".rgba"),pixels);frames.Add(new{Page=key,Sha256=Convert.ToHexString(SHA256.HashData(pixels))});}
                }
                if(game.VictoryCaptionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})game.ConfirmVictoryPresentation();
                if(game.VictoryPresentationActive)game.TickVictoryPresentation();
            }
            Check(!game.VictoryPresentationActive,name+" reward pages finish");
            File.WriteAllText(Path.Combine(output,name+"-actual.json"),game.Save());File.WriteAllText(Path.Combine(output,name+"-expected.json"),expected.Save());
            Check(RewardState(game)==RewardState(expected),name+" reward presentation equals existing native reward math, hand, RNG and return state exactly");
            var earnedXp=game.State.Party[0].Experience-xp;var earnedLevel=game.State.Party[0].Level-level;
            if(kind!=1){Check(pages.Contains("Experience"),"Planet training displays earned XP even without a level.");Check(pages.Contains("Level")== (earnedLevel>0),"Only an actual new level displays level-up.");}
            else Check(!pages.Contains("Experience"),"Ship gravity retains its source direct level-up, no invented XP page.");
            try{game.ConfirmVictoryPresentation();throw new InvalidDataException("Duplicate confirmation accepted.");}catch(InvalidOperationException){}
            Check(RewardState(game)==RewardState(expected),"Repeated confirmation cannot pay again.");
            if(kind==1){for(var t=0;t<44;t++){game.TickStory();expected.TickStory();}Check(RewardState(game)==RewardState(expected),"Ship return advances its day/win counters exactly once after reward acknowledgement.");}
            cases.Add(new{Name=name,AssistedTerminalFixture=assisted,ExperienceGained=earnedXp,LevelsGained=earnedLevel,Pages=pages,Frames=frames});
        }
    }
}

