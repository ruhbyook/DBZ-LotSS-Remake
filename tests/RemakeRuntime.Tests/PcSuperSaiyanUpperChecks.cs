using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using DbzLotss.RemakeRuntime;

internal static class PcSuperSaiyanUpperChecks
{
    internal static object Run(PcContent content,string baseline,string output)
    {
        Directory.CreateDirectory(output);using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(baseline,"baseline.json")));
        var reviewed = new Dictionary<string,string>
        {
            ["player57-0048"]="A4B6B0F9C09F871FE4514D13A7BC83C7E399CBFD551D2AFDA20CBAB2AE024986",
            ["player57-0160"]="2DD332C47249438F5B94427BDE91356A53161ED955736DEBBB94C8E8CD15A7EE",
            ["player57-0288"]="41A6551478718A3F556F2EB8D6D23CF5BBEF499805C6303FD400BFC437CC25FE"
        };
        var checks=0;var frames=0;var samples=0;var changed=0;var futures=0;var gates=0;var cases=new List<object>();
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        void Check(bool value,string why){checks++;if(!value)throw new Exception(why);}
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
                Check(Hash(picture.AsSpan(40*256*4).ToArray())==row.GetProperty("LowerHash").GetString(),"Actor/dialogue/arena changed: "+label);
                if(Hash(picture)!=row.GetProperty("PictureHash").GetString())changed++;
                if(reviewed.TryGetValue(label,out var expected))Check(Hash(picture)==expected,"Reviewed upper scene differs: "+label);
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
        Check(changed>0,"Upper scenery was not added");
        var report=new{Passed=true,Checks=checks,FullPictures=frames,ReviewedPictures=reviewed.Count,ChangedUpperPictures=changed,ExactProtectedRows=199,ProtectedPixelComparisons=(long)frames*256*199,PausedSaves=samples,SavedFutureTicks=futures,ConfirmedGates=gates,Cases=cases,AssistedFixtures=true,ActualPlayerFilesTouched=false,NoGameWindow=true,NoAudioDevice=true,WholeHardwareFilmClaimed=false};
        File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
}
