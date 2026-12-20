using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private void TickBattlePresentationFromInput()
    {
        // Advance sound with each picture tick. A render frame may contain
        // several ticks during TAB or after a hitch, each with its own cues.
        SynchronizeBattleAudio();
        session.TickMotionAudioRelease();
        if(session.NativeSuperSaiyanSceneActive)
            session.SetSuperSaiyanSceneInput(Held(Raylib_cs.KeyboardKey.H)||Held(Raylib_cs.KeyboardKey.Enter),Held(Raylib_cs.KeyboardKey.G));
        if (session.State.Phase == PcPhase.Battle) session.TickBattleClock();
        session.TickBattlePresentation();
        SynchronizeBattleAudio();
    }
    // Shared60Hz presentation clock, including held field wind while no battle
    // is active. Movie ticks own their clock in TickBattlePresentationFromInput.
    // Elapsed time is supplied by Update so this owner can be checked headlessly.
    private void AdvanceBackgroundAudioClock(double elapsed, bool battleClockActive,
        bool battleMovieClock, double speed)
    {
        // Entering battle keeps its existing cadence after an audio-only clock.
        if (battleClockActive && motionAudioOnlyClock) battleClockDebt = 0;
        var audioReleaseActive = session.State.MotionAudioRelease is not null ||
            session.State.NativeFiniteAudioReleases is not null ||
            session.State.NativeEffectAudioHistory is not null || session.State.FieldFlightAudio is not null;
        motionAudioOnlyClock = !battleClockActive && !battleMovieClock && audioReleaseActive;
        if (battleClockActive || !battleMovieClock && audioReleaseActive)
        {
            battleClockDebt = Math.Min(battleClockDebt + Math.Min(elapsed, .1) * speed, .8);
            for (var i = 0; battleClockDebt >= 1.0 / 60 && i < 48; i++)
            {
                battleClockDebt -= 1.0 / 60;
                session.TickMotionAudioRelease();
                if (battleClockActive)
                {
                    if (fieldItemsOpen) session.TickFieldMenuClock();
                    else session.TickBattleClock();
                }
            }
        }
        else battleClockDebt = 0;
    }

}
