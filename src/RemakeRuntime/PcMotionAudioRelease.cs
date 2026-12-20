using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed class PcMotionAudioRelease
{
    public int Clip {get;set;}
    // Absolute60Hz position in the original finite phrase, starting at the
    // existing movie boundary. This clock owns sound only, never pictures.
    public int Frame {get;set;}
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcMotionAudioRelease? MotionAudioRelease {get;set;}
}

public static class PcMotionAudioReleaseData
{
    public sealed record ReleaseProfile(int PcmFrames,int NonzeroEnd);
    // Exact lengths and exclusive final nonzero stereo-frame positions from
    // qualified1550bank14342 plus8group clocks14357/14358. No PCM changes or source wait are introduced.
    private static readonly IReadOnlyDictionary<string,ReleaseProfile> releases=new Dictionary<string,ReleaseProfile>
    {
        // Source14672 and PCM14680 exact first/rest grouped enemy phrases.
        ["battle-motion-98B0FE65B85492587D2B2852D7C401AB7C42D1A33F098C6FE94018A7ED6017FB"]=new(301866,294736),
        ["battle-motion-FA4A121C0DB52AE9E248B96EB3F49AF7F774325FD76961B2204E317101453A3F"]=new(73066,52806),
        // Source14530/14531 and PCM14534 retain the alternate entry-parity cues.
        ["battle-motion-3C9573654ECDBB94B4E59EC40E8F9C9B51A8657B00F22B3066B198A305E59373"]=new(155733,140018),
        ["battle-motion-5F1DE11E9A16CCC9DE455BC66A9C50970BFCF5781177BA3FCF0F386AFC861AF9"]=new(147200,140018),
        // Source14516/PCM14521 measures the two additional shockwave phrases.
        ["battle-motion-87532E71B605B9788755D809E244E67C25EFFE24CFC50A39D1D8CE3F0215CC8B"]=new(158933,128258),
        ["battle-motion-5CDC670E7FFE725D1435C475A92F1E73402F13AE22467CADB72FC192E1022057"]=new(155733,140018),
        // Source14432/PCM14434: Time Freeze has only quiet post-movie padding.
        ["battle-motion-5309E8C35EDA786085AE214BC5C69872562189D9F0B152AE4FBE593A77CD51C7"]=new(98666,53700),
        // Source14414/PCM14416: measured finite ordinary Barrage phrases.
        ["battle-motion-F8E728F6CD67DCD04E5A7DD38D8218555E69ED2190813A3958A7C22D35018A8A"]=new(296000,281884),
        ["battle-motion-9BEE14E2DFEC0848978E1EC7488764C0C08CA759B6E37E118C1B6C03D96D5243"]=new(302933,284572),
        ["battle-motion-BFFC729C5BA9639D06B25F1C3EC4ED73707F4FFC37B005090932BA21F257CE76"]=new(310933,292596),
        ["battle-motion-FE6E18E53CA2221EB42479D25501C86A694274BB2B4D428642B2BDBFECED1837"]=new(382933,375967),
        // Source14394/PCM14398: no audible tail after583; retain all6400quiet samples.
        ["battle-motion-FDBD4F5392096B87B804B94B7CCAE304A3AA9E0D96F5ED1639A6A7D0D5D68796"]=new(317333,298952),
        ["battle-motion-521ADB82CE0ACA2E88A9AF05A302AEF5D42364279F2F3FEA5430289D80B30748"]=new(278400,250181),
        ["battle-motion-6622FD59F0948080F0E83C12F7CC2916B3E5B301E6FA3BAA29C75F9E2DE95DCC"]=new(324800,317527),
        ["battle-motion-AB83E8042126A0DCA5FCB16C56136CEF09D137E07BF6B2BADC8B13815E6B8348"]=new(357866,350816),
        ["battle-motion-71FBABEB8BF7AF24982B2FA10414156623A3C788CCF6ACED2924258BFD000078"]=new(270933,245683),
        ["battle-motion-73BA1F67E2454352F25670417172C26A727ED13CFEE9F6EEDB5EF55978D1AD24"]=new(144533,137440),
        ["battle-motion-861A943CE893E05BDE4F68C650FBE76A0FF13E272DE68E0C23D3D778E4D6C1E2"]=new(158400,151457),
        ["battle-motion-89F363ECAFBD96CBCD3B6ACED69893B56E4E79CBF8BEF2996012D034608CDF89"]=new(192000,184865),
        ["battle-motion-B6831529314170E1114F33E88E891D77E305B06DB35C61B2D395D25A02A59C4F"]=new(144533,137440),
        ["battle-motion-61C8F8ED65D8148547B2D6097BC2070AAE79CD6166412A604B926ECD99CDADA6"]=new(212266,205271),
        ["battle-motion-C070F0626267505B6FD8B813A8B65886D462BB9E6B11471E2F72665ECD723A06"]=new(147200,140018),
        ["battle-motion-EACB6660DF86D7E339170FBC7D262BF995C5588BFF1817B62D2C27A97EFEA31F"]=new(164266,138694),
        ["battle-motion-5B44B8D47478FF335D9C4D36271CF9B73E854F1447E4C949E94EFB50C1FCE3F2"]=new(301333,281882),
        ["battle-motion-73220F6199A3BB0C9358B521FBB7D3F6219FA37D440927A095D1CB2E77D152E0"]=new(301866,294760),
        ["battle-motion-EAAF0C5C4C0112CD82F4A56D8F8AC84551310A544A827D0D6D6DC1DBAA7BB70B"]=new(298666,271286),
        ["battle-motion-8C1BC65B94572126B128CA6AC953E14AEB2C6FD5EEABF2B3422330DF4A4E885A"]=new(306666,279228),
        ["battle-motion-07A6A1F836DEC5183BBD151EA5E20F4C2E3CD206DB1A373CD476AF454AA5DF36"]=new(370133,362783),
        ["battle-motion-D06DD3A3615F6BD2B7D6B683864A671D0BB2037E197918F329E4AFC0D4AEEB72"]=new(382933,375967),
        ["battle-motion-6CD48820B7E068F53FF132577E485CADB19F0BA33BEF07276C36AC4F98485E9F"]=new(387733,380767),
        ["battle-motion-6700BAB9431FBABB87B3B147DF08FF2F33DEB6CA412A514E79645FB364863C84"]=new(392533,385567),
        ["battle-motion-895D0C97B7F79EAB48E690A6B6518D9A2FCCD7350EC4F5D1D51F9FD5C65F85E8"]=new(395733,388510)
    };
    public static ReleaseProfile Release(PcMotionClip motion)
        =>releases.TryGetValue(PcBattleAudioPlayback.Key(motion),out var profile)?profile:throw new InvalidDataException("Unqualified finite motion sound clock.");
    public static bool HasAudibleRelease(PcMotionClip motion)=>Release(motion).NonzeroEnd>(long)motion.Frames.Length*PcAudioBank.SampleRate/60;
    public static int ReleaseEndFrame(PcMotionClip motion)=>checked((int)(((long)Release(motion).PcmFrames*60+PcAudioBank.SampleRate-1)/PcAudioBank.SampleRate));
    public static void ValidateReleaseBound(PcMotionClip motion)
    {
        var profile=Release(motion);var sceneSamples=(long)motion.Frames.Length*PcAudioBank.SampleRate/60;
        // Include all quiet padding in the proof. The longest total release
        // is74134samples, less than the conservative next17/18movie bound84800.
        if(profile.NonzeroEnd<1||profile.NonzeroEnd>profile.PcmFrames||profile.PcmFrames<sceneSamples||profile.PcmFrames-sceneSamples>=159L*PcAudioBank.SampleRate/60)
            throw new InvalidDataException("A qualified motion release can overlap the completion of another qualified motion movie.");
    }
}

