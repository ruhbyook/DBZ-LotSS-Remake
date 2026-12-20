using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBattleCompletion
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    public int LastRefreshResolverTarget { get; private set; }

    public OriginalBattleCompletion(OriginalEffectData data, EffectVmMemory memory)
    {
        _ = new OriginalBattleVisualScript(data, memory);
        this.data = data; this.memory = memory;
    }

    // 05:9C57 through the copyback branch. The returned PC is a continuation, not a completed turn.
    public OriginalCompletionCopyBack ApplyResourcesAndCopyBack()
    {
        foreach (var a in new[] { 0x1420, 0x1460, 0x1421, 0x1461 }) memory.WriteByte(a, 0x80);
        memory.WriteByte(0x1570, 0); memory.WriteByte(0xB7, 0);
        var side = memory.ReadByte(0x14C2);
        side = (side ^ ((side & 2) >> 1)) & 1; memory.WriteByte(0x14C2, side);
        var player = memory.ReadWord(0x14C3); var opponent = memory.ReadWord(0x14C5);
        if ((memory.ReadByte(0x14C7) & 4) != 0)
        {
            var offset = side == 0 ? opponent : player; var start = side == 0 ? 0xE00 : 0xB00;
            memory.WriteWord(0, offset); memory.WriteByte(2, 0);
            var remaining = new OriginalBattleRoster(data, memory).CountEligible(offset, start, skipFirst: true);
            if (remaining == 0) memory.WriteByte(0x14C7, memory.ReadByte(0x14C7) & 0xFB);
        }
        var active = side == 0 ? 0x1400 : 0x1440; int? cost = null; var restored = false;
        if ((memory.ReadByte(0x14C7) & 0x0D) == 0)
        {
            memory.WriteWord(8, 0);
            var action = memory.ReadByte((side == 0 ? 0xB12 + player : 0xE12 + opponent) & 65535);
            var playerGoku = side == 0 && BaseIdentity(memory.ReadByte(active + 1)) == 0;
            if (!playerGoku || action != 0x3C)
            {
                if (playerGoku)
                {
                    var previous = memory.ReadByte(0x1EE); memory.WriteByte(0x1EE, memory.ReadByte(0xC36));
                    if (previous >= 0x80) memory.WriteByte(8, 10);
                }
                // 03:87B7 clears its word scratch and loads the raw action's byte cost.
                memory.WriteWord(0x10, action); memory.WriteWord(0, data.ReadByte(0x03884B + action));
                memory.WriteWord(2, 0); memory.WriteWord(4, 0);
                cost = (memory.ReadWord(0) + memory.ReadWord(8)) & 65535; memory.WriteWord(0, cost.Value);
                var ki = memory.ReadWord(active + 5);
                if (ki <= cost.Value)
                {
                    if (BaseIdentity(memory.ReadByte(active + 1)) == 0 && memory.ReadByte(8) != 0)
                    {
                        memory.WriteByte(0xC36, 0); memory.WriteByte(0x1EE, 0); memory.WriteByte(0xC37, 0);
                        memory.WriteByte(active + 1, 0x39); memory.WriteWord(active + 7, memory.ReadWord(0x1EB));
                        memory.WriteByte(active + 9, memory.ReadByte(0x1ED)); restored = true;
                    }
                    memory.WriteWord(active + 5, 0);
                }
                else memory.WriteWord(active + 5, ki - cost.Value);
            }
        }
        var playerCopied = memory.ReadByte(0x1401) != 0x53;
        if (playerCopied) CopyBack(0x1400, (0xB00 + player) & 65535);
        CopyBack(0x1440, (0xE00 + opponent) & 65535);
        return new(playerCopied ? 0x059D97 : 0x059FA8, active, cost, restored, playerCopied);
    }

    private int BaseIdentity(int id) => data.ReadByte(0x0D8200 + (id & 0x7F)) & 0x7F;

    public OriginalBattleEndDecision CompleteTurn()
    {
        LastRefreshResolverTarget = 0;
        var copyBack = ApplyResourcesAndCopyBack();
        if (copyBack.PlayerCopied) { PreparePostCopyBackProgress(); ApplyProgressAndRefresh(); }
        return ExecuteEndDecision();
    }

    // 05:9F6F..9FA8, including the original byte-width progress operation at A02A.
    public bool ApplyProgressAndRefresh()
    {
        LastRefreshResolverTarget = 0;
        var side = memory.ReadByte(0x14C2) & 1; var offset = memory.ReadWord(side == 0 ? 0x14C3 : 0x14C5);
        var address = ((side == 0 ? 0xB18 : 0xE18) + offset) & 65535; var previous = memory.ReadByte(address);
        memory.WriteByte(1, previous);
        var progress = ((previous & 0x70) + memory.ReadByte(0)) & 255; if (progress >= 0x80) progress = 0x70;
        memory.WriteByte(0, progress); memory.WriteByte(address, (previous & 0x8F) | progress);
        if ((memory.ReadByte(address) & 0x70) == 0x70) return false;
        var refresh = new OriginalBattleCardRefresh(data, memory); refresh.Refresh(side, offset);
        LastRefreshResolverTarget = refresh.LastResolverTarget; return true;
    }

    // 05:9FA8..A011: this is the final decision after progress/card refresh, not a replacement for them.
    public OriginalBattleEndDecision ExecuteEndDecision()
    {
        memory.WriteByte(0xB6, 5); memory.WriteByte(0xAC, 0); memory.WriteWord(0, 0xB00); memory.WriteByte(2, 0);
        var roster = new OriginalBattleRoster(data, memory); var defeat = roster.CheckPlayerDefeat();
        if (!defeat.Zero) return Exit(OriginalBattleEndKind.PlayerDefeat, 0x81);
        memory.WriteWord(0, 0xE00); memory.WriteByte(2, 0);
        if (roster.CountEligible(0xE00, 0) == 0)
        {
            RestoreExitActors(); memory.WriteByte(0xB6, 3);
            return Exit(OriginalBattleEndKind.OpponentDefeat, 0x80);
        }
        if (memory.ReadByte(0x1D6) >= 0x80 && (memory.ReadByte(0x1E7) & 2) != 0 &&
            (memory.ReadByte(0xE18) & memory.ReadByte(0xB18) & 0xF0) == 0xF0 &&
            ((memory.ReadByte(0xC40) + 1) & 255) >= memory.ReadByte(0x7B7))
        {
            RestoreExitActors(); return Exit(OriginalBattleEndKind.StoryLimit, 0x82);
        }
        MarkQueuedActions(); memory.WriteByte(0xAB, 1);
        return new(OriginalBattleEndKind.Continue, 1, defeat);

        OriginalBattleEndDecision Exit(OriginalBattleEndKind kind, int code)
        { memory.WriteByte(0x15FA, code); memory.WriteByte(0xAB, 0x13); return new(kind, 0x13, defeat); }
    }

    private void RestoreExitActors()
    {
        if (memory.ReadByte(0x1D6) < 0x80) return;
        memory.WriteByte(0x1420, memory.ReadByte(0x1401)); memory.WriteByte(0x1460, memory.ReadByte(0x1441));
        memory.WriteByte(0x1421, 0); memory.WriteByte(0x1461, 0);
    }

    private void MarkQueuedActions()
    {
        static bool Special(int action) => action is 0x12 or 0x1C or 0x22 or 0x23 or 0x27;
        for (var offset = 0; offset < 0x120; offset += 32)
        {
            var a = 0xB00 + offset;
            if ((memory.ReadByte(a) & 0xC0) == 0xC0 && memory.ReadByte(a + 0x18) >= 0x80 && Special(memory.ReadByte(a + 0x12)))
                memory.WriteByte(a + 0x18, memory.ReadByte(a + 0x18) | 8);
        }
        for (var offset = 0; offset < 0xA0; offset += 32)
        {
            var a = 0xE00 + offset; var action = memory.ReadByte(a + 0x12);
            if ((memory.ReadByte(a) & 0x40) != 0 && memory.ReadByte(a + 0x18) >= 0x80 &&
                (Special(action) || action == 0x1A && memory.ReadByte(a + 1) == 0x27))
                memory.WriteByte(a + 0x18, memory.ReadByte(a + 0x18) | 8);
        }
    }

    // 05:9D97 through 9F6F. Progress has been selected but not applied to the long record yet.
    public OriginalCompletionProgress PreparePostCopyBackProgress()
    {
        ForcedBodySwitchHandoff = false;
        if (memory.ReadByte(0x15F1) == 2) RestoreBodySwitchKnockouts();
        if (memory.ReadByte(0x14EE) != 0)
        {
            var source = memory.ReadWord(0x14EF);
            for (var i = 0; i < 32; i++) Swap(0xB00 + source + i, 0xE80 + i);
            memory.WriteByte(0x14EE, memory.ReadByte(0x14EE) - 1);
            if (memory.ReadByte(0x14EE) != 0) SelectExtraActor(source + 0x20);
        }
        else if ((memory.ReadByte(0x14C2) & 1) == 0 && (memory.ReadByte(0x14C7) & 4) == 0 &&
            BaseIdentity(memory.ReadByte(0x1401)) == 0x0F && memory.ReadByte(0x1412) == 0x1C && (memory.ReadByte(0x4F) & 3) != 0)
        {
            var count = (memory.ReadByte(0x2F) & 8) | 1; memory.WriteByte(0x14EE, count);
            SelectExtraActor(count == 1 ? memory.ReadByte(0x31) & 0x60 : 0);
        }
        memory.WriteByte(0, 0x70);
        var active = (memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
        if (memory.ReadByte(0xEA3) == 0x51 && active == 0x1400 && memory.ReadWord(0x1443) == 1 && memory.ReadByte(0x15F1) != 2)
        {
            ForcedBodySwitchHandoff = true;
            memory.WriteByte(0x15FA, 0x81); memory.WriteByte(0xE14, 9); memory.WriteByte(0xE16, 5); memory.WriteByte(0xE12, 0x2E);
            memory.WriteByte(0xE18, memory.ReadByte(0xE18) & 0x8F); memory.WriteByte(0xB18, memory.ReadByte(0xB18) | 0x70);
        }
        var delta = 0x70;
        if (memory.ReadByte(active + 0x19) < 0x80 && (memory.ReadByte(0x14C7) & 0x0D) == 0)
        {
            var identity = BaseIdentity(memory.ReadByte(active + 1));
            if (active == 0x1400 && identity == 0x0F) delta = memory.ReadByte(0x14EB) == 0x81 ? 0x70 : 0x40;
            else if (active == 0x1400 && identity == 9 && (memory.ReadByte(0x14EA) & 0x10) != 0 && (memory.ReadByte(0x14EA) & 3) != 0) delta = 0x30;
            else
            {
                var id = memory.ReadByte(active + 1); var packed = data.ReadByte(0x0D8269 + (id >> 1));
                var profile = ((id & 1) == 0 ? packed >> 4 : packed) & 15;
                delta = data.ReadByte(0x05A03E + profile * 4 + (memory.ReadByte(0x2F) & 3));
            }
        }
        memory.WriteByte(0, delta);
        return new(0x059F6F, active, delta);
    }

    internal bool ForcedBodySwitchHandoff { get; private set; }

    private void RestoreBodySwitchKnockouts()
    {
        var player = memory.ReadWord(0x15F2); var enemy = memory.ReadWord(0x15F4);
        if (memory.ReadWord(0x14C3) == player && memory.ReadWord(0xB03 + player) == 0)
        {
            memory.WriteByte(0xB1B + player, memory.ReadByte(0xE1B + enemy));
            for (var i = 1; i <= 13; i++) memory.WriteByte(0xB00 + player + i, memory.ReadByte(0xE00 + enemy + i));
            memory.WriteByte(0x10, 255); memory.WriteWord(0xB03 + player, 0);
            memory.WriteByte(0xE01 + enemy, memory.ReadByte(0x15F7)); memory.WriteByte(0xE1B + enemy, memory.ReadByte(0x15F9));
            if (memory.ReadByte(0xEA3) != 0x51) memory.WriteByte(0x15F1, 0);
        }
        if (memory.ReadWord(0x14C5) != enemy || memory.ReadWord(0xE03 + enemy) != 0) return;
        if (memory.ReadByte(0x15F1) == 2)
        {
            Swap(0xB1B + player, 0xE1B + enemy);
            for (var i = 0; i <= 13; i++) Swap(0xB00 + player + i, 0xE00 + enemy + i);
            memory.WriteByte(0x10, 255); memory.WriteByte(0x15F1, 0);
        }
        memory.WriteByte(0xE00 + enemy, 0); memory.WriteByte(0xB00 + player, memory.ReadByte(0xB00 + player) | 0xC0);
        memory.WriteWord(0xB03 + player, 6);
        var active = (memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
        memory.WriteByte(active + 1, memory.ReadByte(0xB01 + player));
    }

    private void SelectExtraActor(int offset)
    {
        do
        {
            var a = 0xB00 + offset;
            if ((memory.ReadByte(a) & 0xC0) == 0xC0 && memory.ReadByte(a + 0x18) >= 0x80 && BaseIdentity(memory.ReadByte(a + 1)) != 0x0F)
            { memory.WriteWord(0x14EF, offset); return; }
            offset = (offset + 0x20) & 65535;
        } while (offset < 0x120);
        memory.WriteByte(0x14EE, 0);
    }

    private void Swap(int a, int b)
    { var value = memory.ReadByte(a); memory.WriteByte(a, memory.ReadByte(b)); memory.WriteByte(b, value); }

    private void CopyBack(int working, int record)
    {
        var action = memory.ReadByte((record + 0x12) & 65535);
        for (var i = 0; i < 0x20; i++) memory.WriteByte((record + i) & 65535, memory.ReadByte(working + i));
        memory.WriteByte((record + 0x12) & 65535, action);
    }
}

public sealed record OriginalCompletionCopyBack(int NextPc, int ActiveSlot, int? KiCost, bool RestoredForm, bool PlayerCopied);
public sealed record OriginalCompletionProgress(int NextPc, int ActiveSlot, int Delta);
public enum OriginalBattleEndKind { Continue, PlayerDefeat, OpponentDefeat, StoryLimit }
public sealed record OriginalBattleEndDecision(OriginalBattleEndKind Kind, int PhaseAfter, OriginalBattleDefeatCheck PlayerCheck);
