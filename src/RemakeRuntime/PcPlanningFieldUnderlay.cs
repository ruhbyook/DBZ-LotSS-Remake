using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

// The battle backdrop upload replaces only its prefix. Its transparent card
// edges still expose the field's circular tile layer, decoded with the newly
// loaded battle graphics. Own that composition from typed map/camera artwork.
public sealed class PcPlanningFieldUnderlayData
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public ushort? GuardTransformationTile {get;set;}
    public Dictionary<int,ushort[]> AtlasWords {get;set;}=[];
    public byte[][] FieldGraphics {get;set;}=[];
    public byte[][] BattleGraphics {get;set;}=[];
    public int[] MapPrefixBytes {get;set;}=[];
    internal void Validate(PcGameData data)
    {
        if(AtlasWords.Count!=data.Maps.Count||data.Maps.Any(map=>!AtlasWords.TryGetValue(map.Id,out var words)||words.Length==0||map.Tiles.Any(i=>(uint)i>=words.Length))||
            FieldGraphics is not{Length:2}||FieldGraphics.Any(p=>p.Length!=0x8000)||BattleGraphics is not{Length:2}||BattleGraphics.Any(p=>p.Length is<32 or>0x8000||p.Length%32!=0)||
            MapPrefixBytes is not{Length:7}||MapPrefixBytes.Any(n=>n<0||n>0x1000||n%2!=0))throw new InvalidDataException("Invalid retained planning field artwork.");
    }
    internal void Draw(PcSession game,int profile,ushort[] palette,Span<byte> picture)
    {
        if(game.State.Battle is null)return;
        var origin=game.State.Battle.PlanningFieldOrigin;
        var map=game.Data.Map(origin?.Map??game.State.Map);var camera=PcFieldRenderer.Camera(game);
        var tileX=(origin?.CameraX??camera.X)/8;var tileY=(origin?.CameraY??camera.Y)/8;
        var words=AtlasWords[map.Id];var field=FieldGraphics[map.Interior?1:0];var overlay=BattleGraphics[profile==6?1:0];
        byte Graphic(int at)=>at<overlay.Length?overlay[at]:field[at];
        for(var y=0;y<239;y++)for(var x=0;x<256;x++)
        {
            var sy=y+1;var row=sy/8;var column=x/8;if((row*32+column)*2<MapPrefixBytes[profile])continue;
            var wx=(tileX+((column-tileX)&63))*8;var wy=(tileY+((row-tileY)&31))*8;
            var word=origin?.FillTile??game.PlanningRetainedFillTile??((uint)wx<map.Width&&(uint)wy<map.Height?words[map.Tiles[wy/8*(map.Width/8)+wx/8]]:(ushort)0);
            var ry=(sy&7)^((word&0x8000)!=0?7:0);var bit=(x&7)^((word&0x4000)!=0?0:7);var at=(word&1023)*32+ry*2;
            var colour=(Graphic(at)>>bit&1)|(Graphic(at+1)>>bit&1)<<1|(Graphic(at+16)>>bit&1)<<2|(Graphic(at+17)>>bit&1)<<3;
            var rgb=palette[colour==0?0:((word>>10)&7)*16+colour];var dest=(y*256+x)*4;
            for(var c=0;c<3;c++){var v=rgb>>(c*5)&31;picture[dest+c]=(byte)(v<<3|v>>2);}picture[dest+3]=255;
        }
    }
}
public sealed record PcPlanningFieldOrigin(int Map,int CameraX,int CameraY)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public ushort? FillTile {get;init;}
}
public sealed partial class PcBattleState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcPlanningFieldOrigin? PlanningFieldOrigin {get;set;}
}
public sealed partial class PcSession
{
    internal ushort? PlanningRetainedFillTile=>State.Story?.Guards?.Phase==PcNamekGuardPhase.Runner?Data.BattleUi?.PlanningBackgrounds?.RetainedField?.GuardTransformationTile:null;
    private static void ValidatePlanningFieldOrigin(PcGameData data,PcSave save)
    {
        if(save.Battle?.PlanningFieldOrigin is not{} p)return;
        var map=data.Maps.SingleOrDefault(m=>m.Id==p.Map);
        if(map is null||data.BattleUi?.PlanningBackgrounds?.RetainedField is null||p.CameraX<0||p.CameraX>Math.Max(0,map.Width-256)||p.CameraY<0||p.CameraY>Math.Max(0,map.Height-256))throw new InvalidDataException("Invalid retained planning field origin.");
    }
}
