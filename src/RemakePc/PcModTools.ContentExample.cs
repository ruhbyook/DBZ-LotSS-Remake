using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal static partial class PcModTools
{
    internal static void CreateContentExample(PcContent content, string destination)
    {
        destination = Path.GetFullPath(destination);
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new IOException("Choose a new folder; existing mod edits are never replaced.");
        var temporary = destination + ".creating-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(temporary);
        var story = DbzLotss.RemakeRuntime.Examples.StoryExample.Playable(content.Data);
        WriteJson(Path.Combine(temporary, "mod.json"), new PcModManifest
        { Id = "story-example", Name = "The Signal", Story = "story.json",
            Characters = "characters.json", Animations = "animations.json", SkipOpening = true });
        WriteJson(Path.Combine(temporary, "stats.json"), new PcModStats());
        WriteJson(Path.Combine(temporary, "dialogue.json"), new PcModDialogue
        { Intro = ["A pod just landed by the house!", "Hey! Did you see that red light blink?"] });
        WriteJson(Path.Combine(temporary, "sprites.json"), new PcModSprites());
        WriteJson(Path.Combine(temporary, "story.json"), story);
        WriteFighters(content, temporary, "");
        WriteJson(Path.Combine(temporary, "encounters.json"), PcModStoryBook.AvailableEncounters(content.Data).Select(e => new
        {
            e.Id,
            Enemies = e.Slots.Where(id => id.HasValue).Select(id => content.Data.Actor(id!.Value).Name)
        }));
        using (var source = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("ContentExample.StoryExample.cs")!)
        using (var target = File.Create(Path.Combine(temporary, "StoryExample.cs"))) source.CopyTo(target);
        _ = PcModFiles.Prepare(content.Data, temporary, ReadPng);
        Directory.Move(temporary, destination);
    }

    internal static void WriteFighters(PcContent content, string temporary, string prefix)
    {
        WriteJson(Path.Combine(temporary, "characters.json"), DbzLotss.RemakeRuntime.Examples.StoryExample.Characters()
            .Select(c => c with { Sheet = prefix + c.Sheet, Portrait = c.Portrait == null ? null : prefix + c.Portrait }).ToArray());
        WriteJson(Path.Combine(temporary, "animations.json"), DbzLotss.RemakeRuntime.Examples.StoryExample.Animations());
        WriteScoutSheet(content, Path.Combine(temporary, "scout.png"));
        WriteRook(temporary);
        var portrait = content.Data.BattleUi!.RightPortraits[3];
        var face = portrait.Pixels.ToArray();
        ScoutColors(face);
        WritePng(Path.Combine(temporary, "scout-face.png"),face,portrait.Width,portrait.Height);
    }

    private static void ScoutColors(byte[] pixels)
    {
        for (int i = 0; i < pixels.Length; i += 4)
            if (pixels[i+1] > pixels[i] && pixels[i+1] > pixels[i+2])
                (pixels[i+1],pixels[i+2]) = ((byte)(pixels[i+1]*2/3),pixels[i+1]);
    }

    private static void WriteScoutSheet(PcContent content, string path)
    {
        const int size = 64, width = size * 5;
        var sheet = new byte[width * size * 4];
        var idle = content.Data.BattleUi!.PlanningActors[3];
        Copy(0, idle.Pixels, idle.Width, idle.Height, idle.Width / 2, idle.Height / 2);
        int[] poses = [5, 9, 6];
        for (int i = 0; i < poses.Length; i++)
        {
            var image = content.Image($"actors/3/{poses[i]}");
            Copy(i + 1, content.Pixels(image.Id), image.Width, image.Height, image.OriginX, image.OriginY);
        }
        void Copy(int cell, byte[] pixels, int w, int h, int originX, int originY)
        {
            for (int y = 0; y < h; y++)
                Buffer.BlockCopy(pixels, y * w * 4, sheet,
                    ((y + 32 - originY) * width + cell * size + 32 - originX) * 4, w * 4);
        }
        // A bright core, a two-color rim and a short wake, facing right like the poses.
        for (int y = -8; y <= 8; y++)
        for (int x = -17; x <= 8; x++)
        {
            int d = x * x + y * y;
            if (d > 64 && !(x < 0 && Math.Abs(y) * 3 < 18 + x)) continue;
            int at = ((32 + y) * width + 4 * size + 32 + x) * 4;
            sheet[at] = 255;
            sheet[at + 1] = (byte)(d <= 32 ? 255 : d <= 48 ? 196 : 64);
            sheet[at + 2] = (byte)(d <= 16 ? 255 : 0);
            sheet[at + 3] = 255;
        }
        ScoutColors(sheet);
        WritePng(path, sheet, width, size);
    }
}
