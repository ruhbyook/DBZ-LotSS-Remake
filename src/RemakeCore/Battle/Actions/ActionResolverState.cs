namespace DbzLotss.RemakeCore.Battle.Actions;

public sealed class ActionResolverState
{
    public byte PowerUpOnceMask { get; set; }

    public byte GalickGunOnceMask { get; set; }

    public byte StagedGalickGunMask { get; set; }

    public byte KaiokenState { get; set; }

    public byte SpiritBombState { get; set; }

    public void ResetBattleScopedState()
    {
        PowerUpOnceMask = 0;
        GalickGunOnceMask = 0;
        KaiokenState = 0;
        SpiritBombState = 0;
    }

    public void ClearVolatilePowerState()
    {
        KaiokenState = 0;
        SpiritBombState = 0;
    }

    public ActionResolverContextState SaveContextState()
    {
        return new ActionResolverContextState
        {
            PowerUpOnceMask = PowerUpOnceMask,
            KaiokenState = KaiokenState,
            SpiritBombState = SpiritBombState
        };
    }

    public void RestoreContextState(ActionResolverContextState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        PowerUpOnceMask = state.PowerUpOnceMask;
        KaiokenState = state.KaiokenState;
        SpiritBombState = state.SpiritBombState;
    }
}
