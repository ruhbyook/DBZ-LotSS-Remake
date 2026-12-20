namespace DbzLotss.RemakeRuntime;

public sealed partial class PcFieldMenuArtwork
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleItemArtwork? BattleItems { get; set; }
    public Dictionary<int, ushort[]> Templates { get; set; } = [];
    public Dictionary<int, int> Cursors { get; set; } = [];
    public Dictionary<int, PcBattleUiWindow> Windows { get; set; } = [];
    public int[] PortraitPositions { get; set; } = [];
    internal PcFieldMenuArtwork WithHeroStyles(PcModHero[] heroes)
    {
        var copy = (PcFieldMenuArtwork)MemberwiseClone();
        copy.PortraitStyles = new ushort[192];
        PortraitStyles.CopyTo(copy.PortraitStyles, 0);
        foreach (var hero in heroes) copy.PortraitStyles[hero.Curve] = PortraitStyles[hero.PortraitStyle];
        return copy;
    }
    public ushort[] PortraitStyles { get; set; } = [];
    public ushort[] PortraitPalette { get; set; } = [];
    public Dictionary<int, byte[]> PortraitIndices { get; set; } = [];
    public Dictionary<int, ushort[]> ActorPalettes { get; set; } = [];

    internal static void Validate(PcFieldMenuArtwork? art)
    {
        if (art is null) return;
        PcBattleItemArtwork.Validate(art.BattleItems);
        PcNamekHealingCardArtwork.Validate(art);
        PcOptionalTrainingArtwork.Validate(art);
        if (art.RecoveryTemplate is not null && art.RecoveryTemplate.Length != 1024)
            throw new InvalidDataException("Invalid original field recovery artwork.");
        PcFieldPartyArtwork.Validate(art.Party);
        if (art.Templates is null || art.Cursors is null || art.Windows is null ||
            new[] { 2, 3, 4, 5, 6, 7, 8, 11, 12, 14, 20 }.Any(kind => !art.Windows.ContainsKey(kind)) ||
            art.Windows.Values.Any(window => window is null || window.Destination is < 0 or >= 2048 ||
                (window.Destination & 1) != 0 || window.Width is < 2 or > 32 ||
                window.Height is < 2 or > 32 && (window.Height & 0x80) == 0) ||
            new[] { 0, 1, 10, 71 }.Any(kind => !art.Templates.ContainsKey(kind) || !art.Cursors.ContainsKey(kind)) ||
            art.Templates.Values.Any(tiles => tiles is not { Length: 1024 }) ||
            art.Cursors.Values.Any(offset => offset < 0 || offset >= 2048 || (offset & 1) != 0) ||
            art.PortraitPositions is not { Length: 9 } || art.PortraitPositions.Any(offset => offset < 0 || offset >= 2048 || (offset & 1) != 0) ||
            art.PortraitStyles is not { Length: 16 } || art.PortraitPalette is not { Length: 32 } ||
            art.PortraitIndices is null || art.ActorPalettes is null ||
            art.PortraitIndices.Any(pair => pair.Key is < 0 or > 105 || pair.Value is not { Length: 1024 } || pair.Value.Any(index => index > 15)) ||
            art.ActorPalettes.Values.Any(colors => colors is not { Length: 16 }))
            throw new InvalidDataException("Invalid original field menu artwork.");
    }
}

public enum PcFieldMenuPage
{
    Commands, General, Cards, StatusList, StatusDetail, OrderList, OrderConfirm, Text,
    Items, ItemDetail, ItemTarget, ItemDrop, ItemRecovery
}
public sealed record PcFieldMenuView(PcFieldMenuPage Page, int Cursor = 0)
{
    public int RootCursor { get; init; }
    public int GeneralCursor { get; init; }
    public int Actor { get; init; }
    public int[] Order { get; init; } = [];
    public int[]? DisplayOrder { get; init; }
    public int[] ErasedOrderInitials { get; init; } = [];
    public int CardsRevealed { get; init; } = 5;
    public bool CardsReady { get; init; } = true;
    public PcFieldMenuPage PartyRoot { get; init; }
    public int Item { get; init; }
    public int[] Targets { get; init; } = [];
    public bool Battle { get; init; }
    public bool Gift { get; init; }
    public int? RefusalTemplate { get; init; }
    public bool FlightBlocked { get; init; }
}

public static partial class PcFieldMenuRenderer
{
    public static bool Available(PcSession game) => game.Data.FieldMenuArtwork is not null && game.Data.BattleUi is not null;

