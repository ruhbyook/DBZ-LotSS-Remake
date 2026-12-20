using System.Text.Json;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Selected effect50 begins after its independently calculated result and
// action-name header. The working records still precede status application.
public static class PcPsychoBeamReference
{
    internal static JsonElement Selected(JsonElement context, bool enemy)
    {
        var index = context.GetProperty(enemy ? "SelectedEnemyIndex" : "SelectedPlayerIndex").GetInt32();
        return context.GetProperty(enemy ? "Enemies" : "Party").EnumerateArray()
            .Single(row => row.GetProperty("Index").GetInt32() == index).GetProperty("Record");
    }

    public static void ValidateInput(JsonElement context, BattleResultState result, int modifier)
    {
        int Read(string name) => context.GetProperty(name).GetInt32();
        var players = context.GetProperty("Party").EnumerateArray().ToArray();
        var enemies = context.GetProperty("Enemies").EnumerateArray().ToArray();
        if (Read("Actor") != 56 || Read("Action") != 49 || Read("Recipient") != 59 ||
            Read("Map") != 24 || Read("Flags") != 1 || context.GetProperty("Air").GetBoolean() ||
            Read("Encounter") != 86 || Read("Terrain") != 0 || Read("BackgroundIndex") != 0 ||
            Read("SourceSide14C2") != 1 || Read("SourceFlow14C7") != 0x40 ||
            Read("SourceRepeatCount") != 1 || Read("NativeModifier") != 0 || Read("Staged") != 0 ||
            Read("SourceClock4F") is < 0 or > 65535 || Read("SourceClock51") is < 0 or > 65535 ||
            Read("Latch") is < 0 or > 255 ||
            !context.GetProperty("EffectEntryAfterHeader").GetBoolean() ||
            context.GetProperty("SourceRecipe").GetString() != "ordinary-selected-phase2-after-header-1" ||
            players.Length is < 1 or > 9 || enemies.Length != 1 ||
            players.Select(row => row.GetProperty("Index").GetInt32()).Distinct().Count() != players.Length ||
            players.Any(row => row.GetProperty("Index").GetInt32() is < 0 or > 8) ||
            enemies[0].GetProperty("Index").GetInt32() != 0 ||
            enemies[0].GetProperty("Formation").GetInt32() != 0 ||
            Read("SelectedEnemyIndex") != 0 ||
            result.HitCount is not (0 or 1) || result.Rank != 2 ||
            modifier != (result.HitCount == 0 ? 1 : 0) || result.Damage24 != Read("RawDamage"))
            throw new InvalidDataException("Unqualified selected Psycho Beam source input or profile.");
        var player = Selected(context, false);
        var enemy = Selected(context, true);
        if (player.GetProperty("CardId").GetInt32() != 59 ||
            player.GetProperty("CurrentHp").GetInt32() <= 0 ||
            enemy.GetProperty("CardId").GetInt32() != 56 || enemy.GetProperty("ActionId").GetInt32() != 49 ||
            (enemy.GetProperty("Control").GetInt32() & 0x88) != 0x80)
            throw new InvalidDataException("Selected Psycho Beam working records changed their pre-status body roles.");
        _ = context.GetProperty("SourcePreviousKaioken").GetBoolean();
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
                (14, "PriorityValue"), (18, "ActionId"), (19, "ActionCursor"), (20, "CardAttack"),
                (21, "CardDefense"), (22, "Mode"), (23, "DefenseScale"), (24, "Control"),
                (25, "StatusCounter"), (27, "FavoriteCardStyle"), (28, "OriginalRosterIndex"),
                (29, "ActionMetadata"), (30, "ActionScale")
            })
                memory.WriteByte(address + offset, Read(name));
        }

        foreach (var row in context.GetProperty("Party").EnumerateArray())
        {
            var index = row.GetProperty("Index").GetInt32();
            var record = row.GetProperty("Record");
            Record(0xB00 + index * 32, record);
            memory.WriteByte(0x152D + index, record.GetProperty("OriginalStatusGate").GetInt32());
        }
        foreach (var row in context.GetProperty("Enemies").EnumerateArray())
        {
            var formation = row.GetProperty("Formation").GetInt32();
            var record = row.GetProperty("Record");
            Record(0xE00 + formation * 32, record);
            memory.WriteByte(0x1536 + formation, record.GetProperty("OriginalStatusGate").GetInt32());
        }
        Record(0x1400, Selected(context, false));
        Record(0x1440, Selected(context, true));
        var enemy = context.GetProperty("Enemies").EnumerateArray().Single(row =>
            row.GetProperty("Index").GetInt32() == context.GetProperty("SelectedEnemyIndex").GetInt32());
        memory.WriteWord(0x14C3, context.GetProperty("SelectedPlayerIndex").GetInt32() * 32);
        memory.WriteWord(0x14C5, enemy.GetProperty("Formation").GetInt32() * 32);
        memory.WriteByte(0x14C2, 1);
        memory.WriteByte(0x14C7, context.GetProperty("SourceFlow14C7").GetInt32());
        memory.WriteByte(0x14D3, modifier);
        memory.WriteByte(0x14DF, context.GetProperty("SourceRepeatCount").GetInt32());
        memory.WriteByte(0x2F, context.GetProperty("Latch").GetInt32());
        memory.WriteWord(0x14E4, 0);
        memory.WriteByte(0x14E8, context.GetProperty("Staged").GetInt32());
        memory.WriteWord(0x4F, context.GetProperty("SourceClock4F").GetInt32());
        memory.WriteWord(0x51, context.GetProperty("SourceClock51").GetInt32());
        memory.WriteByte(0x1EE, context.GetProperty("SourcePreviousKaioken").GetBoolean() ? 0x80 : 0);
    }

    public static (PcSkillClip Clip, PcResolvedSkillComponentReference.Evidence Proof) Build(
        OriginalEffectData source, OriginalBattleGraphics graphics, JsonElement context,
        int hits, int rank, int modifier, Func<byte[], int, byte[]?, string> texture)
    {
        var result = new BattleResultState(hits, rank, context.GetProperty("RawDamage").GetInt32());
        ValidateInput(context, result, modifier);
        var collector = new PcResolvedSkillComponentReference(59, 56, texture);
        void Capture(int frame, EffectVmMemory memory, OriginalVideoMemory video,
            int frontEnd, int actorEnd, int backEnd)
        {
            if (frame == 0 && (memory.ReadByte(0xB7) != 0x50 || memory.ReadByte(0xB6) != 2 ||
                memory.ReadByte(0x1429) != 0 || memory.ReadByte(0x1469) != 0 ||
                memory.ReadByte(0x14C7) != 0x40 || memory.ReadByte(0x14D3) != modifier ||
                memory.ReadWord(0x4F) != context.GetProperty("SourceClock4F").GetInt32() ||
                memory.ReadWord(0x51) != context.GetProperty("SourceClock51").GetInt32()))
                throw new InvalidDataException("Psycho Beam changed its post-header phase2 drawing boundary.");
            collector.Capture(frame, memory, video, frontEnd, actorEnd, backEnd);
        }
        var motion = PcPhysicalMotionReference.Build(source, 0x50, false, true,
            hits == 0 ? 0 : 1 + Math.Min(3, rank), context.GetProperty("Flags").GetInt32(),
            graphics: graphics, skill: true, playerIdentity: 59, enemyIdentity: 56,
            resultOverride: result, selectedStatus: context, selectedStatusModifier: modifier,
            observeDisplay: collector.Display, observeWrites: collector.Writes,
            observePalette: collector.Palette, observeEffects: Capture);
        return collector.Complete(motion);
    }
}
