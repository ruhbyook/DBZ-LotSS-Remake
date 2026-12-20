using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcGuruMusicChecks
{
    internal static string[] Run(PcContent content,string inputsPath,string output)
    {
        using var inputs=JsonDocument.Parse(File.ReadAllText(inputsPath));var entryPath=inputs.RootElement.GetProperty("GuruEntry").GetString()!;
        var original=File.ReadAllBytes(entryPath);var game=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(original));
        var root=PcCapturePaths.Root(content,output);var bank=new PcAudioBank(inputs.RootElement.GetProperty("AudioBank").GetString()!);var mixer=new PcAudioMixer(bank){Volume=1};
        var checks=0;var steps=0;var futures=0;var phases=new HashSet<PcGuruPhase>();var frames=0;var sounded=new HashSet<string>();string? previous=null;var pcm=new short[128];
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        void Cue()
        {
            var saved=game.Save();var expected=game.State.RoomDoor is null?"music-0-0C":"music-0-0A";var actual=PcAudioCues.ForSession(game);
            Check(actual==expected,$"Guru {game.State.Story?.Guru?.Phase} map{game.State.Map}/door{game.State.RoomDoor} needs {expected}; selected {actual??"silence"}");
            Check(game.Save()==saved,"Music query cannot change gameplay");
            var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&PcAudioCues.ForSession(copy)==expected,"Loaded Guru phase retains its score");
            var before=mixer.MusicPosition;mixer.SetMusic(actual);if(previous==actual)Check(mixer.MusicPosition==before,"Guru dialogue and flash do not restart the same music");
            var samples=previous==actual?pcm:new short[8192];mixer.Mix(samples);if(samples.Any(s=>s!=0))sounded.Add(actual!);frames+=samples.Length/2;previous=actual;
            if(game.State.Story?.Guru is{} n)phases.Add(n.Phase);
        }
        void Step(Action<PcSession> input)
        {
            Check(++steps<2000,"Guru audio route input bound");var saved=game.Save();var copy=PcSession.Restore(content,saved);input(game);input(copy);Check(game.Save()==copy.Save(),"Music-connected Guru input has exact saved future");futures++;Cue();
        }
        void Service()
        {
            for(var i=0;i<1000;i++)
            {
                if(game.State.Dialogue is{} d)
                {
                    Check(d.UnportedEvent is null&&d.Choice is null,"Guru dialogue has its native service");
                    if(d.PendingGift is not null)Step(s=>s.ReplaceForGift(s.State.Inventory.FindIndex(PcSession.CanDiscard)));
                    else Step(s=>s.AdvanceDialogue());
                }
                else if(game.StoryNeedsTicks)Step(s=>s.TickStory());else return;
            }
            throw new InvalidOperationException("Guru music route did not return field control");
        }
        Check(game.State.Story?.Guru is not null&&game.State.Map==11,"Retained Guru entry is a native component checkpoint");Cue();Service();
        Check(game.State.RoomDoor==63,"Guru entry releases lower floor");
        for(var i=0;i<70&&game.State.Story is null;i++)Step(s=>s.Move(0,-1));Service();
        Check(game.QuestFlag(2)&&game.QuestFlag(3)&&game.State.RoomDoor==50,"Guru gift,power and Nail keep native progress");
        File.WriteAllText(Path.Combine(root,"guru-music-powered.pcsave.json"),game.Save());
        for(var i=0;i<50&&game.State.Story is null;i++)Step(s=>s.Move(0,1));Service();Check(game.State.RoomDoor==63,"Guru descent retains interior music");
        for(var i=0;i<100&&game.State.Story is null;i++)Step(s=>s.Move(0,1));Service();
        Check(game.State is{Map:11,RoomDoor:null,Story:null}&&game.QuestFlag(27),"Guru departure restores exterior music");
        Check(phases.Contains(PcGuruPhase.Lift)&&phases.Contains(PcGuruPhase.Flash)&&phases.Contains(PcGuruPhase.WorldReturnFade)&&phases.Contains(PcGuruPhase.Departure),"Source lift,flash,room return anddeparture audio coverage");
        Check(sounded.SetEquals(new[]{"music-0-0C","music-0-0A"}),"Both Guru scores produce native PCM after their natural startup silence");
        Check(SHA256.HashData(File.ReadAllBytes(entryPath)).SequenceEqual(SHA256.HashData(original)),"Retained Guru component input unchanged");
        File.WriteAllText(Path.Combine(root,"guru-music-departed.pcsave.json"),game.Save());
        return [$"Guru music:{checks} checks/{futures} exact saved futures/{phases.Count} source phases/{frames} mixed stereo frames. Native exterior/interior cues continue through house entry,lift,gift,flash,power grant,descent andNail departure without same-cue restarts or gameplay changes. Existing PCM is reused;no ROM/core/window/audio device/player writes.","Retained Guru component checkpoint is not an earned uninterrupted campaign. Music sample position across application save/load and global fade timing remain separate unfinished scope."];
    }
}
