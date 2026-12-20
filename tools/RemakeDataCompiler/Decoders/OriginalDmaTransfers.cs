// SPDX-License-Identifier: GPL-3.0-only
// Based on bsnes S-CPU DMA by byuu. C# implementation: LotSS Remake Kit contributors, 2026.
// Source revision and distribution notice: docs/original_dma_transfers.md and NOTICE.md.
namespace DbzLotss.RemakeGame;

// Transfer-level S-CPU DMA/HDMA. The machine scheduler owns alignment, refresh and request edges.
public sealed class OriginalDmaTransfers
{
    private readonly Func<int, byte> read;
    private readonly Action<int, byte> write;
    private readonly Action<int> advance;
    private readonly Action edge;
    private readonly Channel[] channels = Enumerable.Range(0, 8).Select(_ => new Channel()).ToArray();
    private OriginalDmaPipe pipe = new(false, 0, 0);
    private bool runningDma, runningHdma;

    public OriginalDmaTransfers(Func<int, byte> read, Action<int, byte> write,
        Action<int> advanceMasterClocks, Action? arbitrationEdge = null)
    {
        this.read = read ?? throw new ArgumentNullException(nameof(read));
        this.write = write ?? throw new ArgumentNullException(nameof(write));
        advance = advanceMasterClocks ?? throw new ArgumentNullException(nameof(advanceMasterClocks));
        edge = arbitrationEdge ?? (() => { });
    }

    public long TransferClocks { get; private set; }
    public byte DataLatch { get; private set; }
    public void SetCpuDataLatch(byte value) => DataLatch = value;
    public OriginalDmaPipe Pipe => pipe;
    public byte DmaMask => Mask(c => c.Dma);
    public byte HdmaMask => Mask(c => c.Hdma);
    public byte ActiveHdmaMask => Mask(c => c.Hdma && !c.Completed);
    public OriginalDmaChannel State(int index) => channels[CheckIndex(index)].State;

    public bool ReadRegister(ushort address, out byte value)
    {
        value = DataLatch;
        if (address is < 0x4300 or > 0x437F) return false;
        var c = channels[(address >> 4) & 7];
        value = (address & 15) switch
        {
            0 => c.Control, 1 => c.Destination, 2 => (byte)c.Source, 3 => (byte)(c.Source >> 8),
            4 => c.Bank, 5 => (byte)c.Size, 6 => (byte)(c.Size >> 8), 7 => c.IndirectBank,
            8 => (byte)c.Table, 9 => (byte)(c.Table >> 8), 10 => c.Line, 11 or 15 => c.Unknown,
            _ => DataLatch
        };
        return true;
    }

    public void Restore(IReadOnlyList<OriginalDmaChannel> states, OriginalDmaPipe pendingWrite, byte dataLatch)
    {
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(pendingWrite);
        if (states.Count != 8 || states.Any(s => s is null) || pendingWrite.Address is < 0 or > 0xFFFFFF)
            throw new ArgumentException("DMA requires eight channels and a 24-bit pipeline address.");
        if (runningDma || runningHdma) throw new InvalidOperationException("Cannot restore an executing DMA transfer.");
        for (var i = 0; i < 8; i++) channels[i].Restore(states[i]);
        pipe = pendingWrite; DataLatch = dataLatch; TransferClocks = 0;
    }

    // $420B requests are scheduled by the caller; writing it does not synchronously run DMA.
    public bool WriteRegister(ushort address, byte value)
    {
        if (address is 0x420B or 0x420C)
        {
            for (var i = 0; i < 8; i++)
                if (address == 0x420B) channels[i].Dma = (value & (1 << i)) != 0;
                else channels[i].Hdma = (value & (1 << i)) != 0;
            return true;
        }
        if (address is < 0x4300 or > 0x437F) return false;
        var c = channels[(address >> 4) & 7];
        switch (address & 15)
        {
            case 0: c.Control = value; break;
            case 1: c.Destination = value; break;
            case 2: c.Source = Low(c.Source, value); break;
            case 3: c.Source = High(c.Source, value); break;
            case 4: c.Bank = value; break;
            case 5: c.Size = Low(c.Size, value); break;
            case 6: c.Size = High(c.Size, value); break;
            case 7: c.IndirectBank = value; break;
            case 8: c.Table = Low(c.Table, value); break;
            case 9: c.Table = High(c.Table, value); break;
            case 10: c.Line = value; break;
            case 11: case 15: c.Unknown = value; break;
        }
        return true;
    }

    public void RunDma()
    {
        if (runningDma || runningHdma) throw new InvalidOperationException("DMA cannot recursively start DMA.");
        runningDma = true;
        try
        {
            Drain(); edge();
            foreach (var c in channels)
            {
                if (!c.Dma) continue;
                var index = 0;
                do
                {
                    var address = (c.Bank << 16) | c.Source;
                    if ((c.Control & 8) == 0) c.Source = Wrap(c.Source + ((c.Control & 16) == 0 ? 1 : -1));
                    Transfer(c, index++, address);
                    edge();
                    // A same-channel HDMA interruption stops DMA without decrementing the size.
                    if (!c.Dma) break;
                    c.Size = Wrap(c.Size - 1);
                } while (c.Size != 0);
                Drain(); edge(); c.Dma = false;
            }
        }
        finally { runningDma = false; }
    }

    public void ResetHdmaFrame()
    {
        foreach (var c in channels) { c.Completed = false; c.DoTransfer = false; }
    }

    public void InitializeHdma() => Hdma(true);
    public void RunHdmaLine() => Hdma(false);

