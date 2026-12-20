using DbzLotss.RemakeCore.Content.Effects;

internal static class CameraRasterProfileChecks
{
    public static int Run()
    {
        var checks=0;
        void Check(bool value){if(!value)throw new InvalidOperationException("Camera profile matched outside its qualified context");checks++;}
        void Reject(EffectCameraRasterData data){try{data.Validate();}catch(InvalidDataException){checks++;return;}throw new InvalidOperationException("Malformed camera profile accepted");}
        var context=new EffectCameraRasterContext(8,1,4,0,0,0,0,0,0,8,5,0,1,0,0);
        var before=new EffectCameraScrollState(256,0,256,344);var after=new EffectCameraScrollState(256,1016,256,338);
        var profile=new EffectCameraRasterProfile(context,before,after,[new(111*256,2,1,0),new(112*256,2,256,1016),new(112*256,3,256,338)]);
        var data=new EffectCameraRasterData{Profiles=[profile]};data.Validate();checks++;
        Check(data.Find(context,before,after)==profile);
        Check(data.Find(context with{Player=2},before,after) is null);
        Check(data.Find(context with{Clock51Phase=1},before,after) is null);
        Check(data.Find(context,before with{FarY=343},after) is null);
        Check(data.Find(context,before,after with{NearY=1015}) is null);
        Reject(new(){Profiles=[profile,profile]});
        Reject(new(){Profiles=[profile with{Context=context with{Clock51Phase=12}}]});
        Reject(new(){Profiles=[profile with{Scrolls=[new(0,1,0,0)]}]});
        Reject(new(){Profiles=[profile with{Scrolls=[new(256*239,3,256,338)]}]});
        Reject(new(){Profiles=[profile with{Scrolls=[new(20,3,256,338),new(19,2,256,1016)]}]});
        Reject(new(){Profiles=[profile with{Scrolls=[new(0,2,256,1016)]}]});
        return checks;
    }
}