public sealed partial class PcSession
{
    private PcMotionClip NormalMenuReleaseMotion(PcMotionAudioRelease release)=>Data.BattleArtwork!.Skills!.Clips[release.Clip].Motion;
    public int? MotionAudioReleasePosition=>State.MotionAudioRelease is{} release?checked((int)((long)release.Frame*PcAudioBank.SampleRate/60)):null;
    public string? MotionAudioReleaseCue=>State.MotionAudioRelease is{} release?PcBattleAudioPlayback.Key(NormalMenuReleaseMotion(release)):null;
    public void TickMotionAudioRelease()
    {
        TickNativeFiniteAudioReleases();
        TickNativeEffectAudio();
        TickFieldFlightAudio();
        if(State.MotionAudioRelease is not{} release)return;
        if(++release.Frame>=PcMotionAudioReleaseData.ReleaseEndFrame(NormalMenuReleaseMotion(release)))State.MotionAudioRelease=null;
    }
    private void BeginMotionAudioRelease(PcBattlePresentation presentation)
    {
        if (presentation.NativeSkill?.Audio is not null)
        {
            BeginNativeFiniteAudioRelease(presentation);
            return;
        }
        var selectedClip=presentation.NativeSkill?.ReleaseClip??presentation.SkillClip;
        if(selectedClip is not{} clip||presentation.NativeSkill is null&&State.Battle!.SkillVisuals?.GetValueOrDefault(presentation.Event)?.Scene is not(PcNormalMenuSkillContext.Scene or PcGroupedKiContext.Scene or PcOrdinaryBarrageContext.Scene or PcSyougekihaContext.Scene or PcGroupedExplosionContext.Scene))return;
        var motion=Data.BattleArtwork!.Skills!.Clips[clip].Motion;PcMotionAudioReleaseData.ValidateReleaseBound(motion);
        if(!PcMotionAudioReleaseData.HasAudibleRelease(motion))return;
        // Existing audible owners retain their prior picture bound. Scene23
        // starts its only audible tail after461pictures, then its125-picture
        // continuation outlasts that105-tick total tail and starts no new one.
        if(State.MotionAudioRelease is not null)throw new InvalidOperationException("An older qualified motion release outlived its proven finite boundary.");
        State.MotionAudioRelease=new(){Clip=clip,Frame=motion.Frames.Length};
    }
    private static void ValidateMotionAudioRelease(PcGameData data,PcSave state)
    {
        if(state.MotionAudioRelease is not{} release)return;
        if(data.BattleArtwork?.Skills is not{} bank||(uint)release.Clip>=bank.Clips.Length||!bank.Tracks.Any(t=>(t.Scene is PcNormalMenuSkillContext.Scene or PcGroupedKiContext.Scene or PcOrdinaryBarrageContext.Scene or PcSyougekihaContext.Scene or PcGroupedExplosionContext.Scene)&&t.Clip==release.Clip))throw new InvalidDataException("Saved motion release has no qualified scene.");
        var motion=bank.Clips[release.Clip].Motion;PcMotionAudioReleaseData.ValidateReleaseBound(motion);
        if(!PcMotionAudioReleaseData.HasAudibleRelease(motion)||release.Frame<motion.Frames.Length||release.Frame>=PcMotionAudioReleaseData.ReleaseEndFrame(motion))throw new InvalidDataException("Invalid saved qualified motion sound release clock.");
        // The host's independently capped picture debt can lead this sound
        // clock after a hitch. Validate this owner's own exact interval;
        // BeginMotionAudioRelease separately refuses any real slot overlap.
    }
}

public sealed partial class PcBattleAudioPlayback
{
    private PcMotionAudioRelease? motionReleaseOwner;
    private void SynchronizeMotionAudioRelease(PcSession game)
    {
        var release=game.State.MotionAudioRelease;if(ReferenceEquals(release,motionReleaseOwner))return;
        motionReleaseOwner=release;if(release is null)return;
        var cue=game.MotionAudioReleaseCue!;if(!bank.Contains(cue))return;
        // The live voice already contains its finite tail. Promotion must not
        // start it again; a fresh mixer/restore starts at the saved offset.
        var promoted=owner is PcBattlePresentation prior&&(prior.SkillClip==release.Clip||prior.NativeSkill?.ReleaseClip==release.Clip)&&(prior.Frame==prior.Frames||prior.SyougekihaResultCaption is not null&&prior.Frame==prior.Frames-1)&&ActiveCue==cue&&mixer.EffectPosition(cue) is not null;
        if(!promoted)mixer.PlayEffect(cue,game.MotionAudioReleasePosition!.Value);
    }
}
