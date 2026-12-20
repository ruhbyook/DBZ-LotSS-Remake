using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Actual selected raw1 setup. The existing collector retains body/terrain
// ownership, complete source comparison and unsupported-palette guards.
public static class PcSyougekihaReference
{
    internal static JsonElement Selected(JsonElement context, bool enemy)
    {
        var index = context.GetProperty(enemy ? "SelectedEnemyIndex" : "PlayerIndex").GetInt32();
        return context.GetProperty(enemy ? "Enemies" : "Party").EnumerateArray()
            .Single(row => row.GetProperty("Index").GetInt32() == index).GetProperty("Record");
    }

    public static void ValidateInput(JsonElement context, int hits, int rank, int modifier)
    {
        var actor = Selected(context, false);
        var target = Selected(context, true);
        if (context.GetProperty("Map").GetInt32() != 24 || context.GetProperty("Flags").GetInt32() != 1 ||
            context.GetProperty("Air").GetBoolean() || context.GetProperty("Encounter").GetInt32() != 86 ||
            context.GetProperty("Terrain").GetInt32() != 0 || context.GetProperty("BackgroundIndex").GetInt32() != 0 ||
            context.GetProperty("SourceFlow14C7").GetInt32() != 0 || !context.GetProperty("SelectionFinish").GetBoolean() ||
            context.GetProperty("SourcePreviousKaioken").GetBoolean() ||
            actor.GetProperty("CardId").GetInt32() is not(57 or 59 or 80) || target.GetProperty("CardId").GetInt32() != 56 ||
            actor.GetProperty("ActionId").GetInt32() != 1 || actor.GetProperty("CurrentHp").GetInt32() <= 0 ||
            target.GetProperty("CurrentHp").GetInt32() <= 0 ||
            (actor.GetProperty("SlotFlags").GetInt32() & 0x20) != 0 ||
            (target.GetProperty("SlotFlags").GetInt32() & 0x20) != 0 ||
            (actor.GetProperty("Control").GetInt32() & 0x88) != 0x80 ||
            (actor.GetProperty("Control").GetInt32() & 7) != context.GetProperty("SelectedEnemyIndex").GetInt32() ||
            hits is <0 or >4 || rank is <0 or >4 || modifier != (hits == 0 ? 1 : 0) ||
            context.GetProperty("RawDamage").GetInt32() is <0 or >0xFFFFFF ||
            context.GetProperty("Latch").GetInt32() is <0 or >255 || context.GetProperty("Staged").GetInt32() is <0 or >255 ||
            context.GetProperty("SourceClock4F").GetInt32() is <0 or >65535 ||
            context.GetProperty("SourceClock51").GetInt32() is <0 or >65535)
            throw new InvalidDataException("Unqualified actual chosen Syougekiha source input.");
    }

    internal static void InitializeRecords(EffectVmMemory memory, JsonElement context, int modifier)
    {
        void Record(int address, JsonElement record)
        {
            int Read(string name) => record.GetProperty(name).GetInt32();
            memory.WriteByte(address, Read("SlotFlags"));
            memory.WriteByte(address + 1, Read("CardId"));
            memory.WriteByte(address + 2, Read("Level"));
            memory.WriteWord(address + 3, Read("CurrentHp"));
            memory.WriteWord(address + 5, Read("CurrentKi"));
            var power = record.GetProperty("BaseBattlePower").GetInt64();
            memory.WriteWord(address + 7, (int)power);
            memory.WriteByte(address + 9, (int)(power >> 16));
            memory.WriteWord(address + 10, Read("MaxHp"));
            memory.WriteWord(address + 12, Read("MaxKi"));
            foreach (var (offset, name) in new[]
            {
                (14,"PriorityValue"), (18,"ActionId"), (19,"ActionCursor"), (20,"CardAttack"),
                (21,"CardDefense"), (22,"Mode"), (23,"DefenseScale"), (24,"Control"),
                (25,"StatusCounter"), (27,"FavoriteCardStyle"), (28,"OriginalRosterIndex"),
                (29,"ActionMetadata"), (30,"ActionScale")
            })
                memory.WriteByte(address + offset, Read(name));
        }

        foreach (var row in context.GetProperty("Party").EnumerateArray())
            Record(0xB00 + row.GetProperty("Index").GetInt32() * 32, row.GetProperty("Record"));
        foreach (var row in context.GetProperty("Enemies").EnumerateArray())
            Record(0xE00 + row.GetProperty("Formation").GetInt32() * 32, row.GetProperty("Record"));
        Record(0x1400, Selected(context, false));
        Record(0x1440, Selected(context, true));
        var enemyIndex = context.GetProperty("SelectedEnemyIndex").GetInt32();
        var foe = context.GetProperty("Enemies").EnumerateArray()
            .Single(row => row.GetProperty("Index").GetInt32() == enemyIndex);
        memory.WriteWord(0x14C3, context.GetProperty("PlayerIndex").GetInt32() * 32);
        memory.WriteWord(0x14C5, foe.GetProperty("Formation").GetInt32() * 32);
        memory.WriteByte(0x1412, 1);
        memory.WriteByte(0x14C2, 0);
        memory.WriteByte(0x14C7, 0);
        memory.WriteByte(0x14D3, modifier);
        memory.WriteByte(0x2F, context.GetProperty("Latch").GetInt32());
        memory.WriteByte(0x14E8, context.GetProperty("Staged").GetInt32());
        memory.WriteWord(0x14E4, 0);
        memory.WriteWord(0x4F, context.GetProperty("SourceClock4F").GetInt32());
        memory.WriteWord(0x51, context.GetProperty("SourceClock51").GetInt32());
        memory.WriteByte(0x1EE, context.GetProperty("SourcePreviousKaioken").GetBoolean() ? 0x80 : 0);
    }

    public static (PcSkillClip Clip, PcResolvedSkillComponentReference.Evidence Proof) Build(
        OriginalEffectData source, OriginalBattleGraphics graphics, JsonElement context,
        int hits, int rank, int modifier, Func<byte[], int, byte[]?, string> texture)
    {
        ValidateInput(context, hits, rank, modifier);
        var actor = Selected(context, false).GetProperty("CardId").GetInt32();
        var expectedFamily = actor == 80 ? 10 : 0;
        var expectedPalette = actor == 80 ? 1 : 0;
        if (source.ReadByte(0x1ECB09 + actor * 4) != expectedFamily ||
            source.ReadByte(0x1ECB09 + 56 * 4) != 27 ||
            new PcBattlePaletteSampler(source).Style(actor) != expectedPalette)
            throw new InvalidDataException("Selected Syougekiha source geometry/palette class changed.");
        var collector = new PcResolvedSkillComponentReference(actor, 56, texture);
        var rawDamage = context.GetProperty("RawDamage").GetInt32();
        var motion = PcPhysicalMotionReference.Build(source, 0x20, false, false,
            hits == 0 ? 0 : 1 + Math.Min(3, rank), 1,
            graphics: graphics, skill: true, playerIdentity: actor, enemyIdentity: 56,
            resultOverride: new BattleResultState(hits, rank, rawDamage),
            syougekiha: context, observeDisplay: collector.Display,
            observeWrites: collector.Writes, observePalette: collector.Palette, observeEffects: collector.Capture);
        return collector.Complete(motion);
    }
}
