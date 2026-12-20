namespace DbzLotss.RemakeRuntime;

public sealed class PcMap24FilmData
{
    public byte[][] Pictures { get; set; }=[];
    public int[] Frames { get; set; }=[];
    public byte[] Clock { get; set; }=[];
    public byte[] CounterClock { get; set; }=[];
    public int RestoreFrame { get; set; }
    public void Validate()
    {
        if(Pictures is not{Length:>0 and<=256}||Pictures.Any(p=>p is not{Length:256*239*4}||Enumerable.Range(0,256*239).Any(i=>p[i*4+3]!=255))||
            Frames is not{Length:256}||Frames.Any(i=>i<0||i>=Pictures.Length)||Clock is not{Length:256}||Clock.Any(v=>v>2)||
            CounterClock is not{Length:256}||CounterClock.Any(v=>v>1)||RestoreFrame!=68)throw new InvalidDataException("Invalid complete map24 transition.");
    }
}

public sealed partial class PcSession
{
    public long FieldDrawClock=>State.Ticks+State.FieldClockOffset.GetValueOrDefault();
    private void TickMap24Film()
    {
        var n=State.Story!.Map24!;var film=Data.FirstFrieza.Map24Film!;var frame=n.EntryFrame!.Value;
        var prior=FieldDrawClock;var counter=FrameCounter;State.Ticks++;
        var next=film.Clock[frame] switch{0=>prior,1=>prior+1,_=>((prior+2)&~255L)-2};
        State.FieldClockOffset=checked((int)(next-State.Ticks));
        var nextCounter=film.CounterClock[frame]==0?counter:unchecked((ushort)(counter+1));
        State.FrameCounterOffset=unchecked((ushort)(nextCounter-State.Ticks));
        n.EntryFrame=frame+1;
        if(n.EntryFrame==film.RestoreFrame)RestoreMap24ReadyParty();
        if(n.EntryFrame!=film.Frames.Length)return;
        n.Phase=PcMap24Phase.Introduction;StartMessage(261);
        if(State.Dialogue?.Reveal is{} reveal){reveal.Cursor=CurrentDialoguePage!.Text.Length;reveal.Pace=0;reveal.TailTicks=0;}
    }
}
