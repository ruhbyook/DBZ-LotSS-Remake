using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcModWorldOrigin(int X, int Y);
public sealed record PcModScenery(string Image, int X, int Y, int HalfWidth, int HalfHeight);

// Rooms default to one screen. Cells index 16px tiles in a campaign map, not an
// address in the packed art. The collision mask can be painted independently.
public sealed record PcModMap(string Id, int Source, bool Interior, int[] Tiles, bool[] Blocked,
    int StartX = 136, int StartY = 184)
{
    public const int Columns = 16, Rows = 15, Count = Columns * Rows;
    public int Width { get; init; } = Columns;
    public int Height { get; init; } = Rows;
    public bool Fly { get; init; }
    // Packed 16x16 RGBA cells, row-major within each tile.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public byte[]? Tileset { get; init; }
    public PcModScenery[] Scenery { get; init; } = [];

    // Only rooms explicitly anchored to the outdoor map can launch into it.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModWorldOrigin? FlightOrigin { get; init; }

    public static PcModMap Create(string id,PcMap source,bool interior,int x,int y,bool includeScenery=false,
        bool allowTakeoff=false,int width=Columns,int height=Rows,bool fly=false)
    {
        CheckSize(width,height);
        int cols = source.Width/16, rows = source.Height/16;
        int left = Math.Clamp(x/16-width/2,0,Math.Max(0,cols-width));
        int top = Math.Clamp(y/16-height/2,0,Math.Max(0,rows-height));
        int[] tiles = Enumerable.Range(0,width*height).Select(i =>
            Math.Min(rows-1,top+i/width)*cols + Math.Min(cols-1,left+i%width)).ToArray();
        // Only carry over permanent scenery. Entrances, loot and scripts
        // still belong to the source map.
        var scenery = new List<PcModScenery>();
        if (includeScenery)
            foreach (var obj in source.Objects)
            {
                int px = obj.X-left*16, py = obj.Y-top*16;
                if (obj.ConsumedFlag == null && !string.IsNullOrEmpty(obj.Image) &&
                    (uint)px < width*16 && (uint)py < height*16)
                    scenery.Add(new(obj.Image, px, py, obj.HalfWidth, obj.HalfHeight));
            }
        return new(id,source.Id,interior,tiles,new bool[width*height])
        {
            Width = width, Height = height, Fly = fly,
            Scenery = scenery.ToArray(),
            FlightOrigin = allowTakeoff ? new(left*16,top*16) : null
        };
    }

    internal void Validate(PcGameData data)
    {
        CheckSize(Width, Height);
        int width=Width, height=Height;
        if (Fly && (Interior || FlightOrigin != null))
            throw new InvalidDataException("Local flight needs an outdoor map without a campaign takeoff origin.");
        var source = data.Maps.FirstOrDefault(m => m.Id == Source);
        if (FlightOrigin is {} origin && (source == null || Interior || source.Interior ||
            origin.X < 0 || origin.Y < 0 || origin.X > source.Width-width*16 || origin.Y > source.Height-height*16))
            throw new InvalidDataException("Takeoff requires an outdoor region inside the source map.");
        if (Scenery is not {Length: <= Count} || Scenery.Any(o => o == null ||
            (uint)o.X >= width*16 || (uint)o.Y >= height*16 || (uint)o.HalfWidth > 128 || (uint)o.HalfHeight > 128 ||
            !data.Images.Any(i => i.Id == o.Image && i.Width <= 128 && i.Height <= 128)))
            throw new InvalidDataException("Check scenery sprites and positions in " + Id);
        if (source == null || Tiles?.Length != Width*Height || Blocked?.Length != Width*Height ||
            Tileset!=null && (Tileset.Length is 0 or >1048576 || Tileset.Length%1024!=0) ||
            Tiles.Any(t => (uint)t >= (Tileset?.Length/1024 ?? (source.Width/16)*(source.Height/16))) || !Open(StartX,StartY))
            throw new InvalidDataException("Check the source, tile count, walls and starting position in " + Id);
    }

    private static void CheckSize(int width,int height)
    {
        if (width is < Columns or > 256 || height is < Rows or > 256)
            throw new InvalidDataException("Map size must be 16..256 by 15..256 tiles.");
    }

    internal bool Contains(int x,int y) => x >= 6 && x < Width*16-6 && y >= 8 && y < Height*16-8;
    public bool Open(int x,int y) => Contains(x,y) && !Blocked[y/16*Width+x/16] &&
        !Scenery.Any(o => Math.Abs(o.X-x) < o.HalfWidth && Math.Abs(o.Y-y) < o.HalfHeight);

    // Expand 16px authoring cells once per visited area. The renderer samples
    // just the camera rectangle, including animated water from the palette.
    internal PcMap Expand(PcContent content)
    {
        var source = content.CampaignData.Map(Source);
        int cols = source.Width/16;
        if (Tileset!=null) return source;
        int[] tiles = new int[Tiles.Length*4];
        for(int i=0;i<Tiles.Length;i++)
        {
            int from = Tiles[i]/cols*(source.Width/8)*2 + Tiles[i]%cols*2;
            int to = i/Width*Width*4+i%Width*2;
            for(int j=0;j<2;j++)
            {
                tiles[to+j]=source.Tiles[from+j];
                tiles[to+j+Width*2]=source.Tiles[from+j+source.Width/8];
            }
        }
        return new PcMap { Id = Source, Width = Width*16, Height = Height*16, Atlas = source.Atlas,
            Tiles = tiles, Interior = Interior };
    }

    public byte[] Render(PcContent content,int width=256,int height=239,long clock=0,int left=0,int top=0)
        => RenderArea(content,Expand(content),width,height,clock,left,top);

    internal byte[] RenderArea(PcContent content,PcMap map,int width,int height,long clock,int left,int top)
    {
        byte[] pixels;
        if (Tileset==null) pixels=PcFieldRenderer.RenderMap(content,map,left,top,width,height,clock);
        else
        {
            pixels=new byte[checked(width*height*4)];
            for (int y=Math.Max(top,0);y<Math.Min(top+height,Height*16);y++)
            for (int x=Math.Max(left,0);x<Math.Min(left+width,Width*16);)
            {
                int len=Math.Min(16-x%16,left+width-x);
                int tile=Tiles[y/16*Width+x/16];
                Buffer.BlockCopy(Tileset,tile*1024+(y%16*16+x%16)*4,pixels,((y-top)*width+x-left)*4,len*4);
                x+=len;
            }
        }
        foreach (var obj in Scenery)
            Sprite(content,pixels,width,height,obj.Image,obj.X-left,obj.Y-top);
        return pixels;
    }

    public static void Sprite(PcContent content,byte[] pixels,int width,int height,string id,int x,int y,bool flip=false, PcModStoryBook? sprites=null, PcWaypoint? beamFrom=null)
    {
        var extra = content.Data.FieldFlightArtwork?.Images.GetValueOrDefault(id)
            ?? content.Data.LateGoku?.FieldArtwork?.Images.GetValueOrDefault(id);
        if (extra != null && content.Data.Images.Any(i => i.Id == id)) extra = null;
        PcImage image;
        byte[] source;
        if ((sprites ?? content.ModStory) is {} book && book.Cells.TryGetValue(id, out var cell))
        {
            image = cell.Image;
            source = cell.Pixels.Value;
        }
        else
        {
            image = extra?.Image ?? content.Image(id);
            source = extra?.Pixels ?? content.Pixels(id);
        }
        if (beamFrom is {} start) PaintBeam(pixels, width, height, image, source, start, x, y, flip);
        else Paint(pixels, width, height, image, source, x, y, flip);
    }

    // Sample a horizontal energy sprite along the line from its launch point
    // to the moving tip. Preserve thickness at any angle and at camera edges.
    private static void PaintBeam(byte[] pixels, int width, int height, PcImage image, byte[] source,
        PcWaypoint start, int x, int y, bool flip)
    {
        int dx = x - start.X, dy = y - start.Y;
        if (dx == 0 && dy == 0) return;
        int lengthSquared = dx * dx + dy * dy;
        double scale = image.Width / (double)lengthSquared, across = 1 / Math.Sqrt(lengthSquared);
        int half = image.Height / 2;
        int left = Math.Max(0, Math.Min(x, start.X) - half), right = Math.Min(width - 1, Math.Max(x, start.X) + half);
        int top = Math.Max(0, Math.Min(y, start.Y) - half), bottom = Math.Min(height - 1, Math.Max(y, start.Y) + half);
        for (int j = top; j <= bottom; j++)
        for (int i = left; i <= right; i++)
        {
            int u = i - start.X, v = j - start.Y;
            int along = u * dx + v * dy;
            if (along < 0 || along > lengthSquared) continue;
            int row = half + (int)Math.Round((v * dx - u * dy) * across);
            if ((uint)row >= image.Height) continue;
            int col = Math.Min(image.Width - 1, (int)(along * scale));
            int at = (row * image.Width + (flip ? image.Width - 1 - col : col)) * 4;
            if (source[at + 3] != 0) source.AsSpan(at, 4).CopyTo(pixels.AsSpan((j * width + i) * 4, 4));
        }
    }

    internal static void Paint(byte[] pixels, int width, int height, PcImage image, byte[] source, int x, int y, bool flip)
    {
        for(int j=0;j<image.Height;j++)
        for(int i=0;i<image.Width;i++)
        {
            int dx=x+i-(flip ? image.Width-image.OriginX : image.OriginX),dy=y+j-image.OriginY;
            if ((uint)dx >= width || (uint)dy >= height) continue;
            int at=(j*image.Width+(flip?image.Width-1-i:i))*4;
            if (source[at+3]!=0) source.AsSpan(at,4).CopyTo(pixels.AsSpan((dy*width+dx)*4,4));
        }
    }
}

