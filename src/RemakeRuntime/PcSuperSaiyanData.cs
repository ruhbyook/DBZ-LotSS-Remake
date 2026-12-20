namespace DbzLotss.RemakeRuntime;

// Finite resolved arena/caption records, with real player-confirmation gates.
public sealed record PcSuperSaiyanGate(int Frame,int Message);
public sealed record PcSuperSaiyanTrack(int Player,int KnockoutMask,int Clip,string?[] Captions,PcSuperSaiyanGate[] Gates);
public sealed record PcSuperSaiyanCaptionImage(string Sha256,byte[] Pixels);
public sealed class PcSuperSaiyanData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int NativeSceneVersion {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,PcSuperSaiyanCaptionImage>? CaptionOverrides {get;set;}
    public int[] Players {get;set;}=[];
    public PcSuperSaiyanTrack[] Tracks {get;set;}=[];
    public static void Validate(PcGameData data)
    {
        if(data.SuperSaiyan is not{} scenes){if(data.Format=="lotss-pc-content-58")throw new InvalidDataException("Missing Super Saiyan assets.");return;}
        if(data.Format!="lotss-pc-content-58"||data.BattleArtwork?.Skills is not{} bank||scenes.Players is null||!scenes.Players.SequenceEqual(new[]{0,57,58})||scenes.Tracks is null||scenes.Tracks.Length!=381||scenes.Tracks.Any(t=>t is null)||
            !scenes.Tracks.Select(t=>(t.Player,t.KnockoutMask)).Order().SequenceEqual((from p in scenes.Players from mask in Enumerable.Range(1,127) select(p,mask)).Order()))throw new InvalidDataException("Invalid Super Saiyan tracks.");
        if(scenes.NativeSceneVersion is<0 or>1||scenes.NativeSceneVersion!=0&&data.NativeBattleGraphics is null)throw new InvalidDataException("Invalid native transformation scene version.");
        var images=data.Images.ToDictionary(i=>i.Id,StringComparer.Ordinal);
        foreach(var track in scenes.Tracks)
        {
            if(track.Clip<0||track.Clip>=bank.Clips.Length||track.Captions is null||track.Gates is null)throw new InvalidDataException("Invalid Super Saiyan clip.");
            var clip=bank.Clips[track.Clip];var frames=clip.FrameCount;
            if(track.Captions.Length!=frames||track.Captions.All(id=>id is null)||track.Captions.Any(id=>id is not null&&(!images.TryGetValue(id,out var im)||im.Width!=144||im.Height!=48))||track.Gates.Length is <1 or >16||
                track.Gates.Any(g=>g is null||g.Frame<0||g.Frame>=frames||track.Captions[g.Frame] is null||g.Message is <285 or >289)||!track.Gates.Select(g=>g.Frame).SequenceEqual(track.Gates.Select(g=>g.Frame).Distinct().Order())||
                !bank.DeferredClipValidation&&clip.Visuals.Frames.Any(f=>f.LeftColumns!=0||f.RightColumns!=0||f.Overlays.Length!=1||f.Fills.Length!=1))throw new InvalidDataException("Invalid Super Saiyan caption/gate frames.");
        }
        if(scenes.CaptionOverrides is{} replacements)
        {
            var owned=scenes.Tracks.SelectMany(t=>t.Captions).Where(id=>id is not null).ToHashSet(StringComparer.Ordinal);
            foreach(var (id,image) in replacements)
                if(!owned.Contains(id)||image?.Pixels is not{Length:144*48*4}||
                    Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(image.Pixels))!=image.Sha256)
                    throw new InvalidDataException("Invalid Super Saiyan caption replacement.");
        }
    }
}

public sealed record PcSuperSaiyanVisual(int Player,int KnockoutMask);
public sealed partial class PcSession
{
    private static void ValidateSuperSaiyanVisuals(PcSave s)
    {
        if(s.Battle?.SuperSaiyanVisuals is not{} visuals)return;
        var b=s.Battle;
        if(b.Encounter!=86||s.Story?.FinalFrieza is not{Phase:PcFinalFriezaPhase.Battle}||visuals.Count is <1 or >1||
            visuals.Any(pair=>pair.Key<0||pair.Key>=b.Events.Count||pair.Value is null||pair.Value.Player is not(0 or 57 or 58)||pair.Value.KnockoutMask is <1 or >127||b.Events[pair.Key].Kind!=PcBattleEventKind.SuperSaiyan||b.Events[pair.Key].EnemyActor))
            throw new InvalidDataException("Invalid saved Super Saiyan display request.");
    }
}

public sealed partial class PcSession
{
    public PcSuperSaiyanTrack? ActiveSuperSaiyan=>State.Battle?.Presentation?.SuperSaiyanTrack is{} track?Data.SuperSaiyan!.Tracks[track]:null;
    public bool SuperSaiyanNeedsConfirmation=>NativeSuperSaiyanSceneActive?SuperSaiyanSceneGate is{Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation}:ActiveSuperSaiyan is{} track&&State.Battle!.Presentation is{} p&&p.ConfirmedGates<track.Gates.Length&&track.Gates[p.ConfirmedGates].Frame==p.Frame;
    public void ConfirmSuperSaiyanCaption(bool cancel=false)
    {
        if(!SuperSaiyanNeedsConfirmation)throw new InvalidOperationException("No Super Saiyan caption awaits confirmation.");
        if(NativeSuperSaiyanSceneActive)
        {
            if(cancel&&SuperSaiyanSceneGate?.Kind!=DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation)throw new InvalidOperationException("This transformation page requires confirmation.");
            SetSuperSaiyanSceneInput(!cancel,cancel);return;
        }
        if(cancel)throw new InvalidOperationException("This retained transformation requires its original confirmation.");
        var p=State.Battle!.Presentation!;
        var message=ActiveSuperSaiyan!.Gates[p.ConfirmedGates].Message;
        ConfirmNativeInteractiveMessage(message,0x80,0);
        p.ConfirmedGates++;
    }
    public int? SuperSaiyanAudioHold=>ActiveSuperSaiyan is{} track&&State.Battle!.Presentation is{} p&&p.ConfirmedGates<track.Gates.Length?
        checked((int)((long)(track.Gates[p.ConfirmedGates].Frame+1)*PcAudioBank.SampleRate/60)):null;
}
public static class PcSuperSaiyanRenderer
{
    public static string? Caption(PcSession game)=>game.ActiveSuperSaiyan?.Captions[game.State.Battle!.Presentation!.Frame];
}
