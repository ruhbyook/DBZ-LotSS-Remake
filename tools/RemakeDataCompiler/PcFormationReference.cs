using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcFormationReference
{
    public static object Check(byte[] rom,PcContent content)
    {
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var art=content.Data.BattleUi!;var checks=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        foreach(var pair in art.PlanningActors)
        {
            var id=pair.Key;var sprite=pair.Value;var kind=source.ReadByte(0x01FCA7+id);
            foreach(var slot in new[]{3,4})
            {
                var packed=source.ReadWord(0x01FC2D+slot*18+kind*2);
                var position=PcPlanningFormation.BodyPosition(art,id,slot);
                (int X,int Y)? expectedBody=packed==0?null:((packed/2%32)*8,(packed/64)*8-1);
                Check(position==expectedBody,"Rear body layout differs from original01:F4B2/00:9D2A.");
                var shadow=art.SmallPlanningActors[id];var offset=source.ReadWord(0x01FD79+id*2);var origin=source.ReadWord(0x01FC87+(slot-3)*16+kind*2);
                var expected=(((origin&255)+(offset&255)&255)-shadow.OriginX,((origin>>8)+(offset>>8)&255)-shadow.OriginY);
                Check(PcPlanningFormation.ShadowPosition(art,id,slot)==expected,"Rear shadow differs from01:F9AC/FD79.");
            }
            var loaded=graphics.Load(id,23,new(new byte[8192],new byte[8192]));
            var pointer=0x020000|source.ReadWord(0x02A597+id*2);var columns=source.ReadByte(pointer);
            var palette=source.ReadWord(0x1ECB06+id*4)|source.ReadByte(0x1ECB08+id*4)<<16;
            for(var y=0;y<sprite.Height;y++)for(var x=0;x<sprite.Width;x++)
            {
                var tile=source.ReadByte(pointer+2+(y/8)*columns+x/8);var at=(y*sprite.Width+x)*4;
                var address=tile*32+(y&7)*2;var bit=7-(x&7);var color=tile==255?0:
                    (loaded.Memory.Tiles[address]>>bit&1)|(loaded.Memory.Tiles[address+1]>>bit&1)<<1|
                    (loaded.Memory.Tiles[address+16]>>bit&1)<<2|(loaded.Memory.Tiles[address+17]>>bit&1)<<3;
                if(color==0){Check(sprite.Pixels[at+3]==0,"Original planning body transparency.");continue;}
                var rgb=source.ReadWord(palette+color*2);
                for(var c=0;c<3;c++){var v=rgb>>(5*c)&31;Check(sprite.Pixels[at+c]==(v<<3|v>>2),"Original pose23 body pixels and palette.");}
            }
        }
        return new{Passed=true,Checks=checks,ActorForms=art.PlanningActors.Count,RearLayouts=art.PlanningActors.Count*2,BodyAssetsUnchanged=true,SourceCpuExecuted=false};
    }
}