public sealed record PcModLocation(string Id,PcSpawn Origin)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? BaseMap {get;init;}
}
public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModLocation? ModLocation { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ModStepContact { get; set; }
}

public sealed partial class PcSession
{
    private PcModMap ModMap => SagaMap(State.ModLocation!.Id);

    private void TravelMod(string id, PcModWorldOrigin? arrival)
    {
        if (State.ModHouse is { Door: null } visit)
        {
            if (id == "return") { LeaveHouse(visit); return; }
            State.ModHouse = null;
        }
        var origin = State.ModLocation?.Origin ?? new PcSpawn(State.Map,State.X,State.Y,State.Facing);
        if (id == "return")
        {
            State.ModLocation = null;
            State.ModTunnelContact = Content.ModStory?.Tunnels?.On("Campaign " + origin.Map)
                .FirstOrDefault(t => t.From.Near(origin.X,origin.Y))?.Id;
            (State.Map,State.X,State.Y,State.Facing)=(origin.Map,origin.X,origin.Y,origin.Facing);
        }
        else
        {
            State.ModLocation = new(id,origin);
            (State.X,State.Y,State.Facing)=(arrival?.X ?? ModMap.StartX,arrival?.Y ?? ModMap.StartY,1);
        }
        State.Flying = false;
        State.FlightMotion = null;
        State.FastFlightTick = null;
        State.ModStepContact = null;
        State.LastMovedTick = -1;
        EnsureSagaLanding();
    }

