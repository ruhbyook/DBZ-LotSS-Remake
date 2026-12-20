using System.Security.Cryptography;
using System.Text.Json.Nodes;
namespace DbzLotss.RemakeRuntime.Tests;

public static class PcHighPowerFallbackChecks
{
    public static object Run(PcContent content,PcContent parent,string retained,string output)
    {
        Directory.CreateDirectory(output);var checks=0;var pictures=0;var reloads=0;
        void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);checks++;}
        var bank=content.Data.BattleArtwork!.Motion!;var prior=parent.Data.BattleArtwork!.Motion!;
        Check(bank.Tracks.Length==prior.Tracks.Length,"Physical context count changed.");
        for(var i=0;i<bank.Tracks.Length;i++)
        {
            var t=bank.Tracks[i];var old=prior.Tracks[i];
            Check((t with{Visuals=old.Visuals})==old,"Physical selection/effect changed.");
            Check(bank.Clips[t.Clip].Frames.SequenceEqual(prior.Clips[old.Clip].Frames)&&
                bank.Clips[t.Clip].Cues.SequenceEqual(prior.Clips[old.Clip].Cues),"Physical movement or sound cues changed.");
            if(!t.Strong)Check(t.Visuals==old.Visuals,"Low-power visuals changed.");
        }
        var track=bank.FindTrack(6,false,true,1,true,3)!;
        var frame=bank.Visuals!.Clips[track.Visuals!.Value].Frames[128];
        var image=frame.Overlays[5]!;
        Check(Convert.ToHexString(SHA256.HashData(content.Pixels(image)))==
            "C3D2E563FCC849B581CF928DC10507D2F83B3A4A464779F79D9AA9E2DB17F2B1",
            "Dodoria's high-power burst differs from the qualified clean source BG2 raster.");
        var oldText=File.ReadAllText(retained);var game=PcSession.Restore(content,oldText);
        var previous=PcSession.Restore(parent,oldText);var p=game.State.Battle!.Presentation!;
        Check(p.EnemyAttacks&&p.EnemyIdentity==27&&p.PlayerIdentity==74&&p.Frame==128,
            "Expected retained Dodoria/Vegeta fallback impact.");
        Check(p.NativeSkill is null&&p.NativeGraphics is null,"Expected finite fallback fixture.");
        var view=new PcBattleUiSelection(PcBattleUiMode.Commands,0,0,0,0,0,[]);
        string Domain(PcSession g){var n=JsonNode.Parse(g.Save())!.AsObject();n.Remove("Content");return n.ToJsonString();}
        void Tick(PcSession g){if(g.State.Phase==PcPhase.Battle)g.TickBattleClock();g.TickMotionAudioRelease();g.TickBattlePresentation();}
        var start=p.Event;var ticks=0;
        while(game.State.Battle!.Presentation is{} active&&active.Event==start&&active.SyougekihaResultCaption is null)
        {
            Check(Domain(game)==Domain(previous),"Visual repair changed battle state or audio release timing.");
            if(active.Frame is 128 or 144 or 160 or 192 or 240 or 303)
            {
                var pixels=PcBattleUiRenderer.Render(game,view);
                File.WriteAllBytes(Path.Combine(output,$"fixed-{active.Frame}.rgba"),pixels);pictures++;
                var restored=PcSession.Restore(content,game.Save());
                Check(PcBattleUiRenderer.Render(restored,view).SequenceEqual(pixels),"Loaded fallback raster changed.");reloads++;
            }
            Tick(game);Tick(previous);if(++ticks>1024)throw new InvalidDataException("Fallback did not return.");
        }
        Check(Domain(game)==Domain(previous),"Fallback return changed gameplay state.");
        return new{Passed=true,Checks=checks,Pictures=pictures,Reloads=reloads,Ticks=ticks,
            Tracks=bank.Tracks.Length,StrongContexts=bank.Tracks.Count(t=>t.Strong),
            RetainedSave=Path.GetFullPath(retained),TestAssisted=true,EarnedCampaignEvidence=false,
            SourceSaveReadOnly=File.ReadAllText(retained)==oldText};
    }
}
