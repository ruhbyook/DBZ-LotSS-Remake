using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcAutomaticRoundChecks
{
    public static object Run(PcContent content, string rom, string checkpoint, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose fresh Auto evidence.");
        Directory.CreateDirectory(outputDirectory);
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        var checks = 0;
        void Check(bool condition, string reason)
        { checks++; if (!condition) throw new InvalidDataException(reason); }
        var prepare = typeof(PcSession).GetMethod("PrepareAutomaticRound", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var rows = new List<object>();
        var capturedProposals = PcAutomaticProposalChecks.Verify(content, source);
        // Explicit components, including the signed24-bit strongest selection.
        foreach (var scenario in Enumerable.Range(0, 8))
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.TestAssisted = true;
            game.BeginBattle(0);
            var hand = scenario switch
            {
                0 => new PcCard[] { new(8,1,5),new(7,2,5),new(6,3,0),new(5,4,1),new(4,5,2) },
                1 => new PcCard[] { new(1,1,0),new(2,2,1),new(5,3,2),new(8,4,3),new(8,5,4) },
                2 => new PcCard[] { new(1,1,2),new(2,2,3),new(3,4,4),new(3,8,6),new(3,8,7) },
                3 => new PcCard[] { new(4,1,0),new(4,2,0),new(4,3,1),new(4,4,1),new(4,5,2) },
                _ => new PcCard[] { new(8,1,5),new(8,2,5),new(8,3,0),new(8,4,1),new(8,5,2) }
            };
            game.State.Hand = hand.ToList();
            foreach (var fighter in game.State.Party) fighter.Ki = scenario == 1 || scenario == 2 ? 0 : 100;
            if (scenario == 4) { game.State.Party[0].Bp = 0; game.State.Party[1].Bp = 0xFFFFFF; }
            if (scenario == 5) { game.State.Party[0].Bp = 0xFFFFFF; game.State.Party[1].Bp = 0; }
            if (scenario == 6) { game.State.Party[0].Bp = 10; game.State.Party[1].Bp = 10; }
            var players = game.State.Party.Select(fighter => fighter.ToRecord(content.Data)).ToArray();
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x61, 2); memory.WriteByte(0xEA3, 5); memory.WriteByte(0xD81, 128);
            memory.WriteByte(0x1BB, 2); memory.WriteByte(0x15E, 128);
            for (var index = 0; index < 2; index++)
            {
                var actor = players[index]; var at = 0xB00 + index * 32;
                memory.WriteByte(at, actor.SlotFlags); memory.WriteByte(at + 1, actor.CardId);
                memory.WriteWord(at + 5, actor.CurrentKi);
                memory.WriteWord(at + 7, (int)actor.BaseBattlePower); memory.WriteByte(at + 9, (int)(actor.BaseBattlePower >> 16));
                memory.WriteByte(at + 0x13, actor.ActionCursor);
                memory.WriteByte(at + 0x1B, actor.FavoriteCardStyle); memory.WriteByte(at + 0x1C, actor.OriginalRosterIndex);
            }
            for (var index = 0; index < hand.Length; index++)
            {
                memory.WriteByte(0x143 + index * 6, hand[index].Attack);
                memory.WriteByte(0x144 + index * 6, hand[index].Defense);
                memory.WriteByte(0x145 + index * 6, hand[index].Style);
            }
            var retained = new List<PcOrder>();
            if (scenario == 7)
            {
                retained.Add(new(0, 0, 0, 0));
                memory.WriteByte(0xB14, hand[0].Attack); memory.WriteByte(0xB15, hand[0].Defense);
                memory.WriteByte(0xB16, hand[0].Style); memory.WriteByte(0xB18, 128);
                memory.WriteByte(0x140, 128); memory.WriteByte(0xC3A, 1); memory.WriteByte(0x74B, 1);
            }
            new OriginalRaditzAutoCards(source, memory).Assign(storyAuto: true);
            var plan = prepare.Invoke(game, new object[] { players, retained })!;
            var orders = (IReadOnlyList<PcOrder>)plan.GetType().GetProperty("Orders")!.GetValue(plan)!;
            Check(orders.Count == 2, "Source Auto assigns both ordinary party records.");
            foreach (var order in orders)
            {
                var at = 0xB00 + order.Player * 32;
                var card = hand[order.Card];
                Check(memory.ReadByte(at + 0x14) == card.Attack && memory.ReadByte(at + 0x15) == card.Defense &&
                    memory.ReadByte(at + 0x16) == card.Style, "Source Auto card assignment differs.");
                Check(memory.ReadByte(at + 0x13) == players[order.Player].ActionCursor,
                    "Source Auto action cursor differs.");
                Check(memory.ReadByte(at + 0x12) == order.Skill, "Source Auto raw list selection differs.");
            }
            rows.Add(new { Scenario = scenario, Orders = orders, SourceCardsAndCursorsEqual = true });
        }
        var retainedGame = PcSession.LoadSave(content, File.ReadAllText(checkpoint));
        var before = retainedGame.Save();
        File.WriteAllText(Path.Combine(outputDirectory, "before.pcsave.json"), before);
        var restored = PcSession.Restore(content, before);
        retainedGame.CommitAutomaticRound(); restored.CommitAutomaticRound();
        Check(retainedGame.Save() == restored.Save(), "Public Auto and restored Auto differ.");
        Check(PcSession.Restore(content, retainedGame.Save()).Save() == retainedGame.Save(),
            "The automatic round is not a canonical saved state.");
        File.WriteAllText(Path.Combine(outputDirectory, "after.pcsave.json"), retainedGame.Save());
        var invalid = PcSession.Restore(content, before);
        var refused = false;
        try { invalid.CommitAutomaticRound(new[] { new PcOrder(999,0,0,0) }); }
        catch (ArgumentException) { refused = true; }
        Check(refused, "Invalid automatic draft was accepted.");
        Check(invalid.Save() == before, "Invalid automatic drafts partially changed resources or RNG.");
        return new { Passed = true, Checks = checks, SourceComponents = rows, CapturedProposals = capturedProposals,
            PublicRounds = 1, SavedPublicRoundTrip = true,
            ComponentAssistance = "Declared five-card hands, Ki budgets and BP comparisons only in source assignment components.",
            PublicInputUnchanged = true, NativeCheckpointSha256 = FileSha(checkpoint),
            SourceSha256 = FileSha(rom), SourceCpuExecuted = false };
    }

    private static string FileSha(string path)
    { using var input = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(input)); }
}
