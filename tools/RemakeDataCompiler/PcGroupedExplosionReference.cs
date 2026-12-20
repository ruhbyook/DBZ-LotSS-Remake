using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Offline post-immediate-result entry. The independent source probe owns
// qualification of this projection against the original calculation.
public static class PcGroupedExplosionReference
{
    internal static JsonElement Selected(JsonElement context, bool enemy)
    {
        var index = context.GetProperty(enemy ? "SelectedEnemyIndex" : "SelectedPlayerIndex").GetInt32();
        return context.GetProperty(enemy ? "Enemies" : "Party").EnumerateArray()
            .Single(row => row.GetProperty("Index").GetInt32() == index).GetProperty("Record");
    }

    public static int SourceFlow(JsonElement context)
        => context.GetProperty("GroupOrdinal").GetInt32() == 0 ? 0x44 : 0x54;

    public static void ValidateInput(JsonElement context, BattleResultState result)
    {
        int Read(string name) => context.GetProperty(name).GetInt32();
        var actor = Selected(context, true);
        var target = Selected(context, false);
        var players = context.GetProperty("Party").EnumerateArray().ToArray();
        var enemies = context.GetProperty("Enemies").EnumerateArray().ToArray();
        var enemyRow = enemies.Single(row => row.GetProperty("Index").GetInt32() == Read("SelectedEnemyIndex"));
        if (!context.GetProperty("EnemyCast").GetBoolean() || Read("SourceSide14C2") != 1 ||
            Read("Map") != 5 || Read("Encounter") != 20 || context.GetProperty("Air").GetBoolean() ||
            Read("Flags") is < 0 or > 255 || Read("Terrain") is < 0 or > 255 ||
            Read("BackgroundIndex") is < 0 or > 255 ||
            Read("GroupCount") is < 2 or > 9 || Read("GroupOrdinal") < 0 || Read("GroupOrdinal") >= Read("GroupCount") ||
            Read("SelectedPlayerIndex") is < 0 or > 8 || Read("SelectedEnemyIndex") is < 0 or > 4 ||
            enemyRow.GetProperty("Formation").GetInt32() is < 0 or > 4 ||
            players.Length is < 2 or > 9 || enemies.Length is < 1 or > 5 ||
            players.Select(row => row.GetProperty("Index").GetInt32()).Distinct().Count() != players.Length ||
            enemies.Select(row => row.GetProperty("Index").GetInt32()).Distinct().Count() != enemies.Length ||
            enemies.Select(row => row.GetProperty("Formation").GetInt32()).Distinct().Count() != enemies.Length ||
            players.Any(row => row.GetProperty("Index").GetInt32() is < 0 or > 8) ||
            enemies.Any(row => row.GetProperty("Index").GetInt32() is < 0 or > 4 ||
                row.GetProperty("Formation").GetInt32() is < 0 or > 4) ||
            actor.GetProperty("CardId").GetInt32() != 14 || actor.GetProperty("ActionId").GetInt32() != 28 ||
            (actor.GetProperty("Control").GetInt32() & 8) == 0 ||
            (target.GetProperty("SlotFlags").GetInt32() & 0x40) == 0 || target.GetProperty("Control").GetInt32() < 128 ||
            Read("RawHits") is < 0 or > 4 || Read("RawRank") is < 0 or > 4 ||
            Read("RawDamage") is < 0 or > 0xFFFFFF ||
            result.HitCount != Read("RawHits") || result.Rank != Read("RawRank") || result.Damage24 != Read("RawDamage") ||
            Read("EffectiveModifier") != (result.HitCount == 0 ? 1 : 0) ||
            Read("Latch") is < 0 or > 255 || Read("Staged") != 0 ||
            Read("SourceClock4F") is < 0 or > 65535 || Read("SourceClock51") is < 0 or > 65535)
            throw new InvalidDataException("Grouped Explosion requires its actual grounded Nappa contact and full result.");
        if (context.TryGetProperty("SourceFlow14C7", out var flow) && flow.GetInt32() != SourceFlow(context))
            throw new InvalidDataException("Grouped Explosion flow differs from its source contact ordinal.");
        _ = context.GetProperty("SourcePreviousKaioken").GetBoolean();
    }

