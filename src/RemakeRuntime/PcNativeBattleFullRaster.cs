using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private PcBattleGraphicsResidency? fullRasterEntry;
    private PcNativeSelectedSkillRequest? fullRasterRequest;
    private PcNativeSelectedSkillMovie? fullRasterMovie;

    // Read-only full source viewport. Static owners keep their qualified
    // arena while a matching captured native entry supplies the missing top.
    internal EffectBattleRaster? RenderNativeBattleFull()
    {
        if (State.Battle?.Presentation is not { } presentation) return null;
        if(NappaFinaleActive)return RenderNappaFinaleFull();
        if (presentation.NativeResult is not null) return RenderNativeResultFull();
        if (presentation.NativeHeader is not null)
        {
            _ = RenderNativeSelection();
            return nativeHeaderFullRaster;
        }
        if (presentation.NativeSkill is not null)
        {
            // An isolated legacy movie supplies its upper background from
            // the same drawing as its retained actor viewport. The UI keeps
            // ownership of that save's existing lower composition.
            return ActiveNativeSelectedSkill()!.RenderFull(presentation.Frame);
        }
        if (presentation.NativeGraphics is not { Interactive: null, Exit: not null } graphics ||
            graphics.NativeFrames != presentation.Frames ||
            State.Battle.NativeSkills?.GetValueOrDefault(presentation.Event) is not { } request)
            return null;
        if (!ReferenceEquals(fullRasterEntry, graphics.Entry) ||
            !ReferenceEquals(fullRasterRequest, request))
        {
            var module = Content.ResolveNativeBattleGraphics(graphics.Entry.ModuleSha256);
            var built = PcNativeSelectedSkillMovie.PrepareInitialized(module, request,
                graphics.Entry.Graphics(), NativeSelectedPreparationFrames);
            fullRasterEntry = graphics.Entry;
            fullRasterRequest = request;
            fullRasterMovie = built.Movie;
        }
        if (fullRasterMovie is not { } movie || movie.Frames != presentation.Frames) return null;
        if (RenderLegacySyougekihaOpening(State.Battle, presentation, request, graphics.Entry) is { } opening)
            return opening;
        var full=movie.RenderFull(presentation.Frame);
        if (State.Battle.SkillVisuals?.GetValueOrDefault(presentation.Event)?.Scene==PcSyougekihaContext.Scene &&
            PcBattleRenderer.RenderContinuationUpper(this) is{} upper)
            upper.CopyTo(full.Pixels,0);
        return full;
    }
}
