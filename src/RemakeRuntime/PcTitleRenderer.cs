namespace DbzLotss.RemakeRuntime;

public static class PcTitleRenderer
{
    public static byte[] Render(PcTitleArtwork art,PcTitlePresentation state)
        => RenderInto(art, state, new byte[256*239*4]);

    internal static byte[] RenderInto(PcTitleArtwork art,PcTitlePresentation state,byte[] output)
    {
        var palette=state.PaletteChanged?art.PaletteAfter:art.PaletteBefore;
        var map=art.CopyrightMap;
        var patch=(state.Counter&8)!=0?art.CopyrightEven:art.CopyrightOdd;
        void Pixel(int at,int color)
        {
            var rgb=palette[color];for(int c=0;c<3;c++){var v=(rgb>>(c*5))&31;output[at+c]=(byte)((v<<3)|(v>>2));}output[at+3]=255;
        }
        int Sample(byte[] tiles,int bpp,int tile,int x,int y)
        {
            var at=tile*bpp*8+y*2;if(at+(bpp==4?17:1)>=tiles.Length)return 0;
            var bit=7-x;var c=(tiles[at]>>bit&1)|(tiles[at+1]>>bit&1)<<1;
            if(bpp==4)c|=(tiles[at+16]>>bit&1)<<2|(tiles[at+17]>>bit&1)<<3;return c;
        }
        for(int y=0;y<239;y++)for(int x=0;x<256;x++)
        {
            int at=(y*256+x)*4;Pixel(at,0);
            int ly=(y+1+64)&255,m=((ly/8)*32+x/8)*2,word=(art.LogoMap[m]|art.LogoMap[m+1]<<8)|0x1000;
            var c=Sample(art.Logo,4,word&1023,(word&0x4000)!=0?7-(x&7):x&7,(word&0x8000)!=0?7-(ly&7):ly&7);
            if(c!=0)Pixel(at,((word>>10)&7)*16+c);
            int sx=(x+state.SubtitleX)&511,sy=(y+1+112)&255;
            if(sx<160&&sy<40){c=Sample(art.Subtitle,4,(sy/8)*20+sx/8,sx&7,sy&7);if(c!=0)Pixel(at,80+c);}
            int ty=(y+1+state.CopyrightY)&511;
            if(ty<256){m=((ty/8)*32+x/8)*2;word=state.CopyrightY==8 && m>=0x3CA && m<0x3CA+patch.Length
                ? patch[m-0x3CA]|patch[m+1-0x3CA]<<8 : map[m]|map[m+1]<<8;
                c=Sample(art.Copyright,2,word&1023,x&7,ty&7);if(c!=0)Pixel(at,((word>>10)&7)*4+c);}
        }
        // Original OAM order gives the foreground layout priority over the
        // phonetics. Reverse composition preserves first-object overlap wins.
        for(int i=9;i>=0&&state.Counter<512;i--)
        {
            var position=state.Positions[i];Sprites(art.Phonetics[i],(56+i*16)*(272-position)/72,position-64);
        }
        if(state.FrameForeground>0)Sprites(art.Foreground[state.FrameForeground],166,98-64);
        return output;
        void Sprites(PcTitleSprite[] pieces,int anchorX,int anchorY)
        {
            for(int i=pieces.Length-1;i>=0;i--)
            for(int py=0;py<pieces[i].Size;py++)
            for(int px=0;px<pieces[i].Size;px++)
            {
                var p=pieces[i];
                int x=anchorX+p.X+px,y=anchorY+p.Y+py;if((uint)x>=256||(uint)y>=239)continue;
                int tx=(p.Attributes&64)==0?px:p.Size-1-px,ty=(p.Attributes&128)==0?py:p.Size-1-py;
                int tile=(p.Tile&0x1F0)|((p.Tile+tx/8)&15);tile+=ty/8*16;
                var c=Sample(art.Objects,4,tile,tx&7,ty&7);if(c!=0)Pixel((y*256+x)*4,128+((p.Attributes>>1)&7)*16+c);
            }
        }
    }
}
