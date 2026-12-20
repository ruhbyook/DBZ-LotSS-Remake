using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static void VerifyFusionAudio(PcContent content, string audio, string save)
    {
        var bank = LoadAudioBank(content, audio, deferSamples: false);
        using var host = new PcGameHost(content, "");
        host.sound = new(bank) { Volume = 1 };
        host.battleSound = new(bank, host.sound);
        host.sound.SetMusic("battle");
        host.InstallLoadedSession(PcSession.LoadSave(content, File.ReadAllText(save)));
        if (host.session.State.Story?.NamekFusion is null) throw new InvalidDataException("Expected a fusion save.");
        var samples = new short[64000];
        for (int i = 0; i < 60; i++)
        {
            host.SynchronizeAudioPlayback(false, 1);
            int start = i * 32000 / 60 * 2;
            host.sound.Mix(samples.AsSpan(start, (i + 1) * 32000 / 60 * 2 - start));
        }
        Console.WriteLine($"Music={host.sound.Music}, peak={samples.Max()}, position={host.sound.MusicPosition}");
        if (host.sound.Music != "music-0-0C" || samples.Max() == 0)
            throw new InvalidDataException("Fusion dialogue did not resume field music.");
        host.session.State.Dialogue!.Reveal = new();
        host.session.ConfirmDialogue();
        host.SynchronizeAudioPlayback(false, 1);
        if (host.sound.EffectVoices != 0) throw new InvalidDataException("Text acceleration played a chime.");
        host.session.State.Dialogue.Reveal = null;
        host.session.ConfirmDialogue();
        host.SynchronizeAudioPlayback(false, 1);
        host.sound.Mix(samples.AsSpan(0, 2048));
        host.SynchronizeAudioPlayback(false, 1);
        if (host.sound.EffectVoices != 1 || host.sound.EffectPosition("menu-open") != 1024)
            throw new InvalidDataException("Page confirmation missed or repeated the chime.");
        Console.WriteLine("Dialogue acceleration and single page chime passed.");
        host.InstallLoadedSession(PcSession.LoadSave(content, File.ReadAllText(save)));
        var fusion = host.session.State.Story.NamekFusion;
        fusion.Cadence = 1;
        foreach (var phase in new[] { PcNamekFusionPhase.FirstFusionMovie, PcNamekFusionPhase.DendeFusionMovie,
                                       PcNamekFusionPhase.SpecialFusionMovie })
        {
            fusion.Phase = phase;
            int length = phase == PcNamekFusionPhase.FirstFusionMovie ? 190 :
                phase == PcNamekFusionPhase.DendeFusionMovie ? 192 : 591;
            for (int frame = 0; frame < length; frame++)
            {
                fusion.Timer = frame;
                host.SynchronizeAudioPlayback(false, 1);
                var buffer = samples.AsSpan(0, 2 * ((frame + 1) * 32000 / 60 - frame * 32000 / 60));
                host.sound.Mix(buffer);
                bool special = phase == PcNamekFusionPhase.SpecialFusionMovie;
                bool silent = special && frame is >= 61 and < 164 or >= 462 and < 542;
                string? expected = silent ? null : special && frame is >= 164 and < 462 ? "music-2-01" : "music-0-0C";
                if (host.sound.Music != expected || (silent && buffer.ContainsAnyExcept((short)0)) ||
                    (special && frame == 200 && host.sound.EffectVoices != 1) ||
                    (frame == 550 && !buffer.ContainsAnyExcept((short)0)))
                    throw new InvalidDataException($"Incorrect audio at {phase} frame {frame}.");
            }
            Console.WriteLine($"{phase}: {length} frames passed.");
        }
    }

    internal static object VerifyNamekFusionMenu(PcContent content,string seed)
    {
        var original=File.ReadAllText(seed);var checks=0;var branches=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidDataException(why);}
        foreach(var choice in new[]{0,1})
        {
            using var host=new PcGameHost(content,"");host.title=false;host.session=PcSession.LoadSave(content,original);
            var g=host.session;Check(g.InlineDialogueChoice is{Kind:31}&&g.State.Dialogue!.SelectedChoice==0,"Dende starts on Fusion in the original dialogue window.");
            Check(host.UpdateInlineDialogueChoice(new(Right:true))&&host.dialogueChoice==0,"Horizontal input preserves the vertical choice.");
            if(choice==1)Check(host.UpdateInlineDialogueChoice(new(Down:true))&&host.dialogueChoice==1,"Down selects Dende through the actual PC handler.");
            var saved=g.Save();using var loaded=new PcGameHost(content,"");loaded.title=false;loaded.session=PcSession.Restore(content,saved);
            Check(loaded.dialogueChoice==choice&&PcDialogueRenderer.Available(loaded.session),"Reload retains the in-game choice and its selected arrow.");
            Check(loaded.UpdateInlineDialogueChoice(new(Confirm:true)),"H/Confirm is handled by the original-style choice.");
            Check(loaded.session.QuestFlag(3)==(choice==1),"The selected branch is committed once.");
            Check(loaded.session.State.Story!.NamekFusion!.Phase==(choice==0?PcNamekFusionPhase.SpecialFusionMovie:PcNamekFusionPhase.BeforeOutcome),"Fusion enters the film and Dende enters the healer response.");
            Check(!host.opened&&!host.soundDevice&&!loaded.opened&&!loaded.soundDevice,"The control check opens no physical window or audio device.");branches++;
        }
        return new{Passed=true,Checks=checks,Branches=branches,NoGameWindow=true,NoAudioDevice=true,NoEmulatorCore=true,PlayerFilesChanged=false};
    }
}
