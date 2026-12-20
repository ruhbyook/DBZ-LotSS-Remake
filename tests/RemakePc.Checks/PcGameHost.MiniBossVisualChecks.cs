using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyMiniBossVisuals(PcContent content,string output,string? legacyDirectory=null)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh mini-boss visual evidence.");
        Directory.CreateDirectory(output);
        using var host=new PcGameHost(content,"");host.title=false;
        host.session=PcSession.New(content,skipOpening:true);var game=host.session;game.State.TestAssisted=true;
        game.EnterRoom(4);
        for(var setup=0;game.State.Phase==PcPhase.Field&&setup<1000;setup++)
        {
            if(game.State.Dialogue is not null)game.AdvanceDialogue();
            else if(game.StoryNeedsTicks)game.TickStory();
            else throw new InvalidDataException("Popo story lost its ambush handoff.");
        }
        if(game.State.Battle?.Encounter!=8)throw new InvalidDataException("The actual Popo ambush did not start encounter8.");
        host.ResetOrders();
        // Isolate individual attack graphics from favorite-card grouping.
        for(var player=0;player<2;player++)
        {
            var favorite=game.State.Party[player].ToRecord(content.Data).FavoriteCardStyle;
            var style=(byte)Enumerable.Range(0,5).First(value=>value!=favorite);
            game.State.Hand[player]=new((byte)(player+2),(byte)(player+2),style);
        }
        var planning=game.Save();
        game.CommitRound([new(0,0,0,0),new(1,1,0,1)]);
        var b=game.State.Battle!;var frames=new List<object>();var seen=new HashSet<string>();var ticks=0;var healthyHeaders=new HashSet<int>();
        var checks=0;
        void Check(bool ok,string reason){checks++;if(!ok)throw new InvalidDataException(reason);}
        foreach(var request in b.NativeSkills!.Values)Check(request.Environment is{Map:56,Flags:0,ArenaIndex:7},"The actual room ambush retains Earth flags and uses combat arena7, not planning backdrop00 or training graphics.");
        File.WriteAllText(Path.Combine(output,"committed.pcsave.json"),game.Save());
        File.WriteAllText(Path.Combine(output,"requests.json"),JsonSerializer.Serialize(b.NativeSkills));
        while(b.EventCursor<b.Events.Count)
        {
            if(++ticks>8000)throw new InvalidDataException("Mini-boss round did not release presentation.");
            if(!game.BattlePresentationActive)game.BeginBattlePresentation();
            var p=b.Presentation;
            if(p is not null)
            {
                var stage=p.NativeHeader is not null?"header":p.NativeSkill is not null?"skill":p.NativeResult is not null?"result":"other";
                var key=b.EventCursor+"-"+stage+"-"+(p.NativeHeader?.Steps??p.Frame)/24;
                if(seen.Add(key))
                {
                    var image=PcBattleUiRenderer.Render(game,host.OriginalBattleSelection());
                    var name=$"frame-{ticks:D5}-event-{b.EventCursor}-{stage}";
                    if(p.NativeHeader is{Steps:>=32,SharedZoom:null}&&b.NativeSkills!.GetValueOrDefault(b.EventCursor)?.Header is not null&&healthyHeaders.Add(b.EventCursor))
                    {
                        var sky=(8*256+2)*4;
                        Check(image[sky]<100&&image[sky+1]>100&&image[sky+2]>200,"Every ordinary header has the original blue Earth sky, never the corrupted green palette.");
                    }
                    File.WriteAllBytes(Path.Combine(output,name+".rgba"),image);
                    frames.Add(new{Tick=ticks,Event=b.EventCursor,Stage=stage,Frame=p.Frame,HeaderSteps=p.NativeHeader?.Steps,Name=name});
                    if(stage=="skill"&&seen.Add("save-"+b.EventCursor))File.WriteAllText(Path.Combine(output,name+".pcsave.json"),game.Save());
                }
            }
            if(game.NativeSelectionGate is{Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page})game.ConfirmNativeSelection();
            host.TickBattlePresentationFromInput();
        }
        File.WriteAllText(Path.Combine(output,"frames.json"),JsonSerializer.Serialize(frames));
        // Exercise ordinary Ki capture/render paths in this same actual room,
        // without requiring another campaign route or spending player resources.
        using var specialHost=new PcGameHost(content,"");specialHost.title=false;
        var special=PcSession.Restore(content,planning);specialHost.session=special;
        special.State.Hand[0]=new(2,2,5);special.State.Hand[1]=new(3,3,5);
        Check(special.ManualSkills(0,0).Contains(1)&&special.ManualSkills(1,1).Contains(1),"Both starting fighters can select their original Ki Blast.");
        special.CommitRound([new(0,0,1,0),new(1,1,1,1)]);specialHost.ResetOrders();
        var sb=special.State.Battle!;var specialTicks=0;var specialPictures=0;
        foreach(var request in sb.NativeSkills!.Values)Check(request.Environment is{Map:56,Flags:0,ArenaIndex:7},"Ki entries retain the same Earth background context.");
        while(sb.EventCursor<sb.Events.Count)
        {
            if(++specialTicks>8000)throw new InvalidDataException("Mini-boss Ki round did not release presentation.");
            if(!special.BattlePresentationActive)special.BeginBattlePresentation();
            if(specialTicks%48==0)
            {
                var image=PcBattleUiRenderer.Render(special,specialHost.OriginalBattleSelection());
                File.WriteAllBytes(Path.Combine(output,$"ki-{specialTicks:D5}.rgba"),image);specialPictures++;
            }
            if(special.NativeSelectionGate is{Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page})special.ConfirmNativeSelection();
            specialHost.TickBattlePresentationFromInput();
        }
        Check(PcSession.Restore(content,special.Save()).Save()==special.Save(),"The special-attack round has a canonical saved continuation.");
        var recoveries=0;
        if(legacyDirectory is not null)
        {
            string Domain(string save)
            {
                var root=System.Text.Json.Nodes.JsonNode.Parse(save)!;var result=new System.Text.Json.Nodes.JsonObject();
                foreach(var key in new[]{"Party","StoredParty","Inventory","Hand","StoryFlags","Zeni","AttackRandom","DefenseRandom","Ticks","Phase","Map","X","Y","RoomDoor"})result[key]=root[key]?.DeepClone();
                var battle=root["Battle"]!;
                foreach(var key in new[]{"Enemies","Events","Round","RewardsGranted"})result["Battle"+key]=battle[key]?.DeepClone();
                return result.ToJsonString();
            }
            var paths=new[]{Path.Combine(legacyDirectory,"committed.pcsave.json")}.Concat(
                new[]{0,5,8}.SelectMany(index=>Directory.GetFiles(legacyDirectory,$"*-event-{index}-skill.pcsave.json")));
            foreach(var path in paths)
            {
                var old=File.ReadAllText(path);var restored=PcSession.Restore(content,old);var repaired=restored.Save();
                Check(Domain(old)==Domain(repaired),"Repairing an old corrupted ambush changes no fighters,HP/Ki/XP,items,cards,quests,RNG,events or rewards.");
                Check(restored.State.Battle!.NativeSkills!.Values.All(r=>r.Environment is{Flags:0,ArenaIndex:7}),"Older pending requests recover the correct graphics context.");
                Check(PcSession.Restore(content,repaired).Save()==repaired,"The repaired save is canonical and the repair runs once.");
                using var recoveryHost=new PcGameHost(content,"");recoveryHost.title=false;recoveryHost.session=restored;recoveryHost.ResetOrders();
                for(var tick=0;tick<64;tick++)
                {
                    if(!restored.BattlePresentationActive)restored.BeginBattlePresentation();
                    if(restored.NativeSelectionGate is{Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page})restored.ConfirmNativeSelection();
                    recoveryHost.TickBattlePresentationFromInput();
                }
                var image=PcBattleUiRenderer.Render(restored,recoveryHost.OriginalBattleSelection());var sky=(8*256+2)*4;
                Check(image[sky]<100&&image[sky+1]>100&&image[sky+2]>200,"An old attack/follow-up resumes with the blue Earth backdrop.");
                File.WriteAllBytes(Path.Combine(output,"recovered-"+recoveries+".rgba"),image);recoveries++;
            }
        }
        return new{Passed=true,Checks=checks,LegacyRecoveries=recoveries,HealthyHeaders=healthyHeaders.Count,Ticks=ticks,Events=b.Events.Count,Pictures=frames.Count,SpecialTicks=specialTicks,SpecialEvents=sb.Events.Count,SpecialPictures=specialPictures,Phase=game.State.Phase.ToString(),NoGameWindow=true,NoAudioDevice=true,AssistedFixture=true};
    }
}