    private IEnumerable<PcNpcPlacement> ModResidents => StoryModNpcs.Where(IsResident);
    private bool IsResident(PcNpcPlacement npc) => npc.Id < 20000 ? npc.Edit?.Trigger != "step" : Content.ModStory is not {} book ||
        book.ByNpc.GetValueOrDefault(npc.Id)?.Trigger != "step";

    private bool CanWalkMod(int x,int y) => ModMap.Open(x,y) && !InsideHouseFootprint(x, y) &&
        !ModResidents.Any(n => Math.Abs(n.X-x)<13 && Math.Abs(n.Y-y)<13);

    private bool MoveMod(int dx,int dy,bool fast,Action? afterMovement)
    {
        State.Ticks++;
        MovePursuers();
        State.FastFlightTick = State.Flying && fast ? State.Ticks : null;
        if (dx == 0 && dy == 0) return false;
        if (dx != 0) dy=0;
        State.Facing = dx>0 ? 3 : dx<0 ? 2 : dy>0 ? 0 : 1;
        int speed = State.Flying ? fast ? 4 : 2 : 1;
        int x=State.X+dx*speed,y=State.Y+dy*speed;
        if (!State.Flying && TryHouseDoor(State.Facing)) return true;
        if (State.Flying ? !ModMap.Contains(x,y) || y<40 && dy<0 : !CanWalkMod(x,y)) return false;
        State.X=x;
        State.Y=y;
        State.LastMovedTick=State.Ticks;
        afterMovement?.Invoke();
        if (TryStepEvent() || Content.ModStory?.Tunnels is {} routes && TryTunnel(routes)) return true;
        TryZoneEncounter();
        return true;
    }

