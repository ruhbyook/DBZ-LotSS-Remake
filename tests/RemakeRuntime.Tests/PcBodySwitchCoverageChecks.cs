using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
internal static class PcBodySwitchCoverageChecks
{
    internal static string Run(PcContent content,byte[] rom)
    {
        var source=new OriginalEffectData(rom);var bank=content.Data.BattleArtwork!.Skills!;var expected=0;
        var pool=Enumerable.Range(0,8).Select(i=>(int)source.ReadByte(0x008AE5+i)).Concat(content.Data.Guru.PoweredIdentities.Select(i=>(int)i)).Concat(new[]{16,17,49,57,58,74,77,79,80}).Distinct().Order().ToArray();
        foreach(var player in pool)foreach(var enemy in player==49?new[]{false,true}:new[]{true})
        foreach(var opponent in enemy?new[]{49,98}:new[]{49})foreach(var air in new[]{false,true})foreach(var flags in content.Data.BattleArtwork.MapFlags.Distinct())
        foreach(var state in new[]{0,1,128})foreach(var result in state==0?new[]{0,1,2}:state==1?new[]{3,4}:new[]{0})foreach(var pf in new[]{0,6})foreach(var ef in new[]{0,6})
        {
            var context=PcBodySwitchVisualContext.Create(state,pf,ef);var found=bank.Find(enemy?opponent:player,46,enemy,air,flags,result,context,5,enemy?player:opponent);
            if(found is null)throw new InvalidOperationException($"Missing declared Body Switch owner:{player}/{opponent}/side{enemy}/air{air}/flags{flags}/state{state}/result{result}/affinity{pf}/{ef}");expected++;
        }
        if(bank.Tracks.Count(t=>t.Scene==5)!=expected)throw new InvalidOperationException("Unexpected/incomplete Body Switch owner set.");
        return $"Complete declared Body Switch bank:{expected} exact owner keys/{pool.Length} party identities/both49 and98 initial casters/7 source map-flag variants/ground andair/all source prepass results/both affinity switches. No campaign coverage or arbitrary body-pair claim.";
    }
}
