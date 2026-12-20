using System.Threading;
using System.Threading.Tasks;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

// Run the first field draw and the expensive first skill setup on a private
// session while the title plays. Only the content caches are shared.
internal sealed class PcGameplayWarmup : IDisposable
{
    private readonly CancellationTokenSource stop = new();
    private Task worker;
    private readonly PcGameData data;
    private readonly HashSet<PcStoryStage> prepared = [];
    private PcStoryStage? lastStage;

    internal PcGameplayWarmup(PcContent content)
    {
        data = content.Data;
        worker = Task.Run(() =>
        {
            try { Prepare(content, stop.Token); }
            catch (Exception ex)
            {
                // Optional preparation must never prevent starting a custom game.
                System.Diagnostics.Trace.WriteLine($"Gameplay preparation skipped: {ex}");
            }
        });
    }

    // Queue each large, lazy scene just ahead of its first use. Only the
    // main thread reads game state. The worker shares immutable content.
    internal void Prefetch(PcStoryStage? stage)
    {
        if (stage == lastStage) return;
        lastStage = stage;
        if (stage is not {} chapter || !prepared.Add(chapter)) return;
        switch (chapter)
        {
            case PcStoryStage.NamekSummoning:
                Queue(() => data.FirstFrieza.FusionFilm);
                break;
            case PcStoryStage.NamekNail:
                Queue(() => data.FirstFrieza.TransformationFilm);
                break;
            case PcStoryStage.NamekFirstFrieza:
                Queue(() => data.FriezaReinforcementCinematic);
                Queue(() => data.FirstFrieza.Map24Film);
                break;
            case PcStoryStage.NamekMap24:
                Queue(() => data.FirstFrieza.NamekFusionFilm);
                Queue(() => data.NamekGuardCinematic);
                break;
            case PcStoryStage.NamekChase:
                Queue(() => data.Transformations?.FinalFormFilm);
                break;
        }
    }

    private void Queue(Func<object?> read)
    {
        worker = worker.ContinueWith(previous =>
        {
            if (stop.IsCancellationRequested) return;
            try { read(); }
            catch (Exception ex) { System.Diagnostics.Trace.WriteLine($"Scene preparation skipped: {ex}"); }
        }, TaskScheduler.Default);
    }

    public void Dispose()
    {
        stop.Cancel();
        worker.GetAwaiter().GetResult();
        stop.Dispose();
    }

    internal static bool Prepare(PcContent content, CancellationToken stop)
    {
        if (stop.IsCancellationRequested || content.Module != null) return false;
        var opening = PcSession.New(content);
        if (opening.OpeningActive) _ = PcOpeningRenderer.Render(opening);
        if (stop.IsCancellationRequested) return false;
        var game = PcSession.New(content, skipOpening: true);
        _ = PcDialogueRenderer.Compose(game, PcFieldRenderer.Render(game, 256, 239));
        if (stop.IsCancellationRequested) return false;
        game.State.Dialogue = null;
        game.State.TestAssisted = true;
        _ = PcAudioCues.ForSession(game);
        _ = PcFieldMenuRenderer.Compose(game, PcFieldRenderer.RenderMenu(game), new(PcFieldMenuPage.Commands,0), 0);
        if (stop.IsCancellationRequested) return false;
        game.BeginBattle(0);
        var select = new PcBattleUiSelection(PcBattleUiMode.Commands,0,0,0,0,0,[]);
        _ = PcBattleUiRenderer.Render(game, select);
        if (stop.IsCancellationRequested) return false;

        // A Ki card lets the opening party run the normal Kamehameha path.
        game.State.Hand[0] = new(8,8,5);
        var player = game.State.Party[0];
        player.Ki = player.MaxKi = 30;
        player.Bp = 1000;
        var enemy = game.State.Battle!.Enemies[0];
        enemy.Hp = enemy.MaxHp = 1200;
        enemy.Bp = 650;
        enemy.Attack = 8;
        game.State.AttackRandom = game.State.DefenseRandom = 0;
        game.CommitAutomaticRound([new(0,0,5,0)]);
        var battle = game.State.Battle!;
        var playback = select with { Mode = PcBattleUiMode.Playback };
        // Sample a few frames to initialize the header, skill and result
        // renderers. Simulate the intervening ticks without drawing or audio.
        if (battle.Events.FirstOrDefault() is not { EnemyActor:false, Action:5 }) return false;
        game.BeginBattlePresentation();
        bool skillStarted = false;
        for (int tick = 0; tick < 1000 && !stop.IsCancellationRequested && battle.Presentation is {} stage; tick++)
        {
            skillStarted |= stage.NativeSkill != null;
            if (tick % 64 == 0 || stage.NativeResult != null)
                _ = PcBattleUiRenderer.Render(game, playback);
            if (stage.NativeResult != null) return skillStarted;
            if (game.NativeSelectionGate is { Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                game.ConfirmNativeSelection();
            game.TickMotionAudioRelease();
            game.TickBattleClock();
            game.TickBattlePresentation();
        }
        return skillStarted;
    }
}
