using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcCharacterEditor
{
    // Apply the same hue shift to the field frame, combat poses and portrait.
    // Always write new files because duplicates initially share the source art.
    private void Recolor()
    {
        int width = Actor.Poses.Length * 64;
        var source = PcModTools.ReadPng(PcModFiles.FileIn(root, Actor.Sheet), width, 64);
        var portrait = Actor.Portrait is string path ? PcModTools.ReadPng(PcModFiles.FileIn(root, path), 32, 32) : null;
        var hue = Number(-180, 180, 0);
        var sample = new StudioCanvas { Height = 178 };
        var pixels = source.ToArray();
        var icon = portrait?.ToArray();
        hue.ValueChanged += (_, _) =>
        {
            Shift(source, pixels, (int)hue.Value);
            if (portrait != null) Shift(portrait, icon!, (int)hue.Value);
            sample.Invalidate();
        };
        sample.Paint += (_,e) =>
        {
            var g = e.Graphics;
            Pixels(g);
            using var sheet = BitmapOf(pixels, width, 64);
            int i = Math.Max(0, pose.SelectedIndex);
            g.DrawImage(sheet, new Rectangle(0,0,S(168),S(168)), new Rectangle(i*64,0,64,64), GraphicsUnit.Pixel);
            if (icon == null) return;
            using var face = BitmapOf(icon, 32, 32);
            g.DrawImage(face, new Rectangle(S(178),S(36),S(96),S(96)));
        };
        using var form = Prompt("Recolor fighter", ("Hue shift", hue), ("Preview", sample),
            ("Applies to", Note("Saves new art. Keeps the originals.")));
        if (ShowTool(form) != DialogResult.OK || hue.Value == 0) return;
        CaptureRows();
        string prefix = Actor.Id + "-" + Guid.NewGuid().ToString("N")[..10];
        string png = prefix + ".png";
        string? faceFile = icon == null ? null : prefix + "-face.png";
        PcModTools.WritePng(Path.Combine(root,png), pixels,width,64);
        if (icon != null) PcModTools.WritePng(Path.Combine(root,faceFile!),icon,32,32);
        cast[current] = Actor with { Sheet = png, Portrait = faceFile };
        RefreshArt();
        Record();
    }

    private static void Shift(byte[] src, byte[] dest, int degrees)
    {
        for (int i=0; i<src.Length; i+=4)
        {
            var c = Color.FromArgb(src[i],src[i+1],src[i+2]);
            int low = Math.Min(c.R, Math.Min(c.G,c.B));
            int range = Math.Max(c.R, Math.Max(c.G,c.B)) - low;
            double h = (c.GetHue() + degrees + 360) % 360 / 60;
            byte Channel(int offset)
            {
                double k = (h + offset) % 6;
                return (byte)(low + Math.Round(range * Math.Clamp(Math.Abs(k-3)-1,0,1)));
            }
            dest[i] = Channel(0);
            dest[i+1] = Channel(4);
            dest[i+2] = Channel(2);
        }
    }
}
