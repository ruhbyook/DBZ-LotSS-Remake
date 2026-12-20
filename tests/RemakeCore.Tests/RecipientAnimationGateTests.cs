using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content.Effects;
internal static class RecipientAnimationGateTests
{
    public static void Run()
    {
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        foreach(var id in Enumerable.Range(0,256))foreach(var family in Enumerable.Range(0,33))foreach(var effect in new[]{0,0x21,0x29,0x55})foreach(var sourceFamily in new[]{0,0x18,0x19,0x1A,0x1B,255})
        {
            var state=new EffectVmControlState{TargetActorState20=id,TargetActorState34=family,CurrentEffectIdB7=effect,SourceActorState34=sourceFamily};
            var selected=EffectVmControlCommandExecutor.Execute(new byte[]{0x4B,8,6,6,6,6,6,6,6},0,state);
            // Follow the CMP zero flag through both branches into D230.
            var zero=effect==0x29;
            if(zero){zero=sourceFamily==0x19;if(!zero)zero=sourceFamily==0x1B;}
            var take=zero&&(CardBattlePower.GetOriginalCardAttribute((byte)id)&128)==0&&family is 0 or 1 or 4 or 10 or 26 or 27;
            Check(selected.NextCursor==(take?8:2),"IDA4B branch targets and normalized large-form gate");
        }
        foreach(var side in new[]{0,1})foreach(var slot in new[]{0x1400,0x1440})foreach(var ready in new[]{0,64,128,192})
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x14C2,side);m.WriteByte(0xB8,ready);m.WriteByte(0x1420,3);m.WriteByte(0x1460,54);m.WriteByte(0x14D8,99);
            var expected=m.Bytes.ToArray();expected[side==0?0x1420:0x1460]=128;expected[0x14D7]=128;expected[0xB8]=(byte)(ready|128);
            var state=new EffectVmControlState(m){CurrentActorSlotPointer=slot};var result=EffectVmControlCommandExecutor.Execute(new byte[]{0x49,6},0,state);
            Check(m.Bytes.Span.SequenceEqual(expected)&&result.NextCursor==1&&result.ContinuesSameTick,"IDA49 selects active display,retains all other memory and advances one byte");
        }
    }
}