    internal static void InitializeRecords(EffectVmMemory memory, JsonElement context)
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
        var enemy = context.GetProperty("Enemies").EnumerateArray()
            .Single(row => row.GetProperty("Index").GetInt32() == context.GetProperty("SelectedEnemyIndex").GetInt32());
        memory.WriteWord(0x14C3, context.GetProperty("SelectedPlayerIndex").GetInt32() * 32);
        memory.WriteWord(0x14C5, enemy.GetProperty("Formation").GetInt32() * 32);
        memory.WriteByte(0x1412, 0);
        memory.WriteByte(0x1452, 28);
        memory.WriteByte(0x14C2, 1);
        memory.WriteByte(0x14C7, SourceFlow(context));
        memory.WriteByte(0x14D3, context.GetProperty("EffectiveModifier").GetInt32());
        memory.WriteByte(0x2F, context.GetProperty("Latch").GetInt32());
        memory.WriteWord(0x14E4, 0);
        memory.WriteByte(0x14E8, context.GetProperty("Staged").GetInt32());
        memory.WriteWord(0x4F, context.GetProperty("SourceClock4F").GetInt32());
        memory.WriteWord(0x51, context.GetProperty("SourceClock51").GetInt32());
        memory.WriteByte(0x1EE, context.GetProperty("SourcePreviousKaioken").GetBoolean() ? 0x80 : 0);
    }

    internal static void InitializeAfterImmediateResult(OriginalEffectData source, EffectVmMemory memory)
    {
        // 05:8887's group branch after 05:899C has already supplied the
        // traced result. Keep that observed result and its scratch state
        // while applying the source presentation writes in order.
        var presentation = new OriginalCounterattackPresentation(source, memory);
        presentation.ResetScroll();
        memory.WriteByte(0xB0, 0x10);
        presentation.InitializeActors();
        memory.WriteByte(0x1429, 0);
        memory.WriteByte(0x1469, 0);
        memory.WriteByte(0x1427, 2);
        memory.WriteByte(0x1467, 2);
        memory.WriteWord(0x726, 65535);
        memory.WriteByte(0xB6, (memory.ReadByte(0x14C2) & 1) + 3);

        // Preserve selection Finish's C1C8 classification, which survives
        // the subsequent group actor initialization.
        byte Pulse(int address)
        {
            var flags = memory.ReadByte(address) & 0x24;
            var attribute = source.ReadByte(0x0D8200 + (memory.ReadByte(address + 0x20) & 127));
            if ((attribute & 127) == 0 && memory.ReadByte(0x1EE) >= 128) return 0x81;
            return flags == 0x20 ? (byte)0x82 : flags == 0x24 ? (byte)0x83 : (byte)0x80;
        }
        memory.WriteByte(0x153B, Pulse(0x1400));
        memory.WriteByte(0x153C, Pulse(0x1440));
    }

    public static (PcSkillClip Clip, PcResolvedSkillComponentReference.Evidence Proof) Build(
        OriginalEffectData source, OriginalBattleGraphics graphics, JsonElement context,
        Func<byte[], int, byte[]?, string> texture)
    {
        var result = new BattleResultState(context.GetProperty("RawHits").GetInt32(),
            context.GetProperty("RawRank").GetInt32(), context.GetProperty("RawDamage").GetInt32());
        ValidateInput(context, result);
        var player = Selected(context, false).GetProperty("CardId").GetInt32();
        var collector = new PcResolvedSkillComponentReference(player, 14, texture);
        var motion = PcPhysicalMotionReference.Build(source, 0x3B, false, true,
            result.HitCount == 0 ? 0 : 1 + Math.Min(3, result.Rank), context.GetProperty("Flags").GetInt32(),
            graphics: graphics, skill: true, playerIdentity: player, enemyIdentity: 14,
            resultOverride: result, groupedExplosion: context,
            observeDisplay: collector.Display, observeWrites: collector.Writes,
            observePalette: collector.Palette, observeEffects: collector.Capture);
        return collector.Complete(motion);
    }
}
