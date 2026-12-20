using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcDendePortraitGapChecks
{
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    private static string StateHash(PcSession game)=>Hash(Encoding.UTF8.GetBytes(game.Save()));
    private static void Tick(PcSession game){game.TickMotionAudioRelease();game.TickStory();}
    private static byte[] Expected(byte[] original)
    {
        var image=original.ToArray();
        bool Black(int x,int y)=>image.AsSpan((y*256+x)*4,4).SequenceEqual(new byte[]{0,0,0,255});
        // Independent image specification: the shifted portrait has a black
        // 32-pixel top/bottom border, with a solid backdrop leak above it.
        if(!Enumerable.Range(16,32).All(x=>Black(x,183)&&Black(x,214)))return image;
        var first=image.AsSpan((175*256+16)*4,4).ToArray();
        if(!Enumerable.Range(175,8).All(y=>Enumerable.Range(16,32).All(x=>image.AsSpan((y*256+x)*4,4).SequenceEqual(first))))return image;
        for(var y=175;y<183;y++)for(var x=16;x<48;x++)image.AsSpan((y*256+15)*4,4).CopyTo(image.AsSpan((y*256+x)*4,4));
        return image;
    }
    internal static object Baseline(PcContent content,string seed,string heldSeed,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve baseline evidence.");Directory.CreateDirectory(output);
        var cases=new List<object>();
        foreach(var (label,path) in new[]{("full-entry",seed),("held-gohan",heldSeed)})
        {
            var game=PcSession.Restore(content,File.ReadAllText(path));File.WriteAllText(Path.Combine(output,label+"-entry.pcsave.json"),game.Save());
            var rows=new List<object>();var hold=0;var gates=0;var changed=0;
            for(var tick=0;game.DendeDeathActive;tick++)
            {
                if(tick>1600)throw new Exception("Unbounded Dende fixture.");
                var pending=game.DendeDeathNeedsConfirmation;var confirm=pending&&hold++>=16;if(!pending)hold=0;
                if(confirm){game.ConfirmDendeDeath();hold=0;gates++;}
                var saved=game.Save();var picture=PcTransformationRenderer.Render(game);if(saved!=game.Save())throw new Exception("Baseline drawing mutated state.");
                var expected=Expected(picture);var different=!picture.SequenceEqual(expected);if(different)changed++;
                var sample=tick%64==0||pending&&(hold is 1 or 8 or 16||confirm);
                var name=$"{label}-{tick:D4}";
                if(sample){File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,name+".rgba"),picture);File.WriteAllBytes(Path.Combine(output,name+".expected.rgba"),expected);}
                rows.Add(new{Label=name,Confirm=confirm,StateHash=StateHash(game),OriginalHash=Hash(picture),ExpectedHash=Hash(expected),Sampled=sample,Changed=different});Tick(game);
            }
            File.WriteAllText(Path.Combine(output,label+"-exit.pcsave.json"),game.Save());cases.Add(new{Label=label,Gates=gates,Changed=changed,Rows=rows});
        }
        File.WriteAllText(Path.Combine(output,"baseline.json"),JsonSerializer.Serialize(cases,new JsonSerializerOptions{WriteIndented=true}));
        return new{Passed=true,Cases=2,Output=output,AssistedFixtures=true,NoGameWindow=true,NoAudioDevice=true};
    }
    internal static object Check(PcContent content,string baseline,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve checked evidence.");Directory.CreateDirectory(output);
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(baseline,"baseline.json")));
        var checks=0;var frames=0;var changed=0;var unchanged=0;var futures=0;var gates=0;var pictures=new List<object>();
        void Assert(bool value,string why){checks++;if(!value)throw new Exception(why);}
        foreach(var test in doc.RootElement.EnumerateArray())
        {
            var label=test.GetProperty("Label").GetString()!;var game=PcSession.Restore(content,File.ReadAllText(Path.Combine(baseline,label+"-entry.pcsave.json")));
            foreach(var row in test.GetProperty("Rows").EnumerateArray())
            {
                var name=row.GetProperty("Label").GetString()!;
                if(row.GetProperty("Confirm").GetBoolean()){Assert(game.DendeDeathNeedsConfirmation,"Missing gate: "+name);game.ConfirmDendeDeath();gates++;}
                var saved=game.Save();var picture=PcTransformationRenderer.Render(game);
                Assert(saved==game.Save(),"Drawing mutated state: "+name);Assert(StateHash(game)==row.GetProperty("StateHash").GetString(),"Scene/gameplay timing changed: "+name);
                Assert(Hash(picture)==row.GetProperty("ExpectedHash").GetString(),"Complete expected picture differs: "+name);frames++;
                if(row.GetProperty("Changed").GetBoolean())changed++;else unchanged++;
                if(row.GetProperty("Sampled").GetBoolean())
                {
                    var copy=PcSession.Restore(content,saved);Assert(copy.Save()==saved,"Saved scene not canonical: "+name);
                    Assert(PcTransformationRenderer.Render(copy).SequenceEqual(picture),"Restored complete picture differs: "+name);
                    File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,name+".rgba"),picture);
                    pictures.Add(new{Label=name,Sha256=Hash(picture)});Tick(copy);Tick(game);Assert(copy.Save()==game.Save(),"Saved future differs: "+name);futures++;
                }
                else Tick(game);
            }
            Assert(!game.DendeDeathActive&&game.Save()==File.ReadAllText(Path.Combine(baseline,label+"-exit.pcsave.json")),"Dende KO/fresh final battle changed: "+label);
        }
        Assert(changed>0&&unchanged>0,"Missing changed/control frames.");
        var result=new{Passed=true,Checks=checks,FullPictures=frames,ChangedPictures=changed,UnchangedPictures=unchanged,ProtectedPixelsPerFrame=256*239-32*8,SavedFutures=futures,ConfirmedGates=gates,Pictures=pictures,AssistedFixtures=true,NoGameWindow=true,NoAudioDevice=true,NoGameplayChange=true};
        File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
