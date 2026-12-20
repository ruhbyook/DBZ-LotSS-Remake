using System.Runtime.CompilerServices;

namespace DbzLotss.RemakeRuntime;

// The retained movies include translated glyphs outside their narrow window.
// Project those original glyph cells into the panel, leaving every movie clock,
// page, choice and reward owner intact. No image or live story data is changed.
internal sealed class PcPorungaPanelLayout
{
    private static readonly ConditionalWeakTable<PcContent,PcPorungaPanelLayout> Layouts=new();
    private sealed record Cell(int X,int Y,int ToX,int ToY,int Tile);
    private sealed record Plan(Cell[] Cells,int EndX,int EndY,int ToEndX,int ToEndY);
    private readonly Dictionary<int,Plan> plans=[];
    private readonly byte[] font;
    private const int Left=136,Right=224,Top=31,ReferenceRow=207;

    private PcPorungaPanelLayout(PcGameData data)
    {
        var art=data.DialogueArtwork!;font=art.Font;
        foreach(var operation in data.Messages.SelectMany(m=>m.Operations).Where(o=>o.Kind=="text"&&o.Value is>=2 and<=8))
        {
            var page=operation.Pages?.SingleOrDefault(p=>p.Family==4);if(page is null)continue;
            plans.TryAdd(operation.Value,Build(page.Text,art.Glyphs));
        }
    }
    internal static byte[] Apply(PcSession game,PcDendeClip clip,int frame,byte[] pixels)
    {
        if(game.Data.DialogueArtwork is null||game.Data.Dende.MovieFooters is null)return pixels;
        return Layouts.GetValue(game.Content,_=>new(game.Data)).Arrange(game.State.Story!.Dende!,clip,frame,pixels);
    }
    private static Plan Build(string text,Dictionary<string,int> glyphs)
    {
        var cells=new List<Cell>();var sy=Top;var dy=Top;var sourceEnd=Left;var end=Left;
        foreach(var line in text.Split('\n'))
        {
            var units=new List<(string Key,int Tile)>();
            for(var at=0;at<line.Length;)
            {
                var key=at+1<line.Length&&glyphs.ContainsKey(line.Substring(at,2))?line.Substring(at,2):line.Substring(at,1);
                units.Add((key,glyphs.GetValueOrDefault(key,glyphs["?"])));at+=key.Length;
            }
            var x=Left;var i=0;
            while(i<units.Count)
            {
                if(char.IsWhiteSpace(units[i].Key[0])){i++;continue;}
                var last=i;while(last<units.Count&&!char.IsWhiteSpace(units[last].Key[0]))last++;
                // A rare twelve-cell word fits by removing its inter-letter
                // padding. The original bitmap glyphs are never scaled.
                var advance=Math.Min(8,80/Math.Max(1,last-i-1));
                if(advance<6)throw new InvalidDataException("Porunga word exceeds its panel.");
                var width=(last-i-1)*advance+8;
                if(x>Left&&x+8+width>Right){x=Left;dy+=16;}else if(x>Left)x+=8;
                for(;i<last;i++){cells.Add(new(Left+i*8,sy,x,dy,units[i].Tile));x+=advance;}
            }
            sourceEnd=Left+units.Count*8;end=x;sy+=16;dy+=16;
        }
        if(dy-16+8>ReferenceRow)throw new InvalidDataException("Porunga page exceeds its panel.");
        return new(cells.ToArray(),sourceEnd,sy-16,end,dy-16);
    }
    private byte[] Arrange(PcDendeState state,PcDendeClip clip,int frame,byte[] pixels)
    {
        var ordinal=Array.FindIndex(clip.Pauses,p=>frame<=p.Frame);
        int[] sequence=(state.Variant&1)!=0?[2,3,4,5,8,8,7]:[2,3,4,5,6];
        if((uint)ordinal>=sequence.Length||!plans.TryGetValue(sequence[ordinal],out var plan))return pixels;
        var bg=(ReferenceRow*256+140)*4;
        // Both normal and fading panels retain these palette relationships.
        if(pixels[bg]==0||pixels[bg]<pixels[bg+1]||pixels[bg+1]<pixels[bg+2]||
            pixels[(ReferenceRow*256+228)*4]<=pixels[(ReferenceRow*256+228)*4+1])return pixels;
        var original=pixels.ToArray();var visible=Visible(plan,original,bg);
        if(visible==0&&ordinal>0&&plans.TryGetValue(sequence[ordinal-1],out var previous))
        {var prior=Visible(previous,original,bg);if(prior>0){plan=previous;visible=prior;}}
        var symbols=new List<(int X,int Y,byte[] Pixels)>();
        for(var y=Top;y+8<=ReferenceRow;y+=16)for(var x=Left;x+8<=Right;x+=8)
            if((x!=plan.EndX||y!=plan.EndY)&&Symbol(original,x,y,bg))symbols.Add((x,y,CopyCell(original,x,y)));
        var arrow=Symbol(original,plan.EndX,plan.EndY,bg)?CopyCell(original,plan.EndX,plan.EndY):null;
        // Recreate the clean canvas, right border and outside background from
        // the same frame's text-free lower row. This also removes old residue.
        for(var y=27;y<=ReferenceRow;y++)original.AsSpan((ReferenceRow*256+Left)*4,(256-Left)*4).CopyTo(pixels.AsSpan((y*256+Left)*4));
        for(var i=0;i<visible;i++)
        {var c=plan.Cells[i];Put(pixels,CopyCell(original,c.X,c.Y),c.ToX,c.ToY);}
        foreach(var symbol in symbols)Put(pixels,symbol.Pixels,symbol.X,symbol.Y);
        if(arrow is not null)
        {
            var x=plan.ToEndX;var y=plan.ToEndY;if(x+8>Right){x=Left;y+=16;}
            Put(pixels,arrow,x,y);
        }
        return pixels;
    }
    private int Visible(Plan plan,byte[] pixels,int bg)
    {
        var count=0;
        foreach(var c in plan.Cells)
        {
            if(c.X<Left||c.X+8>256||c.Y+8>ReferenceRow)break;
            var matches=true;
            for(var y=0;y<8&&matches;y++)for(var x=0;x<8;x++)
            {
                var f=((c.Tile/16*8+y)*128+c.Tile%16*8+x)*4;var p=((c.Y+y)*256+c.X+x)*4;
                var ink=font[f]<32&&font[f+1]<32;
                if(ink?pixels[p]>pixels[bg]/4||pixels[p+1]>pixels[bg+1]/4||pixels[p+2]>pixels[bg+2]/2:
                    !pixels.AsSpan(p,3).SequenceEqual(pixels.AsSpan(bg,3))){matches=false;break;}
            }
            if(!matches)break;count++;
        }
        return count;
    }
    private static bool Symbol(byte[] pixels,int x,int y,int bg)
    {
        if(x<Left||x+8>256||y<Top||y+8>ReferenceRow)return false;
        var red=0;var blank=0;
        for(var b=0;b<8;b++)for(var a=0;a<8;a++)
        {var p=((y+b)*256+x+a)*4;if(pixels.AsSpan(p,3).SequenceEqual(pixels.AsSpan(bg,3)))blank++;
            else if(pixels[p]>pixels[p+1]*2&&pixels[p]>pixels[p+2]*2)red++;}
        return red is>0 and<48&&blank>=16;
    }
    private static byte[] CopyCell(byte[] pixels,int x,int y)
    {var cell=new byte[256];for(var row=0;row<8;row++)pixels.AsSpan(((y+row)*256+x)*4,32).CopyTo(cell.AsSpan(row*32));return cell;}
    private static void Put(byte[] pixels,byte[] cell,int x,int y)
    {for(var row=0;row<8;row++)cell.AsSpan(row*32,32).CopyTo(pixels.AsSpan(((y+row)*256+x)*4));}
}
