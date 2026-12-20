using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle.Damage;
internal static class PcSkillHighDamageChecks
{
    internal static string Run(PcContent content,byte[] rom)
    {
        var bank=content.Data.BattleArtwork!.Skills!;var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var checkedClips=0;
        var owners=PcSkillTestContexts.SourceTracks(bank).Where(t=>t.Flags==0&&!t.Air&&t.Result==4).DistinctBy(t=>(t.Actor,t.Action,t.Enemy,t.Context)).ToArray();
        if(owners.Length==0)throw new InvalidOperationException("Missing ordinary high-damage owners.");
        foreach(var t in owners)foreach(var sample in new (int Hits,int Damage)[]{(7,65536),(255,0xFFFFFF)})
        {
            var expected=bank.Clips[t.Clip].Motion;var recipient=PcSkillTestContexts.Recipient(t);var favorite=PcSkillTestContexts.Favorite(t);
            var actual=PcPhysicalMotionReference.Build(source,t.Action+31,t.Air,t.Enemy,t.Result,t.Flags,graphics:graphics,skill:true,playerIdentity:t.Enemy?recipient:t.Actor,enemyIdentity:t.Enemy?t.Actor:recipient,
                playerFavorite:t.Enemy?0:favorite,enemyFavorite:t.Enemy?favorite:0,resultOverride:new BattleResultState(sample.Hits,3,sample.Damage));
            if(!actual.Frames.SequenceEqual(expected.Frames)||!actual.Cues.SequenceEqual(expected.Cues))throw new InvalidOperationException($"24-bit ordinary damage changes source clock/cues:{t}/hits{sample.Hits}/damage{sample.Damage}");
            if(++checkedClips%128==0)Console.WriteLine($"Checked {checkedClips} ordinary24-bit damage/high-hit clocks.");
        }
        return $"Ordinary24-bit damage:{checkedClips} full geometry/camera/pose/cue invariants across{owners.Length} strong side/affinity/recipient owners;65536 and16777215 damage,7 and255 hits. Complements separate default-outcome source raster qualification;no high-damage raster or campaign claim. No CPU/window/audio device/player writes.";
    }
}
