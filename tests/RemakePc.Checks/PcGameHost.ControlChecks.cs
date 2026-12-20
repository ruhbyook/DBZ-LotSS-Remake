using System;
using System.IO;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    // Runs the same shared recovery methods as the normal END button/key path.
    // Run/Update/Draw and the allowed-dialog branches are never entered.
    internal static object VerifyRecoveryControls(PcContent content, string endCardInput, string trainingInput)
    {
        var checks = 0;
        var titleCalls = 0;
        var characterRefusals = 0;
        var partyRefusals = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        static string Sha(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        var endHash = Sha(endCardInput);
        var trainingHash = Sha(trainingInput);
        using var host = new PcGameHost(content, string.Empty);
        Check(!host.opened && !host.soundDevice && !host.soundLoaded && host.ui.CachedFonts == 0 &&
            host.textures.Count == 0 && !host.battleSurfaceReady && !host.nativeCaptionSurfaceReady,
            "The real constructor opens no game/audio device or native render resource.");

        host.session = PcSession.Restore(content, File.ReadAllText(endCardInput));
        host.title = false;
        host.paused = true;
        host.session.SetTextSpeed(4);
        var ended = host.session.Save();
        var endedTicks = host.session.State.Ticks;
        var endedClock = host.session.FrameCounter;
        Check(host.EndCardRecoveryAvailable && host.session.ActiveEnding?.Phase == PcEndingPhase.EndCard &&
            !host.session.StoryNeedsTicks, "The retained terminal card is the real guarded recovery boundary.");
        Check(!host.session.CanOpenCharacterTools && !host.session.CanOpenPartyStatus,
            "END retains its scene owner and refuses testing/status dialogs.");
        host.OpenCharacters();
        characterRefusals++;
        host.OpenPartyStatusFromInput();
        partyRefusals++;
        Check(host.session.Save() == ended, "Actual guarded menu handlers preserve the completed session.");

        host.orders.Add(new(0, 0, 0, 0));
        host.battleItemsOpen = host.fieldItemsOpen = host.porungaOpen = true;
        host.debt = .08;
        host.battleClockDebt = .03;
        host.controllerInput.Sample(true, PcControllerButton.None, 0, 0, 1.0 / 60);
        host.controllerInput.Sample(true, PcControllerButton.South, 0, 0, 1.0 / 60);
        Check(host.controllerInput.Pressed == PcControllerButton.South, "A synthetic pending action is present before recovery.");
        host.ReturnToTitleFromEndCard();
        titleCalls++;
        Check(host.title && !host.paused && host.debt == 0 && host.battleClockDebt == 0 &&
            host.orders.Count == 0 && !host.battleItemsOpen && !host.fieldItemsOpen && !host.porungaOpen &&
            host.controllerInput.Pressed == PcControllerButton.None && host.controllerInput.Held == PcControllerButton.None,
            "The shared END-to-Title handler clears pause,input drafts,debt and pending controller edges.");
        Check(host.session.Save() == ended && host.session.State.Ticks == endedTicks &&
            host.session.FrameCounter == endedClock && !host.EndCardRecoveryAvailable,
            "Title retains the exact completed save without advancing either game clock.");
        Check(PcSession.Restore(content, host.session.Save()).Save() == ended,
            "The completed session remains canonically saveable while Title is shown.");
        host.ReturnToTitleFromEndCard();
        titleCalls++;
        Check(host.title && host.session.Save() == ended, "Repeated recovery is guarded while already at Title.");

        var fresh = host.NewSession();
        var expected = PcSession.New(content);
        expected.SetTextSpeed(4);
        Check(fresh.Save() == expected.Save() && fresh.OpeningActive && fresh.TextSpeed == 4,
            "The actual NewSession factory makes a cold native game and retains the host text-speed setting.");
        Check(host.session.Save() == ended, "Preparing New Game leaves the old completed session intact until assignment.");

        host.session = PcSession.Restore(content, File.ReadAllText(trainingInput));
        host.title = false;
        host.paused = false;
        var training = host.session.Save();
        Check(host.session.HumanTrainingActive && host.session.StoryNeedsTicks &&
            !host.EndCardRecoveryAvailable && !host.session.CanOpenCharacterTools && !host.session.CanOpenPartyStatus,
            "The retained active training scene remains outside END and dialog-edit boundaries.");
        host.ReturnToTitleFromEndCard();
        titleCalls++;
        host.OpenCharacters();
        characterRefusals++;
        host.OpenPartyStatusFromInput();
        partyRefusals++;
        Check(!host.title && host.session.Save() == training,
            "Actual guarded recovery/menu methods preserve the running training owner.");
        var restoredTraining = PcSession.Restore(content, training);
        host.session.TickStory();
        restoredTraining.TickStory();
        Check(host.session.Save() == restoredTraining.Save(),
            "Training resumes through its normal host-used TickStory API with an exact saved next step.");
        var walking = PcSession.New(content, skipOpening: true);
        Check(walking.CanOpenCharacterTools && walking.CanOpenPartyStatus,
            "The ordinary stable field still exposes the existing menu policies.");
        Check(!host.opened && !host.soundDevice && !host.soundLoaded && host.ui.CachedFonts == 0 &&
            host.textures.Count == 0 && !host.battleSurfaceReady && !host.nativeCaptionSurfaceReady,
            "The handler check created no native rendering/audio resource.");
        Check(Sha(endCardInput) == endHash && Sha(trainingInput) == trainingHash, "Both retained inputs remain unchanged.");
        return new
        {
            Passed = true, Checks = checks, SharedTitleHandlerCalls = titleCalls,
            GuardedCharacterHandlerCalls = characterRefusals, GuardedPartyHandlerCalls = partyRefusals,
            NewSessionFactoryChecked = true, CompletedSaveAndClocksPreserved = true,
            ColdOpeningAndTextSpeedChecked = true, TrainingSavedNextStepChecked = true,
            EndCardInputSha256 = endHash, TrainingInputSha256 = trainingHash,
            GameWindowOpened = false, AudioDeviceOpened = false, InputDeviceOpened = false,
            DialogsOpened = false, NativeKeyPolling = false, PlayerFilesChanged = false,
            ExternalDialogChoiceExecuted = false
        };
    }
}
