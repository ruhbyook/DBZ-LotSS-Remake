namespace DbzLotss.RemakeRuntime;

// Finite display artwork and clock operations resolved offline from the
// original scene. These contain no source instructions or machine state.
public sealed class PcNailFusionFilmData
{
    public byte[][] Pictures { get; set; }=[];
    public int[] Frames { get; set; }=[];
    public byte[] MovieClock { get; set; }=[];
    public byte[] ReturnClock { get; set; }=[];
    public byte[] ReturnBrightness { get; set; }=[];
    public void Validate()
    {
        if(Pictures is not{Length:>0 and <=328}||Pictures.Any(p=>p is not{Length:256*239*4}||Enumerable.Range(0,256*239).Any(i=>p[i*4+3]!=255))||
            Frames is not{Length:328}||Frames.Any(i=>i<0||i>=Pictures.Length)||MovieClock is not{Length:328}||MovieClock.Any(v=>v>2)||
            ReturnClock is not{Length:189}||ReturnClock.Any(v=>v>2)||ReturnBrightness is not{Length:189}||ReturnBrightness.Any(v=>v>15))
            throw new InvalidDataException("Invalid complete Nail fusion film.");
    }
}

public sealed partial class PcSession
{
    // Native39 pans the camera to the waiting Gohan/Frieza NPC formation;
    // the walking player remains at Nail until the battle request places it.
    // Older PC saves already store that next position, so suppress only this
    // transitional player view without changing their saved coordinates.
    internal bool NailFusionReturnHidesPlayer=>State.Story?.Frieza?.Phase==PcFirstFriezaPhase.ResumeFieldFade;
    internal bool NailFusionFilmField=>State.Story?.Frieza is{FusionCadence:1,Phase:PcFirstFriezaPhase.BeforeFusion or PcFirstFriezaPhase.Blink or PcFirstFriezaPhase.FusionFadeOut};
    internal bool NailFusionDimBackground=>State.Story?.Frieza is{FusionCadence:1} n&&
        (n.Phase==PcFirstFriezaPhase.Blink&&n.Timer>=1||n.Phase==PcFirstFriezaPhase.FusionFadeOut);
    internal long? NailFusionDrawClock=>State.Story?.Frieza is{FusionCadence:1} n?State.Ticks+n.FusionClockOffset:null;
    internal int NailFusionReturnMosaic=>State.Story?.Frieza is{FusionCadence:1,Phase:PcFirstFriezaPhase.FusionReturn} n?16-Data.FirstFrieza.FusionFilm!.ReturnBrightness[n.Timer]:1;
    internal bool HoldNailBeforeFusionScene=>State.Story?.Frieza is{FusionCadence:1,Phase:PcFirstFriezaPhase.FusionFadeOut};
    private bool TickNailFusionFilm()
    {
        if(State.Story?.Frieza is not{FusionCadence:1} n||n.Phase is not(PcFirstFriezaPhase.BeforeFusion or PcFirstFriezaPhase.Blink or PcFirstFriezaPhase.FusionFadeOut or PcFirstFriezaPhase.Fusion or PcFirstFriezaPhase.FusionReturn))return false;
        var film=Data.FirstFrieza.FusionFilm!;
        var code=n.Phase==PcFirstFriezaPhase.Fusion?film.MovieClock[n.Frame]:n.Phase==PcFirstFriezaPhase.FusionReturn?film.ReturnClock[n.Timer]:
            n.Phase==PcFirstFriezaPhase.FusionFadeOut&&n.Timer==4?(byte)0:(byte)1;
        var prior=State.Ticks+n.FusionClockOffset;State.Ticks++;
        var next=code==0?prior:code==1?prior+1:((prior+2)&~255L)-2;
        n.FusionClockOffset=checked((int)(next-State.Ticks));
        void Go(PcFirstFriezaPhase phase){n.Phase=phase;n.Timer=0;}
        switch(n.Phase)
        {
            case PcFirstFriezaPhase.BeforeFusion:if(++n.Timer==48)Go(PcFirstFriezaPhase.Blink);break;
            case PcFirstFriezaPhase.Blink:
                if(++n.Timer==68){n.BlinkHidden=false;QuestFlag(28,true);Go(PcFirstFriezaPhase.FusionFadeOut);}
                else n.BlinkHidden=n.Timer is>=2 and<=65&&((State.Ticks+n.FusionClockOffset-1)&2)==0;
                break;
            case PcFirstFriezaPhase.FusionFadeOut:if(++n.Timer==5)Go(PcFirstFriezaPhase.Fusion);break;
            case PcFirstFriezaPhase.Fusion:if(++n.Frame==film.Frames.Length)Go(PcFirstFriezaPhase.FusionReturn);break;
            case PcFirstFriezaPhase.FusionReturn:
                if(++n.Timer==film.ReturnBrightness.Length)
                {
                    // The shared reward/resume owner retains its established
                    // legacy sentinel, rather than replaying any old outcome.
                    n.Frame=Data.FirstFrieza.FusionFrames.Length;Go(PcFirstFriezaPhase.PowerDialogue);StartMessage(255);
                }
                break;
        }
        return true;
    }
}
