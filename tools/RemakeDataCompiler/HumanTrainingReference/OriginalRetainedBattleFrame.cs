using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Nonbusy mode-04 NMI and 05:8206. The caller supplies actual input/scanline/SPC observations.
public sealed class OriginalRetainedBattleFrame
{
    private readonly EffectVmMemory memory;
    private readonly OriginalVideoTransfers transfers;
    private readonly OriginalFrameServices services;
    private readonly OriginalBattleMessages messages;
    private readonly OriginalBattleObjectPass drawing;
    private readonly OriginalBattleTransition transition;
    private readonly OriginalAuxiliaryActorAnimation auxiliary;
    private readonly OriginalBattleHud hud;
    private readonly OriginalBattleCamera camera;
    private readonly OriginalBattleStateDispatch dispatch;
    private readonly OriginalBattleFrameCommit commit;
    private readonly List<OriginalMultiplicationWrite> messageMath = [];
    private Func<byte,bool>? echo;
    private bool skipCommit;
    private readonly Action<OriginalVideoRegisterWrite>? registerBus;
    public OriginalRetainedFrameStage Stage { get; private set; }

    public OriginalRetainedBattleFrame(OriginalEffectData data,OriginalBattleGraphics graphics,EffectVmMemory memory,OriginalVideoMemory video,OriginalDivisionRegisters division,
        Action<OriginalVideoRegisterWrite>? registerBus = null)
    {
        ArgumentNullException.ThrowIfNull(division);
        this.registerBus = registerBus;
        this.memory=memory; transfers=new(data,memory,video); services=new(data,memory);
        messages=new(data,memory,(a,b)=>
        {
            messageMath.Add(new(0x4202,a)); messageMath.Add(new(0x4203,b)); division.CompleteMultiplication(b);
        });
        drawing=new(data,graphics,memory,division);
        transition=new(data,memory); auxiliary=new(memory); hud=new(data,memory);
        camera=new(memory); dispatch=new(data,memory,division); commit=new(memory);
    }

    public OriginalRetainedFrameTick Begin(ushort firstPad,ushort secondPad,Func<byte,bool> spcEchoMatches)
    {
        if(Stage==OriginalRetainedFrameStage.Faulted) throw new InvalidOperationException("Reload after a failed original frame.");
        ArgumentNullException.ThrowIfNull(spcEchoMatches);
        if(memory.ReadByte(0x57)!=0)
            return new(OriginalRetainedFrameResult.BusyInterrupt,Publish(new OriginalBattleNmi(memory).ExecuteBusyTick().Select(Convert)),null);
        if(Stage!=OriginalRetainedFrameStage.Idle) throw new InvalidOperationException("Finish the pending original frame.");
        if(memory.ReadByte(0x25)!=4) throw new NotSupportedException("The retained battle frame requires original game mode 04.");
        Stage=OriginalRetainedFrameStage.Faulted;
        messageMath.Clear();
        skipCommit=false;
        var writes=new List<OriginalVideoRegisterWrite>(); echo=spcEchoMatches;
        void Port(int a,int v)
        {
            var write = new OriginalVideoRegisterWrite(a,(byte)v); writes.Add(write); registerBus?.Invoke(write);
        }
        void Append(IEnumerable<OriginalVideoRegisterWrite> values) { foreach (var w in values) Port(w.Address,w.Value); }
        void Scroll(int port,int address) { Port(port,memory.ReadByte(address)); Port(port,memory.ReadByte(address+1)); }
        memory.WriteByte(0x29,memory.ReadByte(0x29)&127); Port(0x2100,memory.ReadByte(0x29));
        Port(0x212C,memory.ReadByte(0xB3)); Port(0x2101,memory.ReadByte(0xAE)); memory.WriteByte(0x57,1);
        writes.AddRange((registerBus is null ? transfers.ExecuteBlankingUpload() : transfers.ExecuteTimedUpload(registerBus)).RegisterWrites);
        Scroll(0x210F,0x33); Scroll(0x2110,0x35); Scroll(0x210D,0x37); Scroll(0x210E,0x39);
        services.SampleControllers(firstPad,secondPad); memory.WriteWord(0x55,0);
        Append(services.ExecuteScreenFade().Select(Convert)); Append(services.ExecuteMosaic().Select(Convert));
        if(memory.ReadByte(0x25)!=4) throw new NotSupportedException("Screen fade handed off to an unconnected non-battle mode.");
        Scroll(0x2111,0x17DF); Scroll(0x2112,0x17E1); Scroll(0x2113,0x17E3); Scroll(0x2114,0x17E5);
        memory.WriteWord(0x33,0); memory.WriteWord(0x35,0);
        if(memory.ReadByte(0x1700)>=128)
        {
            if((memory.ReadByte(0x48)&16)!=0) memory.WriteByte(0x1700,memory.ReadByte(0x1700)^4);
            if((memory.ReadByte(0x1700)&4)!=0)
            {
                memory.WriteWord(0x55,512); writes.AddRange(FinishNmi());
                return new(OriginalRetainedFrameResult.DebugPaused,writes,null);
            }
            if((memory.ReadByte(0x4A)&16)!=0)
            {
                memory.WriteByte(0x15FA,memory.ReadByte(0xEA3)==0x26?0x81:0x80);
                memory.WriteByte(0xAB,0x13); memory.WriteByte(0xAC,0);
            }
        }
        services.ExecuteUiObjects(); messages.ExecuteTick();
        OriginalBattleStateTick? state;
        if(memory.ReadByte(0xAB)>=3)
        {
            var tick=drawing.ExecuteDrawingThroughState(); Append(tick.PpuWrites.Select(Convert)); state=tick.State;
        }
        else
        {
            auxiliary.ExecuteTick(); var gate=transition.ExecuteFrameGate();
            Append((gate.Transition?.PpuWrites??[]).Select(Convert)); state=null;
            if(!gate.SkipRemainingUpdates)
            {
                hud.ExecuteTick(); Append(camera.ExecuteTick().PpuWrites.Select(Convert));
                state=dispatch.ExecuteTick(); Append(state.PpuWrites.Select(Convert));
            }
        }
        // Message waits including 05:8968, 05:8A45 and 05:8DAE call
        // 05:9488, which removes the caller's
        // return while a message is pending, skipping 05:830D's commit.
        skipCommit=memory.ReadByte(0x71B)!=0 &&
            state?.Status==OriginalBattleStateStatus.WaitingForMessage &&
            (state.Handler==0x058A25 ||
             state.Handler==0x05894A && memory.ReadByte(0xB7)<0x20 ||
             state.Handler is 0x058CA1 or 0x0590B3 or 0x058DA7 or 0x058DAE or 0x058C70 or 0x058D92 or 0x058BD4 or 0x059201 or 0x058DC4);
        Stage=OriginalRetainedFrameStage.WaitingForScanline;
        return new(OriginalRetainedFrameResult.WaitingForScanline,writes,state)
        { MultiplicationWrites = messageMath.Concat(state?.MultiplicationWrites ?? []).ToArray() };
    }

