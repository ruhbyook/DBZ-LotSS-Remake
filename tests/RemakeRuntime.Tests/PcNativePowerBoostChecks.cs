using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

// Development-only controlled components. No captured CPU/video state enters
// the playable game, and neither component is an earned campaign.
internal static class PcNativePowerBoostChecks
{
    internal static object Run(PcContent content,byte[] rom,string directory,string reportPath)
    {
        var root=Path.GetFullPath(directory);var output=Path.GetFullPath(reportPath)+".files";
        if(File.Exists(reportPath)||Directory.Exists(output))throw new IOException("Preserve prior Power Up evidence.");Directory.CreateDirectory(output);
        var checks=0;var futures=0;var refusals=0;var samples=0;var tick=0;var stages=new List<object>();string? previous=null;
        void Check(bool yes,string message){checks++;if(!yes)throw new InvalidDataException(message);}
        var parent=Path.GetDirectoryName(root)!;
        var transformed=PcSession.LoadSave(content,File.ReadAllText(Path.Combine(parent,"qa-namek-final-planning-20261202/ssj-probe/pending.pcsave.json")));
        var g=PcSession.LoadSave(content,File.ReadAllText(Path.Combine(parent,"qa-namek-final-planning-20261202/native-planning-2DD77843/frame361.pcsave.json")));
        g.State.Party=JsonSerializer.Deserialize<List<PcFighter>>(JsonSerializer.Serialize(transformed.State.Party))!;
        g.State.Story!.FinalFrieza!.Transformed=true;g.State.Story.FinalFrieza.KnockoutMask=0;
        g.State.Party[0].Hp=800;g.State.Battle!.Enemies[0].Style=5;
        g=PcSession.Restore(content,g.Save());File.WriteAllText(Path.Combine(output,"fresh-entry.pcsave.json"),g.Save());
        g.CommitAutomaticRound();var b=g.State.Battle!;var boost=b.NativeSkills!.Single(p=>p.Value.Action==44);
        Check(boost.Value.PowerBoost is{BeforePower:4000000,AfterPower:6000000,BeforeMask:0,AfterMask:1},"The public final-Freeza turn captures its actual once-only BP change.");
        File.WriteAllText(Path.Combine(output,"queued.pcsave.json"),g.Save());
        // Reject inconsistent saved result owners before any film is prepared.
        var valid=g.Save();
        void Reject(Action<JsonObject> change)
        {
            var node=JsonNode.Parse(valid)!.AsObject();change(node);var refused=false;
            try{PcSession.Restore(content,node.ToJsonString());}catch(InvalidDataException){refused=true;}
            Check(refused,"An altered Power Up result owner was accepted.");refusals++;
        }
        JsonObject Power(JsonObject n)=>n["Battle"]!["NativeSkills"]![boost.Key.ToString()]!["PowerBoost"]!.AsObject();
        Reject(n=>n["Battle"]!["NativeSkills"]![boost.Key.ToString()]!["PowerBoost"]=null);
        Reject(n=>Power(n)["Formation"]=1);Reject(n=>Power(n)["BeforePower"]=-1);
        Reject(n=>Power(n)["BeforePower"]=0x1000000);Reject(n=>Power(n)["AfterPower"]=6000001);
        Reject(n=>Power(n)["AfterMask"]=0);Reject(n=>Power(n)["AfterMask"]=32);Reject(n=>Power(n)["BeforeMask"]=2);
        Reject(n=>n["Battle"]!["Events"]![boost.Key]!["Damage"]=1);
        Reject(n=>n["Battle"]!["Events"]![boost.Key]!["Kind"]=(int)PcBattleEventKind.Damage);
        Reject(n=>n["Battle"]!["Events"]![boost.Key]!["Target"]=3);
        void Tick(PcSession game)
        {
            game.TickMotionAudioRelease();if(game.State.Phase==PcPhase.Battle)game.TickBattleClock();game.TickBattlePresentation();
        }
        void Drain(string label)
        {
            var checkedPoints=new HashSet<string>();
            while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)
            {
                Check(++tick<14000,"The public battle movie exceeded its bound.");b=g.State.Battle!;
                if(!g.BattlePresentationActive)g.BeginBattlePresentation();var p=b.Presentation!;
                if(tick%32==1)
                {
                    if(g.SuperSaiyanNeedsConfirmation)g.ConfirmSuperSaiyanCaption();
                    if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page})g.ConfirmNativeSelection();
                }
                var stage=p.NativeHeader is not null?"header":p.NativeSkill is not null?"native":p.NativeResult is not null?"result":p.SkillClip is not null?"finite-skill":p.MotionClip is not null?"finite-physical":"pose";
                var key=$"{label}/{b.EventCursor}/{stage}";
                if(key!=previous){stages.Add(new{Tick=tick,Key=key,p.Frame,p.Frames,Reason=b.NativeGraphicsResidencyUnavailable});previous=key;}
                Check(b.NativeGraphicsResidencyUnavailable is null,"An actual completed native effect lost the next action's graphics.");
                Check(stage is not("finite-skill" or "finite-physical"),"A following contact fell back to the older finite clip.");
                var checkpoint=label=="power-round"&&((b.EventCursor==boost.Key&&stage=="header")||
                    (b.EventCursor==boost.Key&&stage=="native"&&p.Frame is 0 or 100 or 300)||
                    (b.EventCursor>boost.Key&&stage=="header"&&checkedPoints.Count<7));
                PcSession? copy=null;
                if(checkpoint&&checkedPoints.Add(key+"/"+(stage=="native"?p.Frame:0)))
                {
                    var save=g.Save();var pixels=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
                    Check(g.Save()==save,"Drawing Power Up changed saved gameplay or its queue.");copy=PcSession.Restore(content,save);
                    Check(copy.Save()==save&&pixels.SequenceEqual(PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Commands,0,0,0,0,0,[]))),"Restored Power Up changed its exact picture or checkpoint.");
                    File.WriteAllText(Path.Combine(output,$"checkpoint-{futures}.pcsave.json"),save);samples++;
                }
                Tick(g);if(copy is not null){Tick(copy);Check(copy.Save()==g.Save(),"The saved Power Up future differs after one real tick.");futures++;}
            }
            Check(g.State.Battle!.NativeGraphicsResidency is not null&&g.State.Battle.NativeGraphicsResidencyUnavailable is null,"The complete movie lost its graphics exit.");
            var end=g.Save();Check(PcSession.Restore(content,end).Save()==end,"The completed round cannot be restored.");File.WriteAllText(Path.Combine(output,label+".pcsave.json"),end);
        }
        Drain("power-round");
        g.State.Party.Single(p=>(p.RosterIdentity??p.Curve)==0).Hp=1;
        g.CommitAutomaticRound();Drain("goku-out-round");
        Check(g.State.Phase==PcPhase.Battle&&g.State.Party[0].Hp==0&&g.State.Party.Single(p=>p.Id==1).Hp>0,"Piccolo did not continue after Goku's KO.");
        var arithmetic=PcCapturedPowerChecks.Run(content,rom);
        var original=PcPowerBoostOriginalChecks.Run(content,root,boost.Value,output);
        var result=new{Passed=true,Checks=checks,SavedFutures=futures,MalformedRefusals=refusals,RestoredPictures=samples,PublicFilmTicks=tick,FullNativeGraphicsContinuation=true,Original=original,CapturedPower=arithmetic,AssistedComponents=true,FullMovieParity=false,CampaignComplete=false,Stages=stages};
        File.WriteAllText(reportPath,JsonSerializer.Serialize(result));return result;
    }
}
