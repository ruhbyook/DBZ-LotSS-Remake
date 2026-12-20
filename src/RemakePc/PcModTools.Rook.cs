namespace DbzLotss.RemakePc;

internal static partial class PcModTools
{
    // Original example artwork. Paint the generated PNGs directly to reskin it.
    private static void WriteRook(string folder)
    {
        const int stride = 64 * 7;
        var sheet = new byte[stride * 64 * 4];
        var portrait = new byte[32 * 32 * 4];
        var colors = new Dictionary<char, int>
        {
            ['#']=0x090b20, ['s']=0x31345a, ['m']=0x6569a3, ['h']=0xc5dafa, ['w']=0xffffff,
            ['t']=0x006580, ['c']=0x00c5cb, ['a']=0x8dfff5, ['o']=0xe4491d, ['y']=0xffb526
        };
        void Paint(int cell, int x, int y, int scale, params string[] rows)
        {
            var pixels = cell < 0 ? portrait : sheet;
            int width = cell < 0 ? 32 : stride;
            for (int j = 0; j < rows.Length * scale; j++)
            for (int i = 0; i < rows[j/scale].Length * scale; i++)
            {
                if (!colors.TryGetValue(rows[j/scale][i/scale], out int rgb)) continue;
                int at = ((y+j)*width + Math.Max(0,cell)*64 + x+i)*4;
                pixels[at] = (byte)(rgb >> 16);
                pixels[at+1] = (byte)(rgb >> 8);
                pixels[at+2] = (byte)rgb;
                pixels[at+3] = 255;
            }
        }
        string[] helmet = [
            "...#......#.", "..#y#....#y#", "..#o######o#", ".##hwwwwhhm#",
            ".#mhhhhhhmm#", "#smt#######.", "#st#caaawc#.", "#ss#ttccct#.",
            ".#smm####m#.", "..#shhmmms#.", "...##ss##s#.", ".....#####.."
        ];
        for (int i=0; i<5; i++)
        {
            int x = i == 4 ? 12 : i == 2 ? 22 : 18;
            int y = i == 1 ? 10 : 8;
            Paint(i, x-6, y+28, 2,
                "....##########", "...#mhmssssmm#", "..#mhmss###shm#", "..#tcts#...#tct#",
                ".#stts#.....#ss#", ".#mhh#......#mh#", "#shhm#......#hmms#", "######......######");
            Paint(i, x, y+16, 2,
                "..##########", ".#mhhwwwmhm#", "#tmmhhhhhmct#", "#sttm#yy#mct#",
                ".#sst#yo#ts#", "..#mt#oo#t#", "..#smmhhms#", "..##ssmmss#", "..#hhm##mh#");
            Paint(i, x-6, y+17, 2, "..####", ".#waac#", "#acctt#", "#cttt#",
                ".#ss#",".#hm#",".#mm#","#shhm#","#ssss#",".####");
            Paint(i, x+5, y, 2, helmet[..10]);
            if (i==3)
                Paint(i, x+18, y+18, 2, ".####...###","#acct###mhh#", "#ctttmmhmaa#", ".#######mcc#", "........###");
            else if (i==1)
                Paint(i, x+15, y+10, 2, ".####", "#hwhm#", "#hhmm#", "#smm#","#tcc#","#tct#", ".#s#");
            else
                Paint(i, x+18, y+17, 2, ".####","#acct#","#cttt#", ".#ss#", ".#mm##", ".#hmhm#", "..#sss#", "...###");
        }
        Paint(5, 16, 24, 2, "..........###", ".....####caac#", "..##ttcaawwwac#", "tccaaawwwwwwwac#",
            "..ttccaaawwwac#", "......###caac#", "..........###");
        Paint(6, 25, 30, 1, ".############", "#acmhhyyhhmca#", "#ct#smootm#tc#", "#hm#ttmmtm#mh#",
            ".##smm##mms##", "..#tt#..#tt#", ".#shh#..#hhs#", ".#####..#####");
        Paint(6, 26, 21, 1, helmet);
        for (int y=0;y<32;y++)
            Paint(-1, 0, y, 1, new string(y == 0 || y == 31 ? '#' : 't',32));
        Paint(-1, 1, 1, 1, "##############################");
        Paint(-1, 2, 24, 2, "..##########", ".#hmmssssmmh#", "#cctmhyyhmtcc#", "#tttmhoohmttt#");
        Paint(-1, 4, 2, 2, helmet);
        WritePng(Path.Combine(folder,"rook.png"),sheet,stride,64);
        WritePng(Path.Combine(folder,"rook-face.png"),portrait,32,32);
    }
}
