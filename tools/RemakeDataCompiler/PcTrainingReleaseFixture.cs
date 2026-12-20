using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcTrainingReleaseFixture
{
    public static void Write(string pack,string output)
    {
        if(File.Exists(output))throw new IOException("Choose a fresh assisted verification fixture.");
        using var content=new PcContent(pack);var game=PcSession.New(content,skipOpening:true);game.SetTextSpeed(0);game.State.TestAssisted=true;
        game.State.Party.Single(p=>p.Curve==0).Hp=0;game.State.Story=new(){Stage=PcStoryStage.RaditzAftermath,Scene=new(){Kind=PcEarlySceneKind.HumanTraining}};
        game=PcSession.Restore(content,game.Save());for(var i=0;i<27;i++)game.TickStory();var saved=game.Save();
        if(PcSession.Restore(content,saved).Save()!=saved||!game.HumanTrainingActive)throw new InvalidDataException("Assisted training fixture did not initialize canonically.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);File.WriteAllText(output,saved);
        Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{Passed=true,Output=output,HumanTrainingFrame=27,AssistedFixture=true,PlayerFilesTouched=false,OriginalCpuExecuted=false}));
    }
}
