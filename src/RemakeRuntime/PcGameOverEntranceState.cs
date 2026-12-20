using System.Text.Json;
using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;
// Current projected instances and displayed instances are distinct: A961 uploads
// the previous object list before A898/ABB5 prepares the next source frame.
public sealed class PcGameOverEntranceState
{
    public long Frames { get; set; }
    public long StartTicks { get; set; }
    public ushort InitialRandom { get; set; }
    public ushort Counter { get; set; }
    public PcGameOverParticles Particles { get; set; }=new();
    public PcGameOverParticle[] Pending { get; set; }=[];
    public PcGameOverParticle[] Displayed { get; set; }=[];
    public int? PendingActor { get; set; }
    public int? DisplayedActor { get; set; }
    [JsonIgnore]
    public bool ManualWait=>Frames is>=384 and<449;
    public static PcGameOverEntranceState Begin(ushort random,long ticks)
    {
        var n=new PcGameOverEntranceState{InitialRandom=random,StartTicks=ticks,Particles=PcGameOverParticles.Begin(random),Counter=1};
        n.Pending=n.Particles.ProjectEarly(0);return n;
    }
    public void Advance(byte[] sine)
    {
        var next=checked(Frames+1);
        if(next<384)
        {
            Displayed=Pending;DisplayedActor=PendingActor;
            Pending=Particles.ProjectEarly((int)next);PendingActor=next>=128?(int)next:null;Counter=checked((ushort)(next+1));
        }
        else if(next==384)
        {Displayed=Pending=[];DisplayedActor=PendingActor=null;Particles.PrepareRadial();Counter=384;}
        else if(next<449){Displayed=Pending=[];}
        else if(next==449)
        {Displayed=[];Pending=Particles.ProjectRadial(0x180,sine);Counter=0x181;}
        else if(next<641)
        {Displayed=Pending;var counter=0x180+(int)next-449;Pending=Particles.ProjectRadial(counter,sine);Counter=checked((ushort)(counter+1));}
        else if(next==641)
        {
            // A71E first displays portrait objects alone. AB96 resets phase
            // bytes only; the retained amplitudes/angles must survive.
            Displayed=[];Particles.PrepareRadial();Pending=Particles.ProjectRadial(0x241,sine);Counter=0x242;
        }
        else
        {Displayed=Pending;Pending=Particles.ProjectRadial(Counter,sine);Counter=unchecked((ushort)(Counter+1));}
        Frames=next;
    }
    public void Validate(PcGameOverState parent,PcSave save,PcGameOverEntranceArtwork art)
    {
        if(Frames<0||Frames>long.MaxValue/2||StartTicks<0||StartTicks>save.Ticks||
            save.Ticks!=StartTicks+Frames-Math.Clamp(Frames-384,0,65)||
            (parent.Phase==PcGameOverPhase.Entrance?(Frames>=641||parent.Frame!=0):
            parent.Phase==PcGameOverPhase.Lettering?Frames!=641+parent.Frame:
            parent.Phase!=PcGameOverPhase.Hold||Frames<684||parent.Frame!=43))
            throw new InvalidDataException("Invalid native GameOver entrance clock.");
        if(Particles is null||save.AttackRandom!=Particles.Random||Particles.Early is not{Length:32}||Particles.Radial is not{Length:15}||Pending is null||Displayed is null||
            Pending.Length>16||Displayed.Length>16||Pending.Concat(Displayed).Any(p=>p is null||p.X is<0 or>255||p.Y is<0 or>255||p.Layout<0||p.Layout>=(Frames<384?16:12))||
            Counter!=unchecked((ushort)(Frames<384?Frames+1:Frames<449?384:Frames<641?0x181+Frames-449:0x242+Frames-641))||
            PendingActor!=(Frames is>=128 and<384?(int?)Frames:null)||DisplayedActor!=(Frames is>=129 and<384?(int?)(Frames-1):null))
            throw new InvalidDataException("Invalid native GameOver source residency.");
        // Complete deterministic validation covers entrance and initial settled
        // owner. Long permanent holds retain bounded safe graphics state rather
        // than replaying an unbounded history on every save load.
        if(Frames<=684)
        {
            var expected=Begin(InitialRandom,StartTicks);for(var i=0;i<Frames;i++)expected.Advance(art.Sine);
            if(JsonSerializer.Serialize(expected)!=JsonSerializer.Serialize(this))throw new InvalidDataException("Native GameOver entrance history disagrees with its source seed.");
        }
        else if(Pending.Length>5||Displayed.Length>5||Pending.Concat(Displayed).Any(p=>p.Layout<6)||
            Particles.Radial.Where((p,i)=>i%3==0&&p>=12).Any())
            throw new InvalidDataException("Invalid native GameOver held particle state.");
    }
}
