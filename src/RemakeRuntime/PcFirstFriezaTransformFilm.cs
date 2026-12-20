namespace DbzLotss.RemakeRuntime;

// Finite offline-resolved pictures. The player runs only this native scene
// clock and its existing one-time battle/reward owners.
public sealed class PcFirstFriezaTransformFilmData
{
    public byte[][] Pictures { get; set; }=[];
    public int[] Frames { get; set; }=[];
    public byte[] Clock { get; set; }=[];
    public byte[] DialogueBackdrop { get; set; }=[];
    public byte[] DialogueWindow { get; set; }=[];
    public byte EndCounterLow { get; set; }
    public void Validate()
    {
        const int length=256*239*4;
        if(Pictures is not{Length:>0 and<=928}||Pictures.Any(p=>p is not{Length:length}||Enumerable.Range(0,length/4).Any(i=>p[i*4+3]!=255))||
            Frames is not{Length:928}||Frames.Any(i=>i<0||i>=Pictures.Length)||Clock is not{Length:928}||Clock.Any(i=>i>2)||
            DialogueBackdrop is not{Length:length}||DialogueWindow is not{Length:length}||
            Enumerable.Range(0,length/4).Any(i=>DialogueBackdrop[i*4+3]!=255||DialogueWindow[i*4+3]!=(i/256<167?0:255)))
            throw new InvalidDataException("Invalid complete first-Frieza transformation artwork.");
    }
}

public sealed partial class PcSession
{
    private bool TickFullFirstFriezaTransformation(PcTransformationState scene)
    {
        var art=Data.FirstFrieza.TransformationFilm!;var combat=State.Story!.Frieza!.Combat!;
        var frame=scene.FullFrame!.Value;var prior=State.Ticks+combat.DrawingClockOffset;
        State.Ticks++;
        var next=art.Clock[frame] switch{0=>prior,1=>prior+1,_=>((prior+2)&~255L)-2};
        combat.DrawingClockOffset=checked((int)(next-State.Ticks));
        if(frame+1==art.Frames.Length){ResetFrameCounterLow(art.EndCounterLow);return true;}
        scene.FullFrame=frame+1;
        // Retain a bounded legacy sound cursor. The full picture clock owns
        // loading and return pictures beyond the old isolated effect clip.
        scene.Frame=Math.Min(frame+1,Data.BattleArtwork!.Skills!.Clips[scene.Clip].FrameCount-1);
        return false;
    }
}

public static class PcFirstFriezaTransformPresentation
{
    public static bool Active(PcSession game)=>
        game.State.Phase==PcPhase.Field&&game.State.Story?.Frieza?.Combat?.Phase is
            (PcFriezaCombatPhase.TransformDialogue or PcFriezaCombatPhase.TransformAnnouncement or PcFriezaCombatPhase.SecondIntroduction) &&
        game.Data.FirstFrieza.TransformationFilm is not null;

    public static byte[] Render(PcSession game)
    {
        if(!Active(game))throw new InvalidOperationException("No first-Frieza battle conversation.");
        var art=game.Data.FirstFrieza.TransformationFilm!;
        return game.State.Story!.Frieza!.Combat!.Phase switch
        {
            PcFriezaCombatPhase.TransformDialogue=>art.DialogueBackdrop.ToArray(),
            PcFriezaCombatPhase.TransformAnnouncement=>art.Pictures[art.Frames[703]].ToArray(),
            _=>art.Pictures[art.Frames[^1]].ToArray()
        };
    }

    public static byte[] Compose(PcSession game,byte[] field)
    {
        if(!Active(game)||game.VisibleDialoguePage is not{} page)return field;
        var planning=game.State.Story!.Frieza!.Combat!.Phase==PcFriezaCombatPhase.SecondIntroduction;
        var source=game.Data.FirstFrieza.TransformationFilm!.DialogueWindow;var window=new byte[source.Length];
        if(planning)
        {
            source.AsSpan(167*256*4,(239-175)*256*4).CopyTo(window.AsSpan(175*256*4));
        }
        else source.CopyTo(window,0);
        var top=planning?175:167;
        for(var y=top;y<239;y++)for(var x=0;x<256;x++)if(x<48||x>=208)
            source.AsSpan(167*256*4,4).CopyTo(window.AsSpan((y*256+x)*4,4));
        return PcDialogueRenderer.ComposePage(game,field,page with{Portrait=planning?page.Portrait??54:53,Family=1},
            displayFrame:game.State.Ticks+game.State.Story.Frieza.Combat.DrawingClockOffset,
            continuation:game.State.Story.Frieza.Combat.Phase!=PcFriezaCombatPhase.TransformAnnouncement,
            revealing:game.DialogueTextRevealing,windowOverride:new(1,64,planning?191:183,window));
    }
}
