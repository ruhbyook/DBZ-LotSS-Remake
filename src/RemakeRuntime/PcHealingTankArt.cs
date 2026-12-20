namespace DbzLotss.RemakeRuntime;

// Resolved PC textures, not original map-object records or sprite instructions.
public sealed class PcHealingTankArt
{
    public string[][] Images {get;set;}=[];
    public static void Validate(PcGameData data)
    {
        if(data.HealingTankArt is not{} art)return; // Existing asset packs remain readable.
        if(art.Images.Length!=3||art.Images.Any(row=>row is null||row.Length!=2||row.Any(id=>!data.Images.Any(i=>i.Id==id&&i.Width is >0 and <=128&&i.Height is >0 and <=128&&i.Priority is not null))))
            throw new InvalidDataException("Incomplete healing tank artwork.");
    }
}
