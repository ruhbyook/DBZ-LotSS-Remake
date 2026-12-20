using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;
internal static class PcAudioVerification
{
    internal static void Run(string contentPath,string report)
    {
        var path=Path.Combine(Path.GetDirectoryName(contentPath)!,"audio.pcaudio");
        var bank=new PcAudioBank(path);PcAudioCues.ValidateGameBank(bank);
        using var content=new PcContent(contentPath);PcNamekGuardAudio.ValidateBank(content.Data,bank);PcFriezaReinforcementAudio.ValidateBank(content.Data,bank);PcEndingAudio.ValidateBank(content.Data,bank);PcNamekCutawayAudio.ValidateBank(content.Data,bank);PcGiantPhysicalAudio.ValidateBank(content.Data,bank);PcJumpTrainingAudio.ValidateBank(content.Data,bank);PcSolarFlareAudio.ValidateBank(content.Data,bank);PcMoonPresentationAudio.ValidateBank(content.Data,bank);PcMoonPhysicalAudio.ValidateBank(content.Data,bank);PcNormalMenuSkillAudio.ValidateBank(content.Data,bank);PcGroupedKiAudio.ValidateBank(content.Data,bank);PcCopyPresentationAudio.ValidateBank(content.Data,bank);PcOrdinaryBarrageAudio.ValidateBank(content.Data,bank);PcTimeFreezeAudio.ValidateBank(content.Data,bank);PcPsychoBeamAudio.ValidateBank(content.Data,bank);PcSyougekihaAudio.ValidateBank(content.Data,bank);
        PcNativeFiniteAudioData.ValidateBank(content.Data, bank);
        PcNativeEffectAudioData.ValidateBank(content.Data, bank);
        var samples=new short[64000];var clips=new List<object>();
        var expected = new short[samples.Length];
        foreach(var id in bank.Ids)
        {
            var clip=bank.Clip(id);
            var unusedSilentChannel=bank.ValidateCueAudibility(id);
            var mixer=new PcAudioMixer(bank){Volume=1};mixer.SetMusic(id);mixer.Mix(samples);
            for (var frame = 0; frame < expected.Length / 2; frame++)
            {
                var sourceFrame = frame;
                if (clip.LoopEnd is { } end && sourceFrame >= end)
                    sourceFrame = clip.LoopStart!.Value + (sourceFrame - end) % (end - clip.LoopStart.Value);
                expected[frame * 2] = sourceFrame < clip.Frames ? clip.Samples[sourceFrame * 2] : (short)0;
                expected[frame * 2 + 1] = sourceFrame < clip.Frames ? clip.Samples[sourceFrame * 2 + 1] : (short)0;
            }
            if (!samples.SequenceEqual(expected))
                throw new InvalidDataException("Installed PCM mixer differs from decoded source samples for " + id);
            clips.Add(new{Id=id,clip.Frames,clip.LoopStart,clip.LoopEnd,UnusedSilentChannel=unusedSilentChannel});
        }
        var assemblies=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetName().Name).ToArray();
        if(assemblies.Any(a=>a is "RemakeGame" or "RemakeDesktop"))throw new InvalidDataException("Original runtime loaded during PCM verification.");
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,Clips=clips,PackSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))),
            RuntimeVersion=typeof(PcSession).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false).Cast<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion,
            NoRomRequired=true,NoEmulatorCore=true,NoGameWindow=true,NoAudioDevice=true,PhysicalAudioAccepted=false,FullAudioComplete=false,Assemblies=assemblies}));
    }
}
