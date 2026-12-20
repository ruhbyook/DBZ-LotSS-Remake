using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using DbzLotss.RemakeRuntime;

internal static class PcSuperSaiyanDialogueChecks
{
    internal static object Run(PcContent content,string baseline,string output)
    {
        Directory.CreateDirectory(output);using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(baseline,"baseline.json")));
        var reviewed = new Dictionary<string,string>
        {
            ["player57-0132"]="CFC917BD8EAFE91E10FB9098D7DAFF0A32A5B1BAE50C4A2BE464F7E81FC5A6D4",
            ["player57-0160"]="10F656AD0351D1082B4D6009E394D3F582483A80B41982B90F906688EB37DC42",
            ["player57-0332"]="4DCA708D304748A4BC7667B05086F606A8C921110BF932CA2DEADF5CD1D89737"
        };
        var checks=0;var frames=0;var samples=0;var changed=0;var futures=0;var gates=0;var cases=new List<object>();
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        void Check(bool value,string why){checks++;if(!value)throw new Exception(why);}
        string Protected(byte[] pixels){var copy=pixels.ToArray();for(var y=175;y<223;y++)Array.Clear(copy,(y*256+56)*4,144*4);return Hash(copy);}
        void Tick(PcSession g){g.TickBattleClock();g.TickMotionAudioRelease();g.TickBattlePresentation();}
        foreach(var test in doc.RootElement.EnumerateArray())
        {
            var player=test.GetProperty("Player").GetInt32();var prefix="player"+player;var entry=File.ReadAllText(Path.Combine(baseline,prefix+"-entry.pcsave.json"));
            using var seed=JsonDocument.Parse(entry);var oldIdentity=seed.RootElement.GetProperty("Content").GetString()!;
            string Normal(string text)=>text.Replace(content.Identity,oldIdentity,StringComparison.Ordinal);
            var g=PcSession.Restore(content,entry);var count=0;
            foreach(var row in test.GetProperty("Frames").EnumerateArray())
            {
                var label=row.GetProperty("Label").GetString()!;
                if(row.GetProperty("Confirm").GetBoolean()){Check(g.SuperSaiyanNeedsConfirmation,"Missing original caption gate");g.ConfirmSuperSaiyanCaption();gates++;}
                var picture=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
                Check(Protected(picture)==row.GetProperty("ProtectedHash").GetString(),"Arena, outer window, portrait or upper scenery changed: "+label);
                if(Hash(picture)!=row.GetProperty("PictureHash").GetString())changed++;
                if(reviewed.TryGetValue(label,out var expected))Check(Hash(picture)==expected,"Reviewed dialogue picture differs: "+label);
                frames++;count++;
                if(row.GetProperty("Sampled").GetBoolean())
                {
                    var saved=g.Save();Check(Hash(Encoding.UTF8.GetBytes(Normal(saved)))==row.GetProperty("StateHash").GetString(),"Native state/timing changed: "+label);
                    var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&picture.SequenceEqual(PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Playback,0,0,0,0,0,[]))),"Saved picture differs: "+label);
                    File.WriteAllText(Path.Combine(output,label+".pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,label+".rgba"),picture);samples++;
                    Tick(copy);Tick(g);Check(copy.Save()==g.Save(),"Saved future differs: "+label);futures++;
                }
                else Tick(g);
            }
            Check(g.ActiveSuperSaiyan is null&&Normal(g.Save())==File.ReadAllText(Path.Combine(baseline,prefix+"-exit.pcsave.json")),"Transformation exit changed");
            cases.Add(new{Player=player,Frames=count});
        }
        Check(changed>0,"Caption repair was not visible");
        var original=content.Data.SuperSaiyan!.CaptionOverrides!;var first=original.First();var refusals=0;
        foreach(var bad in new[]{new Dictionary<string,PcSuperSaiyanCaptionImage>{{"not-an-owned-image",first.Value}},new Dictionary<string,PcSuperSaiyanCaptionImage>{{first.Key,first.Value with{Pixels=[1,2,3]}}},new Dictionary<string,PcSuperSaiyanCaptionImage>{{first.Key,first.Value with{Sha256="INVALID"}}}})
        {
            content.Data.SuperSaiyan.CaptionOverrides=bad;
            try{PcSuperSaiyanData.Validate(content.Data);throw new Exception("Malformed caption bank accepted");}
            catch(InvalidDataException){refusals++;}
            finally{content.Data.SuperSaiyan.CaptionOverrides=original;}
        }
        var report=new{Passed=true,Checks=checks,FullPictures=frames,ReviewedPictures=reviewed.Count,ChangedCaptionPictures=changed,ProtectedPixelComparisons=(long)frames*(256*239-144*48),PausedSaves=samples,SavedFutureTicks=futures,ConfirmedGates=gates,MalformedRefusals=refusals,Cases=cases,AssistedFixtures=true,ActualPlayerFilesTouched=false,NoGameWindow=true,NoAudioDevice=true,WholeHardwareFilmClaimed=false};
        File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
}
