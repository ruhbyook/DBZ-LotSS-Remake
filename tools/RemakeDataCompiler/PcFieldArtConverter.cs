using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Development-only planar/layout decoding into ordinary transparent PC images.
// No CPU, PPU, OAM engine or sprite hardware state is part of the PC runtime.
internal sealed class PcFieldArtConverter(OriginalEffectData data)
{
    internal readonly List<string> Warnings = [];
    internal int LastLayoutPieceCount { get; private set; }
    private readonly HashSet<string> exported = [];
    private readonly Dictionary<(int Player, int Objects, bool Interior), (byte[] Vram, byte[] Palette)> resources = [];

    internal (byte[] Vram, byte[] Palette) Resources(int player, int objects, bool interior)
    {
        var key = (player,objects,interior); if (resources.TryGetValue(key,out var cached)) return cached;
        if (player is <0 or >=24 || objects is <0 or >=24) throw new InvalidDataException("Unknown field graphics group.");
        var scratch = new byte[32768]; var known = new bool[scratch.Length]; var vram = new byte[65536];
        var tiles = OriginalGraphicsDecompressor.Decode(data.ReadByte,interior ? 0x08BF20 : 0x088D4C,scratch,known);
        tiles.CopyTo(vram,0x6000);
        _ = OriginalGraphicsDecompressor.Decode(data.ReadByte,0x088000,scratch,known);
        void Group(int group)
        {
            var list = 0x020000 | data.ReadWord(0x028302+group*2);
            for (var n=0;n<256;n++)
            {
                var id=data.ReadByte(list+n); if(id==255)return;
                if(id>=43)throw new InvalidDataException("Invalid field resource id.");
                var entry=0x0283C4+id*4; var pointer=0x0F0000|data.ReadWord(entry);
                var target=data.ReadWord(entry+2)*2;
                var decoded=OriginalGraphicsDecompressor.Decode(data.ReadByte,pointer,scratch,known);
                var offset=0;var length=decoded.Length;
                if(id>=38){var partial=0x028470+(id-38)*4;length=data.ReadWord(partial);offset=data.ReadWord(partial+2);}
                decoded.AsSpan(offset,length).CopyTo(vram.AsSpan(target));
            }
            throw new InvalidDataException("Unterminated field resource list.");
        }
        Group(player);Group(objects);
        var palette=new byte[256];
        void Colors(int group,int length)
        {
            var entry=0x06F945+group*3;var pointer=data.ReadWord(entry)|data.ReadByte(entry+2)<<16;
            for(var i=0;i<length;i++)palette[i]=data.ReadByte(pointer+i);
        }
        Colors(player,256);Colors(objects,128);
        return resources[key]=(vram,palette);
    }

    internal (int Width,int Height,int X,int Y,byte[] Pixels,byte[] Priority) Layout(int pointer,byte[] vram,byte[] palette,int bank,int flagsXor=0,bool flipLayoutX=false,bool flipLayoutY=false,int? pieceIndex=null)
    {
        var size=(data.ReadByte(pointer)&1)==0?8:16;
        var pieces=new List<(int X,int Y,int Tile,int Flags)>();
        for(var cursor=1;cursor<513;cursor+=4)
        {
            var y=data.ReadByte(pointer+cursor);if(y==128)break;
            var flags=(data.ReadByte(pointer+cursor+2)^flagsXor)|bank;
            var rawX=data.ReadByte(pointer+cursor+3);var x=flipLayoutX?unchecked((sbyte)(248-rawX)):(sbyte)rawX;
            pieces.Add((x,flipLayoutY?unchecked((sbyte)(248-y)):(sbyte)y,data.ReadByte(pointer+cursor+1)|((flags&1)<<8),flags));
        }
        LastLayoutPieceCount=pieces.Count;
        if(pieceIndex is{} selected)pieces=[pieces[selected]];
        if(pieces.Count==0)return(1,1,0,0,new byte[4],new byte[1]);
        var left=pieces.Min(p=>p.X);var top=pieces.Min(p=>p.Y);
        var width=pieces.Max(p=>p.X+size)-left;var height=pieces.Max(p=>p.Y+size)-top;
        var rgba=new byte[width*height*4];var priority=new byte[width*height];
        foreach(var p in pieces.AsEnumerable().Reverse())
        for(var y=0;y<size;y++)for(var x=0;x<size;x++)
        {
            var tx=(p.Flags&64)==0?x:size-1-x;var ty=(p.Flags&128)==0?y:size-1-y;
            var tile=(p.Tile&0x1F0)|((p.Tile+(tx/8))&15);tile=(tile+(ty/8)*16)&511;
            var address=tile*32+(ty&7)*2;var bit=7-(tx&7);
            var color=((vram[address]>>bit)&1)|(((vram[address+1]>>bit)&1)<<1)|(((vram[address+16]>>bit)&1)<<2)|(((vram[address+17]>>bit)&1)<<3);
            if(color==0)continue;
            var pal=((p.Flags>>1)&7)*32+color*2;var bgr=palette[pal]|palette[pal+1]<<8;
            var target=((p.Y-top+y)*width+p.X-left+x)*4;
            for(var component=0;component<3;component++){var channel=(bgr>>(component*5))&31;rgba[target+component]=(byte)((channel<<3)|(channel>>2));}
            rgba[target+3]=255;priority[target/4]=(byte)(3+((p.Flags>>4)&3)*3);
        }
        return(width,height,-left,-top,rgba,priority);
    }

