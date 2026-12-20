using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using DbzLotss.RemakeRuntime;

internal static class PcLateGokuFieldChecks
{
    internal static object Run(PcContent content,string baseline,string output)
    {
        Directory.CreateDirectory(output);using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(baseline,"baseline.json")));
        var checks=0;var frames=0;var fields=0;var fullFields=0;var maskedFields=0;var changed=0;var saves=0;var futures=0;long protectedPixels=0;long sourcePixels=0;
        void Check(bool value,string why){checks++;if(!value)throw new Exception(why);}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        byte[] Menu(PcSession g)=>PcFieldMenuRenderer.Compose(g,PcFieldRenderer.RenderMenu(g),new(PcFieldMenuPage.Commands),g.FrameCounter);
        foreach(var row in doc.RootElement.EnumerateArray())
        {
            var label=row.GetProperty("Label").GetString()!;var path=Path.Combine(baseline,label+".pcsave.json");var raw=File.ReadAllBytes(path);var saved=Encoding.UTF8.GetString(raw);var g=PcSession.Restore(content,saved);
            Check(g.Save()==saved&&Hash(raw)==row.GetProperty("StateHash").GetString(),"Old field save changed: "+label);
            var field=PcFieldRenderer.Render(g,height:239);var menu=Menu(g);frames+=2;
            Check(g.Save()==saved,"Drawing mutated saved state: "+label);
            if(label=="field-0-0-0")Check(Hash(field)=="D13E7FF9799B1612FE2EB9E1CD84D0F94486EA0732D5038460A40FBD1537FBB2","Reviewed arrival field picture changed");
            if(label=="field-1-0-16")Check(Hash(menu)=="384182855DFBF82FBD839E1478400F827D7E1E6D798CC43AF7FECE69FC47717E","Reviewed arrival field picture changed");
            if(label=="field-1-0-0")Check(Hash(menu)=="F6CB1DBD7C34CA93C060ACB322609E97A1CAB38F5363F4F8998433687BA32B27","Reviewed arrival field picture changed");
            var old=File.ReadAllBytes(Path.Combine(baseline,label+".rgba"));var oldMenu=File.ReadAllBytes(Path.Combine(baseline,label+"-menu.rgba"));
            Check(Hash(old)==row.GetProperty("PictureHash").GetString()&&Hash(oldMenu)==row.GetProperty("MenuHash").GetString(),"Prior picture changed: "+label);
            if(row.GetProperty("SourceField").GetBoolean())
            {
                Check(PcLateGokuFieldArtwork.Active(g),"Missing late Goku sprite context");var source=File.ReadAllBytes(Path.Combine(baseline,label+"-source.rgba"));var camera=PcFieldRenderer.Camera(g);var wrong=0;
                for(var y=0;y<224;y++)for(var x=0;x<256;x++)
                {
                    // The older untimed flight oracle does not own current
                    // idle/flight offsets. Qualify its map/NPC plane separately.
                    if(g.State.Flying&&x>=88&&x<168&&y>=48&&y<144)continue;
                    sourcePixels++;var at=(y*256+x)*4;
                    for(var c=0;c<3;c++)if((source[at+c]>>3)!=(field[at+c]>>3)){wrong++;break;}
                }
                Check(wrong==0,"Decoded source field differs at "+wrong+" pixels: "+label);fields++;if(g.State.Flying)maskedFields++;else fullFields++;
                var mask=new bool[256*239];
                void Mask(PcImage image,byte[] pixels,int wx,int wy)
                {
                    var left=wx-camera.X-image.OriginX;var top=wy-camera.Y-image.OriginY;
                    for(var y=0;y<image.Height;y++)for(var x=0;x<image.Width;x++)
                        if(pixels[(y*image.Width+x)*4+3]!=0&&(uint)(left+x)<256&&(uint)(top+y)<239)mask[(top+y)*256+left+x]=true;
                }
                var bank=content.Data.LateGoku!.FieldArtwork!.Images;var phase=(g.FieldDrawClock&16)!=0?1:0;
                foreach(var n in g.VisibleNpcs)
                {
                    var before=n.Image!;if(phase==1&&content.Data.Images.Any(x=>x.Id==before[..^1]+"1"))before=before[..^1]+"1";
                    Mask(content.Image(before),content.Pixels(before),n.X,n.Y);var after=bank[$"field/npc/0/22/{n.Type}/{phase}"];Mask(after.Image,after.Pixels,n.X,n.Y);
                }
                foreach(var o in g.VisibleObjects)
                {Mask(content.Image(o.Image!),content.Pixels(o.Image!),o.X,o.Y);var after=bank[$"field/object/0/22/{o.Type}"];Mask(after.Image,after.Pixels,o.X,o.Y);}
                // All player source poses are qualified independently below.
                var bad=0;
                for(var pixel=0;pixel<mask.Length;pixel++)if(!mask[pixel])
                {protectedPixels++;if(!field.AsSpan(pixel*4,4).SequenceEqual(old.AsSpan(pixel*4,4))||!menu.AsSpan(pixel*4,4).SequenceEqual(oldMenu.AsSpan(pixel*4,4)))bad++;}
                Check(bad==0,"Pixels outside field NPC/object sprites changed: "+label);
                if(!field.SequenceEqual(old))changed++;
            }
            else Check(field.SequenceEqual(old)&&menu.SequenceEqual(oldMenu),"Neighboring field changed: "+label);
            var copy=PcSession.Restore(content,saved);Check(PcFieldRenderer.Render(copy,height:239).SequenceEqual(field)&&Menu(copy).SequenceEqual(menu),"Saved field picture differs: "+label);saves++;
            File.WriteAllText(Path.Combine(output,label+".pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,label+".rgba"),field);File.WriteAllBytes(Path.Combine(output,label+"-menu.rgba"),menu);
            if(label.StartsWith("field-")&&label.EndsWith("-0"))
            {
                g.Move(0,0);copy.Move(0,0);Check(g.Save()==copy.Save(),"Saved field input diverged");
                for(var tick=0;tick<4;tick++)
                {if(g.StoryNeedsTicks)g.TickStory();if(copy.StoryNeedsTicks)copy.TickStory();Check(g.Save()==copy.Save(),"Saved connected future diverged");futures++;}
                if(!row.GetProperty("Flying").GetBoolean())Check(g.NativeFinalApproachActive,"Landing/approach no longer starts final contact");
            }
            Check(raw.SequenceEqual(File.ReadAllBytes(path)),"Input save changed");
        }
        foreach(var legacy in new[]{false,true})
        {
            var name=legacy?"legacy-tail":"native-tail";var path=Path.Combine(baseline,name+".pcsave.json");var g=PcSession.Restore(content,File.ReadAllText(path));var saved=g.Save();
            Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(File.ReadAllBytes(Path.Combine(baseline,name+".rgba"))),"Arrival movie tail changed");frames++;
            var copy=PcSession.Restore(content,saved);g.TickStory();copy.TickStory();Check(g.Save()==copy.Save()&&g.Save()==File.ReadAllText(Path.Combine(baseline,name+"-field.pcsave.json")),"Arrival handoff state changed");futures++;
            Check(g.State.LateFriezaField is not null&&g.State.Story is null,"Arrival did not return field control");
            File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);
        }
        foreach(var (id,image) in content.Data.LateGoku!.FieldArtwork!.Images.Where(x=>x.Key.StartsWith("field/player/")))
        {
            var pose=id.Split('/')[4];var before=$"field/player/0/17/{pose}";
            if(PcFieldFlightArtwork.Available(content.Data,before))
            {
                var old=content.Data.FieldFlightArtwork?.Images.GetValueOrDefault(before);var pixels=old?.Pixels??content.Pixels(before);var meta=old?.Image??content.Image(before);
                Check(meta.Width==image.Image.Width&&meta.Height==image.Image.Height&&meta.OriginX==image.Image.OriginX&&meta.OriginY==image.Image.OriginY&&pixels.SequenceEqual(image.Pixels),"Goku player pose unexpectedly changed: "+id);
            }
        }
        var report=new{Passed=true,Checks=checks,FullPictures=frames,SourceFieldCases=fields,FullSourceFields=fullFields,SourceFlyingFieldsOutsidePlayer=maskedFields,ComparedRgb555Pixels=sourcePixels,ChangedFieldPictures=changed,ProtectedPixelComparisons=protectedPixels,PausedSaves=saves,SavedFutureTicks=futures,EmbeddedSprites=content.Data.LateGoku!.FieldArtwork!.Images.Count,AssistedFixtures=true,ActualPlayerFilesTouched=false,NoGameWindow=true,NoAudioDevice=true,WholeHardwareFilmClaimed=false};
        File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
}
