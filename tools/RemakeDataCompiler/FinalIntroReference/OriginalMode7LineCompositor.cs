// SPDX-License-Identifier: GPL-3.0-only
// Standard Mode7/window/colour rules from the pinned bsnes compatibility PPU.
namespace DbzLotss.RemakeGame;

internal sealed class OriginalMode7LineCompositor
{
    private readonly OriginalVideoMemory video;
    private readonly byte[] objects,priorities,eligible,colors=new byte[256];
    internal OriginalMode7LineCompositor(OriginalVideoMemory video,byte selection,int height)
    {
        this.video=video;eligible=new byte[256*height];
        (objects,priorities)=OriginalSpriteLayerRenderer.RenderWithPriority(video,selection,height,eligible);
    }
    internal void Draw(int row,OriginalMode7View view,byte[] r,byte mask,byte[]? controls,int? fixedRgb,byte[] output)
    {
        OriginalMode7Renderer.SampleLine(video.Vram.Span,view,row,colors,r[6]);
        int R(int index)=>controls is null?r[index]:controls[OriginalPpuCompositionRaster.Index(0x2100+index)];
        var palette=video.Cgram;
        int Palette(int index)=>(palette.Span[index*2]|palette.Span[index*2+1]<<8)&32767;
        var cgwsel=R(0x30);var subMask=R(0x2D)&17;var math=r[0x31];
        // Composition registers are constant across this scanline. Resolve
        // the observed-register indices once, not for every pixel/window.
        var selectBg=R(0x23);var selectObj=R(0x25);var logicBg=R(0x2A);var logicObj=R(0x2B);
        var left=(byte)R(0x26);var right=(byte)R(0x27);var left2=(byte)R(0x28);var right2=(byte)R(0x29);
        var mainWindow=R(0x2E);var subWindow=R(0x2F);
        for(var x=0;x<256;x++)
        {
            var pixel=row*256+x;var at=pixel*4;
            bool Window(int layer)=>OriginalLayerWindow.Masked(x,(byte)((layer==0?selectBg:selectObj)&15),(byte)((layer==0?logicBg:logicObj)&3),left,right,left2,right2);
            (int Color,int Owner,bool Eligible) Pick(int enabled,int windowMask)
            {
                var bg=(enabled&1)!=0 && ((windowMask&1)==0 || !Window(0)) && colors[x]!=0;
                var obj=(enabled&16)!=0 && ((windowMask&16)==0 || !Window(4)) && priorities[pixel]!=0;
                if(obj && (!bg || priorities[pixel]>=6))
                    return((objects[at]>>3)|((objects[at+1]>>3)<<5)|((objects[at+2]>>3)<<10),4,eligible[pixel]!=0);
                if(bg)
                {
                    var color=colors[x];
                    var rgb=(cgwsel&1)!=0?((color&7)<<2)|(((color>>3)&7)<<7)|((color>>6)<<13):Palette(color);
                    return(rgb,0,true);
                }
                return(Palette(0),5,true);
            }
            var main=Pick(mask&17,mainWindow);
            var inside=OriginalLayerWindow.Masked(x,(byte)(selectObj>>4),(byte)(logicObj>>2),left,right,left2,right2);
            bool Allowed(int rule)=>rule switch{0=>true,1=>inside,2=>!inside,_=>false};
            var clipped=!Allowed(cgwsel>>6);var rgbMain=clipped?0:main.Color;
            if(main.Eligible && (math&(1<<main.Owner))!=0 && Allowed((cgwsel>>4)&3))
            {
                var sub=(cgwsel&2)!=0?Pick(subMask,subWindow):(Color:0,Owner:5,Eligible:true);
                var source=sub.Owner==5?fixedRgb:sub.Color;
                if(source is{} rgb)rgbMain=OriginalPpuColorMath.Blend(rgbMain,rgb,(math&128)!=0,(math&64)!=0 && !clipped && ((cgwsel&2)==0 || sub.Owner!=5));
            }
            for(var channel=0;channel<3;channel++){var v=(rgbMain>>(channel*5))&31;output[at+channel]=(byte)((v<<3)|(v>>2));}
            output[at+3]=255;
        }
    }
}
