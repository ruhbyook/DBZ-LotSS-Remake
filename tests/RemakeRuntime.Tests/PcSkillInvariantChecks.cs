using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcSkillInvariantChecks
{
    internal static string Run(PcContent content,byte[] rom)
    {
        var bank=content.Data.BattleArtwork!.Skills!;var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var checks=0;
        foreach(var t in PcSkillTestContexts.SourceTracks(bank).Where(t=>t.Flags==0&&!t.Air).DistinctBy(t=>(t.Actor,t.Action,t.Enemy,t.Result,t.Context)))
        {
            Console.WriteLine("Hit/damage invariant: "+t);
            var expected=bank.Clips[t.Clip].Motion;var actual=PcPhysicalMotionReference.Build(source,t.Action+31,t.Air,t.Enemy,t.Result,t.Flags,graphics:graphics,skill:true,playerIdentity:t.Enemy?PcSkillTestContexts.Recipient(t):t.Actor,enemyIdentity:t.Enemy?t.Actor:PcSkillTestContexts.Recipient(t),playerFavorite:t.Enemy?0:PcSkillTestContexts.Favorite(t),enemyFavorite:t.Enemy?PcSkillTestContexts.Favorite(t):0,resultOverride:new BattleResultState(t.Result==0?0:7,t.Result==0?0:t.Result-1,59999));
            if(!actual.Frames.SequenceEqual(expected.Frames)||!actual.Cues.SequenceEqual(expected.Cues))throw new InvalidOperationException("Hit/damage clock depends on result: "+t);checks++;
        }
        foreach(var t in PcSkillTestContexts.SourceTracks(bank).Where(t=>t.Flags==0&&!t.Air&&t.Result is 0 or 4).DistinctBy(t=>(t.Actor,t.Action,t.Enemy,t.Result,t.Context)))
        foreach(var recipient in new[]{0,1,2,9,14,15,21,40,46,50,57}.Where(id=>PcSkillTestContexts.Matches(content.Data.BattleArtwork!,t,id)))
        {
            Console.WriteLine("Recipient invariant: "+t+" / "+recipient);
            var expected=bank.Clips[t.Clip].Motion;var actual=PcPhysicalMotionReference.Build(source,t.Action+31,t.Air,t.Enemy,t.Result,t.Flags,graphics:graphics,skill:true,playerIdentity:t.Enemy?recipient:t.Actor,enemyIdentity:t.Enemy?t.Actor:recipient,playerFavorite:t.Enemy?0:PcSkillTestContexts.Favorite(t),enemyFavorite:t.Enemy?PcSkillTestContexts.Favorite(t):0);
            if(!actual.Frames.SequenceEqual(expected.Frames)||!actual.Cues.SequenceEqual(expected.Cues))throw new InvalidOperationException("Recipient clock differs: "+t+" / "+recipient);checks++;
        }
        return $"Native skill invariants: {checks} hit/damage and recipient clock/cue comparisons; no rendering/window/audio device or player writes.";
    }
}
