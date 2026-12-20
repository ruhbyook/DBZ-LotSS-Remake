namespace DbzLotss.RemakeCore.Content.Effects;

// 05:89B8's readiness boundary followed by the ordinary05:8A25 caption wait.
// The callback writes only observed private visual state and starts its text.
public sealed class EffectBattleResultCaptionTail
{
    private readonly EffectBattleFramePlayer player;
    private readonly Action<EffectVmMemory> beginResult;
    private readonly EffectBattleHud? hud;

    public EffectBattleResultCaptionTail(EffectBattleFramePlayer player, Action<EffectVmMemory> beginResult,
        IEffectGraphicsData? interfaceData = null, bool messageAfterDrawing = false)
    {
        this.player = player ?? throw new ArgumentNullException(nameof(player));
        this.beginResult = beginResult ?? throw new ArgumentNullException(nameof(beginResult));
        hud = interfaceData is null ? null : new(interfaceData, player.Memory);
        MessageAfterDrawing = messageAfterDrawing;
    }

    public bool Started { get; private set; }
    public bool MessageAfterDrawing { get; }

    public void Begin()
    {
        if (Started) throw new InvalidOperationException("The battle result caption has already begun.");
        if (!ConsumeReadiness()) throw new InvalidOperationException("The battle actors have not reached their result boundary.");
        beginResult(player.Memory);
        player.Memory.WriteByte(0xAC, 0);
        player.Memory.WriteByte(0xAB, player.Memory.ReadByte(0xAB) + 1);
        Started = true;
        AdvanceClocks();
    }

    // The shared message owner has ticked before this frame's drawing pass.
    public EffectBattleFrame Advance(bool render, Action? afterDrawing = null)
    {
        if (!Started) throw new InvalidOperationException("The battle result caption has not begun.");
        var drawing = player.DrawOnly(render, hud is null && afterDrawing is null ? null : () =>
        {
            afterDrawing?.Invoke();
            hud?.ExecuteTick();
            return false;
        });
        var frame = player.UpdateDrawnFrame(drawing);
        if (hud is not null) player.CommitFrame();
        // The frame player advances both clocks itself when actors are still
        // running. Source8A25 reaches its timer/message checks only when ready.
        if (!ConsumeReadiness()) return frame with { Completed = false };
        if (player.Memory.ReadWord(0x726) == 0xFFFF) player.Memory.WriteWord(0x726, 60);
        var complete = player.Memory.ReadByte(0x71B) == 0;
        if (complete)
        {
            player.Memory.WriteByte(0xAC, 0);
            player.Memory.WriteByte(0xAB, player.Memory.ReadByte(0xAB) + 1);
        }
        else AdvanceClocks();
        return frame with { Completed = complete };
    }

    private bool ConsumeReadiness()
    {
        if ((player.Memory.ReadByte(0xB8) & 0xC0) != 0xC0) return false;
        // 05:DFE3 retainsB8 and clears the four remembered palette tiers.
        for (var address = 0x1502; address <= 0x1505; address++) player.Memory.WriteByte(address, 0);
        return true;
    }

    private void AdvanceClocks()
    {
        player.Memory.WriteWord(0x4F, player.Memory.ReadWord(0x4F) + 1);
        player.Memory.WriteWord(0x51, player.Memory.ReadWord(0x51) + 1);
    }
}
