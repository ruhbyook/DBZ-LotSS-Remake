namespace DbzLotss.RemakeCore.Content.Effects;

public sealed class EffectBattleVisualSelector(IEffectGraphicsData data, EffectVmMemory memory, Action<byte, byte>? multiplication = null, Action<int, byte>? division = null)
{
    private int B(int a) => memory.ReadByte(a);
    private int W(int a) => memory.ReadWord(a);
    private void B(int a, int value) => memory.WriteByte(a, value);
    private void W(int a, int value) => memory.WriteWord(a, value);
    private void Long(int a, int value) { W(a,value); B(a+2,value>>16); }
    private int Active => (B(0x14C2)&1)==0 ? 0x1400 : 0x1440;
    private int Opposing => Active^0x40;
    private bool Special(int identity) => (data.ReadByte(0x0D8200+(identity&0x7F))&0x80)!=0;

    // 05:B00A uses the first persistent enemy's HP, not the selected working record.
    private int RelativeEnemyHealth()
    {
        var arithmetic=new EffectGraphicsArithmetic(memory, multiplication);
        Long(0x17EA,10); W(0x17ED,W(0xE03)); arithmetic.Multiply24By16();
        arithmetic.Write40(0x17EA,arithmetic.Read40(0x17EF));
        W(0x17EF,W(0xE0A)); W(0x17F1,0); B(0x17F3,0); arithmetic.Divide40();
        return B(0x17EA);
    }

    // B6F2's pure visual power read, including favorite-card truncation.
    private int EffectivePower(int actor)
    {
        var value = memory.ReadLong(actor + 7);
        if ((data.ReadByte(0x0D8200 + (B(actor + 1) & 127)) & 0x80) == 0 &&
            (B(actor + 0x16) == 7 || B(actor + 0x16) == B(actor + 0x1B)))
            value = (value + (value >> 2)) & 0xFFFFFF;
        Long(0x17FA, value);
        return value;
    }

    // 05:BA04 retains the original unusual ratio progression and every early overflow exit.
    private bool RatioOverride()
    {
        B(0x10,0);
        Long(7,EffectivePower(Active)); Long(0x17,EffectivePower(Opposing));
        Long(0xA,memory.ReadLong(7)); var threshold=memory.ReadLong(0x17)*2; Long(0x17,threshold); var bucket=0;
        if (threshold<=0xFFFFFF && memory.ReadLong(7)>=threshold)
        {
            threshold=(threshold*2)&0xFFFFFF; Long(0x17,threshold);
            threshold+=memory.ReadLong(0xA); Long(0x17,threshold);
            if (threshold<=0xFFFFFF)
            {
                bucket=1;
                if (memory.ReadLong(7)>=threshold)
                {
                    threshold*=2; Long(0x17,threshold);
                    if (threshold<=0xFFFFFF) { bucket=2; if (memory.ReadLong(7)>=threshold) bucket=3; }
                }
            }
        }
        W(0x11,bucket); if ((B(0x2F)&3)<bucket) B(0x10,1); return B(0x10)!=0;
    }

    private int SelectTableEffect()
    {
        var index=0x20+(B(0x2F)&3);
        if ((B(0x1E7)&2)==0)
        {
            var level=Math.Min((B(Active+2)-1)&255,47);
            division?.Invoke(0x4204,(byte)level); division?.Invoke(0x4205,0); division?.Invoke(0x4206,6);
            var group=data.ReadByte(0x1D9568+((level/6*8)|B(Active+0x14)));
            index=(group*4)&255;
            if ((B(0x1E7)&4)==0) { if ((B(0x17D2)&1)==0) index+=2; if (B(0x2F)>=128) index++; }
        }
        for (var tries=0;tries<256;tries++,index++)
        {
            var effect=data.ReadByte(0x1D95A9+index); B(0xB7,effect);
            if (effect is 5 or 8 && B(0x1E7)>=128) continue;
            if (effect==13 && (B(0x1E7)&4)!=0) B(0xB7,11);
            return B(0xB7);
        }
        throw new InvalidDataException("Original physical animation retry table did not terminate.");
    }

    public IReadOnlyList<EffectVideoWrite> SelectEffect()
    {
        int effect;
        if (B(0x1D6)>=128)
        {
            B(0xB6,2); var health=RelativeEnemyHealth(); W(0,health<4 ? 8 : health<7 ? 4 : 0); B(1,B(0x14C2)&1);
            effect=(B(0x2F)&2)|0x70|B(0)|B(1);
        }
        else if (B(0x1401)==0x53) effect=0x6B;
        else if (W(0x14E4)==0x148) effect=0x5A;
        else
        {
            B(0,(Special(B(Active+1)) ? 1 : 0)|(Special(B(Opposing+1)) ? 2 : 0));
            if (B(0)!=0) effect=0x6C+B(0);
            else
            {
                effect=SelectTableEffect();
                if ((B(0x14C7)&0x44)==4) effect=0x0E+((B(0x17D2)&1)^1);
                else if (RatioOverride()) effect=0x13+((B(0x17D2)&1)^1);
            }
        }
        return new EffectBattleSetup(memory).Start(effect);
    }

}