    internal void PopulateStory(PcGameData game, Action<string,int,int,byte[],int,int> image)
    {
        var r=Resources(2,5,false);
        void Export(string id,int pointer,int bank)
        {
            if(game.Images.Any(i=>i.Id==id))return;
            var d=Layout(pointer,r.Vram,r.Palette,bank);image(id,d.Width,d.Height,d.Pixels,d.X,d.Y);
            game.Images[^1]=game.Images[^1] with { Priority=d.Priority };
        }
        foreach(var type in game.EarlyStory.Actors.Select(a=>a.Type).Distinct())
        foreach(var pose in new[]{0,1,2,3,4,5,6,7})
        {
            var table=0x020000|data.ReadWord(0x02806C+type*2);
            Export($"story/actor/{type}/{pose}",0x020000|data.ReadWord(table+pose*2),1);
        }
        var player=0x020000|data.ReadWord(0x028000+2*2);
        foreach(var pose in game.StandingPoses.Concat(game.WalkingPoses).Concat(game.FlyingPoses).Concat(new byte[]{0,4,5,6,7,8,9,10,11}).Distinct())
            Export($"story/player/{pose}",0x020000|data.ReadWord(player+pose*2),0);
        r=Resources(2,game.Map(5).ObjectGroup,false);
        foreach(var type in game.EarlyStory.Pods.Select(p=>p.Type).Distinct())
            Export($"story/pod/{type}",0x020000|data.ReadWord(0x02802E+type*2),1);
    }

    internal void PopulateTrainingJourney(PcGameData game, Action<string,int,int,byte[],int,int> image)
    {
        var r = Resources(0, 8, false);
        foreach (var actor in game.TrainingJourney.Actors)
        foreach (var pose in new[] { 0, 1 })
        {
            var table = 0x020000 | data.ReadWord(0x02806C + actor.Type*2);
            var d = Layout(0x020000 | data.ReadWord(table+pose*2), r.Vram, r.Palette, 1);
            image($"story/snake-actor/{actor.Type}/{pose}", d.Width, d.Height, d.Pixels, d.X, d.Y);
        }
    }

    internal void PopulateEarthReturn(PcGameData game,Action<string,int,int,byte[],int,int> image)
    {
        var r=Resources(2,9,false);
        foreach(var type in game.EarthReturn.ArrivalActors.Select(a=>a.Type))for(var pose=0;pose<8;pose++)
        {
            var table=0x020000|data.ReadWord(0x02806C+type*2);
            var d=Layout(0x020000|data.ReadWord(table+pose*2),r.Vram,r.Palette,1);
            image($"story/arrival-actor/{type}/{pose}",d.Width,d.Height,d.Pixels,d.X,d.Y);
        }
    }

