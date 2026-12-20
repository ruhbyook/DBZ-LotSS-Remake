using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcPorungaFooterChecks
{
    internal static object Run(PcContent content,string configPath)
    {
        using var config=JsonDocument.Parse(File.ReadAllBytes(configPath));var root=config.RootElement;var checks=0;var futures=0;var pixels=0;
        void Check(bool good,string why){checks++;if(!good)throw new InvalidDataException(why);}
        byte[] Bound(string path,string expected)
        {var bytes=File.ReadAllBytes(path);Check(Convert.ToHexString(SHA256.HashData(bytes)).Equals(expected,StringComparison.OrdinalIgnoreCase),"Changed original footer input:"+path);return bytes;}
        var seed=Bound(root.GetProperty("Seed").GetString()!,root.GetProperty("SeedSha256").GetString()!);
        var game=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(seed));
        Check(game.State.Story?.Dende?.Phase==PcDendePhase.Spot,"Retained native summoning-spot checkpoint.");
        for(var i=0;game.State.Dialogue is not null;i++){Check(i<10,"Summoning spot acknowledges once.");game.AdvanceDialogue();}
        var rows=new List<object>();
        foreach(var item in root.GetProperty("Cases").EnumerateArray())
        {
            var frame=item.GetProperty("MovieFrame").GetInt32();
            for(var i=0;!game.NamekStoryConfirmation;i++){Check(i<1500&&game.StoryNeedsTicks,"Original next Porunga pause is reachable.");game.TickStory();}
            Check(game.State.Story?.Dende is{Phase:PcDendePhase.Playback,Variant:2} n&&n.Frame==frame,"Retained story pause order.");
            using var report=JsonDocument.Parse(Bound(item.GetProperty("Report").GetString()!,item.GetProperty("ReportSha256").GetString()!));
            Check(report.RootElement.GetProperty("passed").GetBoolean()&&report.RootElement.GetProperty("romSha256").GetString()=="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c","Actual supported original cartridge capture.");
            var expected=Bound(item.GetProperty("Argb").GetString()!,item.GetProperty("ArgbSha256").GetString()!);
            var saved=game.Save();var actual=PcDendeRenderer.Render(game);File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configPath))!,"native-porunga-"+frame+".rgba239"),actual);Check(actual.Length==256*239*4&&expected.Length==actual.Length,"Complete239-row source and PC picture.");
            var different=0;
            for(var p=0;p<256*239;p++)
            {
                var at=p*4;var equal=(actual[at]>>3)==(expected[at+2]>>3)&&(actual[at+1]>>3)==(expected[at+1]>>3)&&(actual[at+2]>>3)==(expected[at]>>3);
                if(!(p%256>=136&&p/256 is>=27 and<=207)&&!(frame>game.Data.Dende.Clip(game.State).Pauses[^7].Frame&&p%256>=16&&p/256>=175)){Check(equal,"Original pixel outside wrapped Porunga panel:"+frame+"/"+p%256+"/"+p/256);pixels++;}
            }

            Check(game.Save()==saved,"Drawing changes no story state.");var copy=PcSession.Restore(content,saved);Check(PcDendeRenderer.Render(copy).SequenceEqual(actual),"Saved page retains full-height picture.");
            game.ContinueNamekStoryPage();copy.ContinueNamekStoryPage();Check(game.Save()==copy.Save(),"Saved page advances identically.");futures++;
            rows.Add(new{Frame=frame,FooterDifferentPixels=0,UnchangedUpperRowsDifferentPixels=different});
        }
        for(var i=0;game.State.Story is not null;i++){Check(i<1000&&game.StoryNeedsTicks,"Original field return remains finite.");game.TickStory();}
        Check((game.State.Map,game.State.X,game.State.Y)==(22,1136,2480),"Ordinary Freeza-map field control returns.");
        return new{Passed=true,Checks=checks,OriginalProtectedPictureRegions=rows.Count,ComparedProtectedRgb555Pixels=pixels,SavedFutures=futures,Rows=rows,CompleteMovieParityClaimed=false,RuntimeRequiresRomOrCore=false,PlayerFilesTouched=false};
    }
}
