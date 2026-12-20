using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcShopUiReference
{
    public static object Check(string rom, PcContent content, string output)
    {
        Directory.CreateDirectory(output);
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        PcShopReference.Check(File.ReadAllBytes(rom));
        var checks = 0; var portraits = 0;
        void Assert(bool ok, string why) { checks++; if (!ok) throw new InvalidDataException(why); }
        var windows = new EffectVmMemory(new byte[0x20000]);
        windows.WriteByte(0xD66, 0x3B); new OriginalMessageWindows(source, windows).Redraw();
        Assert(source.ReadWord(0x02E0F2 + 0x3B * 4) == 0x0814 && source.ReadWord(0x02E0F4 + 0x3B * 4) == 0x008C,
            "Original merchant six-card window.");
        int[] names = [0x110,0x122,0x190,0x1A2,0x210,0x222];
        for (var i = 0; i < 6; i++) Assert(source.ReadWord(0x01B317 + i * 2) == names[i], "Original two-column name/cursor positions.");
        foreach (var pair in content.Data.FieldMenuArtwork!.BattleItems!.Items)
        {
            var m = new EffectVmMemory(new byte[0x20000]);
            m.WriteByte(0x61, 1); m.WriteByte(0xD86, 0x80);
            // 01:C987 dispatches90 and91 to the same item-family branch.
            // Relocate the shop's slot1 object to slot0 for this existing
            // tile/palette reference helper; layout15 and position stay exact.
            m.WriteByte(0xD00, 0x92); m.WriteByte(0xD01, pair.Key); m.WriteWord(0xD02, 0x5068);
            m.WriteByte(0xD75, 0x90); m.WriteWord(0xD7A, 0x0E80);
            for (var i = 0; i < 512; i += 4) m.WriteByte(0x401 + i, 240);
            var ui = new OriginalUiPortraits(source, m); ui.RefreshRequested(); ui.AppendObjects();
            var vram = new byte[65536];
            foreach (var q in new[] {0x800,0x808}) m.Bytes.Slice(m.ReadWord(q + 3),m.ReadWord(q + 6)).CopyTo(vram.AsMemory(m.ReadWord(q + 1) * 2));
            var video = new OriginalVideoMemory(vram, m.Bytes.Span.Slice(0x200,512),m.Bytes.Span.Slice(0x400,544));
            var expected = OriginalSpriteLayerRenderer.Render(video);
            File.WriteAllBytes(Path.Combine(output, $"source-item-{pair.Key}.rgba"), expected);
            var native = new byte[256 * 224 * 4]; var p = pair.Value.Portrait;
            for(var y=0;y<p.Height;y++)for(var x=0;x<p.Width;x++)
            {
                var left=80+p.OriginX+x;var top=103+p.OriginY+y;
                if((uint)left<256&&(uint)top<224)p.Pixels.AsSpan((y*p.Width+x)*4,4).CopyTo(native.AsSpan((top*256+left)*4,4));
            }
            Assert(expected.SequenceEqual(native), "Shop91 portrait/palette/layout differs for item" + pair.Key);
            portraits++;
        }
        var grids = 0;
        foreach(var room in content.Data.Rooms.Where(r => PcShopCatalog.Stock(r.Door).Count > 0))
        {
            var game = PcSession.New(content,skipOpening:true); game.State.TestAssisted=true;
            game.State.Map=room.ExteriorMap; game.State.X=room.ReturnX; game.State.Y=room.ReturnY;
            game.EnterRoom(room.Door);
            var npc=room.Npcs.Single(n => content.Data.Npcs.Single(d => d.Id==n.Id).Rules.Any(r => r.Kind=="message"&&r.Value==27));
            game.State.X=npc.X;game.State.Y=npc.Y+8;game.State.Facing=1;game.Talk();game.AdvanceDialogue();game.ChooseShopMode(PcShopMode.Buy);
            for(var page=0;page*6<game.ShopStock.Count;page++)
            {
                game.SelectShopRow(page*6);
                var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xD66,0x3B);new OriginalMessageWindows(source,m).Redraw();
                var writer=new OriginalPlanningMenuArtwork(source,m);
                for(var row=0;row<Math.Min(6,game.ShopStock.Count-page*6);row++)writer.ItemLabel(game.ShopStock[page*6+row].Item,names[row]);
                m.WriteWord(0x3000+names[0]-2,0x2927);
                // 01:A6F0/A6FA: source up/down markers on the border.
                if(page>0)m.WriteWord(0x309E,0x2926);
                if(page*6+6<game.ShopStock.Count)m.WriteWord(0x325E,0x2913);
                var words=Enumerable.Range(0,1024).Select(i=>(ushort)m.ReadWord(0x3000+i*2)).ToArray();
                var original=new byte[256*239*4];PcBattleUiRenderer.Rasterize(content.Data.BattleUi!,words,original);
                var native=PcFieldMenuRenderer.ComposeShop(game,new byte[256*239*4],0);
                File.WriteAllBytes(Path.Combine(output,$"original-grid-{room.Door}-{page}.rgba"),original);
                File.WriteAllBytes(Path.Combine(output,$"native-grid-{room.Door}-{page}.rgba"),native);
                for(var y=15;y<79;y++)for(var x=48;x<208;x++)
                {
                    var at=(y*256+x)*4;
                    Assert(original.AsSpan(at,4).SequenceEqual(native.AsSpan(at,4)),"Original shop grid pixels differ at "+room.Door+"/"+page+":"+x+","+y);
                }
                grids++;
            }
        }
        var labelMemory = new EffectVmMemory(new byte[0x20000]);
        new OriginalPlanningMenuArtwork(source,labelMemory).Label(0x0F,0x646);
        var label = content.Data.BattleUi!.Labels[0x0F];
        for(var i=0;i<label.Length;i++) Assert(labelMemory.ReadWord(0x3646+i*2)==(0x2400|label[i]),"Original balance caption.");
        return new { Passed=true, Checks=checks, Portraits=portraits, Grids=grids, OriginalWindow=true, TwoColumnsThreeRows=true, SourceCpuExecuted=false };
    }
}
