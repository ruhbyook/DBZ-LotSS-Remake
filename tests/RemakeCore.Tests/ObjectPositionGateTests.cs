using DbzLotss.RemakeCore.Content.Effects;
internal static class ObjectPositionGateTests
{
    internal static void Run()
    {
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        Check(EffectCommandDecoder.Decode(new byte[]{0x72,0,20}).EncodedLength==3,"IDA command72 consumes slot and threshold");
        foreach(var actor in new[]{0x1400,0x1440})foreach(var slot in new[]{0,16})foreach(var phase in new[]{0,2})
        foreach(var position in new[]{0,1,65535})foreach(var timer in new[]{0,254,255})foreach(var threshold in new[]{0,1,3,255})
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(4,199);m.WriteWord(0x4F,phase);m.WriteWord(0x150B+slot,position);
            m.WriteWord(0x150D+slot,0x3456);m.WriteByte(actor+0x2B,timer);m.WriteByte((actor^0x40)+0x2B,113);
            var expected=m.Bytes.ToArray();var next=(timer+1)&255;var complete=next>=threshold;var pos=(position+(phase==0?-2:2))&65535;
            expected[4]=(byte)threshold;expected[0x150B+slot]=(byte)pos;expected[0x150C+slot]=(byte)(pos>>8);expected[actor+0x2B]=(byte)(complete?0:next);
            var state=new EffectVmControlState(m){CurrentActorSlotPointer=actor};
            var result=EffectVmObjectSlotCommandExecutor.Execute(new byte[]{0x72,(byte)slot,(byte)threshold},0,state);
            Check(m.Bytes.Span.SequenceEqual(expected),"IDA72 preserves all memory except signed position,threshold scratch and byte actor timer");
            Check(result.EncodedLength==3&&result.NextCursor==(complete?3:0)&&!result.ContinuesSameTick,"IDA72 waits or advances after byte carry comparison,including timer wrap");
        }
    }
}