    // Talk can temporarily turn a project actor toward the speaker. Leave
    // props, fixed poses and older sheets with no directional frames alone.
    private (string Image, bool Flip) TalkingPose(PcNpcPlacement npc)
    {
        string image = npc.Image!;
        if (State.Dialogue == null || State.ModEvent is not {} active ||
            Content.ModStory is not {} book || !book.ByNpc.TryGetValue(npc.Id, out var owner) ||
            !owner.FacePlayer || owner.Trigger != "talk" || owner.Id != active.Id ||
            !image.StartsWith("fighter/",StringComparison.Ordinal) || !image.EndsWith("/field",StringComparison.Ordinal))
            return (image, false);

        int dx = State.X - npc.X, dy = State.Y - npc.Y;
        string side = Math.Abs(dx) > Math.Abs(dy) ? (dx < 0 ? "-left" : "-right") : dy < 0 ? "-up" : "-down";
        if (book.Cells.ContainsKey(image + side)) return (image + side, false);
        if (side == "-left" && book.Cells.ContainsKey(image + "-right")) return (image + "-right", true);
        if (side == "-right" && book.Cells.ContainsKey(image + "-left")) return (image + "-left", true);
        return (image, false);
    }

    private void TalkOnModMap()
    {
        var point=InteractionPoint(State.Facing,10);
        var npc=ModResidents.FirstOrDefault(n=>Math.Abs(n.X-point.X)<=11 && Math.Abs(n.Y-point.Y)<=11);
        if (npc==null || !TryStartModEvent(npc)) StartMessage(0x31);
    }

    private (PcModMap? Area, PcMap? Tiles) modView;
    internal (int X,int Y) ModCamera(int width, int height) =>
        (Math.Clamp(State.X-width/2,0,Math.Max(0,ModMap.Width*16-width)),
         Math.Clamp(State.Y-height/2,0,Math.Max(0,ModMap.Height*16-Math.Max(height,240))));

