using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalCounterattackPresentation(OriginalEffectData data, EffectVmMemory memory, Action<byte, byte>? multiplication = null, Action<int, byte>? division = null)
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
        var arithmetic=new OriginalBattleArithmetic(memory, multiplication);
        Long(0x17EA,10); W(0x17ED,W(0xE03)); arithmetic.Multiply24By16();
        arithmetic.Write40(0x17EA,arithmetic.Read40(0x17EF));
        W(0x17EF,W(0xE0A)); W(0x17F1,0); B(0x17F3,0); arithmetic.Divide40();
        return B(0x17EA);
    }

    // 05:BA04 retains the original unusual ratio progression and every early overflow exit.
    private bool RatioOverride()
    {
        var hits=new OriginalBattleHitCalculation(data,memory); B(0x10,0);
        Long(7,hits.EffectivePower(Active)); Long(0x17,hits.EffectivePower(Opposing));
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

    public IReadOnlyList<OriginalPpuWrite> SelectEffect()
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
        return new OriginalBattleEffectSetup(memory).Start(effect);
    }

    public IReadOnlyList<OriginalPpuWrite> StartHighPowerImpact()
    {
        if (memory.ReadLong(0x1407)<10000 || memory.ReadLong(0x1447)<10000) return [];
        B(0x1541,2);
        return new OriginalImpactAnimation(data,memory).StartTierGraphics(5);
    }

    public void ResetScroll()
    {
        W(0x17DD,0); W(0x17E1,0); W(0x14FF,0);
        var x=0; var y=0x14;
        if ((B(0x1E7)&2)!=0 || B(0x1D6)<128)
        {
            y=0x1C;
            if (B(0x1E7)<128)
            {
                x=0xAC; y=0x18;
                if ((B(0x17D2)&1)==0) { y=0x1C; x=0x158; }
            }
        }
        W(0x17E5,x); B(0xB0,y);
    }

    public void InitializeActors()
    {
        B(0x1420,B(0xB7)==0x44 ? B(0x14D5) : B(0x1401)); W(0x1422,2); B(0x1432,2);
        var x=0x40;
        if (B(0x1D6)>=128) { B(0x1429,0); x=RelativeEnemyHealth()<7 ? 0x30 : 0x80; }
        W(0x1424,x); B(0x1460,B(0x1441)); W(0x1462,0x145); B(0x1472,0x45); W(0x1464,0xC0);
        B(0x1421,0x85); B(0x1461,0x85);
        if (W(0x1424)==0x80) B(0x1421,0x97);
        else if (B(0x1401) is 0x53 or 0x6B) B(0x1421,0x80);
        foreach (var actor in new[] {0x1400,0x1440})
        {
            var special=Special(B(actor+0x20)); if (special) B(actor+0x21,0);
            W(actor+0x26,special ? 0x100 : 0x70); W(actor+0x2E,0); W(actor+0x35,0);
        }
        LoadPalette(0x1400); LoadPalette(0x1440);
    }

    internal void LoadPalette(int actor, bool incrementDirty = true)
    {
        W(0x10,actor); var index=(B(actor+0x20)&0x7F)*4;
        W(0,data.ReadWord(0x1ECB06+index));
        if (index==0x24 && (B(0xB7)==0x5C || (B(actor+0x21)&0x7F)==0x1E)) W(0,0xCE4E);
        B(2,data.ReadByte(0x1ECB08+index)); B(actor+0x34,data.ReadByte(0x1ECB09+index));
        var start=(B(actor+0x22)&14)*16;
        for (var i=0;i<32;i+=2)
        {
            var reader=new OriginalBattleVisualScript(data,memory); var source=(B(2)<<16)+W(0)+i;
            var value=reader.ReadByte(source)|(reader.ReadByte(source+1)<<8); W(0x300+start+i,value);
            if (start+i is >=0x20 and <0x60) W(0x16E1+start+i,value);
        }
        if (incrementDirty) B(0x715,B(0x715)+1);
    }
}
