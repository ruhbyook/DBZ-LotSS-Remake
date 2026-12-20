namespace DbzLotss.RemakeRuntime;

public sealed record PcFlightFrame(int Scale,int ScreenMask);
public static class PcSaiyanFlight
{
    public static IReadOnlyList<PcFlightFrame> Frames { get; }=Build();
    private static PcFlightFrame[] Build()
    {
        // Resolved class-four curve04:8D47; ordinary named motion data.
        (int Threshold,int Step)[] curve=[(192,4),(160,6),(128,8),(64,12),(0,16),(160,0),(160,0),(160,0)];
        var frames=new List<PcFlightFrame>();var scale=256;var previous=256;var stage=0;var mask=17;
        for(var clock=0;clock<2048;clock++)
        {
            var view=previous;previous=scale;var more=true;
            if(clock>=16)
            {
                if(scale!=0)
                {
                    var row=curve[stage];if(row.Threshold>=scale&&stage<7)stage++;
                    scale=(scale-row.Step)&65535;
                    if(scale>=32768)scale=0;
                    else {frames.Add(new(view,mask));continue;}
                }
                if((clock&255)>=96)more=false;
                else if((clock&7)==0)mask=(clock&8)==0?1:0;
            }
            frames.Add(new(view,mask));if(!more)return frames.ToArray();
        }
        throw new InvalidDataException("Unbounded Saiyan flight.");
    }
}
