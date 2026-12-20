using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 03:812D's Auto branch for the ordinary Goku/Piccolo party. Scene entry,
// enemy preparation and action materialization remain separate owners.
internal sealed class OriginalRaditzAutoCards(OriginalEffectData data, EffectVmMemory memory)
{
    private int B(int a) => memory.ReadByte(a);
    private int W(int a) => memory.ReadWord(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private void W(int a, int v) => memory.WriteWord(a, v);

    internal void ValidateAssignment(int scene = 2, bool storyAuto = false)
    {
        if (memory.Bytes.Length != 0x20000 || B(0x61) != scene || B(0xEA3) != 5 || B(0xD81) < 128 ||
            B(0x1BB) != 2 || B(0xC37) >= 128 || B(0xC3E) >= 128 || B(0xC3A) > 4 ||
            B(0xB00) != 0xC0 || B(0xB20) != 0xC0 || B(0xB01) != 0 ||
            B(0xB21) != (storyAuto ? 1 : 2) ||
            B(0xB1C) != 0 || B(0xB3C) != 2 || B(0xB1B) > 7 || B(0xB3B) > 7 ||
            Enumerable.Range(2, 7).Any(i => B(0xB00 + i * 32) != 0))
            throw new NotSupportedException("Raditz Auto cards require the ordinary two-person Goku/Piccolo party.");
        var committed = (B(0xB18) >= 128 ? 1 : 0) + (B(0xB38) >= 128 ? 1 : 0);
        var available = Enumerable.Range(0, 5).Count(i => B(0x140 + i * 6) < 128);
        if (committed == 2 || B(0x74B) != committed || available < 2 - committed ||
            B(0xC3A) + 2 - committed > 5 || Enumerable.Range(0, 5).Any(i => B(0x140 + i * 6) < 128 &&
                (B(0x143 + i * 6) is < 1 or > 8 || B(0x144 + i * 6) is < 1 or > 8 || B(0x145 + i * 6) > 7)))
            throw new NotSupportedException("Raditz Auto cards require enough valid cards and consistent participation counters.");
    }

    internal void Assign(bool storyAuto = false)
    {
        ValidateAssignment(storyAuto: storyAuto);
        B(0x10, 0); // 03:8280 identity-zero search; normal Goku has no transformation override.
        var cards = new OriginalBattleCardRefresh(data, memory);
        do
        {
            var actor = B(0xB18) < 128 ? 0xB00 : 0xB20;
            if (actor == 0xB00 && B(0xB38) < 128 &&
                ((memory.ReadLong(actor + 7) - memory.ReadLong(0xB27)) & 0x800000) != 0) actor = 0xB20;
            var selected = BestAttack(i => B(0x145 + i) == 5);
            var choosePhysical = selected < 0;
            if (selected >= 0)
            {
                Install(actor, selected);
                W(0x1E, W(actor + 5));
                if (cards.HasAffordableSkill(B(actor + 1)))
                {
                    cards.SelectCursor(actor); choosePhysical = B(actor + 0x12) == 0;
                }
                else
                {
                    B(actor + 0x12, 0);
                    choosePhysical = Enumerable.Range(0, 5).Any(i => B(0x140 + i * 6) < 128 && B(0x145 + i * 6) != 5);
                }
            }
            if (choosePhysical)
            {
                selected = BestAttack(i => B(0x145 + i) == B(actor + 0x1B));
                if (selected >= 0)
                {
                    if (B(0x65) < 5)
                        for (var i = 0; i < 30; i += 6)
                            if (B(0x140 + i) < 128 && B(0x143 + i) >= 5) { selected = i; break; }
                    if (B(actor + 0x1B) == B(0x145 + selected)) B(actor + 0x18, B(actor + 0x18) | 8);
                }
                else
                {
                    selected = BestAttack(_ => true);
                    if (B(0x65) < 4)
                    {
                        B(0x66, 0);
                        for (var i = 0; i < 30; i += 6)
                            if (B(0x140 + i) < 128 && B(0x144 + i) >= B(0x66))
                            { B(0x66, B(0x144 + i)); W(0x67, i); }
                        if (B(0x66) >= 4) selected = W(0x67);
                    }
                }
                Install(actor, selected);
            }
            B(0x140 + selected, 128);
            new OriginalPlanningCardAnimation(data, memory).CompactOrRefill();
            B(0xC3A, B(0xC3A) + 1); B(0x74B, B(0x74B) + 1);
        } while (B(0x74B) < B(0x1BB) && B(0xC3A) < 5);
        B(0xC3E, 128); B(0x10, 7); // No identity07 guest or identity>=0B records in this party.
    }

    // 03:8F5F, followed by 03:90A6 and 03:9105 in the scene-four initializer.
    internal void PrepareActions(bool committedStory = false, bool storyAuto = false)
    {
        if (committedStory && storyAuto)
            throw new ArgumentException("Story cards cannot be both committed and assigned by Auto.");
        if (memory.Bytes.Length != 0x20000 || B(0x61) != 2 || B(0xEA3) != 5 ||
            (committedStory ? B(0xD81) != 0 || B(0x1648) != 128 || B(0x1D8) != 1 || B(0x1E7) != 0 :
                storyAuto ? B(0xD81) < 128 || B(0x1648) != 128 || B(0x1D8) != 1 || B(0x1E7) != 0 :
                B(0xD81) < 128) ||
            B(0xC3E) < 128 || B(0x1BB) != 2 || B(0x74B) != (committedStory ? 3 : 2) ||
            B(0xB00) != 0xC0 || B(0xB20) != 0xC0 || B(0xB01) != 0 || B(0xB21) != (committedStory || storyAuto ? 1 : 2) ||
            B(0xB18) < 128 || B(0xB38) < 128 || B(0xE00) != 0x40 || B(0xE01) != 2 ||
            B(0xE16) > 7 || B(0xE1B) > 7 ||
            Enumerable.Range(2, 7).Any(i => B(0xB00 + i * 32) != 0 || B(0xB18 + i * 32) >= 128) ||
            Enumerable.Range(1, 4).Any(i => B(0xE00 + i * 32) != 0 || B(0xE18 + i * 32) >= 128))
            throw new NotSupportedException("Raditz action preparation requires the assigned two-person Auto party and one Raditz record.");
        var cards = new OriginalBattleCardRefresh(data, memory);
        B(0xE18, B(0xE18) | 128);
        if (B(0xE16) == 5)
        {
            W(0x1E, W(0xE05));
            if (cards.HasAffordableSkill(B(0xE01))) cards.SelectCursor(0xE00);
            else B(0xE12, 0);
        }
        else
        {
            if (B(0xE16) == B(0xE1B)) B(0xE18, B(0xE18) | 8);
            B(0xE12, 0);
        }
        for (var offset = 0; offset < 64; offset += 32)
        {
            if (B(0xB16 + offset) != 5) B(0xB12 + offset, 0);
            cards.Materialize(0, offset);
        }
        cards.Materialize(1, 0);
    }

    private int BestAttack(Func<int, bool> accepts)
    {
        B(0x65, 0);
        for (var i = 0; i < 30; i += 6)
            if (B(0x140 + i) < 128 && accepts(i) && B(0x143 + i) >= B(0x65))
            { B(0x65, B(0x143 + i)); W(0x63, i); }
        return B(0x65) == 0 ? -1 : W(0x63);
    }

    private void Install(int actor, int card)
    {
        W(actor + 0x14, W(0x143 + card)); B(actor + 0x16, B(0x145 + card));
        if (B(actor + 0x16) != 5) B(actor + 0x12, 0);
        B(actor + 0x18, B(actor + 0x18) | 128);
    }
}