    private void Hdma(bool initialize)
    {
        if (runningHdma) throw new InvalidOperationException("HDMA cannot recursively start HDMA.");
        runningHdma = true;
        try
        {
            Drain();
            for (var i = 0; i < 8; i++)
            {
                var c = channels[i];
                if (!c.Hdma || (!initialize && c.Completed)) continue;
                c.Dma = false;
                if (initialize)
                {
                    c.Table = c.Source; c.Line = 0; UpdateLine(i);
                }
                else if (c.DoTransfer)
                {
                    var length = (c.Control & 7) switch { 0 => 1, 1 or 2 or 6 => 2, _ => 4 };
                    for (var n = 0; n < length; n++)
                    {
                        var indirect = (c.Control & 64) != 0;
                        var address = indirect ? (c.IndirectBank << 16) | c.Size : (c.Bank << 16) | c.Table;
                        if (indirect) c.Size = Wrap(c.Size + 1); else c.Table = Wrap(c.Table + 1);
                        Transfer(c, n, address);
                    }
                }
            }
            if (!initialize)
                for (var i = 0; i < 8; i++)
                {
                    var c = channels[i];
                    if (!c.Hdma || c.Completed) continue;
                    c.Line = unchecked((byte)(c.Line - 1)); c.DoTransfer = (c.Line & 128) != 0;
                    UpdateLine(i);
                }
        }
        finally { runningHdma = false; }
    }

    private void UpdateLine(int index)
    {
        var c = channels[index];
        ReadTable(c, increment: false);
        if ((c.Line & 127) != 0) return;
        c.Line = DataLatch; c.Table = Wrap(c.Table + 1);
        c.Completed = c.Line == 0; c.DoTransfer = !c.Completed;
        if ((c.Control & 64) == 0) return;
        ReadTable(c, increment: true, value => c.Size = (ushort)(value << 8));
        // A final indirect terminator omits its second pointer read unless another channel is active.
        if (!c.Completed || channels.Skip(index + 1).Any(next => next.Hdma && !next.Completed))
        {
            ReadTable(c, increment: true, value => c.Size = (ushort)((c.Size >> 8) | (value << 8)));
        }
    }

    private void ReadTable(Channel c, bool increment, Action<byte>? onRead = null)
    {
        var address = (c.Bank << 16) | c.Table;
        if (increment) c.Table = Wrap(c.Table + 1);
        Clocks(4); DataLatch = ReadA(address); onRead?.Invoke(DataLatch); Clocks(4); Queue(new(false, 0, 0));
    }

    private void Transfer(Channel c, int index, int address)
    {
        var offset = (c.Control & 7) switch { 1 or 5 => index & 1, 3 or 7 => (index >> 1) & 1, 4 => index & 3, _ => 0 };
        var bbus = (byte)(c.Destination + offset);
        var valid = bbus != 0x80 || ((address & 0xFE0000) != 0x7E0000 && (address & 0x40E000) != 0);
        Clocks(4);
        if ((c.Control & 128) == 0)
        {
            DataLatch = ReadA(address); Clocks(4); Queue(new(valid, 0x2100 | bbus, DataLatch));
        }
        else
        {
            DataLatch = valid ? read(0x2100 | bbus) : (byte)0;
            Clocks(4); Queue(new(ValidA(address), address, DataLatch));
        }
    }

    private void Queue(OriginalDmaPipe next)
    {
        if (pipe.Valid) write(pipe.Address, pipe.Data);
        pipe = next;
    }
    private byte ReadA(int address) => ValidA(address) ? read(address) : (byte)0;
    private static bool ValidA(int address) => (address & 0x40FF00) != 0x2100 &&
        (address & 0x40FE00) != 0x4000 && (address & 0x40FFE0) != 0x4200 && (address & 0x40FF80) != 0x4300;
    private void Clocks(int clocks) { TransferClocks += clocks; advance(clocks); }
    private void Drain() { Clocks(8); Queue(new(false, 0, 0)); }
    private byte Mask(Func<Channel, bool> predicate) => (byte)channels.Select((c, i) => predicate(c) ? 1 << i : 0).Sum();
    private static int CheckIndex(int index) => index is >= 0 and < 8 ? index : throw new ArgumentOutOfRangeException(nameof(index));
    private static ushort Low(ushort word, byte value) => (ushort)((word & 0xFF00) | value);
    private static ushort High(ushort word, byte value) => (ushort)((word & 255) | (value << 8));
    private static ushort Wrap(int value) => unchecked((ushort)value);

    private sealed class Channel
    {
        public byte Control = 255, Destination = 255, Bank = 255, IndirectBank = 255, Line = 255, Unknown = 255;
        public ushort Source = 65535, Size = 65535, Table = 65535;
        public bool Dma, Hdma, Completed, DoTransfer;
        public OriginalDmaChannel State => new(Control, Destination, Source, Bank, Size, IndirectBank, Table,
            Line, Unknown, Dma, Hdma, Completed, DoTransfer);
        public void Restore(OriginalDmaChannel s)
        {
            Control = s.Control; Destination = s.Destination; Source = s.Source; Bank = s.SourceBank;
            Size = s.SizeOrIndirectAddress; IndirectBank = s.IndirectBank; Table = s.TableAddress;
            Line = s.LineCounter; Unknown = s.Unknown; Dma = s.DmaEnabled; Hdma = s.HdmaEnabled;
            Completed = s.HdmaCompleted; DoTransfer = s.HdmaDoTransfer;
        }
    }
}

public sealed record OriginalDmaPipe(bool Valid, int Address, byte Data);
public sealed record OriginalDmaChannel(byte Control, byte Destination, ushort Source, byte SourceBank,
    ushort SizeOrIndirectAddress, byte IndirectBank, ushort TableAddress, byte LineCounter, byte Unknown,
    bool DmaEnabled, bool HdmaEnabled, bool HdmaCompleted, bool HdmaDoTransfer);
