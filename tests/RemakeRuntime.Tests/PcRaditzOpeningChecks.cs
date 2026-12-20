using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using DbzLotss.RemakeRuntime;

internal static class PcRaditzOpeningChecks
{
    internal static object Run(PcContent content,string baseline,string output)
    {
        Directory.CreateDirectory(output);using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(baseline,"baseline.json")));
        var reviewed = new Dictionary<string,string>
        {
            ["speed2-0032"]="6F2E96507BC8D0207CAB73F230D6A876928B5E84AC5E27A93297BB6847398A91",
            ["speed2-0160"]="2CFEC9CF683BB4574FEDC691AA273DC83CED979C605A82623A631C503BCD0C7C",
            ["speed2-0384"]="FC4D7DB395035146213C4926CA21B35378F5AD9CA56E4B6EF6940750A320C3EE",
            ["speed2-0736"]="46839FE64040EA1AF5DE648FA19A2754BE50524AA7A057ADDE3867E8E602E288"
        };
        var checks=0;var frames=0;var samples=0;var futures=0;var changed=0;var gates=0;long artwork=0;long protectedPixels=0;var phases=new HashSet<string>();
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        void Check(bool value,string why){checks++;if(!value)throw new Exception(why);}
        var data=content.Data.Opening!;var texture=content.Pixels(data.Backdrop);var ink=Enumerable.Range(0,1024*1024).Where(i=>texture[i*4+3]!=0).ToArray();
        foreach(var test in doc.RootElement.EnumerateArray())
        {
            var speed=test.GetProperty("Speed").GetInt32();var prefix="speed"+speed;var g=PcSession.Restore(content,File.ReadAllText(Path.Combine(baseline,prefix+"-entry.pcsave.json")));
            foreach(var row in test.GetProperty("Frames").EnumerateArray())
            {
                var label=row.GetProperty("Label").GetString()!;
                if(row.GetProperty("Confirm").GetBoolean()){Check(g.CanAdvanceOpening,"Original caption gate changed");g.ConfirmOpening();gates++;}
                var saved=g.Save();Check(Hash(Encoding.UTF8.GetBytes(saved))==row.GetProperty("StateHash").GetString(),"Opening clocks/input/gameplay changed: "+label);
                var old=PcOpeningLegacyRaster.Render(g);Check(Hash(old)==row.GetProperty("PictureHash").GetString(),"Previous renderer oracle differs from QA252: "+label);
                var picture=PcOpeningRenderer.Render(g);Check(g.Save()==saved,"Renderer altered saved state: "+label);if(!picture.SequenceEqual(old))changed++;
                if(reviewed.TryGetValue(label,out var golden))Check(Hash(picture)==golden,"Reviewed flight picture differs: "+label);
                var n=g.State.Story!.Opening!;var view=n.Display;phases.Add(n.Phase.ToString());
                if(n.Phase==PcOpeningPhase.FieldEntry||n.Phase is PcOpeningPhase.ExitWait or PcOpeningPhase.FadeOut)
                    Check(picture.SequenceEqual(old),"Field/fade handoff changed: "+label);
                else
                {
                    if(n.Caption is not null&&view.Objects)
                    {
                        var at=data.Caption!.FirstRow*256*4;Check(picture.AsSpan(at).SequenceEqual(old.AsSpan(at)),"Caption band changed: "+label);protectedPixels+=(picture.Length-at)/4;
                    }
                    if(view.Objects)
                    {
                        var overlays=new List<string>();if(view.Lines>=0)overlays.Add(data.Lines[view.Lines]);
                        foreach(var id in overlays)
                        {
                            var im=content.Data.Images.Single(x=>x.Id==id);var rgba=content.Pixels(id);
                            for(var i=0;i<im.Width*im.Height;i++)if(rgba[i*4+3]!=0)
                            {var x=i%im.Width-im.OriginX;var y=i/im.Width-im.OriginY;if((uint)x>=256||(uint)y>=239)continue;var at=(y*256+x)*4;if(!picture.AsSpan(at,4).SequenceEqual(old.AsSpan(at,4)))throw new Exception("Flight line changed: "+label);protectedPixels++;}
                        }
                        foreach(var head in data.Heads.Take(view.Heads))
                        {
                            var im=content.Data.Images.Single(x=>x.Id==head.Image);var rgba=content.Pixels(head.Image);
                            for(var i=0;i<im.Width*im.Height;i++)if(rgba[i*4+3]!=0)
                            {var x=head.X+i%im.Width-im.OriginX;var y=head.Y+i/im.Width-im.OriginY;if((uint)x>=256||(uint)y>=239)continue;var at=(y*256+x)*4;if(!picture.AsSpan(at,4).SequenceEqual(old.AsSpan(at,4)))throw new Exception("Story portrait changed: "+label);protectedPixels++;}
                        }
                    }
                    if(view.Objects&&(n.Caption is not null||n.Phase==PcOpeningPhase.Lead))
                    {
                        int Signed(int value)=>value>=32768?value-65536:value;
                        var dx=(int)Math.Round(Signed(view.ScrollX)/2.0,MidpointRounding.AwayFromZero);var dy=(int)Math.Round(Signed(view.ScrollY)/2.0,MidpointRounding.AwayFromZero);
                        foreach(var i in ink)
                        {
                            var x=i%1024-dx;var y=i/1024-dy-1;if((uint)x>=256||(uint)y>=239||n.Caption is not null&&y>=data.Caption!.FirstRow)continue;
                            var at=(y*256+x)*4;
                            for(var c=0;c<3;c++)if(picture[at+c]!=(byte)(texture[i*4+c]*view.Brightness/15))throw new Exception("Settled pixel art was distorted or blurred: "+label);
                            artwork++;
                        }
                    }
                }
                if(row.GetProperty("Sampled").GetBoolean())
                {
                    var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&picture.SequenceEqual(PcOpeningRenderer.Render(copy)),"Saved drawing differs: "+label);
                    File.WriteAllText(Path.Combine(output,label+".pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,label+".rgba"),picture);samples++;
                    copy.TickStory();g.TickStory();Check(copy.Save()==g.Save(),"Saved future tick differs: "+label);futures++;
                }
                else g.TickStory();
                frames++;
            }
            Check(!g.OpeningActive&&g.Save()==File.ReadAllText(Path.Combine(baseline,prefix+"-exit.pcsave.json")),"Opening exit/state changed");
        }
        Check(changed>0&&phases.Count==10&&artwork>0,"Opening coverage missing");
        var preview=PcSession.Restore(content,File.ReadAllText(Path.Combine(output,"speed2-0160.pcsave.json")));var previewDirectory=Path.Combine(output,"preview");Directory.CreateDirectory(previewDirectory);
        for(var frame=0;frame<96;frame++)
        {
            if((frame&1)==0){File.WriteAllBytes(Path.Combine(previewDirectory,frame.ToString("D3")+"-before.rgba"),PcOpeningLegacyRaster.Render(preview));File.WriteAllBytes(Path.Combine(previewDirectory,frame.ToString("D3")+"-after.rgba"),PcOpeningRenderer.Render(preview));}
            preview.TickStory();
        }
        var report=new{Passed=true,Checks=checks,ReviewedPictures=reviewed.Count,FullPictures=frames,ChangedActorPictures=changed,ExactSettledArtworkPixels=artwork,ProtectedOverlayPixels=protectedPixels,PausedSaves=samples,SavedFutureTicks=futures,Confirmations=gates,Phases=phases.Order().ToArray(),ScriptedNewGameInputs=true,ActualPlayerFilesTouched=false,NoGameWindow=true,NoAudioDevice=true,WholeHardwareFilmClaimed=false};
        File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
}
