namespace DbzLotss.RemakeCore.Content.Effects;

// Native graphics baseline. Mechanics have already populated the typed rows.
public static class EffectBattleEntryInitializer
{
    public static EffectBattleGraphicsResidency Initialize(IEffectGraphicsData data,
        EffectOrdinarySkillInput input) => Initialize(data, input, kiTraining: false);

    internal static EffectBattleGraphicsResidency InitializeKiTraining(IEffectGraphicsData data,
        EffectOrdinarySkillInput input) => Initialize(data, input, kiTraining: true);

    private static EffectBattleGraphicsResidency Initialize(IEffectGraphicsData data,
        EffectOrdinarySkillInput input, bool kiTraining)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(input);
        var memory = new EffectVmMemory(new byte[0x20000]);
        var video = new EffectVideoMemory();
        EffectBattleSelectionState.BindRows(memory, input);
        if (kiTraining)
        {
            memory.WriteByte(0x1D6, 0x60);
            // Native57 has stored the one selected actor in persistent slot0.
            // The new visual scene starts with deterministic empty work rows.
            for (var offset = 0; offset < 32; offset++)
            {
                memory.WriteByte(0x1400 + offset, 0);
                memory.WriteByte(0x1440 + offset, 0);
            }
        }
        memory.WriteByte(0x29, 15);
        memory.WriteByte(0x61, 1); // The ordinary battle inherits the game dialogue mode.
        memory.WriteByte(0x1BC, input.Environment.Air ? 1 : 0);
        memory.WriteWord(0x4F, input.Environment.Clock4F);
        memory.WriteWord(0x51, input.Environment.Clock51);
        memory.WriteWord(0x2F, input.Result.AttackSeed ?? input.Result.Latch);
        memory.WriteWord(0x31, input.Result.DefenseSeed ?? 0);

        // 05:800C selects Mode0 and these screen/tile registers.
        memory.WriteByte(0xAE, 0);
        memory.WriteByte(0xAF, 1);
        memory.WriteByte(0x62, 0);
        memory.WriteByte(0xB1, 1);
        memory.WriteByte(0xB2, 0x11);
        memory.WriteByte(0x14FC, 0);
        memory.WriteByte(0x14FE, 0);
        memory.WriteWord(0, 0);
        memory.WriteWord(2, 0x4000);
        video.SetVramAddress(0x5000, 0x80);
        // 00:8887 uses fixed source00:0000 and mode1 byte alternation.
        for (var index = 0; index < 0x4000; index++) video.WriteVramPort((index & 1) != 0, 0);
        memory.WriteWord(0x55, 0);
        for (var index = 0; index < 512; index += 4) memory.WriteByte(0x401 + index, 0xF0);
        foreach (var address in new[] { 0x1552, 0x1558, 0x1560, 0x1568, 0x1570 })
            memory.WriteByte(address, 0);

        if (kiTraining) EffectKiTrainingPresentation.Setup(data, memory);
        else
        {
            var background = new EffectBattleBackground(data, memory);
            background.InitializeIndex(input.Environment.ArenaIndex, input.Environment.Flags);
            // Main ordinary path at05:80D0 keeps all four body lanes disabled.
            foreach (var address in new[] { 0x1420, 0x1460, 0x1480, 0x14A0 })
                memory.WriteByte(address, 0x80);
            memory.WriteWord(0x14DD, 0xFFFF);
            memory.WriteByte(0x14DF, 0);
            memory.WriteByte(0x14C7, 0);
            memory.WriteByte(0xB0, 0);
            memory.WriteByte(0xAC, 0);
            memory.WriteByte(0xAB, 0);
        }

        // This private graphics owner begins with no resident body. It owns
        // deterministic empty layouts, without choosing a previous body pose.
        foreach (var lane in new[] { 0, 2, 4, 6 })
        {
            var layout = 0x10000 + data.ReadWord(0x05C021 + lane);
            memory.WriteByte(layout, 0);
            memory.WriteByte(layout + 1, 0x80);
        }
        new EffectBattleVisualScript(data, memory).InitializeBattleTable();
        memory.WriteByte(0xD66, 0x1D);
        for (var index = 0; index < 64; index++) memory.WriteByte(0xD00 + index, 0);
        new EffectBattleScreenResources(data, memory, video).Initialize();
        new EffectBattleHud(data, memory).ExecuteTick();
        var transfers = new EffectVideoTransfers(data, memory, video);
        var portraits = new EffectBattlePortrait(data, memory);
        portraits.RefreshLeft();
        transfers.ExecuteBlankingUpload();
        portraits.RefreshRight();
        transfers.ExecuteBlankingUpload();
        new EffectBattleSelectionHud(data, memory).Draw();
        transfers.ExecuteBlankingUpload();
        new EffectBattleBackgroundUpload(memory, video).Upload();
        memory.WriteByte(0x14FE, memory.ReadByte(0x14FE) + 1);
        memory.WriteWord(0x200, memory.ReadWord(0x2C0));
        memory.WriteByte(0x715, 1);
        transfers.ExecuteBlankingUpload();
        return new(memory.Bytes.Span, video, new byte[] { 0x3C, 0x61, 0x69, 0x73 },
            new byte[] { 2, 3, 4, 5 });
    }
}
