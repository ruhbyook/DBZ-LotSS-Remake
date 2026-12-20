using System.Security.Cryptography;
namespace DbzLotss.RemakeRuntime;
public sealed class PcEarthReadinessArtwork
{
    public Dictionary<string,PcFieldFlightImage> Images {get;set;}=[];
    public static readonly int[] Poses=[6,2,6,0];
    internal static void Validate(PcEarthReadinessArtwork? art)
    {
        if(art is null)return;
        if(art.Images is null||art.Images.Count!=8)throw new InvalidDataException("Incomplete Earth reinforcement poses.");
        for(var type=20;type<=23;type++)for(var step=0;step<2;step++)
        {
            var id=$"field/earth-ready/{type}/{Poses[type-20]+step}";
            if(!art.Images.TryGetValue(id,out var entry)||entry is null||entry.Image is not{} im||im.Id!=id||im.Width is <1 or >64||im.Height is <1 or >64||
                im.OriginX is <-64 or >64||im.OriginY is <-64 or >64||entry.Pixels is null||entry.Pixels.Length!=im.Width*im.Height*4||
                im.Priority is null||im.Priority.Length!=im.Width*im.Height||im.Priority.Any(p=>p>12)||im.Sha256!=Convert.ToHexString(SHA256.HashData(entry.Pixels)))
                throw new InvalidDataException("Invalid Earth reinforcement pose.");
        }
    }
}
public sealed partial class PcSession
{
    private PcNpcPlacement EarthReadinessNpc(PcNpcPlacement npc)
    {
        if(State.Map!=5||State.RoomDoor is not null||!QuestFlag(35)||npc.Id is <104 or >107||Data.EarthReadinessArtwork is null)return npc;
        var pose=PcEarthReadinessArtwork.Poses[npc.Type-20]+((State.Ticks&8)!=0?1:0);
        return npc with{Image=$"field/earth-ready/{npc.Type}/{pose}"};
    }
}