    internal byte[] RenderModMap(int width,int height,bool showNpcs,bool dim,PcFieldLayers? capture)
    {
        var (left,top) = ModCamera(width,height);
        if (modView.Area != ModMap) modView = (ModMap,ModMap.Expand(Content));
        var result=ModMap.RenderArea(Content,modView.Tiles!,width,height,State.Ticks,left,top);
        Content.ModStory?.Tunnels?.DrawProject(ModMap.Id,result,width,height,left,top);
        foreach (var house in LocalHouses)
            PcModMap.Sprite(Content,result,width,height,house.Image,house.X-left,house.Y-top);
        if (capture != null) capture.Background=result.ToArray();
        var layer=capture == null ? result : capture.Sprites=new byte[result.Length];
        if (ProjectLift > 0 && (SagaSprite != null || ModHero(0)?.Sheet?.Images.Any(i => i.Id == "field") == true))
            DrawFlightShadow(layer, width, height, State.X - left, State.Y - top);
        // Grounded figures overlap by several pixels on adjacent tiles. Sort by
        // their feet so walking south never puts the player's boots on a face.
        // Step triggers stay on the ground, and flight clears the entire cast.
        bool drawn = false;
        int Depth(PcNpcPlacement npc) => IsResident(npc) ? npc.Y : int.MinValue;
        if (showNpcs)
            foreach (var npc in StoryModNpcs.OrderBy(Depth))
            {
                if (!drawn && !State.Flying && !FieldFlightActive && Depth(npc) > State.Y)
                {
                    DrawMapLeader(layer, width, height, left, top);
                    drawn = true;
                }
                var pose = TalkingPose(npc);
                PcModMap.Sprite(Content,layer,width,height,pose.Image,npc.X-left,npc.Y-top,pose.Flip);
            }
        if (!drawn) DrawMapLeader(layer, width, height, left, top);
        DrawModCue(layer,width,height);
        if(capture!=null)
            for(int i=0;i<result.Length;i+=4)
                if(layer[i+3]!=0) layer.AsSpan(i,4).CopyTo(result.AsSpan(i,4));
        if(dim) for(int i=0;i<result.Length;i++) if(i%4!=3) result[i]/=2;
        return result;
    }

    private void DrawMapLeader(byte[] layer, int width, int height, int left, int top)
    {
        var map=Data.Map(State.Map);
        int family=State.WorldPlayerGroup??map.PlayerGroup, facing=State.Facing;
        if (SagaSprite is {} skin)
            DrawLeader(skin,layer,width,height,left,top);
        else if (ModHero(0)?.Sheet is {} sheet && sheet.Images.Any(i => i.Id == "field"))
        {
            // A single field pose is enough. Add directional poses and a
            // second walk frame when the new party leader needs them.
            string direction = facing switch { 0 => "down", 1 => "up", 2 => "left", _ => "right" };
            string action = ProjectGliding ? "fly" : State.Flying || FieldFlightActive ? "field" :
                State.LastMovedTick == State.Ticks && (State.Ticks & 8) != 0 ? "walk" : "field";
            bool mirror = false;
            int Find(string pose) => Array.FindIndex(sheet.Images, i => i.Id == pose);
            int cell = Find(action + "-" + direction);
            if (cell < 0 && facing == 2)
            {
                cell = Find(action + "-right");
                mirror = cell >= 0;
            }
            if (cell < 0) cell = Find(action);
            if (cell < 0) cell = sheet.Index("field");
            int lift = ProjectLift;
            DrawFlightWake(layer, width, height, State.X - left, State.Y - top - lift);
            PcModMap.Paint(layer, width, height, sheet.Images[cell], sheet.Pixels[cell].Value,
                State.X - left, State.Y - top - lift, mirror);
        }
        else if (State.Flying && !FieldFlightActive && Data.WorldFlight is {} flight)
        {
            foreach (var sprite in flight.Sprites(Data,State,family,map.ObjectGroup).AsEnumerable().Reverse())
                PcModMap.Sprite(Content,layer,width,height,sprite.Image,sprite.X-left,sprite.Y-top,sprite.Flip);
        }
        else
        {
            int pose=State.FieldFlight?.Transition.Pose ?? (State.LastMovedTick>=0
                ? Data.WalkingPoses[facing]+((State.LastMovedTick&8)!=0?1:0) : Data.StandingPoses[facing]);
            int lift=State.FieldFlight is {} transition ? transition.Transition.Offset+12 : family==1?8:12;
            string id=$"field/player/{family}/{map.ObjectGroup}/{pose}";
            if (!PcFieldFlightArtwork.Available(Data,id))
                id=$"field/player/0/{Data.Map(Data.InitialSpawn.Map).ObjectGroup}/{Data.StandingPoses[facing]}";
            PcModMap.Sprite(Content,layer,width,height,id,State.X-left,State.Y-top-lift,facing==3);
        }
    }
}
