namespace DbzLotss.RemakeRuntime;

// Offline-resolved fixed story artwork. Interactive captions and gameplay
// stay native; no original CPU state or video hardware snapshot is loaded.
public sealed class PcDendeBlastFilmData
{
    public byte[][] Pictures {get;set;}=[];
    public int[] Frames {get;set;}=[];
    public byte[] Clock {get;set;}=[];
    public byte[] Counter {get;set;}=[];
    public byte[] ReturnBrightness {get;set;}=[];
    public void Validate()
    {
        const int length=256*239*4;
        if(Pictures is not{Length:>0 and<=413}||Pictures.Any(p=>p is not{Length:length}||Enumerable.Range(0,length/4).Any(i=>p[i*4+3]!=255))||
            Frames is not{Length:413}||Frames.Any(i=>i<0||i>=Pictures.Length)||
            Clock is not{Length:413}||Clock.Any(i=>i>1)||Counter is not{Length:413}||Counter.Any(i=>i is not(0 or 1 or 5))||
            ReturnBrightness is not{Length:34}||ReturnBrightness.Any(i=>i>15)||ReturnBrightness[0]!=15||ReturnBrightness[^1]!=0)
            throw new InvalidDataException("Invalid Dende blast artwork/timing.");
    }
}
