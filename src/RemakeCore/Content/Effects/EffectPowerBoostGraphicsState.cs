namespace DbzLotss.RemakeCore.Content.Effects;

// Observed A700 result. Gameplay owns the one-use decision and BP arithmetic;
// only the working visual row changes when the effect reaches its result tail.
public sealed class EffectPowerBoostGraphicsState
{
    public EffectPowerBoostGraphicsState(int formation,byte beforeMask,byte afterMask,long beforePower,long afterPower)
    {
        if((uint)formation>=5||beforeMask>31||afterMask!=(beforeMask|(1<<formation))||beforePower is<0 or>0xFFFFFF||afterPower is<0 or>0xFFFFFF)throw new InvalidDataException("Invalid observed power-boost graphics result.");
        Formation=formation;BeforeMask=beforeMask;AfterMask=afterMask;BeforePower=beforePower;AfterPower=afterPower;
    }
    public int Formation { get; }
    public byte BeforeMask { get; }
    public byte AfterMask { get; }
    public long BeforePower { get; }
    public long AfterPower { get; }
    internal void Initialize(EffectVmMemory memory)=>memory.WriteByte(0x1529,BeforeMask);
    public EffectBattleResultCaptionTail CreateResultTail(IEffectGraphicsData data,EffectBattleFramePlayer player)
        =>new(player,memory=>
        {
            var active=(memory.ReadByte(0x14C2)&1)==0?0x1400:0x1440;
            if(memory.ReadLong(active+7)!=BeforePower||memory.ReadByte(0x1529)!=BeforeMask)throw new InvalidDataException("Power-boost visual state differs from its captured input.");
            memory.WriteByte(0x1529,AfterMask);memory.WriteWord(active+7,(int)AfterPower);memory.WriteByte(active+9,(int)(AfterPower>>16));
            // A700 exits through A907 with X=0/Y=FFFF: no new result text.
            memory.WriteByte(0xB6,4);memory.WriteWord(0x1527,0);
        },data,messageAfterDrawing:true);
}
