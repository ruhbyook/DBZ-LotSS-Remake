namespace DbzLotss.RemakeCore.Content.Effects;

public sealed class EffectBattleActorSetup
{
    private readonly IEffectGraphicsData data;
    private readonly EffectVmMemory memory;
    private readonly EffectActorPalette palettes;
    private readonly Action<byte, byte>? multiplication;

    public EffectBattleActorSetup(IEffectGraphicsData data, EffectVmMemory memory,
        Action<byte, byte>? multiplication = null)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        palettes = new(data, memory);
        this.multiplication = multiplication;
    }

    private int B(int address) => memory.ReadByte(address);
    private int W(int address) => memory.ReadWord(address);
    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);
    private void Long(int address, int value) { W(address, value); B(address + 2, value >> 16); }
    private bool Special(int identity) => (data.ReadByte(0x0D8200 + (identity & 0x7F)) & 0x80) != 0;

    // 05:B00A uses the first persistent enemy's HP, not the selected working record.
    private int RelativeEnemyHealth()
    {
        var arithmetic=new EffectGraphicsArithmetic(memory, multiplication);
        Long(0x17EA,10); W(0x17ED,W(0xE03)); arithmetic.Multiply24By16();
        arithmetic.Write40(0x17EA,arithmetic.Read40(0x17EF));
        W(0x17EF,W(0xE0A)); W(0x17F1,0); B(0x17F3,0); arithmetic.Divide40();
        return B(0x17EA);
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
        palettes.LoadPalette(0x1400); palettes.LoadPalette(0x1440);
    }

}
