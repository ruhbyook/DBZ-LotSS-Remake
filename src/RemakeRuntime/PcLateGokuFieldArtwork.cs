using System.Security.Cryptography;
namespace DbzLotss.RemakeRuntime;

// Header19 returns with field object group16hex. Keep this small sprite set
// separate from the global battle image catalogue and its stable indices.
public sealed class PcLateGokuFieldArtwork
{
    public Dictionary<string,PcFieldFlightImage> Images {get;set;}=[];
    public static bool Active(PcSession g)=>g.Data.LateGoku?.FieldArtwork is not null&&
        g.State.Map==24&&g.State.RoomDoor is null&&g.State.WorldPlayerGroup==0&&
        (g.State.LateFriezaField is not null||g.State.Story?.ThirdFrieza?.Phase==PcThirdFriezaPhase.ArrivalCaption);
    public static string[] Required(PcGameData data)=>data.Map(24).Objects.Select(o=>$"field/object/0/22/{o.Type}")
        .Concat(data.Map(24).Npcs.SelectMany(n=>new[]{$"field/npc/0/22/{n.Type}/0",$"field/npc/0/22/{n.Type}/1"}))
        .Concat(PcNormalNamekFieldArtwork.PlayerPoses(data,0).Select(p=>$"field/player/0/22/{p}")).Distinct().Order().ToArray();
    internal void Validate(PcGameData data)
    {
        if(Images is null||!Images.Keys.Order().SequenceEqual(Required(data)))throw new InvalidDataException("Incomplete late Goku field sprites.");
        foreach(var (id,entry) in Images)
        {
            if(entry is null||entry.Image is null||entry.Pixels is null)throw new InvalidDataException("Missing late Goku field sprite "+id);
            var image=entry.Image;
            if(image.Id!=id||image.Width is<1 or>256||image.Height is<1 or>256||
                image.OriginX is< -8192 or>8192||image.OriginY is< -8192 or>8192||
                entry.Pixels.Length!=image.Width*image.Height*4||image.Priority is null||image.Priority.Length!=image.Width*image.Height||
                image.Priority.Any(p=>p>12)||image.Sha256!=Convert.ToHexString(SHA256.HashData(entry.Pixels)))
                throw new InvalidDataException("Invalid late Goku field sprite "+id);
        }
    }
}
