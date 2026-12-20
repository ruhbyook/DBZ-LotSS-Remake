using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using DbzLotss.RemakeRuntime;

// Read-only old-owner fixtures plus a separately decoded source field. The
// route uses public dialogue/story actions and never changes player files.
internal static class PcFusionReturnSpriteChecks
{
    internal static object Run(PcContent content,string baseline,string output)
    {
        Directory.CreateDirectory(output);
        using var input=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(baseline,"baseline.json")));
        var checks=0;var frames=0;var changed=0;var fields=0;var pauses=0;var futures=0;long protectedPixels=0;
        var cases=new List<object>();
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
        byte[] Picture(PcSession g)=>g.State.Phase==PcPhase.Battle
            ?PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]))
            :PcDialogueRenderer.Compose(g,PcEarlyStoryRenderer.Render(g));
        void Step(PcSession g)
        {
            if(g.State.Dialogue is not null)
            {while(g.DialogueTextRevealing)g.TickDialogueText(false);g.AdvanceDialogue();}
            else g.TickStory();
        }
        foreach(var legacy in new[]{false,true})
        {
            var tag=legacy?"legacy":"film";var entry=Path.Combine(baseline,tag+"-entry.pcsave.json");var bytes=File.ReadAllBytes(entry);
            var g=PcSession.Restore(content,Encoding.UTF8.GetString(bytes));var caseFrames=0;
            foreach(var row in input.RootElement.EnumerateArray().Where(x=>x.GetProperty("Legacy").GetBoolean()==legacy))
            {
                var label=row.GetProperty("Label").GetString()!;var saved=g.Save();var n=g.State.Story!.Frieza!;
                Check(Hash(Encoding.UTF8.GetBytes(saved))==row.GetProperty("StateHash").GetString(),"Gameplay/timing changed: "+label);
                var actual=Picture(g);var prior=File.ReadAllBytes(Path.Combine(baseline,label+".rgba"));
                Check(Hash(prior)==row.GetProperty("PictureHash").GetString(),"Changed prior picture: "+label);
                Check(g.Save()==saved,"Drawing mutated save: "+label);frames++;caseFrames++;
                if(label=="legacy-134")Check(Hash(actual)=="709B0280FC3A72A15A737870B650D7FFBB930CE324291ABCBA759AC89CF777CA","Reviewed return picture changed");
                if(label=="film-134")Check(Hash(actual)=="709B0280FC3A72A15A737870B650D7FFBB930CE324291ABCBA759AC89CF777CA","Reviewed return picture changed");
                if(n.Phase==PcFirstFriezaPhase.ResumeFieldFade)
                {
                    Check(!g.QuestFlag(26)&&!g.QuestFlag(27)&&g.QuestFlag(25),"Return NPC flags changed");
                    Check(g.VisibleNpcs.Any(x=>x.Id==94)&&g.VisibleNpcs.Any(x=>x.Id==93),"Waiting Gohan/Frieza missing");
                    var source=File.ReadAllBytes(Path.Combine(baseline,"source-"+label+".rgba"));
                    var field=PcFieldRenderer.Render(g,height:239);var wrong=0;
                    for(var at=0;at<source.Length;at+=4)for(var c=0;c<3;c++)if((source[at+c]>>3)!=(field[at+c]>>3)){wrong++;break;}
                    Check(wrong==0,"Full source field differs at "+wrong+" pixels: "+label);fields++;
                    var camera=PcFieldRenderer.Camera(g);var pose=g.State.LastMovedTick>=0?content.Data.WalkingPoses[g.State.Facing]+((g.State.LastMovedTick&8)!=0?1:0):content.Data.StandingPoses[g.State.Facing];
                    var art=content.Image($"field/player/1/19/{pose}");var pixels=content.Pixels(art.Id);var mask=new bool[256*239];
                    var left=g.State.X-camera.X-art.OriginX;var top=g.State.Y-camera.Y-8-art.OriginY;
                    for(var y=0;y<art.Height;y++)for(var x=0;x<art.Width;x++)
                        if(pixels[(y*art.Width+x)*4+3]!=0&&(uint)(left+x)<256&&(uint)(top+y)<239)mask[(top+y)*256+left+x]=true;
                    var diff=0;var protectedWrong=0;
                    for(var pixel=0;pixel<mask.Length;pixel++)
                    {
                        if(!mask[pixel]){protectedPixels++;if(!actual.AsSpan(pixel*4,4).SequenceEqual(prior.AsSpan(pixel*4,4)))protectedWrong++;}
                        if(!actual.AsSpan(pixel*4,4).SequenceEqual(prior.AsSpan(pixel*4,4)))diff++;
                    }
                    Check(protectedWrong==0,"Non-player pixel changed: "+label);
                    if(diff>0)changed++;
                }
                else Check(actual.SequenceEqual(prior),"Neighboring scene/battle changed: "+label);
                if(n.Timer is 0 or 1 or 16 or 32||g.State.Phase==PcPhase.Battle)
                {
                    var restore=PcSession.Restore(content,saved);Check(restore.Save()==saved&&Picture(restore).SequenceEqual(actual),"Saved page changed: "+label);pauses++;
                    File.WriteAllText(Path.Combine(output,label+".pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,label+".rgba"),actual);
                    if(n.Phase==PcFirstFriezaPhase.ResumeFieldFade)
                    {
                        var a=PcSession.Restore(content,saved);var b=PcSession.Restore(content,saved);
                        for(var tick=0;tick<8&&a.State.Phase!=PcPhase.Battle;tick++)
                        {Step(a);Step(b);Check(a.Save()==b.Save()&&Picture(a).SequenceEqual(Picture(b)),"Saved future diverged: "+label);futures++;}
                    }
                }
                if(g.State.Phase==PcPhase.Battle)
                {Check(g.State.Battle!.Encounter==83&&g.State.FirstFriezaField!.Fused,"Wrong following fight");break;}
                Step(g);
            }
            Check(bytes.SequenceEqual(File.ReadAllBytes(entry)),"Input save changed");cases.Add(new{Route=tag,Frames=caseFrames});
        }
        var report=new{Passed=true,Checks=checks,FullPictures=frames,SourceFieldPictures=fields,ChangedReturnPictures=changed,ProtectedPixelComparisons=protectedPixels,PausedSaves=pauses,SavedFutureTicks=futures,Cases=cases,AssistedFixtures=true,ActualPlayerFilesTouched=false,NoGameWindow=true,NoAudioDevice=true,OfflineFieldReference=true,HardwareFilmParityClaimed=false};
        File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
}
