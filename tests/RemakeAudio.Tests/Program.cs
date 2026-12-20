using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

var cases=0;var refusals=0;
void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);cases++;}
void Reject(Action action,string why)
{try{action();}catch(Exception ex)when(ex is ArgumentException or InvalidDataException or JsonException){refusals++;return;}throw new InvalidOperationException("Accepted "+why);}
var root=Path.Combine(Path.GetTempPath(),"lotss-pcm-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try
{
    byte[] Pcm(params short[] samples){var raw=new byte[samples.Length*2];for(var i=0;i<samples.Length;i++)BinaryPrimitives.WriteInt16LittleEndian(raw.AsSpan(i*2),samples[i]);return raw;}
    object Descriptor(string id,string entry,byte[] raw,int? start=null,int? end=null)=>new{Id=id,Entry=entry,Frames=raw.Length/4,LoopStart=start,LoopEnd=end,Sha256=Convert.ToHexString(SHA256.HashData(raw))};
    var loop=Pcm(-100,100,200,-200,300,-300);var burst=Pcm(32767,-32768,1000,-1000,1500,-1500,2000,-2000);
    string Write(string name,object catalog,params (string,byte[])[] assets)
    {var path=Path.Combine(root,name+".pcaudio");using var zip=ZipFile.Open(path,ZipArchiveMode.Create);void Add(string id,byte[] raw){using var output=zip.CreateEntry(id).Open();output.Write(raw);}Add("audio.json",JsonSerializer.SerializeToUtf8Bytes(catalog));foreach(var (id,raw) in assets)Add(id,raw);return path;}
    object Catalog(object[] clips,int rate=32000,int channels=2,int bits=16,string format="lotss-pc-audio-1")=>new{Format=format,SampleRate=rate,Channels=channels,Bits=bits,Clips=clips};
    var pack=Write("valid",Catalog([Descriptor("loop","pcm/loop.pcm",loop,1,3),Descriptor("burst","pcm/burst.pcm",burst)]),("pcm/loop.pcm",loop),("pcm/burst.pcm",burst));
    // Two identical full phrases followed by a short stereo tail. Include
    // wraparound at both 16-bit extremes and a loop crossing the boundary.
    var phrase = new byte[2048 * 4];
    new Random(266).NextBytes(phrase);
    var repeated = phrase.Concat(phrase).Concat(burst).ToArray();
    var music = Write("phrases", Catalog([Descriptor("song", "pcm/song.pcm", repeated, 100, 4097),
        Descriptor("part", "pcm/part.pcm", phrase)]), ("pcm/song.pcm", repeated), ("pcm/part.pcm", phrase));
    var compact = Path.Combine(root, "compact.pcaudio");
    PcAudioBank.PackPhrases(music, compact);
    Check(new FileInfo(compact).Length < repeated.Length, "Duplicate PCM phrases were stored more than once.");
    foreach (var defer in new[] { true, false })
    {
        var packed = new PcAudioBank(compact, defer);
        Check(packed.Clip("song") is { LoopStart: 100, LoopEnd: 4097 } &&
            Pcm(packed.Clip("song").Samples).SequenceEqual(repeated) &&
            Pcm(packed.Clip("part").Samples).SequenceEqual(phrase), "Packed stereo or loop metadata changed.");
    }
    var broken = File.ReadAllBytes(compact);
    broken[1000] ^= 1;
    File.WriteAllBytes(compact, broken);
    Reject(() => _ = new PcAudioBank(compact, true).Clip("song").Samples, "damaged audio phrase");
    var lazy = new PcAudioBank(pack, deferSamples: true);
    _ = lazy.Clip("loop").Samples;
    var realtime = new PcAudioMixer(lazy) { Realtime = true, Volume = 1 };
    realtime.SetMusic("loop");
    realtime.PlayEffect("burst");
    var firstBuffer = new short[4];
    realtime.Mix(firstBuffer);
    Check(firstBuffer.SequenceEqual(new short[] { -100, 100, 200, -200 }) &&
          realtime.MusicPosition == 2 && realtime.EffectPosition("burst") == 0,
        "A cold effect leaves the current music uninterrupted and retains its first sample");
    _ = lazy.Clip("burst").Samples;
    realtime.Mix(firstBuffer);
    Check(firstBuffer.SequenceEqual(new short[] { 32767, -32768, 1200, -1200 }) &&
          realtime.EffectPosition("burst") == 2,
        "A prepared effect resumes from its first sample alongside continuous music");
    var expanded=Enumerable.Range(0,512).Select(i=>Descriptor(new string('c',65)+i,"pcm/expanded-"+i+".pcm",loop)).ToArray();
    var expandedPack=Write("expanded",Catalog(expanded),Enumerable.Range(0,512).Select(i=>("pcm/expanded-"+i+".pcm",loop)).ToArray());
    var expandedBank=new PcAudioBank(expandedPack);Check(expandedBank.Ids.Count==512&&expandedBank.Ids.All(id=>expandedBank.Clip(id).Samples.Length==6),"A PC sound bank supports more than256 finite clips and a catalog larger than64KiB without changing PCM");
    var bank=new PcAudioBank(pack);Check(bank.Ids.Count==2&&bank.Clip("loop").Samples.SequenceEqual(new short[]{-100,100,200,-200,300,-300}),"PCM little-endian signed stereo decode");
    var mixer=new PcAudioMixer(bank){Volume=1};mixer.SetMusic("loop");var output=new short[14];mixer.Mix(output);
    Check(output.SequenceEqual(new short[]{-100,100,200,-200,300,-300,200,-200,300,-300,200,-200,300,-300}),"Loop intro plays once and end is exclusive");
    var position=mixer.MusicPosition;mixer.SetMusic("loop");Check(mixer.MusicPosition==position,"Repeated cue polling does not restart playback");
    Reject(()=>mixer.SetMusic("missing"),"unknown music");Check(mixer.Music=="loop"&&mixer.MusicPosition==position,"Failed cue switch is atomic");
    mixer.Paused=true;Array.Fill(output,(short)123);mixer.Mix(output);Check(output.All(x=>x==0)&&mixer.MusicPosition==position,"Pause produces silence without advancing score");
    mixer.Paused=false;mixer.Muted=true;mixer.Mix(output);Check(output.All(x=>x==0)&&mixer.MusicPosition!=position,"Mute advances music without output");
    mixer.Muted=false;mixer.SetMusic("burst");mixer.PlayEffect("burst");mixer.Mix(output);Check(output[0]==32767&&output[1]==-32768&&mixer.EffectVoices==0,"Mixing saturates signed samples and retires finite effects");
    Check(output.Skip(8).All(x=>x==0)&&mixer.MusicPosition==4,"Finite music ends in silence without guessed looping");
    mixer.Stop();Check(mixer.Music is null&&mixer.EffectVoices==0,"Stop clears all presentation voices");
    for(var i=0;i<8;i++)Check(mixer.PlayEffect("burst"),"Bounded effect voice accepted");Check(!mixer.PlayEffect("burst")&&mixer.EffectVoices==8,"Full effect queue does not steal or overflow");
    Reject(()=>mixer.Mix(new short[3]),"partial stereo frame");Check(mixer.EffectVoices==8,"Invalid render buffer leaves voices unchanged");
    Reject(()=>mixer.Volume=float.NaN,"NaN volume");Reject(()=>mixer.Volume=1.01f,"high volume");Reject(()=>mixer.Volume=-.01f,"negative volume");
    var a=new PcAudioMixer(bank){Volume=.63f};var b=new PcAudioMixer(bank){Volume=.63f};a.SetMusic("loop");b.SetMusic("loop");a.PlayEffect("burst");b.PlayEffect("burst");
    var whole=new short[20000];a.Mix(whole);var split=new short[whole.Length];var cursor=0;var chunks=new[]{2,14,2048,510,4096};var chunk=0;
    while(cursor<split.Length){var count=Math.Min(chunks[chunk++%chunks.Length],split.Length-cursor);b.Mix(split.AsSpan(cursor,count));cursor+=count;}
    Check(whole.SequenceEqual(split)&&a.MusicPosition==b.MusicPosition,"PCM is exactly independent of stream/render chunk boundaries");
    a.Stop();b.Stop();a.EffectSpeed=b.EffectSpeed=1.375;a.PlayEffect("loop",1);b.PlayEffect("loop",1);a.Mix(whole);cursor=0;chunk=0;
    while(cursor<split.Length){var length=Math.Min(chunks[chunk++%chunks.Length],split.Length-cursor);b.Mix(split.AsSpan(cursor,length));cursor+=length;}
    Check(whole.SequenceEqual(split)&&a.EffectPosition("loop")==b.EffectPosition("loop"),"Fractional accelerated effect playback preserves phase across stream chunks and loop wrapping");
    a.Stop();a.Volume=1;a.EffectSpeed=5;a.PlayEffect("loop",1);var fast=new short[8];a.Mix(fast);
    Check(fast.SequenceEqual(new short[]{200,-200,300,-300,200,-200,300,-300}),"Effect speed preserves the overshoot at source loop boundaries");
    var voices=a.EffectVoices;Reject(()=>a.PlayEffect("burst",-1),"negative effect seek");Check(a.EffectVoices==voices&&!a.PlayEffect("burst",4),"Invalid or ended effect seeks do not add voices");
    foreach(var rate in new[]{double.NaN,double.PositiveInfinity,0,.124,16.01})Reject(()=>a.EffectSpeed=rate,"invalid effect speed");
    Check(a.EffectSpeed==5,"Rejected speed is atomic");

    Check(PcAudioCues.ForPhase(PcPhase.Battle)=="music-2-01"&&PcAudioCues.ForPhase(PcPhase.Victory)=="music-2-02"&&PcAudioCues.ForPhase(PcPhase.Defeat)=="defeat"&&PcAudioCues.ForPhase(PcPhase.Field)is null,"Battle outcomes select audited cues; unmapped field does not invent music");
    var bad=0;
    void Bad(object catalog,params (string,byte[])[] assets){var path=Write("bad"+(bad++),catalog,assets);Reject(()=>new PcAudioBank(path),"malformed PCM pack");}
    Bad(Catalog([]));Bad(Catalog([Descriptor("x","pcm/a.pcm",loop)],channels:1),("pcm/a.pcm",loop));Bad(Catalog([Descriptor("x","pcm/a.pcm",loop)],rate:44100),("pcm/a.pcm",loop));
    Bad(Catalog([Descriptor("x","pcm/a.pcm",loop)],bits:8),("pcm/a.pcm",loop));Bad(Catalog([Descriptor("x","pcm/a.pcm",loop)],format:"spc"),("pcm/a.pcm",loop));
    Bad(Catalog([Descriptor("x","pcm/a.pcm",loop,2,2)]),("pcm/a.pcm",loop));Bad(Catalog([Descriptor("x","pcm/a.pcm",loop,-1,2)]),("pcm/a.pcm",loop));Bad(Catalog([Descriptor("x","pcm/a.pcm",loop,0,4)]),("pcm/a.pcm",loop));Bad(Catalog([Descriptor("x","pcm/a.pcm",loop,0,null)]),("pcm/a.pcm",loop));
    Bad(Catalog([Descriptor("x","pcm/a.pcm",loop)]),("pcm/a.pcm",burst));Bad(Catalog([Descriptor("x","../x.pcm",loop)]),("../x.pcm",loop));
    Bad(Catalog([Descriptor("x","pcm/a.pcm",loop),Descriptor("x","pcm/b.pcm",loop)]),("pcm/a.pcm",loop),("pcm/b.pcm",loop));
    Bad(Catalog([Descriptor("x","pcm/a.pcm",loop)]),("pcm/a.pcm",loop),("pcm/A.pcm",loop));
    Bad(Catalog([new{Id="x",Entry=(string?)null,Frames=3,LoopStart=(int?)null,LoopEnd=(int?)null,Sha256=""}]));
    Reject(()=>PcAudioCues.ValidateGameBank(bank),"incomplete game soundtrack before device startup");
    // The full installed check once accepted unused voice6 but rejected voice7.
    var audibleScore = Pcm(1000, 1000, 2000, 2000);
    var silentStem = Pcm(0, 0, 0, 0);
    PcAudioBank AudibilityBank(string name, int? voice, int[] notes, bool deferred = false, bool silentScore = false)
    {
        var score = silentScore ? silentStem : audibleScore;
        var channel = voice is {} v ? new[] {new PcMusicChannelData("score", "stem", v, 0, notes, [], [], [])} : [];
        var manifest = new {Format="lotss-pc-audio-1",SampleRate=32000,Channels=2,Bits=16,
            Clips=new[]{Descriptor("score","pcm/score.pcm",score),Descriptor("stem","pcm/stem.pcm",silentStem),
                Descriptor("silent-effect","pcm/effect.pcm",silentStem)},MusicChannels=channel};
        return new PcAudioBank(Write(name, manifest, ("pcm/score.pcm",score), ("pcm/stem.pcm",silentStem),
            ("pcm/effect.pcm",silentStem)), deferred);
    }
    foreach(var voice in new[]{6,7})
    {
        var unused = AudibilityBank("unused-voice-"+voice, voice, []);
        Check(unused.ValidateCueAudibility("stem"), "An unused silent voice"+voice+" stem is explicitly accepted");
        Check(!unused.ValidateCueAudibility("score"), "The complete score remains audible with an unused voice"+voice);
        Reject(()=>unused.ValidateCueAudibility("silent-effect"), "Unrelated silent effects cannot borrow a music-stem exception");
        var active = AudibilityBank("active-silent-voice-"+voice, voice, [0]);
        Reject(()=>active.ValidateCueAudibility("stem"), "A keyed-on voice"+voice+" with missing audio is still rejected");
    }
    var deferredStem = AudibilityBank("deferred-unused-seven", 7, [], deferred:true);
    Check(deferredStem.ValidateCueAudibility("stem"), "Deferred loading authenticates and accepts the unused voice7 stem");
    var unregisteredStem = AudibilityBank("unregistered-zero-stem", null, []);
    Reject(()=>unregisteredStem.ValidateCueAudibility("stem"), "A silent clip without source routing metadata is rejected");
    var silentFullScore = AudibilityBank("silent-full-score", 7, [], silentScore:true);
    Reject(()=>silentFullScore.ValidateCueAudibility("score"), "A complete song is never exempted by its silent channel");
    try { unregisteredStem.ValidateCueAudibility("silent-effect"); throw new Exception("Silent effect accepted"); }
    catch(InvalidDataException error) { Check(error.Message.Contains("silent-effect"), "Silent-cue errors identify the failing asset"); }

    var silence = Pcm(new short[10000]);
    var impulse = Pcm(10000, 10000);
    var echoPack = Write("battle-echo", Catalog([
        Descriptor("music-2-01", "pcm/score.pcm", silence, 0, 5000),
        Descriptor("music-2-07", "pcm/score7.pcm", silence, 0, 5000),
        Descriptor("battle-motion-echo", "pcm/impulse.pcm", impulse),
        Descriptor("ordinary", "pcm/ordinary.pcm", impulse)]),
        ("pcm/score.pcm", silence), ("pcm/score7.pcm", silence),
        ("pcm/impulse.pcm", impulse), ("pcm/ordinary.pcm", impulse));
    var echoBank = new PcAudioBank(echoPack);
    PcAudioMixer EchoMixer(string score = "music-2-01")
    {
        var player = new PcAudioMixer(echoBank) { Volume = 1 };
        player.SetMusic(score);
        player.PlayEffect("battle-motion-echo");
        return player;
    }
    var echoWhole = new short[7000];
    var echoSplit = new short[7000];
    var echoA = EchoMixer();
    var echoB = EchoMixer();
    echoA.Mix(echoWhole);
    for (var at = 0; at < echoSplit.Length; at += 14)
        echoB.Mix(echoSplit.AsSpan(at, Math.Min(14, echoSplit.Length - at)));
    Check(echoWhole.SequenceEqual(echoSplit), "Battle echo preserves exact stream chunk parity");
    Check(echoWhole[0] == 10000 && echoWhole[1] == 10000 &&
          echoWhole.Skip(2).Take(2046).All(value => value == 0) &&
          echoWhole[2048] == 585 && echoWhole[2049] == 683 && echoA.EffectVoices == 0,
        "Source-profile stereo echo starts after32ms and survives the effect's natural end");
    Check(echoWhole.Skip(4096).Any(value => value != 0), "Battle echo retains its filtered feedback tail");
    var shortEcho = EchoMixer("music-2-07");
    var shortOutput = new short[1030];
    shortEcho.Mix(shortOutput);
    Check(shortOutput[1024] == 390 && shortOutput[1025] == 488,
        "The alternate score uses its16ms delay and stereo gains");
    var pausedEcho = EchoMixer();
    var firstEcho = new short[2];
    pausedEcho.Mix(firstEcho);
    pausedEcho.Paused = true;
    pausedEcho.Mix(echoSplit);
    Check(echoSplit.All(value => value == 0) && pausedEcho.MusicPosition == 1,
        "Pause freezes the pending battle echo and score together");
    pausedEcho.Paused = false;
    pausedEcho.Mix(echoSplit.AsSpan(0, 2048));
    Check(echoSplit[2046] == 585 && echoSplit[2047] == 683,
        "The delayed sound resumes at its exact position after pause");
    var mutedEcho = EchoMixer();
    mutedEcho.Muted = true;
    mutedEcho.Mix(echoSplit);
    mutedEcho.Muted = false;
    mutedEcho.Mix(firstEcho);
    var afterWhole = new short[2];
    echoA.Mix(afterWhole);
    Check(firstEcho.SequenceEqual(afterWhole), "Mute advances the pending echo without replay on unmute");
    var restartedEcho = EchoMixer();
    restartedEcho.Mix(new short[2]);
    restartedEcho.SetMusic("music-2-01", restart: true);
    restartedEcho.Mix(echoSplit);
    Check(echoSplit.All(value => value == 0), "Restarting a score clears its old battle echo");
    restartedEcho.PlayEffect("ordinary");
    restartedEcho.Mix(echoSplit);
    Check(echoSplit[0] == 10000 && echoSplit.Skip(2).All(value => value == 0),
        "General PCM effects retain their existing dry playback");
    var fullChannel = Pcm(Enumerable.Repeat((short)1000, 10000).ToArray());
    var dryChannel = Pcm(Enumerable.Repeat((short)400, 10000).ToArray());
    var zeroChannel = Pcm(0, 0);
    var routingRows = (5000 * 60 + PcAudioBank.SampleRate - 1) / PcAudioBank.SampleRate;
    var channelData = new PcMusicChannelData("music-2-01", "music5-test", 5, 15,
        [0, 5, 10, 250, 600, 900, 1000, 1100, 2500, 4999],
        Enumerable.Repeat(2, routingRows).ToArray(), Enumerable.Repeat(4, routingRows).ToArray(),
        Enumerable.Repeat(8, routingRows).ToArray());
    var channelDescriptors = new[] {
        Descriptor("music-2-01", "pcm/full.pcm", fullChannel, 1000, 5000),
        Descriptor("music5-test", "pcm/channel.pcm", dryChannel, 1000, 5000),
        Descriptor("lease-zero", "pcm/zero.pcm", zeroChannel) };
    object ChannelCatalog(params PcMusicChannelData[] channels) => new {
        Format = "lotss-pc-audio-1", SampleRate = PcAudioBank.SampleRate, Channels = 2, Bits = 16,
        Clips = channelDescriptors, MusicChannels = channels };
    var channelAssets = new[] { ("pcm/full.pcm", fullChannel), ("pcm/channel.pcm", dryChannel), ("pcm/zero.pcm", zeroChannel) };
    var channelBank = new PcAudioBank(Write("music-channel", ChannelCatalog(channelData), channelAssets));
    var sourcePart = new PcNativeEffectAudioPart(5, "lease-zero", 0, 1, null, null, channelBank.Checksum("lease-zero"));
    var channelCommands = new PcNativeEffectAudioData { Commands = [
        new(15, 1, [new(5, 0)], [sourcePart]), new(128, 1, [], [], Reset: true)] };
    var standaloneChannel = new PcNativeEffectAudioPlayer(channelBank,
        PcNativeEffectAudioPlan.Build(channelCommands, [new(0, 15, 0)]));
    Check(standaloneChannel.EndSample == 1, "The public component player retains its PCM-only duration contract");
    void Route(PcAudioMixer player, bool emit = true, bool reset = false)
    {
        PcNativeEffectAudioRequest[] requests = reset ? [new(0, 15, 0), new(1, 128, 1)] : [new(0, 15, 0) { EmitParts = emit }];
        var plan = PcNativeEffectAudioPlan.Build(channelCommands, requests);
        typeof(PcAudioMixer).GetMethod("SetNativeEffectPlan", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(player, [plan, 0L, false]);
    }
    PcAudioMixer ChannelMixer(PcAudioBank? source = null)
    {
        var player = new PcAudioMixer(source ?? channelBank) { Volume = 1 };
        player.SetMusic("music-2-01");
        return player;
    }
    var channelA = ChannelMixer();
    var channelB = ChannelMixer();
    Route(channelA);
    Route(channelB, emit: false);
    var channelWhole = new short[64];
    var channelSplit = new short[64];
    channelA.Mix(channelWhole);
    for (var at = 0; at < channelSplit.Length; at += 2) channelB.Mix(channelSplit.AsSpan(at, 2));
    Check(channelWhole.SequenceEqual(channelSplit), "Music ownership follows both component and finite-phrase controls across stream chunks");
    Check(channelWhole.Take(8).All(value => value == 1000) && channelWhole.Skip(8).Take(12).All(value => value == 600),
        "Effect15 suppresses only its shared music channel after the observed key-off");
    Check(channelWhole.Skip(20).All(value => value == 1000), "Music returns on its next note after the effect releases its channel");
    var plainChannel = ChannelMixer();
    plainChannel.Mix(channelSplit);
    Check(channelSplit.All(value => value == 1000), "Full recorded music is bit-exact until a shared-channel effect occurs");
    var pausedChannel = ChannelMixer();
    Route(pausedChannel);
    pausedChannel.Mix(new short[8]);
    pausedChannel.Paused = true;
    pausedChannel.Mix(channelSplit);
    Check(channelSplit.All(value => value == 0) && pausedChannel.MusicPosition == 4 && pausedChannel.NativeEffectPosition == 4,
        "Pause freezes music and effect ownership together");
    pausedChannel.Paused = false;
    pausedChannel.Mix(firstEcho);
    Check(firstEcho.All(value => value == 600), "Ownership resumes at the same cut-off after pause");
    var fastChannel = ChannelMixer();
    fastChannel.EffectSpeed = 5;
    Route(fastChannel);
    var fastChannelSamples = new short[12];
    fastChannel.Mix(fastChannelSamples);
    Check(fastChannelSamples.Take(2).All(value => value == 1000) && fastChannelSamples.Skip(2).Take(8).All(value => value == 600) &&
          fastChannelSamples.Skip(10).All(value => value == 1000), "Accelerated effects reclaim music on the actual score clock");
    var mutedChannel = ChannelMixer();
    Route(mutedChannel);
    mutedChannel.Muted = true;
    mutedChannel.Mix(new short[16]);
    mutedChannel.Muted = false;
    mutedChannel.Mix(firstEcho);
    Check(firstEcho.All(value => value == 600), "Muted playback advances music ownership without replaying its earlier note");
    var loopChannel = ChannelMixer();
    loopChannel.Mix(new short[4997 * 2]);
    Route(loopChannel);
    var loopGate = new short[220];
    loopChannel.Mix(loopGate);
    Check(loopGate.Take(4).All(value => value == 1000) && loopGate.Skip(4).Take(202).All(value => value == 600) &&
          loopGate.Skip(206).All(value => value == 1000), "Channel suppression and note recovery cross the score loop boundary");
    var heldChannel = channelData with { ReleaseSamples = Enumerable.Repeat(800, routingRows).ToArray() };
    var heldBank = new PcAudioBank(Write("held-channel", ChannelCatalog(heldChannel), channelAssets));
    var naturalChannel = ChannelMixer(heldBank);
    var resetChannel = ChannelMixer(heldBank);
    Route(naturalChannel);
    Route(resetChannel, reset: true);
    var naturalSamples = new short[2000];
    var resetSamples = new short[2000];
    naturalChannel.Mix(naturalSamples);
    resetChannel.Mix(resetSamples);
    Check(naturalSamples[1200] == 600 && naturalSamples[1800] == 1000 && resetSamples[1200] == 1000,
        "A source reset releases the shared voice and permits the next music note");
    void BadChannel(string name, params PcMusicChannelData[] values) =>
        Reject(() => new PcAudioBank(Write(name, ChannelCatalog(values), channelAssets)), "invalid music channel metadata");
    BadChannel("bad-channel-length", channelData with { ReleaseSamples = [1] });
    BadChannel("bad-channel-cue", channelData with { Cue = "lease-zero" });
    BadChannel("bad-channel-interval", channelData with { ReleaseSamples = new int[routingRows] });
    BadChannel("bad-channel-notes", channelData with { KeyOnSamples = [1, 0] });
    BadChannel("bad-channel-duplicate", channelData, channelData);
    Check(bank.MusicChannels.Count == 0, "Earlier audio banks retain their existing playback without shared-channel metadata");

    var retainedChannel = channelData with {
        ReleaseSamples = Enumerable.Repeat(2000, routingRows).ToArray(),
        RetainActiveEffectFrames = Enumerable.Repeat((bool?)true, routingRows).ToArray() };
    var restartedChannel = retainedChannel with { RetainActiveEffectFrames = Enumerable.Repeat((bool?)false, routingRows).ToArray() };
    var retainedBank = new PcAudioBank(Write("retained-effect", ChannelCatalog(retainedChannel), channelAssets));
    var restartedBank = new PcAudioBank(Write("restarted-effect", ChannelCatalog(restartedChannel), channelAssets));
    var repeatPlan = PcNativeEffectAudioPlan.Build(channelCommands, [new(0, 15, 0), new(1, 15, 1)]);
    var setPlan = typeof(PcAudioMixer).GetMethod("SetNativeEffectPlan", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    var retainedPlayer = ChannelMixer(retainedBank);
    var restartedPlayer = ChannelMixer(restartedBank);
    setPlan.Invoke(retainedPlayer, [repeatPlan, 0L, false]);
    setPlan.Invoke(restartedPlayer, [repeatPlan, 0L, false]);
    retainedPlayer.Mix(new short[2501 * 2]);
    restartedPlayer.Mix(new short[2501 * 2]);
    var suppression = typeof(PcAudioMixer).GetField("musicChannelSuppressed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    Check(!(bool)suppression.GetValue(retainedPlayer)! && (bool)suppression.GetValue(restartedPlayer)!,
        "Retained effects release music on the earlier note while restarted effects keep owning the channel");
    var controlled = typeof(PcAudioMixer).GetField("controlledEffectVoices", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    long SharedStart(PcAudioMixer player)
    {
        var state = ((Array)controlled.GetValue(player)!).GetValue(0)!;
        return (long)state.GetType().GetField("ActiveStart")!.GetValue(state)!;
    }
    Check(SharedStart(retainedPlayer) == 0 && SharedStart(restartedPlayer) == PcNativeEffectAudioPlan.SampleAt(2),
        "The shared effect retains or replaces its PCM according to source admission");
    var incremental = ChannelMixer(retainedBank);
    Route(incremental);
    incremental.Mix(new short[1000 * 2]);
    setPlan.Invoke(incremental, [repeatPlan, 1000L, true]);
    incremental.Mix(new short[1501 * 2]);
    Check(SharedStart(incremental) == 0 && !(bool)suppression.GetValue(incremental)!,
        "Appending a live request preserves the current shared effect and its music release");
    BadChannel("bad-retrigger-frames", channelData with { RetainActiveEffectFrames = [true] });

    PcAudioPlaybackState RoundTrip(PcAudioMixer source)
        => JsonSerializer.Deserialize<PcAudioPlaybackState>(JsonSerializer.Serialize(source.CapturePlayback()))!;
    void SameFuture(PcAudioMixer first, PcAudioMixer restored, string description)
    {
        var expected = new short[9600]; var actual = new short[9600];
        first.Mix(expected);
        for (var offset = 0; offset < actual.Length; offset += 192)
            restored.Mix(actual.AsSpan(offset, 192));
        Check(expected.SequenceEqual(actual), description);
    }
    var saveMusic = new PcAudioMixer(bank) { Volume = .63f, EffectSpeed = 1.375 };
    saveMusic.SetMusic("loop"); saveMusic.PlayEffect("loop", 1); saveMusic.Mix(new short[10]);
    var restoredMusic = new PcAudioMixer(bank) { Volume = .63f, EffectSpeed = 1.375 };
    restoredMusic.RestorePlayback(RoundTrip(saveMusic));
    SameFuture(saveMusic, restoredMusic, "Saved music, effect loop and fractional speed resume at exact stereo samples");

    var saveEcho = new PcAudioMixer(echoBank) { Volume = 1 };
    saveEcho.SetMusic("music-2-01"); saveEcho.PlayEffect("battle-motion-echo"); saveEcho.Mix(new short[1400]);
    var restoredEcho = new PcAudioMixer(echoBank) { Volume = 1 };
    restoredEcho.RestorePlayback(RoundTrip(saveEcho));
    SameFuture(saveEcho, restoredEcho, "Expired effects retain their stereo echo tails across a serialized restore");

    foreach (var saveAt in new[] { 0, 32, 1000, 1200, 2501 })
    {
        var saveChannels = ChannelMixer(retainedBank); Route(saveChannels);
        saveChannels.Mix(new short[saveAt * 2]);
        var restoredChannels = ChannelMixer(retainedBank); Route(restoredChannels);
        restoredChannels.RestorePlayback(RoundTrip(saveChannels));
        SameFuture(saveChannels, restoredChannels,
            "Pending/repeated shared voices, removed music echo and dispatch cursor resume at sample " + saveAt);
    }
    var validPlayback = RoundTrip(restoredEcho);
    var beforeInvalid = JsonSerializer.Serialize(restoredEcho.CapturePlayback());
    Reject(() => restoredEcho.RestorePlayback(validPlayback with { Effects = [null!] }), "null saved effect");
    Reject(() => restoredEcho.RestorePlayback(validPlayback with { NativeFraction = double.NaN }), "invalid saved fraction");
    Reject(() => restoredEcho.RestorePlayback(validPlayback with { Echo = validPlayback.Echo with { Left = [] } }), "short saved delay buffer");
    Reject(() => restoredEcho.RestorePlayback(validPlayback with { Music = validPlayback.Music! with { Sha256 = new string('0', 64) } }), "changed saved PCM asset");
    Check(JsonSerializer.Serialize(restoredEcho.CapturePlayback()) == beforeInvalid,
        "Rejected saved PCM state preserves every live voice, clock and delay buffer");
    var preferences = new PcAudioMixer(echoBank) { Volume = .21f, Muted = true, Paused = true, EffectSpeed = 5 };
    preferences.RestorePlayback(validPlayback);
    Check(preferences.Volume == .21f && preferences.Muted && preferences.Paused && preferences.EffectSpeed == 5,
        "Loading presentation audio preserves current volume, mute, pause and Tab preferences");

    var idleDefinition = new PcNativeEffectAudioCommand(28, 1, [new(7, 0)],
        [new(7, "burst", 0, 4, null, null, bank.Checksum("burst"))]);
    var scoreDefinition = idleDefinition with { Parts =
        [new(7, "loop", 0, 3, 1, 3, bank.Checksum("loop"))] };
    var idleCatalogue = new PcNativeEffectAudioData { Commands = [idleDefinition] };
    var scoreCatalogue = new PcNativeEffectAudioData { Commands = [scoreDefinition] };
    PcNativeEffectAudioHistory SoundHistory(PcNativeEffectAudioCommand selected) => new()
        { Runs = [new(0, 1, [new(0, 28)], [selected], true)] };
    var oldHistory = SoundHistory(idleDefinition);
    var battleHistory = SoundHistory(scoreDefinition);
    oldHistory.Validate(idleCatalogue, scoreCatalogue);
    battleHistory.Validate(idleCatalogue, scoreCatalogue);
    Check(oldHistory.Plan().Segments.Single().Part.Cue == "burst" &&
        battleHistory.Plan().Segments.Single().Part.Cue == "loop",
        "Both source instrument contexts retain their selected saved PCM");
    Reject(() => battleHistory.Validate(idleCatalogue), "battle PCM without its retained catalogue");
    var altered = scoreDefinition with { Parts =
        [scoreDefinition.Parts[0] with { DelaySamples = 1 }] };
    Reject(() => SoundHistory(altered).Validate(idleCatalogue, scoreCatalogue),
        "unqualified saved battle PCM definition");
    var conflict = SoundHistory(idleDefinition);
    conflict.Runs.Add(new(0, 1, [new(0, 28)], [scoreDefinition], true));
    conflict.Validate(idleCatalogue, scoreCatalogue);
    Check(conflict.Plan().Segments.Select(segment=>segment.Part.Cue).SequenceEqual(new[]{"burst","loop"}),
        "Qualified simultaneous instrument contexts retain separate run-owned samples");

    var finalDefinition = scoreDefinition with { AcknowledgeFrames = 2 };
    var finalCatalogue = new PcNativeEffectAudioData { Commands = [finalDefinition] };
    var scoreProfiles = new Dictionary<string, PcNativeEffectAudioData>
        { ["music-2-06"] = finalCatalogue, ["music-2-07"] = scoreCatalogue };
    SoundHistory(finalDefinition).Validate(idleCatalogue, scoreCatalogue, scoreProfiles);
    Check(SoundHistory(finalDefinition).Plan().Dispatches[0].Command == 28,
        "A third retained score context validates and retains its original request");
    Reject(() => SoundHistory(finalDefinition).Validate(idleCatalogue, scoreCatalogue),
        "unretained score-specific definition");
    Reject(() => PcNativeEffectAudioData.ValidateProfiles(new() { NativeEffectAudio = idleCatalogue,
        BattleEffectAudioByMusic = new() { ["music-0-03"] = finalCatalogue } }),
        "field music presented as a converted battle profile");
    Reject(() => PcNativeEffectAudioData.ValidateProfiles(new() { NativeEffectAudio = idleCatalogue,
        BattleEffectAudioByMusic = new() { ["music-2-06"] = null! } }), "null battle profile");

    var changingHistory = new PcNativeEffectAudioHistory
    {
        Frame = 2,
        Runs = [new(0, 1, [new(0, 28)], [scoreDefinition], true),
            new(2, 1, [new(0, 28)], [idleDefinition], true)]
    };
    changingHistory.Validate(idleCatalogue, scoreCatalogue);
    var changingPlan = changingHistory.Plan();
    Check(changingPlan.Segments.Count == 2 &&
        changingPlan.Segments[0].Part == scoreDefinition.Parts[0] &&
        changingPlan.Segments[1].Part == idleDefinition.Parts[0],
        "A score transition keeps the old held sound but gives the next request its current instrument");
    Check(changingPlan.Segments[0].EndSample == changingPlan.Segments[1].StartSample &&
        changingPlan.Segments[1].StartSample == PcNativeEffectAudioPlan.SampleAt(2),
        "New-context effects interrupt the shared physical voice at their normal queue dispatch");
    var changedCopy = JsonSerializer.Deserialize<PcNativeEffectAudioHistory>(JsonSerializer.Serialize(changingHistory))!;
    changedCopy.Validate(idleCatalogue, scoreCatalogue);
    Check(JsonSerializer.Serialize(changedCopy.Plan().Segments) == JsonSerializer.Serialize(changingPlan.Segments),
        "Mixed-context saved sounds retain exact instrument and interruption futures");
    var changingPlayer = new PcNativeEffectAudioPlayer(bank, changingPlan);
    changingPlayer.Seek(PcNativeEffectAudioPlan.SampleAt(2));
    var changedPcm = new short[4];
    for(var frame=0;frame<2;frame++){changingPlayer.Read(out var left,out var right);changedPcm[frame*2]=(short)left;changedPcm[frame*2+1]=(short)right;changingPlayer.Advance(1);}
    Check(changedPcm.SequenceEqual(bank.Clip("burst").Samples.Take(4)),
        "A changed score produces the actual current-context PCM after a saved seek");
    var legacyPlan = PcNativeEffectAudioPlan.Build(scoreCatalogue,
        [new(0,28,0),new(2,28,1)]);
    var sameContext = new PcNativeEffectAudioHistory
        {Frame=2,Runs=[new(0,1,[new(0,28)],[scoreDefinition],true),new(2,1,[new(0,28)],[scoreDefinition],true)]};
    Check(JsonSerializer.Serialize(legacyPlan.Segments)==JsonSerializer.Serialize(sameContext.Plan().Segments) &&
        JsonSerializer.Serialize(legacyPlan.Dispatches)==JsonSerializer.Serialize(sameContext.Plan().Dispatches),
        "Already-saved same-score sound schedules remain byte-for-byte identical");
    var foreignHistory = JsonSerializer.Deserialize<PcNativeEffectAudioHistory>(JsonSerializer.Serialize(changingHistory))!;
    foreignHistory.Runs[1] = foreignHistory.Runs[1] with {Definitions=[finalDefinition]};
    Reject(()=>foreignHistory.Validate(idleCatalogue,scoreCatalogue),"a mixed history containing an unretained instrument definition");

    var score6Pcm = Pcm(Enumerable.Repeat((short)200, 10000).ToArray());
    var stem6Pcm = Pcm(Enumerable.Repeat((short)100, 10000).ToArray());
    var fx6Pcm = Pcm(1000,1000,1000,1000,1000,1000,0,0);
    var sixChannel = new PcMusicChannelData("music-2-01", "stem-six", 6, 0, [0,8,20], [], [], []);
    var sixManifest = new { Format="lotss-pc-audio-1", SampleRate=32000, Channels=2, Bits=16,
        Clips=new[]{Descriptor("music-2-01","pcm/six-score.pcm",score6Pcm,0,5000),
            Descriptor("stem-six","pcm/six-stem.pcm",stem6Pcm,0,5000),
            Descriptor("effect-six","pcm/six-fx.pcm",fx6Pcm)}, MusicChannels=new[]{sixChannel} };
    var sixBank = new PcAudioBank(Write("six-channel",sixManifest,
        ("pcm/six-score.pcm",score6Pcm),("pcm/six-stem.pcm",stem6Pcm),("pcm/six-fx.pcm",fx6Pcm)));
    var sixPart = new PcNativeEffectAudioPart(6,"effect-six",0,4,null,null,sixBank.Checksum("effect-six"))
        { Music6OwnershipSamples=3 };
    var sixData = new PcNativeEffectAudioData { Commands=[new(22,1,[new(6,0)],[sixPart])] };
    PcNativeEffectAudioData.RequireMusic6Stem(sixData,sixBank,"music-2-01");
    Reject(()=>PcNativeEffectAudioData.RequireMusic6Stem(sixData,sixBank,"music-2-06"),"wrong-score music6 stem");
    Reject(()=>PcNativeEffectAudioData.RequireMusic6Stem(sixData,bank,"music-2-01"),"missing music6 stem");
    var sixPlan = PcNativeEffectAudioPlan.Build(sixData,[new(0,22,0)]);
    PcAudioMixer SixMixer(){var m=new PcAudioMixer(sixBank){Volume=1};m.SetMusic("music-2-01");setPlan.Invoke(m,[sixPlan,0L,false]);return m;}
    var sixPlayer=SixMixer();var sixOutput=new short[24];sixPlayer.Mix(sixOutput);
    Check(sixOutput.Take(6).All(x=>x==1100) && sixOutput.Skip(6).Take(10).All(x=>x==100) &&
        sixOutput.Skip(16).All(x=>x==200),
        "A finite voice6 effect borrows the music channel and returns it on the next source note");
    foreach(var at in new[]{0,1,3,6,9,1100}){
        var live=SixMixer();live.Mix(new short[at*2]);var saved=RoundTrip(live);
        var restored=SixMixer();restored.RestorePlayback(saved);
        SameFuture(live,restored,"Shared music6, its pending return and removed echo restore at sample "+at);
    }
    var longTailPcm=Pcm(Enumerable.Repeat((short)1000,40).ToArray());
    var tailManifest=new{Format="lotss-pc-audio-1",SampleRate=32000,Channels=2,Bits=16,
        Clips=new[]{Descriptor("music-2-01","pcm/score.pcm",score6Pcm,0,5000),Descriptor("stem-six","pcm/stem.pcm",stem6Pcm,0,5000),Descriptor("long-tail","pcm/tail.pcm",longTailPcm)},MusicChannels=new[]{sixChannel}};
    var tailBank=new PcAudioBank(Write("music6-tail",tailManifest,("pcm/score.pcm",score6Pcm),("pcm/stem.pcm",stem6Pcm),("pcm/tail.pcm",longTailPcm)));
    var tailPart=new PcNativeEffectAudioPart(6,"long-tail",0,20,null,null,tailBank.Checksum("long-tail")){Music6OwnershipSamples=3};
    var tailPlan=PcNativeEffectAudioPlan.Build(new(){Commands=[new(22,1,[new(6,0)],[tailPart])]},[new(0,22,0)]);
    var tailMixer=new PcAudioMixer(tailBank){Volume=1};tailMixer.SetMusic("music-2-01");setPlan.Invoke(tailMixer,[tailPlan,0L,false]);
    var tailOutput=new short[24];tailMixer.Mix(tailOutput);
    Check(tailOutput.Take(16).All(x=>x==1100)&&tailOutput.Skip(16).All(x=>x==200),
        "The next music6 note retires a still-audible effect tail instead of doubling the channel");
    var ownedPastPcm = sixPart with { Music6OwnershipSamples=2000 };
    var longOwnership = PcNativeEffectAudioPlan.Build(new(){Commands=[new(22,1,[new(6,0)],[ownedPastPcm])]},[new(0,22,0)]);
    Check(longOwnership.RoutingEndSample==2000,"Source voice6 ownership survives an earlier finite PCM end");
    var interruptedOwnership = PcNativeEffectAudioPlan.Build(new(){Commands=[new(22,1,[new(6,0)],[ownedPastPcm]),new(128,1,[],[],true)]},[new(0,22,0),new(1,128,1)]);
    Check(interruptedOwnership.Dispatches.Single(write=>write.Command==128).Frame==1 &&
        interruptedOwnership.Segments[0].Music6OwnershipEnd==PcNativeEffectAudioPlan.SampleAt(1),
        "A following source reset truncates shared-channel ownership after its actual handshake");
    Reject(()=>new PcNativeEffectAudioData{Commands=[new(22,1,[new(6,0)],[sixPart with {Music6OwnershipSamples=0}])]} .Validate(),"empty music6 ownership");
    Reject(()=>new PcNativeEffectAudioData{Commands=[new(22,1,[new(7,0)],[sixPart with {Voice=7}])]} .Validate(),"music6 ownership assigned to another voice");
    var malformedSix=RoundTrip(SixMixer());var stableSix=SixMixer();var stableBefore=JsonSerializer.Serialize(stableSix.CapturePlayback());
    Reject(()=>stableSix.RestorePlayback(malformedSix with {Music6=null}),"missing saved music6 state");
    Reject(()=>stableSix.RestorePlayback(malformedSix with {Music6=malformedSix.Music6! with {Sha256=new string('0',64)}}),"changed music6 PCM");
    Check(JsonSerializer.Serialize(stableSix.CapturePlayback())==stableBefore,"Rejected music6 restoration leaves the entire live mixer intact");

    var heldSixPcm=Pcm(Enumerable.Repeat((short)1000,80).ToArray());
    var releaseSixPcm=Pcm(Enumerable.Repeat((short)1000,200).ToArray());
    var heldSixChannel=sixChannel with {KeyOnSamples=[0,8,600,1000,2000]};
    var heldSixManifest=new{Format="lotss-pc-audio-1",SampleRate=32000,Channels=2,Bits=16,
        Clips=new[]{Descriptor("music-2-01","pcm/music.pcm",score6Pcm,0,5000),
            Descriptor("stem-six","pcm/stem.pcm",stem6Pcm,0,5000),
            Descriptor("held-six","pcm/held.pcm",heldSixPcm,0,40),
            Descriptor("release-six","pcm/release.pcm",releaseSixPcm)},MusicChannels=new[]{heldSixChannel}};
    var heldSixBank=new PcAudioBank(Write("held-six-channel",heldSixManifest,
        ("pcm/music.pcm",score6Pcm),("pcm/stem.pcm",stem6Pcm),("pcm/held.pcm",heldSixPcm),("pcm/release.pcm",releaseSixPcm)));
    var heldSixPart=new PcNativeEffectAudioPart(6,"held-six",0,40,0,40,heldSixBank.Checksum("held-six")){Music6OwnershipUntilStop=true};
    var releaseSixPart=new PcNativeEffectAudioPart(6,"release-six",0,100,null,null,heldSixBank.Checksum("release-six")){Music6OwnershipSamples=3};
    var heldSixData=new PcNativeEffectAudioData{Commands=[new(3,1,[new(6,0)],[heldSixPart]),
        new(131,1,[new(6,0,3)],[releaseSixPart]),new(128,1,[],[],true)]};
    PcNativeEffectAudioData.RequireMusic6Stem(heldSixData,heldSixBank,"music-2-01");
    Reject(()=>PcNativeEffectAudioData.RequireMusic6Stem(new(){Commands=[heldSixData.Commands[0]]},bank,"music-2-01"),"held music6 without matching stem");
    var openSixPlan=PcNativeEffectAudioPlan.Build(heldSixData,[new(0,3,0)]);
    Check(openSixPlan.RoutingEndSample is null,"A held shared voice has no invented finite ownership timeout");
    var heldSixPlan=PcNativeEffectAudioPlan.Build(heldSixData,[new(0,3,0),new(1,131,0)]);
    Check(heldSixPlan.Segments[0].Music6OwnershipEnd==533 && heldSixPlan.Segments[1].Music6OwnershipEnd==536,
        "A guarded paired close transfers held music6 ownership into its short release");
    PcAudioMixer HeldSixMixer(PcNativeEffectAudioPlan? plan=null){var m=new PcAudioMixer(heldSixBank){Volume=1};m.SetMusic("music-2-01");setPlan.Invoke(m,[plan??heldSixPlan,0L,false]);return m;}
    var heldSixMixer=HeldSixMixer();var heldSixOutput=new short[1600];heldSixMixer.Mix(heldSixOutput);
    Check(heldSixOutput.Take(1200).All(x=>x==1100)&&heldSixOutput.Skip(1200).All(x=>x==200),
        "Held sound suppresses intervening music notes and its release ends at the next music note");
    var neverClosed=HeldSixMixer(openSixPlan);var openOutput=new short[1600];neverClosed.Mix(openOutput);
    Check(openOutput.All(x=>x==1100),"An unclosed held sound keeps its shared channel over repeated music notes");
    var resetSixPlan=PcNativeEffectAudioPlan.Build(heldSixData,[new(0,3,0),new(1,128,0)]);
    Check(resetSixPlan.RoutingEndSample==533&&resetSixPlan.Segments[0].Music6OwnershipEnd==533,
        "Priority reset cuts indefinite shared-channel ownership at its real dispatch");
    foreach(var at in new[]{0,1,500,533,535,600,900,1500,6000}){
        var live=HeldSixMixer();live.Mix(new short[at*2]);var saved=RoundTrip(live);
        var restored=HeldSixMixer();restored.RestorePlayback(saved);
        SameFuture(live,restored,"Held music6, release, music return and echo resume at sample "+at);
    }
    Reject(()=>new PcNativeEffectAudioData{Commands=[new(3,1,[new(6,0)],[heldSixPart with {LoopStart=null,LoopEnd=null}])]} .Validate(),"indefinite music6 attached to finite PCM");
    Reject(()=>new PcNativeEffectAudioData{Commands=[new(3,1,[new(7,0)],[heldSixPart with {Voice=7}])]} .Validate(),"indefinite music6 attached to another voice");
    Reject(()=>new PcNativeEffectAudioData{Commands=[new(3,1,[new(6,0)],[heldSixPart with {Music6OwnershipSamples=3}])]} .Validate(),"conflicting finite and indefinite music6 ownership");
    Check(!JsonSerializer.Serialize(sixPart).Contains("Music6OwnershipUntilStop"),"Legacy component JSON omits the new ownership flag");

    // Field wind uses both shared lanes; voice7 needs the same saved release
    // and next-note recovery as the previously supported voice6.
    var fieldChannel = heldSixChannel with { Music="music-0-03", Voice=7 };
    var fieldManifest = new { Format="lotss-pc-audio-1", SampleRate=32000, Channels=2, Bits=16,
        Clips=new[]{Descriptor("music-0-03","pcm/music.pcm",score6Pcm,0,5000),
            Descriptor("stem-six","pcm/stem.pcm",stem6Pcm,0,5000),
            Descriptor("held-six","pcm/held.pcm",heldSixPcm,0,40),
            Descriptor("release-six","pcm/release.pcm",releaseSixPcm)},MusicChannels=new[]{fieldChannel}};
    var fieldBank=new PcAudioBank(Write("field-seven-channel",fieldManifest,
        ("pcm/music.pcm",score6Pcm),("pcm/stem.pcm",stem6Pcm),("pcm/held.pcm",heldSixPcm),("pcm/release.pcm",releaseSixPcm)));
    var wind=heldSixPart with {Voice=7,Music6OwnershipUntilStop=false,Music7OwnershipUntilStop=true};
    var windRelease=releaseSixPart with {Voice=7,Music6OwnershipSamples=null,Music7OwnershipSamples=3};
    var fieldData=new PcNativeEffectAudioData{Bank=0,Commands=[new(13,1,[new(7,0)],[wind]),
        new(141,1,[new(7,0,13)],[windRelease]),new(128,1,[],[],true)]};
    var fieldGame=new PcGameData {FieldFlightAudioByMusic=new(){["music-0-03"]=fieldData}};
    PcNativeEffectAudioData.ValidateBank(fieldGame,fieldBank);
    var fieldPlan=PcNativeEffectAudioPlan.Build(fieldData,[new(0,13,0),new(1,141,0)]);
    Check(fieldPlan.Segments[0].Music7OwnershipEnd==533&&fieldPlan.Segments[1].Music7OwnershipEnd==536,
        "Field wind transfers voice7 to its guarded release at the actual dispatch");
    PcAudioMixer FieldMixer(){var m=new PcAudioMixer(fieldBank){Volume=1};m.SetMusic("music-0-03");
        typeof(PcAudioMixer).GetMethod("SetNativeEffectPlanWithField",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
            .Invoke(m,[fieldPlan,0L,false,true]);return m;}
    var fieldMix=FieldMixer();var fieldOutput=new short[1600];fieldMix.Mix(fieldOutput);
    Check(fieldOutput.Take(1200).All(x=>x==1100)&&fieldOutput.Skip(1200).All(x=>x==200),
        "Field wind suppresses music7 and restores the next music note after release");
    foreach(var at in new[]{0,1,500,533,535,600,900,1500,6000}){
        var live=FieldMixer();live.Mix(new short[at*2]);var saved=RoundTrip(live);
        var restored=FieldMixer();restored.RestorePlayback(saved);
        SameFuture(live,restored,"Field wind7, signed stereo echo and returning music resume at sample "+at);
    }
    var fieldSaved=RoundTrip(FieldMixer());
    Reject(()=>FieldMixer().RestorePlayback(fieldSaved with {Music7=null}),"missing saved music7 state");
    Reject(()=>new PcNativeEffectAudioData{Bank=0,Commands=[new(13,1,[new(6,0)],[wind with {Voice=6}])]} .Validate(),"music7 ownership attached to voice6");
    Reject(()=>PcNativeEffectAudioData.ValidateProfiles(new(){NativeEffectAudio=fieldData}),"field catalogue installed as battle bank");
    Reject(()=>PcNativeEffectAudioData.ValidateFieldProfiles(new(){FieldFlightAudioByMusic=new(){["music-2-01"]=fieldData}}),"battle score installed as field profile");
    Reject(()=>PcNativeEffectAudioData.ValidateBank(fieldGame,heldSixBank),"field profile without music7 stem");
    Check(!JsonSerializer.Serialize(sixPart).Contains("Music7Ownership"),"Old component JSON omits voice7 defaults");

    var actual=new List<object>();
    if(args.Length>0)
    {
        var source=new PcAudioBank(args[0]);PcAudioCues.ValidateGameBank(source);var stems=source.Ids.Where(id=>id.StartsWith("battle-motion-",StringComparison.Ordinal)).ToArray();
        var scenes=source.Ids.Where(id=>id is "story-late-goku-arrival" or PcFinalFriezaIntro.AudioCue).ToArray();
        Check(PcAudioCues.RequiredMusic.Count(id => source.Clip(id).LoopStart is not null) == 14,"Required source music retains fourteen loops alongside finite cues and converted effect components");
        foreach(var id in scenes)
        {
            var clip=source.Clip(id);
            Check(clip.LoopStart is null&&(id=="story-late-goku-arrival"?clip.Frames==488000:clip.Frames>=PcFinalFriezaIntro.FrameCount*PcAudioBank.SampleRate/60&&clip.Frames<=(PcFinalFriezaIntro.FrameCount+120)*PcAudioBank.SampleRate/60),"Finite story cue matches its bounded native clock");
        }
        Check(source.Clip("music-2-02").LoopStart is null&&PcAudioCues.MenuEffect(PcPhase.Battle)=="menu-open-2"&&PcAudioCues.MenuEffect(PcPhase.Field)=="menu-open","Finite source battle victory and program-specific menu effect");
        if(stems.Length>0&&args.Length>2)
        {
            using var content=new PcContent(args[2]);var expected=content.Data.BattleArtwork!.Motion!.Clips.Concat(content.Data.BattleArtwork.Skills?.Clips.Select(c=>c.Motion)??[]).Where(c=>c.Cues.Length>0).Select(PcBattleAudioPlayback.Key).Distinct().Order();
            Check(stems.Order().SequenceEqual(expected),"Every supported physical sound timeline has its exact native asset key");
        }
        foreach(var id in source.Ids)
        {
            var clip=source.Clip(id);source.ValidateCueAudibility(id);Check(true,"Original cue is audible or an explicitly unused shared stem: "+id);
            var m1=new PcAudioMixer(source){Volume=1};var m2=new PcAudioMixer(source){Volume=1};m1.SetMusic(id);m2.SetMusic(id);var x=new short[64000];var y=new short[64000];m1.Mix(x);for(var offset=0;offset<y.Length;offset+=2000)m2.Mix(y.AsSpan(offset,2000));Check(x.SequenceEqual(y),"Original PCM chunk parity: "+id);
            if(clip.LoopStart is{} begin&&clip.LoopEnd is{} end)
            {
                var looping=new PcAudioMixer(source){Volume=1};looping.SetMusic(id);var scratch=new short[64000];var remaining=end+100;
                while(remaining>0){var frames=Math.Min(remaining,scratch.Length/2);looping.Mix(scratch.AsSpan(0,frames*2));remaining-=frames;}
                var expected=clip.Samples.AsSpan((begin+100)*2,2000).ToArray();var next=new short[2000];looping.Mix(next);
                Check(next.SequenceEqual(expected)&&looping.MusicPosition==begin+1100,"Actual original score repeats source loop rather than falling silent: "+id);
            }
            else
            {
                var ended=new PcAudioMixer(source){Volume=1};ended.SetMusic(id);var scratch=new short[64000];var remaining=clip.Frames;
                while(remaining>0){var frames=Math.Min(remaining,scratch.Length/2);ended.Mix(scratch.AsSpan(0,frames*2));remaining-=frames;}
                ended.Mix(scratch);ended.SetMusic(id);ended.Mix(scratch);
                Check(scratch.All(x=>x==0)&&ended.MusicPosition==clip.Frames,"Finite source cue naturally stays ended across polling: "+id);
            }
            actual.Add(new{Id=id,clip.Frames,clip.LoopStart,clip.LoopEnd,Peak=clip.Samples.Max(x=>Math.Abs((int)x))});
        }
    }
    var result=new{Passed=true,Checks=cases,Rejected=refusals,OriginalClips=actual,NoAudioDevice=true,NoGameWindow=true,NoRomRequired=true,NoEmulatorCore=true,FullAudioComplete=false};
    if(args.Length>1)File.WriteAllText(args[1],JsonSerializer.Serialize(result));Console.WriteLine(JsonSerializer.Serialize(result));
}
finally
{
    // Only known direct test files; no recursive deletion or player paths.
    foreach(var file in Directory.EnumerateFiles(root))File.Delete(file);Directory.Delete(root);
}
