namespace DbzLotss.RemakeRuntime;

public sealed record PcRadarBall(int Ball,int X,int Y);
public sealed record PcRadarPoint(int X,int Y);
public sealed class PcRadarOrigin { public int X { get; set; } public int Y { get; set; } }
public sealed class PcRadarData
{
    public int[] MapGroups { get; set; }=[];
    public PcRadarBall[][] Groups { get; set; }=[];
    public byte[] Radius { get; set; }=[];
    public string[] Faces { get; set; }=[];
    public string[] Signals { get; set; }=[];
    public string[] Centers { get; set; }=[];
    public static void Validate(PcGameData data)
    {
        var r=data.Radar;
        if(r is null||r.MapGroups is not{Length:48}||r.MapGroups.Any(g=>g<0||g>=7)||r.Groups is not{Length:7}||r.Groups.Any(g=>g is null||g.Length>7||g.Any(p=>p is null||p.Ball is <1 or >7||p.X is <0 or >65535||p.Y is <0 or >65535))||r.Radius is not{Length:24}||r.Radius.Any(x=>x is <4 or >27)||r.Faces is not{Length:8}||r.Signals is not{Length:4}||r.Centers is not{Length:4}||r.Faces.Any(id=>!data.Images.Any(i=>i.Id==id&&i.Width==256&&i.Height==239))||r.Signals.Concat(r.Centers).Any(id=>!data.Images.Any(i=>i.Id==id&&i.Width==8&&i.Height==8)))throw new InvalidDataException("PC Dragon Radar content is incomplete.");
    }
}
public sealed record PcRadarResolution(PcRadarPoint[] Points,int CenterX,int CenterY,PcRadarOrigin? Origin);
public static class PcRadarRules
{
    public static bool RemembersTransition(int destination,bool interior,int x)
    {
        if(interior)return true;
        if(destination is 8 or 15)return false;
        var selector=destination;
        if(destination is 13 or 27){selector=(x>>8)&255;if(selector==0)return false;}
        return selector<32||selector>=48;
    }
    public static PcRadarResolution? Resolve(PcRadarData data,int map,int? exterior,int x,int y,PcRadarOrigin? origin,int owned,bool quest26,bool quest30,bool quest153)
    {
        var local=new List<PcRadarPoint>();var world=new List<PcRadarPoint>();var room=exterior is not null;var area=exterior??map;
        var next=origin is null?null:new PcRadarOrigin{X=origin.X,Y=origin.Y};
        bool Has(int ball)=>(owned&(1<<(ball-1)))!=0;
        PcRadarPoint? Outside()=>next is null?null:new(next.X,next.Y);
        if(!room&&map==10)next=new(){X=x,Y=y};
        if(room&&map is 51 or 52)local.Add(Has(1)?new(x,y):new(128,32));
        else if(area is 16 or 17)
        {
            if(area==17&&quest26){if(Outside() is not{} p)return null;world.Add(p);}
            else if(area==17&&quest30)
            {world.Add(new(352,1456));next=new(){X=x,Y=y};world.Add(new(x,y));}
            else if(!quest30)world.Add(new(1920,896));
            else
            {world.Add(new(1840,688));if(room){if(Outside() is not{} p)return null;world.Add(p);}else if(Has(1))world.Add(new(x,y));}
            if(room)local.AddRange(world);
        }
        else
        {
            foreach(var ball in data.Groups[data.MapGroups[area]])
            {
                if(!Has(ball.Ball))world.Add(new(ball.X,ball.Y));
                else if(room||PcFieldTravelRules.Alternate(map)){if(Outside() is not{} p)return null;world.Add(p);}
                else world.Add(new(x,y));
            }
            // F57D clears exactly the third physical point,not a ball identity.
            if(quest153&&world.Count>2)world.RemoveAt(2);
            if(room)local.AddRange(world);
        }
        if(room||PcFieldTravelRules.Alternate(map))
        {
            if(local.Count>0)return new(local.ToArray(),x,y,next);
            if(world.Count==0)return new([],next?.X??0,next?.Y??0,next);
            if(Outside() is not{} center)return null;
            return new(world.ToArray(),center.X,center.Y,next);
        }
        return new(world.ToArray(),x,y,next);
    }
    public static PcRadarPoint[] Project(PcRadarData data,IEnumerable<PcRadarPoint> points,int centerX,int centerY,int zoom)
    {
        if(zoom is <0 or >3)throw new ArgumentOutOfRangeException(nameof(zoom));
        var result=new List<PcRadarPoint>();
        foreach(var p in points)
        {
            if((p.X&0x8000)!=0)continue;
            var dx=unchecked((short)(p.X-centerX));var dy=unchecked((short)(p.Y-centerY));
            // F2D5 uses ones' complement for negative deltas;retain its edge quirk.
            var ax=(dx<0?(~(ushort)dx)&65535:dx)>>(zoom+4);var ay=(dy<0?(~(ushort)dy)&65535:dy)>>(zoom+4);
            if(ay>=24||ax>=data.Radius[ay]-3)continue;
            result.Add(new(128+(dx<0?-ax:ax),128+(dy<0?-ay:ay)));
        }
        return result.ToArray();
    }
}
