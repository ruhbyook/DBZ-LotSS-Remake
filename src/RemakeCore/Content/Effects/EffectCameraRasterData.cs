namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectCameraRasterContext(int Effect,int Player,int Enemy,int Backdrop,int Palette,
    int Direction,int Layout,int Clock4FPhase,int Clock51Phase,int CameraFlags,int ImpactTier,
    int Presentation,int Marker,int Pulse0,int Pulse1);
public sealed record EffectCameraScrollState(ushort NearX,ushort NearY,ushort FarX,ushort FarY);
public sealed record EffectCameraRasterProfile(EffectCameraRasterContext Context,
    EffectCameraScrollState Before,EffectCameraScrollState After,EffectBackgroundScroll[] Scrolls);

// Converted presentation data: resolved layer offsets at canvas positions.
// No CPU instructions, machine snapshots or video-port interpreter are stored.
public sealed class EffectCameraRasterData
{
    public const string CurrentFormat="lotss-camera-raster-1";
    public string Format {get;set;}=CurrentFormat;
    public EffectCameraRasterProfile[] Profiles {get;set;}=[];

    public void Validate()
    {
        if(Format!=CurrentFormat||Profiles is null||Profiles.Length is <1 or >16384||
            Profiles.Any(p=>p is null)||Profiles.Select(p=>(p.Context,p.Before,p.After)).Distinct().Count()!=Profiles.Length)
            throw new InvalidDataException("Invalid resolved camera profiles.");
        foreach(var p in Profiles){
            if(p.Context is not{} c||p.Before is not{} before||p.After is not{} after||p.Scrolls is not{Length:>0 and <=128}||
                new[]{c.Effect,c.Player,c.Enemy,c.Backdrop,c.Palette,c.Direction,c.Layout,c.CameraFlags,c.ImpactTier,
                    c.Presentation,c.Marker,c.Pulse0,c.Pulse1}.Any(x=>x is <0 or >255)||
                c.Clock4FPhase is <0 or >3||c.Clock51Phase is <0 or >11||
                new[]{before.NearX,before.NearY,before.FarX,before.FarY,after.NearX,after.NearY,after.FarX,after.FarY}.Any(x=>x>1023))
                throw new InvalidDataException("Invalid camera profile context.");
            var state=before;var previous=-1;
            foreach(var scroll in p.Scrolls){
                if(scroll is null||scroll.Pixel<previous||scroll.Pixel<0||scroll.Pixel>=256*239||
                    scroll.Layer is not(2 or 3)||scroll.X>1023||scroll.Y>1023)
                    throw new InvalidDataException("Invalid resolved camera offset.");
                state=scroll.Layer==2?state with{NearX=scroll.X,NearY=scroll.Y}:state with{FarX=scroll.X,FarY=scroll.Y};
                previous=scroll.Pixel;
            }
            if(state!=after)throw new InvalidDataException("Camera offsets do not reach their declared destination.");
        }
    }

    public EffectCameraRasterProfile? Find(EffectCameraRasterContext context,
        EffectCameraScrollState before,EffectCameraScrollState after)
        =>Profiles.FirstOrDefault(p=>p.Context==context&&p.Before==before&&p.After==after);

    // Reposition a qualified stationary-X camera schedule on its current canvas.
    // Exact profiles keep priority. The row timing stays with the same actors,
    // animation and clock phases; no other actor's schedule is substituted.
    public EffectCameraRasterProfile? TranslateCamera(EffectCameraRasterContext context,
        EffectCameraScrollState rawBefore,EffectCameraScrollState rawAfter,
        EffectCameraRasterProfile? exact=null)
    {
        if(context.Marker is <1 or >255||
            rawBefore.NearX!=rawAfter.NearX||rawBefore.FarX!=rawAfter.FarX)return null;
        static ushort Offset(int value)=>(ushort)(value&1023);
        static EffectCameraScrollState Canvas(EffectCameraScrollState value)=>new(
            Offset(value.NearX),Offset(value.NearY),Offset(value.FarX),Offset(value.FarY));
        var before=Canvas(rawBefore);var after=Canvas(rawAfter);
        var sourceContext=context with{Marker=1};
        var source=exact;
        if(exact is not null&&(exact.Context!=context||exact.Before!=before||exact.After!=after||!HasComboOffsets(exact)))return null;
        foreach(var profile in exact is null?Profiles:[]){
            if(profile.Context!=sourceContext||profile.Before.NearY!=before.NearY||
                profile.Before.FarY!=before.FarY||profile.After.NearY!=after.NearY||
                profile.After.FarY!=after.FarY||profile.Before.NearX!=profile.After.NearX||
                profile.Before.FarX!=profile.After.FarX||!HasComboOffsets(profile))continue;
            // A translated lookup must not guess between different timings.
            if(source is not null)return null;
            source=profile;
        }
        if(source is null)return null;
        var x=rawAfter.NearX;var y=rawAfter.NearY;var fx=rawAfter.FarX;var fy=rawAfter.FarY;
        var firstX=Offset(((x&255)<<8)|((rawBefore.FarY>>8)&248)|((rawBefore.NearX>>8)&7));
        var firstY=Offset(((y&255)<<8)|(x>>8));
        var firstFarX=Offset(((fx&255)<<8)|((y>>8)&248)|((rawBefore.FarX>>8)&7));
        var firstFarY=Offset(((fy&255)<<8)|(fx>>8));
        var states=new (ushort X,ushort Y)[]{
            (firstX,before.NearY),(after.NearX,before.NearY),
            (after.NearX,firstY),(after.NearX,after.NearY),
            (firstFarX,before.FarY),(after.FarX,before.FarY),
            (after.FarX,firstFarY),(after.FarX,after.FarY)};
        var scrolls=source.Scrolls.Select((scroll,index)=>scroll with{
            X=states[index].X,Y=states[index].Y}).ToArray();
        return new(context,before,after,scrolls);
    }

    private static bool HasComboOffsets(EffectCameraRasterProfile profile)
    {
        var s=profile.Scrolls;var b=profile.Before;var a=profile.After;
        return s.Length==8&&s.Take(4).All(x=>x.Layer==2)&&s.Skip(4).All(x=>x.Layer==3)&&
            s[0].Y==b.NearY&&s[1].X==a.NearX&&s[1].Y==b.NearY&&
            s[2].X==a.NearX&&s[3].X==a.NearX&&s[3].Y==a.NearY&&
            s[4].Y==b.FarY&&s[5].X==a.FarX&&s[5].Y==b.FarY&&
            s[6].X==a.FarX&&s[7].X==a.FarX&&s[7].Y==a.FarY;
    }
}
