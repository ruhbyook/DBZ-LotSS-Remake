using DbzLotss.RemakeCore.Battle.Power;
namespace DbzLotss.RemakeRuntime;

// Native PC particle coordinates only. Source display uploads precede the
// next projection: an owner must retain the displayed instances separately.
public sealed record PcGameOverParticle(int Layout,int X,int Y);
public sealed class PcGameOverParticles
{
    public ushort Random { get; set; }
    public byte[] Early { get; set; }=new byte[32];
    public byte[] Radial { get; set; }=new byte[15];
    private byte Next(){Random=CardSetupGenerator.AdvanceRng(Random);return(byte)Random;}
    public static PcGameOverParticles Begin(ushort seed)
    {
        var state=new PcGameOverParticles{Random=seed};
        for(var x=30;x>=0;x-=2){state.Early[x]=state.Next();state.Early[x+1]=state.Next();}return state;
    }
    // Source00:A898. Results are in foreground-first native ordering.
    public PcGameOverParticle[] ProjectEarly(int counter)
    {
        if(Early.Length!=32)throw new InvalidDataException("Invalid GameOver early particle state.");
        var result=new List<PcGameOverParticle>();
        for(var x=30;x>=0;x-=2)
        {
            var motion=(x&7)+2;if(counter>=256)motion<<=3;motion=(motion+(counter&3))>>2;
            var total=Early[x+1]+motion;Early[x+1]=(byte)total;if(total>255)Early[x]=Next();
            result.Add(new(x/2,Early[x+1],Early[x]));
        }
        return result.ToArray();
    }
    public void PrepareRadial()
    {if(Radial.Length!=15)throw new InvalidDataException("Invalid GameOver radial state.");for(var x=0;x<15;x+=3)Radial[x]=(byte)(128+x*2/3);}
    // Source00:A8E9, after the displayed frame has already been uploaded.
    // The actual GameOver path keeps75 negative throughout both radial phases.
    public PcGameOverParticle[] ProjectRadial(int counter,byte[] sine)=>ProjectRadial(counter,sine,negative75:true);
    // Title00:ABB5 selects the alternate branch with75=0. Existing GameOver
    // calls retain the source-negative75 branch without changing their API.
    public PcGameOverParticle[] ProjectRadial(int counter,byte[] sine,bool negative75)
    {
        if(Radial.Length!=15||sine.Length!=128)throw new InvalidDataException("Invalid GameOver radial state.");
        var result=new List<PcGameOverParticle>();
        int Scale(int coordinate,int amplitude)
        {coordinate&=255;var value=sine[coordinate&127]*amplitude>>8;return(coordinate&128)==0?value:(-value)&255;}
        for(var slot=0;slot<15;slot+=3)
        {
            var phase=(int)Radial[slot];
            if((counter&1)==0)
            {
                phase=(phase+1)&255;Radial[slot]=(byte)phase;
                if((phase&127)>=12)
                {
                    var high=(counter>>8)-2-((counter&255)<128?1:0);
                    phase=negative75?0:(((high&255)>>1)|(high>=0?128:0))&128;
                    Radial[slot]=(byte)phase;Radial[slot+1]=128;Radial[slot+2]=Next();
                }
            }
            if((phase&128)!=0)continue;
            var amplitude=Math.Max(0,Radial[slot+1]-8);Radial[slot+1]=(byte)amplitude;
            if(phase>=6)continue;var angle=Radial[slot+2];
            result.Add(new(phase+(negative75?6:0),(Scale(angle,amplitude)+128)&255,(Scale(angle+64,amplitude)+120)&255));
        }
        return result.ToArray();
    }
    public static int CameraAt(int counter)
    {
        var camera=0x140;
        for(var frame=0x80;frame<counter;frame++)
        {
            if(frame<0xE0)
            {if(camera==0x80)continue;var step=(((camera-0x80)>>2)+1+(frame&3))>>2;camera-=step<<1;}
            else
            {var distance=(0x80-camera)&65535;var step=(((distance>>2)+1+(frame&3))>>2)<<1;if(camera<0x8000||camera>=0xFFC0)camera=(camera-step)&65535;}
        }
        return camera;
    }
    public static int PortraitScaleAt(int counter)
    {var scale=0x4000;for(var frame=0x1C0;frame<counter;frame++)scale=scale>0x100?(scale-(scale>>5)-4)&65535:0x100;return scale;}
}
