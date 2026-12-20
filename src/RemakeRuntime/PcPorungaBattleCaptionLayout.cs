using System.Runtime.CompilerServices;

namespace DbzLotss.RemakeRuntime;

// The six Vegeta pages following Porunga share a three-line movie window.
// Widen its empty left side rather than shrinking the font or adding input
// pauses. Projection observes already visible cells and never edits the movie.
internal sealed class PcPorungaBattleCaptionLayout
{
    private static readonly ConditionalWeakTable<PcContent,PcPorungaBattleCaptionLayout> Layouts=new();
    private sealed record Cell(int X,int Y,int ToX,int ToY,int Tile);
    private sealed record Plan(Cell[] Cells,int EndX,int EndY,int ToEndX,int ToEndY);
    private readonly Plan[] plans;
    private readonly PcDialogueArtwork art;
    private readonly PcDialoguePortrait portrait;
    private const int SourceLeft=64,Left=32,Right=200,Top=191;

    private PcPorungaBattleCaptionLayout(PcGameData data)
    {
        art=data.DialogueArtwork!;portrait=art.Portraits.Single(p=>p.Id==15);
        var ops=data.Messages.Single(m=>m.Id==176).Operations;
        Plan Page(int value,int page)=>Build(ops.Single(o=>o.Kind=="text"&&o.Value==value).Pages![page].Text,value==272&&page==1?3:0);
        plans=[Page(243,0),Page(272,0),Page(272,1),Page(273,0),Page(274,0),Page(274,1)];
    }
    internal static byte[] Apply(PcSession game,PcDendeClip clip,int frame,byte[] pixels)
    {
        if(game.Data.DialogueArtwork is null||game.Data.Dende.MovieFooters is null||
            (game.State.Story!.Dende!.Variant&2)==0||clip.Pauses.Length<7||frame<=clip.Pauses[^7].Frame)return pixels;
        return Layouts.GetValue(game.Content,_=>new(game.Data)).Arrange(clip,frame,pixels);
    }
    private Plan Build(string text,int hiddenPrefix)
    {
        var cells=new List<Cell>();var sy=Top;var dy=Top;var sourceEnd=SourceLeft;var end=Left;
        foreach(var line in text.Split('\n'))
        {
            var units=new List<(string Key,int Tile)>();
            for(var at=0;at<line.Length;)
            {
                if(line.AsSpan(at).StartsWith("[glyph:")&&at+10<=line.Length&&line[at+9]==']')
                {units.Add((" ",Convert.ToInt32(line.Substring(at+7,2),16)));at+=10;continue;}
                var key=at+1<line.Length&&art.Glyphs.ContainsKey(line.Substring(at,2))?line.Substring(at,2):line.Substring(at,1);
                units.Add((key,art.Glyphs.GetValueOrDefault(key,art.Glyphs["?"])));at+=key.Length;
            }
            // The patched second272 page exposes [glyph:00]M0 before
            // its opening quote. Retain the source cursor positions while
            // excluding those three non-dialogue cells from the display.
            var x=Left;var i=sy==Top?hiddenPrefix:0;
            while(i<units.Count)
            {
                if(char.IsWhiteSpace(units[i].Key[0])){i++;continue;}
                var last=i;while(last<units.Count&&!char.IsWhiteSpace(units[last].Key[0]))last++;
                if(x>Left&&x+8+(last-i)*8>Right){x=Left;dy+=16;}else if(x>Left)x+=8;
                for(;i<last;i++){if(x+8>Right){x=Left;dy+=16;}cells.Add(new(SourceLeft+i*8,sy,x,dy,units[i].Tile));x+=8;}
            }
            sourceEnd=SourceLeft+units.Count*8;end=x;sy+=16;dy+=16;
        }
        if(dy-16>223)throw new InvalidDataException("Porunga Vegeta caption exceeds its three rows.");
        return new(cells.ToArray(),sourceEnd,sy-16,end,dy-16);
    }
    private byte[] Arrange(PcDendeClip clip,int frame,byte[] pixels)
    {
        var bg=(199*256+56)*4;
        // Border-only opening/closing pictures remain native. All source text
        // is written after this complete 64-row caption window has opened.
        if(pixels[bg]==0||pixels[bg]<pixels[bg+1]||pixels[bg+1]<pixels[bg+2]||
            !pixels.AsSpan(bg,3).SequenceEqual(pixels.AsSpan((183*256+56)*4,3))||
            !pixels.AsSpan(bg,3).SequenceEqual(pixels.AsSpan((223*256+56)*4,3))||
            pixels[(176*256+64)*4]<=pixels[(176*256+64)*4+1]*2)return pixels;
        var ordinal=Array.FindIndex(clip.Pauses,p=>frame<=p.Frame);
        var index=ordinal<0?5:Math.Clamp(ordinal-(clip.Pauses.Length-6),0,5);
        var plan=plans[index];var visible=Visible(plan,pixels,bg);
        if(index>0){var prior=Visible(plans[index-1],pixels,bg);if(prior>visible){plan=plans[index-1];visible=prior;}}
        var original=pixels.ToArray();var arrow=Symbol(original,plan.EndX,plan.EndY,bg)?CopyCell(original,plan.EndX,plan.EndY):null;
        // Keep the native corners and horizontal/vertical border styles.
        // Column56 is a text-free interior strip; row199 retains the clean
        // right border even when translated cells have overwritten that edge.
        for(var y=175;y<239;y++)
        {
            original.AsSpan((y*256+48)*4,8*4).CopyTo(pixels.AsSpan((y*256+16)*4));
            for(var x=24;x<200;x++)original.AsSpan((y*256+56)*4,4).CopyTo(pixels.AsSpan((y*256+x)*4));
            original.AsSpan(((y is>=183 and<=230?199:y)*256+200)*4,8*4).CopyTo(pixels.AsSpan((y*256+200)*4));
            for(var x=208;x<256;x++)original.AsSpan((y*256+248)*4,4).CopyTo(pixels.AsSpan((y*256+x)*4));
        }
        // The text also overwrites Vegeta's portrait. Restore its packaged
        // bitmap only after it appears, with this movie frame's RGB fade.
        var brightness=(int)Math.Round(original[bg]*15.0/255);
        var corner=(183*256+208)*4;
        if(original[corner]==0&&original[corner+1]==0&&original[corner+2]==0)
        for(var y=0;y<portrait.Height;y++)for(var x=0;x<portrait.Width;x++)
        {
            var source=(y*portrait.Width+x)*4;var target=((y+183)*256+x+208)*4;
            for(var c=0;c<3;c++)pixels[target+c]=(byte)(portrait.Pixels[source+c]*brightness/15);
            pixels[target+3]=portrait.Pixels[source+3];
        }
        for(var i=0;i<visible;i++){var cell=plan.Cells[i];Put(pixels,CopyCell(original,cell.X,cell.Y),cell.ToX,cell.ToY);}
        if(arrow is not null)
        {
            var x=plan.ToEndX;var y=plan.ToEndY;if(x+8>Right){x=Left;y+=16;}
            if(y>223)throw new InvalidDataException("Porunga Vegeta continue arrow exceeds its window.");Put(pixels,arrow,x,y);
        }
        return pixels;
    }
    private int Visible(Plan plan,byte[] pixels,int bg)
    {
        var count=0;
        foreach(var cell in plan.Cells)
        {
            if(cell.X+8>256||cell.Y+8>239)break;var matches=true;
            for(var y=0;y<8&&matches;y++)for(var x=0;x<8;x++)
            {
                var f=((cell.Tile/16*8+y)*128+cell.Tile%16*8+x)*4;var p=((cell.Y+y)*256+cell.X+x)*4;
                var ink=art.Font[f]<32&&art.Font[f+1]<32;
                if(ink?pixels[p]>pixels[bg]/4||pixels[p+1]>pixels[bg+1]/4||pixels[p+2]>pixels[bg+2]/2:
                    !pixels.AsSpan(p,3).SequenceEqual(pixels.AsSpan(bg,3))){matches=false;break;}
            }
            if(!matches)break;count++;
        }
        return count;
    }
    private static bool Symbol(byte[] pixels,int x,int y,int bg)
    {
        if(x<SourceLeft||x+8>256||y<Top||y+8>239)return false;var red=0;var blank=0;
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
