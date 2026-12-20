namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public byte[]? NativeBattleCaption()
    {
        if(State.Battle?.Presentation?.TrainingCaption is{} training)
            return new DbzLotss.RemakeCore.Content.Effects.EffectBattleCaptionLayer(BattleResultMessageData()).Render(TrainingCaptionDisplayMemory());
        if (State.Battle?.Presentation?.NativeResult is not null) return RenderNativeResultCaption();
        if (State.Battle?.Presentation?.NativeHeader is not null) return RenderNativeSelectionCaption();
        if (State.Battle?.Presentation?.NativeSkill is null) return RenderSyougekihaCaption() ?? NativeKaiokenStaticCaption();
        if (State.Battle?.Presentation is not { NativeSkill: not null } presentation) return null;
        return ActiveNativeSelectedSkill()?.RenderCaption(presentation.Frame) ?? RenderSyougekihaCaption();
    }
}
