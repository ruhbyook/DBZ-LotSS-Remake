namespace DbzLotss.RemakeRuntime;

// A small presentation adapter for the generic content battle system.
// Campaign encounters keep their original renderer; modules share its font/window.
public static class PcModuleRenderer
{
    public static byte[] Render(PcSession session)
    {
        var interaction = session.ModuleInteraction ?? throw new InvalidOperationException("No module interaction.");
        if (interaction.Battle is null)
            return PcDialogueRenderer.ComposePage(session, PcFieldRenderer.Render(session, 256, 239),
                new(null, interaction.Pages[interaction.Page], Family: 3));

        var module = session.Content.Module!;
        var quest = module.Quests[interaction.Quest];
        var enemy = module.Enemies[quest.Enemy];
        var snapshot = session.ModuleBattleSnapshot!;
        var playerState = snapshot.Players[0]; var enemyState = snapshot.Opponents[0];
        var frame = new byte[256 * 239 * 4];
        Rect(0, 0, 256, 170, 0xBADDE8FF);
        for (var y = 60; y < 120; y++)
        for (var x = 0; x < 256; x++)
            if (y > 65 + Math.Abs(x % 100 - 50) / 2) Pixel(x, y, 0x6B9E99FF);
        Rect(0, 113, 256, 57, 0x6EAB4BFF);
        for (var y = 120; y < 170; y += 12)
        { Rect(0, y, 256, 1, 0x608F44FF); for (var x = (y % 24 == 0 ? 0 : 12); x < 256; x += 24) Rect(x, y, 1, 12, 0x608F44FF); }
        Rect(0, 170, 256, 69, 0x21314FFF);
        Panel(8, 8, 240, 48);
        Text(module.Player.Name, 16, 16); Text(enemy.Name, 136, 16);
        Text($"HP {playerState.CurrentHp}/{playerState.MaxHp}", 16, 28);
        Text($"HP {enemyState.CurrentHp}/{enemyState.MaxHp}", 136, 28);
        Text($"KI {playerState.CurrentKi}/{playerState.MaxKi}", 16, 40);
        Text($"KI {enemyState.CurrentKi}/{enemyState.MaxKi}", 136, 40);
        Sprite(module.Player.Sprite, 57, 148, 1);
        Sprite(enemy.Sprite, 196, 148, 2);
        if (interaction.AnimationFrame > 0)
        {
            var t = interaction.AnimationFrame;
            if (t <= 18)
            {
                var x = 72 + t * 7;
                if (interaction.Projectile)
                {
                    Rect(x - 11, 112, 14, 3, 0xFFC638FF); Rect(x - 3, 109, 7, 9, 0xFFF9B0FF);
                    Rect(x - 1, 107, 3, 13, 0xFFFFFFFF);
                }
                else if (t > 12) { Rect(186, 102, 3, 22, 0xFFFFFFFF); Rect(177, 111, 21, 3, 0xFFD438FF); }
            }
        }
        Panel(8, 177, 240, 54);
        var choices = session.ModuleActionChoices;
        var choice = choices[interaction.SelectedAction];
        var move = module.Attacks[choice.ActionRef];
        for (var arrowRow = 0; arrowRow < 7; arrowRow++) Rect(16, 185 + arrowRow, 4 - Math.Abs(3 - arrowRow), 1, 0xFF5500FF);
        Text($"{move.Name}  KI {move.KiCost}", 24, 185);
        var log = interaction.LastMove.Length == 0 ? "Left/Right to choose\nH uses / G retreats" : interaction.LastMove;
        var row = 201;
        foreach (var line in log.Split('\n')) { Text(line, 16, row); row += 12; }
        return frame;

        void Panel(int x, int y, int width, int height)
        {
            Rect(x, y, width, height, 0x8B1600FF);
            Rect(x + 2, y + 2, width - 4, height - 4, 0xFF7700FF);
            Rect(x + 4, y + 4, width - 8, height - 8, 0xFFF0CEFF);
        }
        void Sprite(string id, int centerX, int bottom, int scale)
        {
            var image = session.Content.Image(id); var pixels = session.Content.Pixels(id);
            for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
            {
                var at = (y * image.Width + x) * 4;
                if (pixels[at + 3] == 0) continue;
                uint color = (uint)(pixels[at] << 24 | pixels[at + 1] << 16 | pixels[at + 2] << 8 | pixels[at + 3]);
                Rect(centerX - image.Width * scale / 2 + x * scale, bottom - image.Height * scale + y * scale, scale, scale, color);
            }
        }
        void Text(string text, int left, int top)
        {
            var art = session.Data.DialogueArtwork!;
            foreach (var c in text.Take(28))
            {
                var tile = art.Glyphs.GetValueOrDefault(c.ToString(), art.Glyphs["?"]);
                for (var y = 0; y < 8; y++)
                for (var x = 0; x < 8; x++)
                {
                    var at = ((tile / 16 * 8 + y) * 128 + tile % 16 * 8 + x) * 4;
                    if (art.Font[at + 3] != 0)
                        Pixel(left + x, top + y, (uint)(art.Font[at] << 24 | art.Font[at + 1] << 16 | art.Font[at + 2] << 8 | art.Font[at + 3]));
                }
                left += 8;
            }
        }
        void Rect(int left, int top, int width, int height, uint color)
        { for (var y = top; y < top + height; y++) for (var x = left; x < left + width; x++) Pixel(x, y, color); }
        void Pixel(int x, int y, uint color)
        {
            if ((uint)x >= 256 || (uint)y >= 239) return;
            var at = (y * 256 + x) * 4;
            frame[at] = (byte)(color >> 24); frame[at + 1] = (byte)(color >> 16);
            frame[at + 2] = (byte)(color >> 8); frame[at + 3] = (byte)color;
        }
    }
}
