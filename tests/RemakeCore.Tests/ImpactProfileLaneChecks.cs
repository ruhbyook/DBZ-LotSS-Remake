using DbzLotss.RemakeCore.Content.Effects;

// Source05:DE55..DE62 calls DBF3 when a profile selects tier20; replacing only
// lane1541 leaves enemy projectiles reading fighter tiles from OBJ bank0.
internal static class ImpactProfileLaneChecks
{
    public static int Run()
    {
        int checks=0;
        void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);checks++;}
        foreach(byte opcode in new byte[]{0x27,0x34})
        foreach(byte profile in new byte[]{0xE0,0xE2})
        foreach(byte side in new byte[]{0,1})
        foreach(byte inputLane in new byte[]{2,0x82})
        {
            var memory=new EffectVmMemory();memory.WriteByte(0x14C2,side);
            memory.WriteByte((side==0?0x1400:0x1440)+0x20,8);
            memory.WriteWord(4,profile|(inputLane<<8));
            memory.WriteByte(0x155E,0xC3);memory.WriteByte(0x1559,0x67);memory.WriteByte(0x155F,0x89);
            memory.WriteByte(0x1566,0xA5);memory.WriteByte(0x1561,0xB6);memory.WriteByte(0x1567,0xC7);
            var state=new EffectVmControlState(memory){CurrentActorSlotPointer=side==0?0x1400:0x1440,SideLaneSetupGroupOffset=8,
                ImpactGraphicsLoader=_=>{},ImpactGraphicsSizeLookup=_=>32};
            _=EffectVmImpactCommandExecutor.Execute(new[]{opcode,profile,inputLane},0,state);
            Check(state.ImpactTier1540==0x20&&state.ImpactLane1541==0x10,"profile retains source forced tier/lane");
            Check(memory.ReadWord(4)==0x1020,"forced source normalized DP04/05");
            Check(state.SideLaneSetupGroupOffset==0,"forced source setup chooses root group");
            Check(memory.ReadByte(0x155E)==side&&memory.ReadByte(0x1559)==0&&memory.ReadByte(0x155F)==0,"source root bank/delay/substate reset for either side");
            Check(memory.ReadByte(0x1566)==0xA5&&memory.ReadByte(0x1561)==0xB6&&memory.ReadByte(0x1567)==0xC7,"unselected secondary group preserved");
        }
        // Ordinary profile/literal tiers keep their prior root flags and scratch.
        foreach(byte low in new byte[]{0xE1,0x20})
        {
            var memory=new EffectVmMemory();memory.WriteByte(0x14C2,1);memory.WriteByte(0x1460,8);memory.WriteByte(0x155E,0xA5);
            memory.WriteByte(0x1559,0x67);memory.WriteByte(0x155F,0x89);memory.WriteWord(4,low|0x200);
            var state=new EffectVmControlState(memory){CurrentActorSlotPointer=0x1440,ImpactGraphicsLoader=_=>{},ImpactGraphicsSizeLookup=_=>32};
            _=EffectVmImpactCommandExecutor.Execute(new byte[]{0x27,low,2},0,state);
            Check(state.ImpactLane1541==2&&memory.ReadWord(4)==(low|0x200),"ordinary tier does not force side-lane setup");
            Check(memory.ReadByte(0x155E)==0xA5&&memory.ReadByte(0x1559)==0x67&&memory.ReadByte(0x155F)==0x89,"ordinary root remains unchanged");
        }
        return checks;
    }
}
