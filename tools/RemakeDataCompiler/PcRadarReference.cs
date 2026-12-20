using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Direct register/table projection of1A:F3FC,F53D,F25E/F2D5;no CPU executes.
public sealed class PcRadarReference(byte[] rom)
{
    private readonly OriginalEffectData d=new(rom);
    public bool RemembersTransition(int destination,bool interior,int x)
    {
        if(interior)return true;
        if(destination==d.ReadByte(0x009269)||destination==d.ReadByte(0x00926D))return false;
        var a=destination;
        if(a==d.ReadByte(0x009271)||a==d.ReadByte(0x009275)){a=(x>>8)&255;if(a==0)return false;}
        return a<d.ReadByte(0x00927E)||a>=d.ReadByte(0x009282);
    }
    public PcRadarResolution Resolve(int map,int? exterior,int x,int y,PcRadarOrigin origin,int owned,bool q26,bool q30,bool q153)
    {
        var m=new EffectVmMemory(new byte[0x20000]);void W(int a,int v)=>m.WriteWord(a,v);int R(int a)=>m.ReadWord(a);
        W(0x1A2,x);W(0x1A4,y);W(0x1DE,origin.X);W(0x1E0,origin.Y);for(var i=0;i<28;i+=2){W(0x1343+i,65535);W(0x135F+i,65535);}
        bool Has(int ball)=>(owned&(1<<(ball-1)))!=0;var alternate=d.ReadByte(0x02E41B+map)>=128;var room=exterior is not null;var area=exterior??map;
        if(room&&map is 51 or 52){W(0x1343,Has(1)?x:128);W(0x1345,Has(1)?y:32);}
        else
        {
            if(!room&&map==10){W(0x1DE,x);W(0x1E0,y);}
            if(area is 16 or 17)
            {
                if(area==17&&q26){W(0x135F,R(0x1DE));W(0x1361,R(0x1E0));}
                else if(area==17&&q30){W(0x135F,352);W(0x1361,1456);W(0x1DE,x);W(0x1E0,y);W(0x1363,x);W(0x1365,y);}
                else if(!q30){W(0x135F,1920);W(0x1361,896);}
                else {W(0x135F,1840);W(0x1361,688);if(room||Has(1)){W(0x1363,room?R(0x1DE):x);W(0x1365,room?R(0x1E0):y);}}
            }
            else
            {
                var group=d.ReadByte(0x1AF60A+area);var p=0x1A0000|d.ReadWord(0x1AF5C6+group*2);var slot=0;
                for(var i=0;i<8;i++,p+=5,slot+=4){var ball=d.ReadByte(p);if(ball>=128){if(q153){W(0x1367,65535);W(0x1369,65535);}break;}W(0x135F+slot,Has(ball)?room||alternate?R(0x1DE):x:d.ReadWord(p+1));W(0x1361+slot,Has(ball)?room||alternate?R(0x1E0):y:d.ReadWord(p+3));}
            }
            if(room)for(var i=0;i<28;i+=2)W(0x1343+i,R(0x135F+i));
        }
        var start=0x135F;var cx=x;var cy=y;
        if(room||alternate)
        {if(Enumerable.Range(0,7).Any(i=>R(0x1343+i*4)<32768))start=0x1343;else{cx=R(0x1DE);cy=R(0x1E0);}}
        return new(Enumerable.Range(0,7).Where(i=>R(start+i*4)!=65535).Select(i=>new PcRadarPoint(R(start+i*4),R(start+i*4+2))).ToArray(),cx,cy,new(){X=R(0x1DE),Y=R(0x1E0)});
    }
    public PcRadarPoint[] Project(IEnumerable<PcRadarPoint> points,int cx,int cy,int zoom)
    {
        var result=new List<PcRadarPoint>();
        foreach(var p in points)
        {if((p.X&32768)!=0)continue;var xx=(p.X-cx)&65535;var yy=(p.Y-cy)&65535;var nx=(xx&32768)!=0;var ny=(yy&32768)!=0;var ax=nx?xx^65535:xx;var ay=ny?yy^65535:yy;for(var bit=0;bit<zoom+4;bit++){ax>>=1;ay>>=1;}if(ay>=24||ax>=d.ReadByte(0x1AF35F+ay)-3)continue;result.Add(new(nx?128-ax:128+ax,ny?128-ay:128+ay));}
        return result.ToArray();
    }
}
