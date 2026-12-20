using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcJumpTrainingContinuationChecks
{
    internal static object Run(PcContent content,byte[] rom)
    {
        var source=new OriginalEffectData(rom);
        foreach(var pin in new[]{(0x058B22,"ADD6013016"),(0x05BC1D,"A5B7C920B037")})
        {
            var expected=Convert.FromHexString(pin.Item2);
            if(!expected.Select((b,i)=>source.ReadByte(pin.Item1+i)==b).All(x=>x))throw new InvalidDataException("Training continuation source guard changed.");
        }
        var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=7;g.State.X=128;g.State.Y=95;g.State.Facing=1;
        var actor=PcFighter.Create(content.Data,0,0,40);actor.Hp=actor.MaxHp=60000;actor.Bp=100;actor.BattleRage=0;
        g.State.Party=[actor];g.State.StoredParty=[PcFighter.Create(content.Data,9,1,9),PcFighter.Create(content.Data,1,2,8)];g.State.StoryFlags.Add("chapter:king-kai");
        g.Talk();for(var i=0;g.State.Dialogue is not null;i++){if(i>=25)throw new InvalidOperationException("Bounded Jump dialogue did not finish.");g.AdvanceDialogue();}
        if(!g.InKingKaiTraining)throw new InvalidOperationException("Expected public Jump menu.");g.ChooseKingKaiCommand(0);
        var before=new{Attack=g.State.AttackRandom,Defense=g.State.DefenseRandom,Hp=actor.Hp,EnemyHp=g.State.Battle!.Enemies[0].Hp,Hand=g.State.Hand.ToArray()};
        g.CommitKingKaiCard(0);var b=g.State.Battle!;
        var extra=b.Events.Where(e=>e.Kind is PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack or PcBattleEventKind.Pursuit).ToArray();
        var saved=g.Save();var canonical=PcSession.Restore(content,saved).Save()==saved;
        return new{Passed=extra.Length==0&&canonical,SourceSpecialTrainingNoContinuations=true,ExtraEvents=extra,Events=b.Events.ToArray(),Before=before,
            After=new{Attack=g.State.AttackRandom,Defense=g.State.DefenseRandom,Hp=g.State.Party[0].Hp,EnemyHp=b.Enemies[0].Hp,Phase=g.State.Phase.ToString()},Canonical=canonical,
            OriginalCpuExecuted=false,Scope="One assisted public King Kai Jump round; records the former extra-hit behavior and resulting HP/RNG without using a campaign or external training session."};
    }
}
