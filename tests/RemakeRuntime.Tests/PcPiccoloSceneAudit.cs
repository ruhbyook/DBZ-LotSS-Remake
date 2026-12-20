using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
namespace DbzLotss.RemakeRuntime.Tests;

public static class PcPiccoloSceneAudit
{
    public static object Run(PcContent content,string fixtures,string proofPath,string output,byte[]? rom=null)
    {
        Directory.CreateDirectory(output);using var proof=JsonDocument.Parse(File.ReadAllText(proofPath));
        var checks=0;var frames=0;var clips=0;var pictures=0;var hudPixels=0;var hudDifferences=0;var problems=new List<string>();var movies=new List<object>();var physicalProofs=new List<object>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var bank=content.Data.BattleArtwork!.Skills!;var view=new PcBattleUiSelection(PcBattleUiMode.TrainingCommands,0,0,0,0,0,[]);
        var baseSave=File.ReadAllText(Path.Combine(fixtures,"stage-0-commands.pcsave.json"));
        void Capture(PcSession g,string label,PcBattleUiMode mode=PcBattleUiMode.TrainingCommands)
        {
            var before=g.Save();File.WriteAllBytes(Path.Combine(output,label+".rgba"),PcBattleUiRenderer.Render(g,new(mode,0,0,0,0,0,[])));
            Check(g.Save()==before,"Scene capture is read only.");File.WriteAllText(Path.Combine(output,label+".pcsave.json"),before);pictures++;
        }
        foreach(var row in proof.RootElement.GetProperty("Contexts").EnumerateArray().Where(r=>r.GetProperty("Player").GetInt32()==1&&!r.GetProperty("Air").GetBoolean()))
        {
            var g=PcSession.Restore(content,baseSave);var selected=g.State.Hand[0];g.State.Party[0].Attack=selected.Attack;g.State.Party[0].Defense=selected.Defense;g.State.Party[0].Style=selected.Style;var b=g.State.Battle!;var effect=row.GetProperty("Effect").GetInt32();var result=row.GetProperty("Result").GetInt32();var enemy=(effect&1)!=0;var clip=row.GetProperty("Clip").GetInt32();var motion=bank.Clips[clip].Motion;
            b.Events.Clear();b.Events.Add(new(0,enemy,0,0,result==0?0:10,result==0,false));b.EventCursor=0;
            b.SkillVisuals=new(){[0]=new(0,result,2,false,1,85){Scene=PcJumpTrainingContext.Scene,Context=effect,TrainingRank=(byte)Math.Max(0,result-1)}};
            b.Presentation=new(){Event=0,Frame=0,Frames=motion.Frames.Length,SkillClip=clip,PlayerIdentity=1,EnemyIdentity=85,EnemyAttacks=enemy};
            var hashes=proof.RootElement.GetProperty("SourceFrameHashes").GetProperty(clip.ToString());Check(hashes.GetArrayLength()==motion.Frames.Length,"Original and packaged Jump clocks match.");
            for(var frame=0;frame<motion.Frames.Length;frame++)
            {
                b.Presentation.Frame=frame;var image=PcBattleRenderer.Render(g,includeTerrain:false);
                Check(Convert.ToHexString(SHA256.HashData(image))==hashes[frame].GetString(),"Piccolo Jump pixels differ from the original source observer.");frames++;
                if(frame==motion.Frames.Length/2){
                    if(rom is not null)
                    {
                        var hud=g.BattleHud;
                        PcBattleHudFighter Resolved(PcBattleHudFighter h,PcFighter f)=>h with{CardAttack=h.CardAttack??(byte)f.Attack,CardDefense=h.CardDefense??(byte)f.Defense,CardStyle=h.CardStyle??(byte)f.Style,Favorite=h.Favorite??f.BattleFavorite??(byte)content.Data.Actor(f.Id).Favorite};
                        var sourceHud=PcPiccoloVisualReference.Hud(rom,Resolved(hud.Party[0],g.State.Party[0]),Resolved(hud.Enemies[0],b.Enemies[0]),enemy,true);
                        var full=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
                        for(var y=168;y<224;y++)for(var x=0;x<256;x++){var at=(y*256+x)*4;if(sourceHud[at+3]==0)continue;hudPixels++;if(!sourceHud.AsSpan(at,4).SequenceEqual(full.AsSpan(at,4)))hudDifferences++;}
                        if(effect==0x70&&result==1)File.WriteAllBytes(Path.Combine(output,"source-training-hud.rgba"),sourceHud);
                    }
                    File.WriteAllBytes(Path.Combine(output,$"jump-{effect:X2}-{result}.rgba"),PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[])));pictures++;}
            }
            clips++;
        }
        for(var stage=0;stage<3;stage++)
        {
            var g=PcSession.Restore(content,File.ReadAllText(Path.Combine(fixtures,$"stage-{stage}-commands.pcsave.json")));Capture(g,$"training-{stage}-commands");
            foreach(var command in new[]{0,1,2}){g.ChoosePiccoloTrainingCommand(command);Capture(g,$"training-{stage}-menu-{command}",command==0?PcBattleUiMode.Cards:command==1?PcBattleUiMode.TrainingStop:PcBattleUiMode.TrainingMenu);g.BackFromPiccoloTrainingMenu();}
        }
        var boss=PcSession.Restore(content,File.ReadAllText(Path.Combine(fixtures,"stage-2-commands.pcsave.json")));
        boss.State.Battle!.Enemies[0].Hp=0;boss.State.Phase=PcPhase.Victory;boss.CompletePiccoloTraining();for(var i=0;i<42;i++)boss.TickStory();
        boss.State.X=117;boss.State.Y=78;boss.State.Facing=3;boss.State.Party[0].Hp=boss.State.Party[0].MaxHp;boss.Talk();
        while(boss.State.Dialogue is not null)boss.AdvanceDialogue();
        Check(boss.State.Battle is{Encounter:82}&&boss.State.Battle.Enemies.Select(p=>p.Id).SequenceEqual([14,2]),"The actual completed-training conversation starts Nappa and Raditz.");
        Capture(boss,"boss-planning",PcBattleUiMode.Commands);
        var profile=content.Data.BattleUi!.PlanningBackgrounds!.Frames[1];var plan=PcBattleUiRenderer.Render(boss,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));var wrong=0;
        for(var y=80;y<140;y++)foreach(var x in new[]{0,8,232,240,248,255})
        {var rgb=profile.Palette[profile.Indices[y*256+x]];for(var c=0;c<3;c++){var n=rgb>>(c*5)&31;if(plan[(y*256+x)*4+c]!=(byte)(n<<3|n>>2))wrong++;}}
        if(wrong>0)problems.Add($"Boss planning loses source King Kai profile1 ({wrong} component differences).");
        // Deliberately assisted health permits both opponents to show an actual ordinary round.
        boss.State.Party[0].Hp=boss.State.Party[0].MaxHp=60000;boss.State.Party[0].Bp=10000;
        foreach(var e in boss.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=10000;}
        boss.State.Hand[0]=new(4,4,0);boss.CommitRound([new(0,0,0,0)]);
        var battle=boss.State.Battle;
        while(battle.EventCursor<battle.Events.Count)
        {
            var index=battle.EventCursor;var ev=battle.Events[index];
            if(ev.Kind!=PcBattleEventKind.Damage&&battle.NativeSkills?.ContainsKey(index)!=true){boss.AdvanceEvent();continue;}
            boss.BeginBattlePresentation();var p=battle.Presentation!;
            movies.Add(new{Event=index,ev.EnemyActor,ev.Actor,ev.Target,ev.Action,p.PlayerIdentity,p.EnemyIdentity,p.Frames,p.MotionClip,p.SkillClip,p.PoseTimeline,Native=p.NativeGraphics is not null});
            PcPiccoloVisualReference.PhysicalProof? physical=null;
            if(rom is not null&&ev.Kind==PcBattleEventKind.Damage&&ev.Action==0&&battle.PhysicalVisuals?.GetValueOrDefault(index) is{} visual&&battle.NativeSkills?.GetValueOrDefault(index) is{} request)
            {
                physical=PcPiccoloVisualReference.Physical(rom,visual.Effect,visual.Result,ev.EnemyActor,visual.Strong,visual.EnemyIdentity,request.Result);
                File.WriteAllBytes(Path.Combine(output,$"boss-source-{index}-first.arena.rgba"),physical.Pictures[0]);
                File.WriteAllBytes(Path.Combine(output,$"boss-source-{index}-middle.arena.rgba"),physical.Pictures[physical.Frames/2]);
            }
            var originalHashes=physical?.Hashes.ToHashSet();var matched=new HashSet<string>();var matchedFrames=0;var nativeFrames=0;
            var snapshots=new HashSet<string>();var ticks=0;
            while(battle.EventCursor==index&&battle.Presentation is not null)
            {
                if(++ticks>6000)throw new InvalidDataException("Ordinary Piccolo duel movie stalled.");
                p=battle.Presentation;
                var phase=p.NativeHeader is not null?"header":p.NativeGraphics is not null?"native":p.NativeResult is not null?"result":p.SyougekihaResultCaption is not null?"caption":"finite";
                if(p.NativeSkill is not null&&physical is not null)
                {
                    var rgba=PcBattleRenderer.Render(boss);nativeFrames++;var hash=Convert.ToHexString(SHA256.HashData(rgba));
                    if(originalHashes!.Contains(hash)){matchedFrames++;matched.Add(hash);}
                }
                var key=phase+"-"+(ticks/30);
                if(snapshots.Add(key)&&snapshots.Count<=18)Capture(boss,$"boss-event-{index}-{phase}-tick-{ticks}",PcBattleUiMode.Playback);
                if(boss.NativeSelectionGate is not null)boss.ConfirmNativeSelection();
                if(boss.State.Phase==PcPhase.Battle)boss.TickBattleClock();boss.TickMotionAudioRelease();boss.TickBattlePresentation();
            }
            if(physical is not null)physicalProofs.Add(new{Event=index,SourceFrames=physical.Frames,SourceUnique=originalHashes!.Count,NativeFrames=nativeFrames,MatchedFrames=matchedFrames,MatchedUnique=matched.Count});
        }
        if(hudDifferences>0)problems.Add($"Training HUD differs at {hudDifferences}/{hudPixels} opaque source pixels.");
        Check(problems.Count==0,string.Join("; ",problems));
        return new{Passed=true,Checks=checks,SourceJumpClips=clips,SourceJumpFrames=frames,Pictures=pictures,SourceHudPixels=hudPixels,HudDifferences=hudDifferences,Problems=problems,ActualBossMovies=movies,PhysicalComparisons=physicalProofs,MoveInventory=new[]{1,14,2}.ToDictionary(id=>id,id=>content.Data.Actor(id).Skills),TestAssisted=true,EarnedCampaignEvidence=false,NoGameWindow=true,NoAudioDevice=true};
    }
}