    // 05:8300 tests the low byte of the newly latched vertical counter, not elapsed wall time.
    public OriginalRetainedFrameTick ObserveScanline(int verticalCounter)
    {
        if(verticalCounter is <0 or >511) throw new ArgumentOutOfRangeException(nameof(verticalCounter));
        if(Stage!=OriginalRetainedFrameStage.WaitingForScanline) throw new InvalidOperationException("No original scanline wait is pending.");
        if((verticalCounter&255)<180) return new(OriginalRetainedFrameResult.WaitingForScanline,[],null);
        Stage=OriginalRetainedFrameStage.Faulted;
        if(!skipCommit) commit.ExecuteTick();
        return new(OriginalRetainedFrameResult.Completed,FinishNmi(),null);
    }

    private IReadOnlyList<OriginalVideoRegisterWrite> FinishNmi()
    {
        var cursor=memory.ReadWord(0x55);
        if(cursor>512 || (cursor&3)!=0) throw new InvalidDataException("Invalid OAM cursor at original frame completion.");
        for(var a=cursor;a<512;a+=4) memory.WriteByte(0x401+a,240);
        var writes=Publish(services.ExecuteSoundCommands(echo!).Select(Convert));
        memory.WriteWord(0x4F,memory.ReadWord(0x4F)+1); memory.WriteWord(0x51,memory.ReadWord(0x51)+1); memory.WriteWord(0x57,0);
        echo=null; Stage=OriginalRetainedFrameStage.Idle; return writes;
    }
    private static OriginalVideoRegisterWrite Convert(OriginalPpuWrite w) => new(w.Register,w.Value);
    private OriginalVideoRegisterWrite[] Publish(IEnumerable<OriginalVideoRegisterWrite> values)
    {
        var writes = values.ToArray();
        try { foreach (var write in writes) registerBus?.Invoke(write); }
        catch { Stage=OriginalRetainedFrameStage.Faulted; throw; }
        return writes;
    }
}

public enum OriginalRetainedFrameStage { Idle,WaitingForScanline,Faulted }
public enum OriginalRetainedFrameResult { BusyInterrupt,DebugPaused,WaitingForScanline,Completed }
public sealed record OriginalRetainedFrameTick(OriginalRetainedFrameResult Result,IReadOnlyList<OriginalVideoRegisterWrite> RegisterWrites,OriginalBattleStateTick? State)
{
    public IReadOnlyList<OriginalMultiplicationWrite> MultiplicationWrites { get; init; } = [];
}
