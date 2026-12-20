namespace DbzLotss.RemakeRuntime;

public enum PcRadarPhase { Load,Upload,Prepare,Active,Zoom,Reproject }
public sealed class PcRadarState
{
    public PcRadarPhase Phase { get; set; }
    public int Slot { get; set; }
    public byte Attributes { get; set; }
    public int InventoryCount { get; set; }
    public int Map { get; set; }
    public int? Room { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int CenterX { get; set; }
    public int CenterY { get; set; }
    public PcRadarPoint[] Points { get; set; }=[];
    public int Zoom { get; set; }
    public bool Drawn { get; set; }
    public bool AlternateFace { get; set; }
    public bool DrawMarkers { get; set; }
    public long LastDrawTick { get; set; }
}
public sealed partial class PcSession
{
    public bool RadarActive=>State.Radar is not null;
    public bool RadarNeedsInput=>State.Radar?.Phase==PcRadarPhase.Active;
    private PcRadarResolution? RadarResolution()=>PcRadarRules.Resolve(Data.Radar!,State.Map,State.RoomDoor is{} door?Data.Rooms.Single(r=>r.Door==door).ExteriorMap:null,State.X,State.Y,State.RadarOrigin,RadarOwned(),QuestFlag(26),QuestFlag(30),QuestFlag(153));
    private int RadarOwned()=>State.Inventory.Where(i=>i.Id is >=33 and <=39).Aggregate(0,(mask,i)=>mask|1<<(i.Id-33));
    public bool CanUseRadar(int slot)=>CanOpenFieldItems&&(uint)slot<State.Inventory.Count&&State.Inventory[slot].Id==23&&RadarResolution() is not null;
    private void BeginRadar(int slot)
    {
        if(!CanUseRadar(slot))throw new InvalidOperationException("The Radar needs a retained field position.");
        var resolution=RadarResolution()!;State.RadarOrigin=resolution.Origin;
        State.Radar=new(){Slot=slot,Attributes=State.Inventory[slot].Attributes,InventoryCount=State.Inventory.Count,Map=State.Map,Room=State.RoomDoor,X=State.X,Y=State.Y,CenterX=resolution.CenterX,CenterY=resolution.CenterY,Points=resolution.Points};
    }
    public void TickRadar(bool zoomPressed=false,bool closePressed=false,bool confirmHeld=false)
    {
        var n=State.Radar??throw new InvalidOperationException("No Dragon Radar is open.");State.Ticks++;
        switch(n.Phase)
        {
            case PcRadarPhase.Load:n.Phase=PcRadarPhase.Upload;return;
            case PcRadarPhase.Upload:n.Phase=PcRadarPhase.Prepare;return;
            case PcRadarPhase.Prepare:n.Phase=PcRadarPhase.Active;return;
            case PcRadarPhase.Active:
                if(closePressed)
                {
                    if(State.Inventory.Count!=n.InventoryCount||(uint)n.Slot>=State.Inventory.Count||State.Inventory[n.Slot]!=new PcInventoryItem(23,n.Attributes))throw new InvalidOperationException("The selected Radar card changed.");
                    // The Radar is reusable; closing only releases its field owner.
                    State.Radar=null;return;
                }
                n.Drawn=true;n.AlternateFace=confirmHeld||zoomPressed;n.DrawMarkers=true;n.LastDrawTick=State.Ticks;if(zoomPressed)n.Phase=PcRadarPhase.Zoom;return;
            case PcRadarPhase.Zoom:
                n.Zoom=(n.Zoom+1)&3;n.AlternateFace=true;n.DrawMarkers=false;n.LastDrawTick=State.Ticks;n.Phase=PcRadarPhase.Reproject;return;
            case PcRadarPhase.Reproject:n.AlternateFace=true;n.DrawMarkers=false;n.LastDrawTick=State.Ticks;n.Phase=PcRadarPhase.Active;return;
            default:throw new InvalidDataException("Invalid Radar phase.");
        }
    }
    private void RememberRadarOrigin()=>State.RadarOrigin=new(){X=State.X,Y=State.Y};
    private void RememberRadarWarpOrigin(int destination)
    {
        // 00:9251..9295 preserves scratch in cave08/0F,crank20..2F and
        // the first X-page of0D/1B. Ordinary interior exits always store.
        if(PcRadarRules.RemembersTransition(destination,State.RoomDoor is not null,State.X))RememberRadarOrigin();
    }
    private static void ValidateRadar(PcGameData data,PcSave state)
    {
        if(state.RadarOrigin is{} origin&&(origin.X is <0 or >65535||origin.Y is <0 or >65535))throw new InvalidDataException("Invalid Radar field history.");
        if(state.Radar is not{} n)return;
        if(!Enum.IsDefined(n.Phase)||state.Phase!=PcPhase.Field||state.Story is not null||state.Battle is not null||state.Dialogue is not null||state.PendingFieldScript is not null||state.CardUtility is not null||n.Map!=state.Map||n.Room!=state.RoomDoor||n.X!=state.X||n.Y!=state.Y||n.InventoryCount!=state.Inventory.Count||(uint)n.Slot>=state.Inventory.Count||state.Inventory[n.Slot]!=new PcInventoryItem(23,n.Attributes)||n.Zoom is <0 or >3||n.Points is null||n.Points.Length>7||n.Points.Any(p=>p is null)||n.LastDrawTick<0||n.LastDrawTick>state.Ticks)throw new InvalidDataException("Invalid Radar ownership.");
        var owned=state.Inventory.Where(i=>i.Id is >=33 and <=39).Aggregate(0,(mask,i)=>mask|1<<(i.Id-33));
        var goal=PcRadarRules.Resolve(data.Radar!,state.Map,state.RoomDoor is{} door?data.Rooms.Single(r=>r.Door==door).ExteriorMap:null,state.X,state.Y,state.RadarOrigin,owned,state.StoryFlags.Contains("quest:26"),state.StoryFlags.Contains("quest:30"),state.StoryFlags.Contains("quest:153"));
        if(goal is null||goal.CenterX!=n.CenterX||goal.CenterY!=n.CenterY||!goal.Points.SequenceEqual(n.Points)||n.Phase is PcRadarPhase.Load or PcRadarPhase.Upload or PcRadarPhase.Prepare&&(n.Zoom!=0||n.Drawn||n.DrawMarkers||n.AlternateFace||n.LastDrawTick!=0)||!n.Drawn&&(n.Zoom!=0||n.DrawMarkers||n.AlternateFace||n.LastDrawTick!=0||n.Phase is PcRadarPhase.Zoom or PcRadarPhase.Reproject)||n.DrawMarkers&&!n.Drawn||n.Phase==PcRadarPhase.Reproject&&(!n.Drawn||n.DrawMarkers||!n.AlternateFace))throw new InvalidDataException("Radar view differs from retained field data.");
    }
}
public static class PcRadarRenderer
{
    public static void Overlay(PcSession game,byte[] pixels,int width,int height)
    {
        if(game.State.Radar is not{Drawn:true} n)return;var data=game.Data.Radar!;
        void Blit(string id,int x,int y)
        {var image=game.Content.Image(id);var rgba=game.Content.Pixels(id);for(var row=0;row<image.Height;row++)for(var col=0;col<image.Width;col++){var xx=x+col;var yy=y+row;if((uint)xx>=width||(uint)yy>=height)continue;var source=(row*image.Width+col)*4;if(rgba[source+3]!=0)rgba.AsSpan(source,4).CopyTo(pixels.AsSpan((yy*width+xx)*4,4));}}
        Blit(data.Faces[n.Zoom*2+(n.AlternateFace?1:0)],0,0);
        if(!n.DrawMarkers)return;
        if((n.LastDrawTick&8)==0)foreach(var point in PcRadarRules.Project(data,n.Points,n.CenterX,n.CenterY,n.Zoom).AsEnumerable().Reverse())Blit(data.Signals[n.Zoom],point.X-4,point.Y-4);
        Blit(data.Centers[n.Zoom],124,124);
    }
}
