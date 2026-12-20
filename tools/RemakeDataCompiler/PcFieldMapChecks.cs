using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline all-map audit. The player uses only packaged PC assets.
public static class PcFieldMapChecks
{
    public static object Run(byte[] rom, PcContent content, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh all-map evidence.");
        Directory.CreateDirectory(output); var source = new OriginalEffectData(rom);
        var markers = content.Data.FieldMarkers ?? throw new InvalidDataException("Missing field markers.");
        var checks = 0; var cells = 0; var tilePictures = 0; var entrances = 0; var warps = 0; var futures = 0;
        var maps = new List<object>(); var art = new PcFieldArtConverter(source);
        void Check(bool ok, string why) { checks++; if (!ok) throw new InvalidDataException(why); }
        foreach (var map in content.Data.Maps)
        {
            var original = new OriginalFieldMap(source, (byte)map.Id, map.Id >= 48);
            Check(map.Width == original.Width && map.Height == original.Height, $"Map{map.Id} dimensions.");
            var seen = new Dictionary<int, ushort>(); var atlas = content.Image(map.Atlas); var pixels = content.Pixels(map.Atlas);
            var header = 0x060000 | source.ReadWord(0x06F2DE + map.Id * 2);
            for (var y = 0; y < map.Height; y += 8) for (var x = 0; x < map.Width; x += 8)
            {
                // Independent coordinate/address projection of06:F089, including
                // the original definition-word byte order and four quadrants.
                var chunk = source.ReadByte(header + 2 + (y >> 8) * (map.Width >> 8) + (x >> 8));
                var block = source.ReadWord(0x06F1EE + chunk * 2) << 8;
                var metatile = source.ReadWord(block + ((y & 240) | ((x & 255) >> 4)) * 2) & 0x3FDE;
                var address = (map.Id >= 48 ? 0x08FA00 : 0x09EFB0) + metatile * 2 + ((x & 8) >> 2) + ((y & 8) << 3);
                var word = (ushort)(source.ReadByte(address) << 8 | source.ReadByte(address + 1));
                var terrain = source.ReadByte((map.Id >= 48 ? 0x06E575 : 0x06E035) + metatile + ((x & 8) >> 3) + ((y & 8) << 2));
                var sample = original.Sample(x,y)!.Value;
                Check(sample.Tile == word && sample.Terrain == terrain && map.TerrainAt(x,y) == terrain, $"Map{map.Id} source terrain/tile at{x}/{y}.");
                cells++; var slot = map.Tiles[y / 8 * (map.Width / 8) + x / 8];
                if (seen.TryGetValue(slot, out var prior)) { Check(prior == word, $"Map{map.Id} atlas identity."); continue; }
                seen.Add(slot, word); var expected = original.RenderLayer(x,y,8,8,0);
                for (var row = 0; row < 8; row++)
                {
                    var at = ((slot / (atlas.Width / 8) * 8 + row) * atlas.Width + slot % (atlas.Width / 8) * 8);
                    Check(pixels.AsSpan(at * 4,32).SequenceEqual(expected.Pixels.AsSpan(row * 32,32)), $"Map{map.Id} background pixels.");
                    Check(atlas.Priority!.AsSpan(at,8).SequenceEqual(expected.Priority.AsSpan(row * 8,8)), $"Map{map.Id} background priority.");
                }
                tilePictures++;
            }
            if (map.Id < 48)
            {
                var list = 0x060000 | source.ReadWord(0x06FA2D + map.Id * 2); var row = 0;
                while (source.ReadWord(list) != 65535)
                {
                    Check(row < map.Warps.Length, $"Map{map.Id} missing original travel row{row}.");
                    var w = map.Warps[row++];
                    Check(w.X == source.ReadWord(list) && w.Y == source.ReadWord(list+2) && w.DestinationX == source.ReadWord(list+4) &&
                        w.DestinationY == source.ReadWord(list+6) && w.DestinationMap == source.ReadByte(list+8) && w.Direction == source.ReadByte(list+9), $"Map{map.Id} original travel row.");
                    warps++; list += 10;
                }
                Check(row == map.Warps.Length, $"Map{map.Id} has no invented travel row.");
            }
            var expectedMarkers = new List<(int Id,int Kind,int X,int Y)>();
            if (map.Id < 32)
            {
                var list = 0x020000 | source.ReadWord(0x02EF8A + map.Id * 2);
                for (var row = 0; row <= 8; row++)
                {
                    var id = source.ReadByte(list + row); if (id == 255) break;
                    Check(row < 8, "Original marker list terminates.");
                    var packed = source.ReadWord(0x02EF4E + id * 4);
                    expectedMarkers.Add((id,packed>>15,packed&32767,source.ReadWord(0x02EF50+id*4)));
                }
            }
            Check(markers.Maps[map.Id].Length == expectedMarkers.Count, $"Map{map.Id} original marker count.");
            for (var index=0;index<expectedMarkers.Count;index++)
            {
                var expected=expectedMarkers[index];var marker=markers.Maps[map.Id][index];entrances++;
                Check((marker.Id,marker.Kind,marker.X,marker.Y)==expected, $"Map{map.Id} original marker placement and variant.");
                var image=markers.Images[marker.Image];var resource=art.Resources(map.PlayerGroup,map.ObjectGroup,false);
                // The original sprite writer/scanline decoder independently
                // checks the converter's flattened RGBA layout and palette/bank.
                var memory=new EffectVmMemory(); memory.WriteWord(0,source.ReadWord(0x0282FE+marker.Kind*2));memory.WriteByte(2,2);
                memory.WriteWord(0x0C,128);memory.WriteWord(0x0A,112);memory.WriteByte(0x10,marker.Kind==0?1:0);
                for(var i=0;i<128;i++)memory.WriteByte(0x401+i*4,240);
                new OriginalSpriteLayoutWriter(source,memory).AppendFieldLayout();
                var palette=new byte[512];resource.Palette.CopyTo(palette,256);
                var sprite=OriginalSpriteLayerRenderer.Render(new OriginalVideoMemory(resource.Vram,palette,memory.Bytes.Span.Slice(0x400,544)));
                var expectedSprite=new byte[sprite.Length];
                for(var yy=0;yy<image.Image.Height;yy++)for(var xx=0;xx<image.Image.Width;xx++)
                {
                    var dx=128-image.Image.OriginX+xx;var dy=112-image.Image.OriginY+yy;
                    if((uint)dx<256&&(uint)dy<224)image.Pixels.AsSpan((yy*image.Image.Width+xx)*4,4).CopyTo(expectedSprite.AsSpan((dy*256+dx)*4,4));
                }
                if (!sprite.SequenceEqual(expectedSprite))
                {
                    File.WriteAllBytes(Path.Combine(output,$"mismatch-{map.Id}-{index}-source.rgba224"),sprite);
                    File.WriteAllBytes(Path.Combine(output,$"mismatch-{map.Id}-{index}-converted.rgba224"),expectedSprite);
                }
                Check(sprite.SequenceEqual(expectedSprite),$"Map{map.Id} entrance art matches original sprite projection.");
                var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
                game.State.Map=map.Id;game.State.X=marker.X;game.State.Y=marker.Y+72;game.State.Ticks=0;
                var before=game.Save();var actual=PcFieldRenderer.Render(game,showNpcs:false);
                var viewX=Math.Clamp(game.State.X-128,0,map.Width-256);var viewY=Math.Clamp(game.State.Y-120,0,map.Height-224);
                var background=original.RenderLayer(viewX,viewY+1,256,224,0);
                var projected=OriginalSpriteLayerRenderer.RenderWithPriority(new OriginalVideoMemory(resource.Vram,palette,memory.Bytes.Span.Slice(0x400,544)));
                var opaque=0;
                for(var sy=0;sy<224;sy++)for(var sx=0;sx<256;sx++)
                {
                    var at=sy*256+sx;if(projected.Pixels[at*4+3]==0)continue;
                    var dx=marker.X-viewX+sx-128;var dy=marker.Y-viewY+sy-112;
                    if((uint)dx>=256||(uint)dy>=224)continue;
                    var target=dy*256+dx;
                    var expectedPixel=projected.Priority[at]>background.Priority[target]?projected.Pixels.AsSpan(at*4,4):background.Pixels.AsSpan(target*4,4);
                    Check(actual.AsSpan(target*4,4).SequenceEqual(expectedPixel),$"Map{map.Id} visible entrance matches original field priority/composition.");opaque++;
                }
                Check(opaque>0,"Actual field view contains the original entrance.");
                Check(game.Save()==before,"Entrance rendering spends no gameplay resources.");
                var restored=PcSession.Restore(content,before);
                Check(restored.Save()==before&&PcFieldRenderer.Render(restored,showNpcs:false).SequenceEqual(actual),"Entrance survives canonical save/load.");futures++;
                File.WriteAllBytes(Path.Combine(output,$"map-{map.Id:D2}-entrance-{index}.rgba224"),actual);
            }
            maps.Add(new{Map=map.Id,Cells=map.Tiles.Length,UniqueTiles=seen.Count,Entrances=expectedMarkers.Count,Warps=map.Warps.Length});
        }
        return new{Passed=true,Checks=checks,Maps=maps,Cells=cells,DecodedTilePictures=tilePictures,Entrances=entrances,WarpRecords=warps,SavedFutures=futures,SourceCpuExecuted=false,NoGameWindow=true,NoAudioDevice=true};
    }
}
