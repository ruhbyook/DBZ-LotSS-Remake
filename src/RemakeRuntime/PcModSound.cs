namespace DbzLotss.RemakeRuntime;

// Keys distinguish field ambience, battle overrides and film playback.
public sealed record PcModSound(string Target,string? Music,string? Effect)
{
    public static readonly string[] Effects=["menu-open","menu-open-2","training-impact-1C","training-impact-1D",
        "field-healing-tank","story-late-goku-arrival","story-namek-guard-transform","story-final-frieza-intro"];
    public static IEnumerable<string> Targets(PcGameData data,PcModStory story)
    {
        foreach (var map in story.Maps.Select(m=>m.Id).Concat(data.Maps.Select(m=>"Campaign "+m.Id)))
        {
            yield return "Map / "+map;
            yield return "Battle / "+map;
        }
        foreach(var film in story.Films) yield return "Film / "+film.Id;
        foreach(var e in data.Encounters) yield return "Encounter / "+e.Id;
        foreach(var e in story.Field.Where(e=>e.Steps.Any(s=>s.Opponent!=null || s.Encounter!=null)))
            yield return "Event battle / "+e.Id;
        if (story.AfterNamek.Length>0) yield return "Event battle / "+PcModStoryBook.Ending;
    }
}

public sealed partial class PcModStoryBook
{
    internal Dictionary<string,PcModSound> Sounds {get;}=[];
    private void IndexAudio(PcGameData data,PcModStory story)
    {
        var custom = new HashSet<string>();
        foreach (var sample in story.Samples ?? [])
        {
            if (sample == null || string.IsNullOrWhiteSpace(sample.Name) || sample.Name.Length > 80 ||
                sample.Name.Any(char.IsControl) || sample.Hash is not { Length:64 } ||
                !sample.Hash.All(char.IsAsciiHexDigitUpper) || !custom.Add(sample.Id))
                throw new InvalidDataException("Invalid or duplicate imported sound.");
        }
        foreach(var cut in story.Films.SelectMany(f=>f.Shots))
            if(cut.Stage?.Effect is {} id && (!id.StartsWith("sfx-") || !custom.Contains(id)))
                throw new InvalidDataException("A cutscene uses a missing imported sound.");
        if(story.Audio==null)return;
        var targets=PcModSound.Targets(data,story).ToHashSet();
        foreach(var s in story.Audio)
            if(s==null || !targets.Contains(s.Target) || !Sounds.TryAdd(s.Target,s) ||
                s.Music!=null && s.Music!="Silence" && !PcAudioCues.RequiredMusic.Contains(s.Music) &&
                    !(s.Music.StartsWith("song-") && custom.Contains(s.Music)) ||
                s.Effect!=null && !PcModSound.Effects.Contains(s.Effect) &&
                    !(s.Effect.StartsWith("sfx-") && custom.Contains(s.Effect)))
                throw new InvalidDataException("Unknown or duplicate audio assignment: "+s?.Target);
    }
}

public sealed partial class PcSession
{
    public PcModSound? ProjectSound()
    {
        if(Content.ModStory?.Sounds is not {Count:>0} bank) return null;
        if (State.Story?.Scene is {} scene && Content.ModStory.Scenes.TryGetValue(scene.Kind,out var clip))
        {
            long frame=scene.Frames-clip.ReplaceScene!.FromFrame;
            if (frame>=0 && frame<clip.Shots.Sum(s=>s.Frames)) return bank.GetValueOrDefault("Film / "+clip.Id);
        }
        if(ModFilmActive) return bank.GetValueOrDefault("Film / "+CurrentFilm!.Id);
        var map=State.ModLocation?.Id ?? "Campaign "+State.Map;
        if(State.Battle is {} fight && (State.Phase==PcPhase.Battle ||
            fight.RewardReceipt==null && (fight.Presentation!=null || fight.EventCursor<fight.Events.Count)))
            return bank.GetValueOrDefault("Event battle / "+State.ModEvent?.Id)
                ?? bank.GetValueOrDefault("Encounter / "+fight.Encounter) ?? bank.GetValueOrDefault("Battle / "+map);
        return State.Phase==PcPhase.Field && (State.Story==null || State.Story.OptionalTraining?.Trainer!=null) && !VictoryPresentationActive ?
            bank.GetValueOrDefault("Map / "+map) : null;
    }
}