    internal void PopulateEarthGoku(PcGameData game,Action<string,int,int,byte[],int,int> image)=>PopulateEarthPlayer(game,image,0);
    internal void PopulateEarthGohan(PcGameData game,Action<string,int,int,byte[],int,int> image)
    {
        PopulateEarthPlayer(game,image,1);
        var resources=Resources(1,9,false);var table=0x020000|data.ReadWord(0x02806C+51*2);
        for(var frame=0;frame<2;frame++)
        {
            var decoded=Layout(0x020000|data.ReadWord(table+(8+frame)*2),resources.Vram,resources.Palette,1);
            image($"field/vegeta-goku/{frame}",decoded.Width,decoded.Height,decoded.Pixels,decoded.X,decoded.Y);
            game.Images[^1]=game.Images[^1] with{Priority=decoded.Priority};
        }
    }
    private void PopulateEarthPlayer(PcGameData game,Action<string,int,int,byte[],int,int> image,int family)
    {
        var groups=game.Rooms.Where(r=>r.ExteriorMap==5).Select(r=>(r.ObjectGroup,true)).Append((game.Map(5).ObjectGroup,false)).Distinct();
        var table=0x020000|data.ReadWord(0x028000+family*2);
        var poses=game.StandingPoses.Concat(game.WalkingPoses).Concat(game.FlyingPoses).Concat(game.WalkingPoses.Concat(game.FlyingPoses).Select(p=>(byte)(p+1))).Distinct();
        foreach(var (group,interior) in groups)
        {
            var r=Resources(family,group,interior);
            foreach(var pose in poses)
            {
                var id=$"field/player/{family}/{group}/{pose}";if(game.Images.Any(i=>i.Id==id))continue;
                var d=Layout(0x020000|data.ReadWord(table+pose*2),r.Vram,r.Palette,0);
                image(id,d.Width,d.Height,d.Pixels,d.X,d.Y);game.Images[^1]=game.Images[^1] with{Priority=d.Priority};
            }
        }
    }

    internal void Populate(PcGameData game,Action<string,int,int,byte[],int,int> image)
    {
        string Export(string id,int pointer,int player,int objects,bool interior,int bank)
        {
            if(exported.Add(id))
            {
                try
                {
                    var r=Resources(player,objects,interior);var decoded=Layout(pointer,r.Vram,r.Palette,bank);
                    image(id,decoded.Width,decoded.Height,decoded.Pixels,decoded.X,decoded.Y);
                    game.Images[^1]=game.Images[^1] with { Priority=decoded.Priority };
                }
                catch(InvalidDataException ex){Warnings.Add($"{id}: {ex.Message}");exported.Remove(id);return "";}
            }
            return id;
        }
        PcNpcPlacement Npc(PcNpcPlacement npc,int player,int objects,bool interior)
        {
            var table=0x020000|data.ReadWord(0x02806C+npc.Type*2);
            var id=$"field/npc/{player}/{objects}/{npc.Type}";
            var first=Export(id+"/0",0x020000|data.ReadWord(table),player,objects,interior,1);
            _=Export(id+"/1",0x020000|data.ReadWord(table+2),player,objects,interior,1);
            return npc with{Image=string.IsNullOrEmpty(first)?null:first};
        }
        void Player(int player,int objects,bool interior)
        {
            var table=0x020000|data.ReadWord(0x028000+player*2);
            foreach(var pose in game.StandingPoses.Concat(game.WalkingPoses).Concat(game.FlyingPoses).Concat(game.WalkingPoses.Concat(game.FlyingPoses).Select(p=>(byte)(p+1))).Append((byte)0).Distinct())
                _=Export($"field/player/{player}/{objects}/{pose}",0x020000|data.ReadWord(table+pose*2),player,objects,interior,0);
        }
        foreach(var map in game.Maps.Where(m=>!m.Interior))
        {
            map.Objects=map.Objects.Select(obj=>obj with{Image=Export($"field/object/{map.PlayerGroup}/{map.ObjectGroup}/{obj.Type}",
                0x020000|data.ReadWord(0x02802E+obj.Type*2),map.PlayerGroup,map.ObjectGroup,false,1)}).ToArray();
            map.Npcs=map.Npcs.Select(n=>Npc(n,map.PlayerGroup,map.ObjectGroup,false)).ToArray();
            Player(map.PlayerGroup,map.ObjectGroup,false);
        }
        for(var i=0;i<game.Rooms.Count;i++)
        {
            var room=game.Rooms[i];var player=game.Map(room.ExteriorMap).PlayerGroup;
            game.Rooms[i]=room with{Npcs=room.Npcs.Select(n=>Npc(n,player,room.ObjectGroup,true)).ToArray()};
            Player(player,room.ObjectGroup,true);
        }
    }
}