    private static byte[] ComposeCore(PcSession game, byte[] field, PcFieldMenuView view, long displayFrame)
    {
        if (!Available(game)) return field;
        if (field.Length != 256 * 239 * 4)
            throw new ArgumentException("Original field menus use the239-row game viewport.", nameof(field));
        if (view.Page == PcFieldMenuPage.ItemRecovery) return ComposeRecovery(game, field);
        if (TryComposeParty(game, field, view, displayFrame, out var party)) return party;
        if (TryComposeItems(game, field, view, displayFrame, out var items)) return items;
        if (view.Page == PcFieldMenuPage.Cards) return ComposeCards(game, field, view, displayFrame);
        var art = game.Data.FieldMenuArtwork!;
        var tiles = art.Templates[MainKind(game)].ToArray();
        var kind = MainKind(game);
        var cursor = view.RootCursor;
        if (view.Page == PcFieldMenuPage.General)
        {
            var nested = art.Templates[1];
            for (var i = 0; i < tiles.Length; i++) if (nested[i] != 0) tiles[i] = nested[i];
            kind = 1;
            cursor = view.Cursor;
        }
        var count = kind == 10 ? 3 : kind == 71 ? 4 : 5;
        if ((uint)cursor >= count) throw new ArgumentOutOfRangeException(nameof(view));
        var destination = art.Cursors[kind] / 2 + cursor * 64;
        tiles[destination] = (ushort)(((displayFrame & 8) == 0) ? 0x2927 : 0x2928);
        if (view.Page == PcFieldMenuPage.Commands && view.FlightBlocked)
        {
            const int start = (21*32 + 11)*2;
            DrawWindow(tiles, new(start, 19, 6, 0));
            DrawText(game.Data.BattleUi!, tiles, game.State.Flying ? "No room to land." : "No room to fly.", start+130);
            DrawText(game.Data.BattleUi!, tiles, game.State.Flying ? "Try clear ground." : "Step away first.", start+258);
        }
        var result = field.ToArray();
        DrawPortraits(game, art, result);
        PcBattleUiRenderer.Rasterize(game.Data.BattleUi!, tiles, result);
        return result;
    }

    internal static void DrawWindow(ushort[] tiles, PcBattleUiWindow window, int? heightOverride = null)
    {
        var height = heightOverride ?? window.Height;
        if (window.Width < 2 || height < 2 || window.Width > 32 || height > 32)
            throw new InvalidDataException("Invalid original field window dimensions.");
        for (var y = 0; y < height; y++)
        for (var x = 0; x < window.Width; x++)
        {
            var tile = y == 0 ? x == 0 ? 0x2832 : x == window.Width - 1 ? 0x2834 : 0x2833 :
                y == height - 1 ? x == 0 ? 0x283B : x == window.Width - 1 ? 0x283D : 0x283C :
                x == 0 ? 0x2835 : x == window.Width - 1 ? 0x2836 : 0x2801;
            var at = window.Destination / 2 + y * 32 + x;
            if ((uint)at >= tiles.Length) throw new InvalidDataException("Field window exceeds its tilemap.");
            tiles[at] = (ushort)tile;
        }
    }

    internal static void Put(ushort[] tiles, int byteDestination, ReadOnlySpan<byte> glyphs)
    {
        foreach (var encoded in glyphs)
        {
            var glyph = (int)encoded;
            if (glyph is >= 0xA0 and < 0xE8)
            {
                tiles[(byteDestination - 64) / 2] = (ushort)(0x2400 | (glyph < 0xD2 ? 0x40 : 0x41));
                glyph -= glyph < 0xB9 ? 0x97 : glyph < 0xD2 ? 0x70 : glyph < 0xD7 ? 0xB5 : 0x7A;
            }
            if ((uint)(byteDestination / 2) >= tiles.Length) throw new InvalidDataException("Field text exceeds its tilemap.");
            tiles[byteDestination / 2] = (ushort)(0x2400 | glyph);
            byteDestination += 2;
        }
    }

    public static int MainKind(PcSession game)
    {
        if (game.State.Flying) return 10;
        return game.FieldOffersFlight ? 0 : 71;
    }

    private static void DrawPortraits(PcSession game, PcFieldMenuArtwork art, byte[] output)
    {
        var party=game.NamekFusionPortraitParty??game.State.Party;
        for (var index = 0; index < Math.Min(9, party.Count); index++)
        {
            var actor = party[index];
            if (!art.PortraitIndices.TryGetValue(actor.Id, out var pixels))
                throw new InvalidDataException("Missing original field menu portrait.");
            var slotFlags = actor.ToRecord(game.Data).SlotFlags;
            if (slotFlags == 0) continue;
            var curve = (slotFlags & 2) != 0 ? 15 : actor.Curve ?? 0;
            if ((uint)curve >= art.PortraitStyles.Length) throw new InvalidDataException("Invalid field menu portrait style.");
            var palette = art.PortraitStyles[curve] >> 10 & 7;
            var custom = palette == 5 ? art.ActorPalettes.GetValueOrDefault(actor.Id) : null;
            if (palette == 5 && custom is null) throw new InvalidDataException("Missing actor field menu palette.");
            var at = art.PortraitPositions[index] / 2;
            var left = at % 32 * 8;
            var top = at / 32 * 8 - 1;
            if (game.DrawModPortrait(output, index, left, top)) continue;
            for (var y = 0; y < 32; y++)
            for (var x = 0; x < 32; x++)
            {
                var color = pixels[y * 32 + x];
                if (color == 0) continue;
                var rgb = custom is not null ? custom[color] : art.PortraitPalette[(palette - 6) * 16 + color];
                var destination = ((top + y) * 256 + left + x) * 4;
                for (var channel = 0; channel < 3; channel++)
                {
                    var value = rgb >> (channel * 5) & 31;
                    output[destination + channel] = (byte)(value << 3 | value >> 2);
                }
                output[destination + 3] = 255;
            }
        }
    }
}
