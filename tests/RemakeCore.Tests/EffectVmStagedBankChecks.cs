using DbzLotss.RemakeCore.Content.Effects;

internal static class EffectVmStagedBankChecks
{
    internal static void Run()
    {
        // Split attacks borrow the primary OBJ bank for all four copies.
        // Command58 must restore the whole STX words before drawing the enemy.
        foreach(var attached in new[]{false,true})
        {
            var memory=attached?new EffectVmMemory(new byte[0x20000]):null;
            var state=new EffectVmControlState(memory)
            {
                PrimaryLaneInitState1401=11, SecondaryLaneInitState1441=7,
                PrimaryDisplayLane1423=1, SecondaryDisplayLane1463=0,
                PrimaryDisplayLane1432=255, SecondaryDisplayLane1472=255,
                StagedDisplay1480State20=11, StagedDisplay14A0State20=11
            };
            memory?.WriteByte(0x1433,0x6A);memory?.WriteByte(0x1473,0x35);
            EffectVmImpactCommandExecutor.Execute(new byte[]{0x58},0,state);
            if(state.PrimaryDisplayLane1422!=2||state.PrimaryDisplayLane1423!=0||
               state.SecondaryDisplayLane1462!=0x45||state.SecondaryDisplayLane1463!=1)
                throw new Exception("Command58 failed to restore both actor OBJ banks.");
            if(state.PrimaryDisplayLane1432!=2||state.SecondaryDisplayLane1472!=0x45||
               state.StagedDisplay1480State20!=128||state.StagedDisplay14A0State20!=128)
                throw new Exception("Command58 failed to retire clones and restore orientations.");
            if(memory is not null&&(memory.ReadByte(0x1433)!=0x6A||memory.ReadByte(0x1473)!=0x35))
                throw new Exception("Command58 extended its byte-sized orientation backup writes.");
        }
    }
}
