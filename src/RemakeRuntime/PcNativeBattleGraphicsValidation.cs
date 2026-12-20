using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private int? nativeCompletedGraphicsEvent;

    private void RetireNativeGraphicsEvent(int index)
    {
        if (State.Battle is not { } battle) return;
        if (NativeGroupCaption(battle,index) || NativeGohanRagePrefix(battle,index))
        {
            nativeCompletedGraphicsEvent = null;
            return;
        }
        if (nativeCompletedGraphicsEvent == index)
        {
            nativeCompletedGraphicsEvent = null;
            CompleteNativeHelperGraphics(index);
            CompleteNativeActionGraphics(index);
        }
        else if (battle.NativeGraphicsResidency is not null || battle.NativeSkills?.ContainsKey(index) == true)
            LoseNativeGraphicsResidency("The event was advanced without its native graphics completion.");
    }

    private static PcNativeSelectedSkillBuild PrepareSavedNativeMovie(PcNativeBattleGraphics module,
        PcNativeSelectedSkillRequest request, PcNativeSelectedSkillPlayback saved,
        PcNativeGraphicsPlayback? graphics)
    {
        if (saved.InitializedEntrySha256 is not { } hash)
        {
            if (graphics is not null)
                throw new InvalidDataException("An isolated native movie has an orphaned graphics entry.");
            return PcNativeSelectedSkillMovie.Prepare(module, request, saved.EntryClock4F,
                saved.EntryClock51, NativeSelectedPreparationFrames);
        }
        if (graphics is null || graphics.Entry.ModuleSha256 != saved.ModuleSha256 ||
            graphics.Entry.Identity() != hash)
            throw new InvalidDataException("Saved native movie lost its initialized graphics entry.");
        return PcNativeSelectedSkillMovie.PrepareInitialized(module, request,
            graphics.Entry.Graphics(), NativeSelectedPreparationFrames, saved.SourceFrameCommit);
    }

    private static void ValidateNativeGraphicsState(PcContent content, PcSave state)
    {
        if (state.Battle is not { } battle) return;
        if (battle.NativeGraphicsResidency is { } resident)
        {
            _ = content.ResolveNativeBattleGraphics(resident.ModuleSha256);
            _ = resident.Graphics();
            if (battle.NativeGraphicsResidencyUnavailable is not null)
                throw new InvalidDataException("Unavailable battle graphics retain a resident checkpoint.");
        }
        if (battle.NativeActionCompletions is { } journal)
        {
            var previousEnd = -1;
            foreach (var (key, completion) in journal.OrderBy(pair => pair.Key))
            {
                if (completion is null || completion.FirstEvent <= previousEnd ||
                    completion.LastEvent != key || completion.LastEvent < completion.FirstEvent ||
                    (uint)completion.LastEvent >= battle.Events.Count || completion.Party is null ||
                    completion.Enemies is null)
                    throw new InvalidDataException("Invalid native main-action journal range.");
                ValidateNativePowerRestored(battle, completion);
                var representative = battle.NativeSkills?.FirstOrDefault(pair =>
                    pair.Key >= completion.FirstEvent && pair.Key <= completion.LastEvent).Value;
                if (representative is not null) _ = completion.After(representative);
                previousEnd = completion.LastEvent;
            }
        }
        if (battle.NativeSkills is { } requests)
            foreach (var (index, request) in requests)
            {
                if (request is null) continue; // The existing request validator reports this.
                if (request.Header is { } header)
                {
                    if (header.Party is null || header.Enemies is null)
                        throw new InvalidDataException("Invalid selected graphics header roster.");
                    _ = header.Input(request.Environment.Clock4F, request.Environment.Clock51);
                    _ = request.SelectionInput(request.Environment.Clock4F, request.Environment.Clock51);
                }
                if (request.ActionStartEvent is { } first &&
                    (first < 0 || first > index || battle.NativeActionCompletions?.Values.Any(completion =>
                        completion.FirstEvent == first && index <= completion.LastEvent) != true))
                    throw new InvalidDataException("Captured native contact lost its main-action journal.");
            }
        var presentation = battle.Presentation;
        if (presentation?.NativeHeader is { } headerState)
        {
            var module = content.ResolveNativeBattleGraphics(headerState.ModuleSha256);
            var request = NativePresentationRequest(battle, presentation.Event, headerState);
            if (!ValidateNativePhysicalHeader(content, request, headerState))
            {
                if (request.Header is null)
                    throw new InvalidDataException("Native selection lost its captured header.");
                _ = module.RestoreSelection(request.SelectionInput(headerState.EntryClock4F, headerState.EntryClock51),
                    headerState.Current.Graphics(), NativePresentationHeader(headerState, request).Input(headerState.EntryClock4F, headerState.EntryClock51),
                    NativeSelectionCallbacks(module));
            }
        }
        if (presentation?.NativeGraphics is not { } graphics) return;
        if (graphics.Interactive is not null)
        {
            _ = content.ResolveNativeBattleGraphics(graphics.Entry.ModuleSha256);
            _ = graphics.Entry.Graphics();
            if(battle.NativeSkills?.GetValueOrDefault(presentation.Event) is{} finale&&NappaFinaleRequest(finale))ValidateNappaFinalePresentation(state);
            else ValidateNativeInteractiveGraphics(battle,presentation,graphics);
            return;
        }
        var selected = battle.NativeSkills?.GetValueOrDefault(presentation.Event)
            ?? throw new InvalidDataException("Native graphics shadow lost its captured contact.");
        if (presentation.NativeSkill is not null) return; // Validated with its bound checkpoint below.
        var owner = content.ResolveNativeBattleGraphics(graphics.Entry.ModuleSha256);
        var build = PcNativeSelectedSkillMovie.PrepareInitialized(owner, selected, graphics.Entry.Graphics(),
            NativeSelectedPreparationFrames);
        if (build.Movie is { } movie)
        {
            if (graphics.NativeFrames != movie.Frames || graphics.UnavailableReason is not null ||
                graphics.Exit is null || graphics.Exit.ModuleSha256 != graphics.Entry.ModuleSha256 ||
                graphics.Exit.Identity() != PcBattleGraphicsResidency.Capture(graphics.Entry.ModuleSha256,
                    movie.FinalGraphicsResidency).Identity())
                throw new InvalidDataException("Saved native graphics shadow differs from its selected input.");
        }
        else if (graphics.Exit is not null || graphics.NativeFrames != 0 ||
            graphics.UnavailableReason != build.UnavailableReason)
            throw new InvalidDataException("Saved unavailable graphics shadow differs from its selected input.");
    }
}
