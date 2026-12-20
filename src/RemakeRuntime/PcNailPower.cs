using System.Text.Json;
using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // The development translation edited actor34 from 42,000 to 952,000.
    // Read old records through a bounded converter so stored parties and story
    // continuations receive the same correction as the active party.
    private static PcSave ReadSaveWithNailPower(PcContent content,string json)
    {
        if(content.Data.Actors.FirstOrDefault(a=>a.Id==34)?.Bp!=42000||content.Data.Guru.Nail?.Bp!=42000)
            return JsonSerializer.Deserialize<PcSave>(json)??throw new InvalidDataException("Missing PC save.");
        var repair=new NailPowerSaveConverter(content.Data);
        var options=new JsonSerializerOptions();options.Converters.Add(repair);
        var state=JsonSerializer.Deserialize<PcSave>(json,options)??throw new InvalidDataException("Missing PC save.");
        // A BP-card count-up may be saved between the two known endpoints.
        // Resume at the same tick using corrected endpoints, not an old-sized
        // intermediate number. Normal validation still checks the entire state.
        if(state.BattleRecovery is{Item:5 or 6,Before:{} before,Goals:{} goals} n&&(uint)n.Target<before.Length&&
            (uint)n.Target<goals.Length&&repair.Repaired.Contains(before[n.Target])&&
            repair.Repaired.Contains(goals[n.Target])&&n.RestoreTicks is >=0 and <=65536&&
            state.Party is{} party&&(uint)n.Target<party.Count&&party[n.Target] is{} p)
        {
            var oldGoal=n.Item==5?1190000L:1428000L;
            var oldSteps=(int)((oldGoal-952000+PcPowerItemCount.Increment(oldGoal)-1)/PcPowerItemCount.Increment(oldGoal));
            if(n.Phase==PcBattleRecoveryPhase.Wait?n.RestoreTicks!=oldSteps:n.RestoreTicks>=oldSteps)
                throw new InvalidDataException("Invalid legacy Nail count clock.");
            var oldPower=952000L;for(var i=0;i<n.RestoreTicks;i++)oldPower=PcPowerItemCount.Step(oldPower,oldGoal);
            if(!repair.OriginalBp.TryGetValue(p,out var retained)||retained!=oldPower)
                throw new InvalidDataException("Invalid legacy Nail count value.");
            if(n.Phase==PcBattleRecoveryPhase.Wait)
            {
                var goal=n.Goals[n.Target].Bp;var start=n.Before[n.Target].Bp;
                n.RestoreTicks=(int)((goal-start+PcPowerItemCount.Increment(goal)-1)/PcPowerItemCount.Increment(goal));
            }
            var expected=RecoveryExpectedParty(n,content.Data)[n.Target];
            p.Bp=expected.Bp;p.BattlePowerBackup=expected.BattlePowerBackup;
        }
        if(content.Data.StockPowerLegacyContentIdentities.Contains(state.Content)||state.PendingStockPowerRepair)
        {
            if(PcStockBattlePower.Deferred(state))
            {
                state.PendingStockPowerRepair=true;
                if(content.Data.StockPowerLegacyContentIdentities.Contains(state.Content)&&state.BattleRecovery is{Item:0 or 8 or 14} legacy)
                    for(var i=0;i<legacy.Before.Length&&i<legacy.Goals.Length;i++)
                        if((legacy.Before[i].RosterIdentity??legacy.Before[i].Curve)==1&&legacy.Before[i].Level==47&&legacy.Goals[i].Level==48&&legacy.Goals[i].Bp==((legacy.Before[i].Bp+2758250)&0xFFFFFF))legacy.LegacyGohanGrowthReward=true;
            }
            else {foreach(var candidate in repair.StockCandidates)PcStockBattlePower.Repair(candidate,content.Data);state.PendingStockPowerRepair=false;}
        }
        return state;
    }
    private sealed class NailPowerSaveConverter(PcGameData data):JsonConverter<PcFighter>
    {
        internal HashSet<PcFighter> Repaired {get;}=[];
        internal List<PcFighter> StockCandidates {get;}=[];
        internal Dictionary<PcFighter,long> OriginalBp {get;}=[];
        public override PcFighter Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
        {
            var p=JsonSerializer.Deserialize<PcFighter>(ref reader)??throw new InvalidDataException("Missing fighter.");
            PcGinyuBossPower.Repair(p,data);StockCandidates.Add(p);
            if(p.Id!=34||p.Curve!=8||p.BodyChangeOrigin is not null||p.Level!=25||
                p.MaxHp!=375||p.MaxKi!=100||p.Experience!=65150||p.BattlePowerBackup is not(null or 952000))return p;
            OriginalBp[p]=p.Bp;
            var old=p.PowerCard switch{null=>952000,5=>1190000,6=>1428000,_=>-1};
            if(p.Bp!=old)return p;
            p.Bp=p.PowerCard switch{5=>52500,6=>63000,_=>42000};
            if(p.BattlePowerBackup==952000)p.BattlePowerBackup=42000;
            Repaired.Add(p);return p;
        }
        public override void Write(Utf8JsonWriter writer,PcFighter value,JsonSerializerOptions options)=>throw new NotSupportedException();
    }
}
