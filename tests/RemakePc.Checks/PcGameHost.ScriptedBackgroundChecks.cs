using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyScriptedBackgrounds(PcContent content,string reference,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh scripted battle evidence.");Directory.CreateDirectory(output);
        var rom=File.ReadAllBytes(reference);var header=rom.Length%0x8000;byte R(int a)=>rom[header+((a>>16)&127)*0x8000+(a&32767)];
        var checks=0;var frames=0;var futures=0;var saves=0;var pictures=0;var cases=new List<object>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        Check(Convert.FromHexString("9CFF14A900EBADE701A20A008902D037E8ADD6013031ADE7011012A20D00ADA001C923B022AABF32951DAA").Select((v,i)=>R(0x0598C8+i)==v).All(v=>v),"IDA pinned general source combat selector.");
        foreach(var label in new[]{"warriors","final-frieza"})
        {
            using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,label+" profile"));host.title=false;
            var g=host.session=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            if(label=="warriors")
            {
                g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.Party=[PcFighter.Create(content.Data,9,1,25)];
                foreach(var flag in new[]{4,5,27,28,30})g.State.StoryFlags.Remove("quest:"+flag);
                var npc=content.Data.Map(9).Npcs.Single(n=>n.Id==60);g.State.X=npc.X;g.State.Y=npc.Y+8;g.State.Facing=1;
                g.Talk();for(var i=0;g.State.Dialogue is not null;i++){Check(i<30,"Original warrior conversation terminates.");g.AdvanceDialogue();}
                Check(g.State.Battle?.Encounter==38,"Public Namek warrior conversation enters its real battle.");
            }
            else
            {
                g.State.Map=24;g.State.X=2048;g.State.Y=2560;g.State.Party=[PcFighter.Create(content.Data,57,0,48)];g.State.StoredParty=[PcFighter.Create(content.Data,9,1,25)];
                g.State.LateFriezaField=new(){Opponent=PcFighter.Create(content.Data,104),Round=4,ReadyOrder=[1]};g.State.StoryFlags.Add("quest:8");g.MoveFromFieldInput(0);
                for(var i=0;g.State.Battle is null;i++){Check(i<2000,"Final arrival reaches combat.");if(g.State.Dialogue is not null)g.AdvanceDialogue();else g.TickStory();}
                Check(g.State.Battle.Encounter==86,"Public final arrival enters the retained Frieza battle.");
            }
            var map=g.State.Map;var terrain=content.Data.Map(map).TerrainAt(g.State.X,g.State.Y);var flags=R(0x02E41B+map);
            // Retained cached-scene controls: coordinates alone do not reconstruct
            // the source script's pre-contact terrain/cache.
            Check(flags==1,"Both source scripted Namek contacts retain world flags1.");
            var expected=label=="warriors"?4:0;
            Check(g.CombatBackgroundIndex(terrain)==expected,"Retained Namek cached arena4 and already-correct final arena0 stay unchanged.");
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=300;}
            foreach(var e in g.State.Battle.Enemies){e.Hp=e.MaxHp=60000;e.Ki=0;e.Bp=300;}
            g.State.Hand[0]=new(3,8,0);File.WriteAllText(Path.Combine(output,label+"-before.json"),g.Save());g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]);
            var b=g.State.Battle!;Check(b.NativeSkills is{Count:>0}&&b.NativeSkills.Values.All(r=>r.Environment.ArenaIndex==expected),"Every actual scripted attack retains its qualified cached arena.");
            File.WriteAllText(Path.Combine(output,label+"-resolved.json"),g.Save());
            var resources=JsonSerializer.Serialize(new{g.State.Party,Enemies=b.Enemies,g.State.Hand,g.State.Inventory,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni});
            var sampled=new HashSet<string>();var ticks=0;
            while(b.EventCursor<b.Events.Count)
            {
                Check(ticks++<16000,"Full scripted Namek round completes.");if(!g.BattlePresentationActive)g.BeginBattlePresentation();
                if(b.Presentation is{} p&&p.Frame>=8)
                {
                    var key=b.EventCursor+"-"+(p.NativeHeader is not null?"header":p.NativeSkill is not null?"movie":p.NativeResult is not null?"result":"other");
                    if(sampled.Add(key))
                    {
                        var copy=PcSession.Restore(content,g.Save());var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
                        var image=PcBattleUiRenderer.Render(g,view);Check(image.SequenceEqual(PcBattleUiRenderer.Render(copy,view)),"Corrected scripted frame resumes pixel-identically.");
                        File.WriteAllBytes(Path.Combine(output,label+"-"+key+".rgba"),image);pictures++;
                        g.TickBattlePresentation();copy.TickBattlePresentation();Check(g.Save()==copy.Save(),"Scripted attack has an exact saved next frame.");futures++;continue;
                    }
                }
                if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();
                else if(g.BattlePresentationActive)g.TickBattlePresentation();else g.AdvanceEvent();frames++;
            }
            Check(g.State.Phase==PcPhase.Battle&&resources==JsonSerializer.Serialize(new{g.State.Party,Enemies=b.Enemies,g.State.Hand,g.State.Inventory,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni}),"Corrected full movie returns to planning without applying combat twice.");
            host.Save();Check(host.playerSaves.Read(content,out var fallback).Save()==g.Save()&&!fallback,"Managed save retains the corrected Namek environment.");saves++;
            cases.Add(new{label,Map=map,Terrain=terrain,Planning=4,Combat=expected,Events=b.Events.Count,Ticks=ticks});
        }
        return new{Passed=true,Checks=checks,FullPlaybackTicks=frames,ManagedSaves=saves,ExactSavedFrameFutures=futures,Pictures=pictures,Cases=cases,
            RetainedNamekControls=true,SourceSelectorCompared=false,AssistedDurability=true,OriginalCpuExecuted=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,FullOriginalFilmParity=false};
    }
}
