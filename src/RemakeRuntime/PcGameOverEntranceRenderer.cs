// SPDX-License-Identifier: GPL-3.0-only
// Adapted from anomie/byuu's bsnes Mode-7 algorithm, BizHawk revision
// 5524c45c319609563a13dc949260b9b6d1eee48b, ppu-compatibility/render/mode7.cpp.
// Scale-only affine inputs are converted native graphics assets.
namespace DbzLotss.RemakeRuntime;
public static class PcGameOverEntranceRenderer
{
    public static byte[] Render(PcGameOverEntranceArtwork art,PcGameOverEntranceState state,int selector,byte[]? lettering=null)
    {
        var output=new byte[256*224*4];for(var i=3;i<output.Length;i+=4)output[i]=255;
        if(state.Frames<384)
        {
            DrawParticles(output,state.Displayed,art.Early);
            if(state.DisplayedActor is{} counter)
            {
                var actor=art.Actors[selector];var pose=counter is>=0x90 and<0xE0?actor.Pose9:actor.Pose2;
                Draw(output,pose,PcGameOverParticles.CameraAt(counter+1),128,counter is<0xB0 or>=0xD0);
            }
        }
        else if(state.Frames<449)return output;
        else if(state.Frames<641)
        {
            var scale=PcGameOverParticles.PortraitScaleAt(0x180+(int)state.Frames-449);
            var cover=Sample(art.Portraits[selector].Texture,scale,output,art.Portraits[selector].Palette);
            DrawParticles(output,state.Displayed,art.Radial,cover);
        }
        else
        {
            if(lettering is not{Length:229376})throw new InvalidDataException("Missing native GameOver lettering layer.");
            lettering.CopyTo(output,0);var frame=(int)Math.Min(43,state.Frames-641);
            var cover=Sample(art.LetterTextures[selector],frame*6,null,null);
            var portrait=art.Portraits[selector].Objects;
            // Source A87E allocates portrait objects before ABB5's particles.
            // Both use OBJ priority0; BG1 nonzero pixels also occlude them.
            for(var pixel=0;pixel<cover.Length;pixel++)cover[pixel]|=portrait[pixel*4+3]!=0;
            DrawParticles(output,state.Displayed,art.Radial,cover);
        }
        return output;
    }
    private static bool[] Sample(byte[] texture,int scale,byte[]? output,byte[]? palette)
    {
        var cover=new bool[256*224];var a=(short)scale;
        var sx=((a*-128)&~63)+(128<<8);
        for(var y=0;y<224;y++)
        {
            var sy=((a*-120)&~63)+((a*(y+1))&~63)+(120<<8);
            for(var x=0;x<256;x++)
            {
                var px=(sx+a*x)>>8;var py=sy>>8;var color=0;
                // A8F0 selects repeat2: samples outside1024 are transparent.
                if(((px|py)&~1023)==0)
                {var tile=texture[(((py>>3)*128+(px>>3))<<1)];color=texture[((tile*64+(py&7)*8+(px&7))<<1)+1];}
                var pixel=y*256+x;cover[pixel]=color!=0;
                if(output is null)continue;
                var rgb=palette![color*2]|palette[color*2+1]<<8;
                for(var c=0;c<3;c++){var value=rgb>>(c*5)&31;output[pixel*4+c]=(byte)(value<<3|value>>2);}
                output[pixel*4+3]=255;
            }
        }
        return cover;
    }
    private static void DrawParticles(byte[] output,PcGameOverParticle[] rows,PcGameOverSprite[] sprites,bool[]? cover=null)
    {
        for(var i=rows.Length-1;i>=0;i--){var row=rows[i];Draw(output,sprites[row.Layout],row.X,row.Y,false,cover);}
    }
    private static void Draw(byte[] output,PcGameOverSprite sprite,int centerX,int centerY,bool flip,bool[]? cover=null)
    {
        for(var piece=sprite.Pieces.Length-1;piece>=0;piece--)
        {
            var p=sprite.Pieces[piece];var offset=flip?unchecked((sbyte)(0xF8-p.X)):p.X;
            var rawX=(centerX+offset)&65535;var rawY=(centerY+p.Y)&65535;
            if(rawY>=240||rawX>=256&&rawX<65280)continue;
            var x0=rawX>=65280?rawX-65536:rawX;
            // OAM evaluator y+1 and output scanline-1 cancel one another.
            var y0=rawY;
            for(var y=0;y<p.Size;y++)for(var x=0;x<p.Size;x++)
            {
                var dx=x0+x;var dy=y0+y;if((uint)dx>=256||(uint)dy>=224)continue;
                var target=dy*256+dx;if(cover?[target]==true)continue;
                var at=(y*p.Size+(flip?p.Size-1-x:x))*4;
                if(p.Rgba[at+3]!=0)p.Rgba.AsSpan(at,4).CopyTo(output.AsSpan(target*4,4));
            }
        }
    }
}
