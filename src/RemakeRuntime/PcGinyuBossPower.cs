namespace DbzLotss.RemakeRuntime;

internal static class PcGinyuBossPower
{
    // Exact edited boss bases from the development reference. Preserve borrowed
    // bodies,player copies,custom BP and already-resolved combat history.
    internal static void Repair(PcFighter p,PcGameData data)
    {
        if(p.Curve is not null||p.BodyChangeOrigin is{} origin&&origin!=p.Id||p.CopyOrigin is not null||p.PowerCard is not null)return;
        var pair=p.Id switch{37=>(15500L,13500L),40=>(85000L,65000L),43=>(92500L,62500L),46=>(74000L,64000L),49=>(150000L,120000L),_=>(0L,0L)};
        if(pair.Item1==0||data.Actor(p.Id).Bp!=pair.Item2)return;
        if(p.Bp==pair.Item1)p.Bp=pair.Item2;
        if(p.BattlePowerBackup==pair.Item1)p.BattlePowerBackup=pair.Item2;
    }
}
