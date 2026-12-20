// Developer-only title oracle. Namespace-isolated copy of OriginalFieldSourceCpu.cs.
// Source SHA256: B6AD85D257CD04568C858E6685B0610468BFA3D055A9355C0EA6A53F50B58570
// Existing independent-animation CPU guard remains unchanged; no Runtime reference.
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler.TitleReference;

internal sealed record OriginalMode7MultiplyState(ushort MatrixA,ushort MatrixB,byte Latch);

// Hosted instruction-boundary state. Stack entries retain this executor's
// return-address representation; this is not a hardware/cycle snapshot.
internal sealed record OriginalFieldSourceCpuState(int ProgramCounter, int Accumulator, int X, int Y,
    int Status, int DataBank, int[] Stack, int MultiplyLeft, int Product, int Dividend, int Quotient, int WramPort,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] OriginalMode7MultiplyState? Mode7Multiply=null);

// Bounded ROM instruction executor for source-backed field callbacks.
internal static class OriginalFieldSourceCpu
{
    public static OriginalFieldRestoreResource[] Run(OriginalEffectData rom, EffectVmMemory m, int pc, Action<bool>? onReturn = null, int initialAccumulator = 0, int? stopBefore = null, int initialX = 0, Action<int, int>? ppuWrite = null, bool initialWide = false, int maxInstructions = 4096, Action<int, int, int>? registersAtReturn = null, Func<int, bool>? serviceCall = null, Func<int, int?>? ioRead = null, int initialY = 0, Action<int, int, int>? onWramWrite = null, bool executeResourceLists = false, bool captureNmiRegister = false, bool executePaletteResources = false, Action<int, int, int, int, int>? onInstruction = null,
        OriginalFieldSourceCpuState? initialState = null, Action<OriginalFieldSourceCpuState>? captureState = null, Func<int, bool>? shouldStop = null,
        Func<int,int?>? cartridgeRead = null, Func<int,byte,bool>? cartridgeWrite = null,
        bool nativeBootReset = false, bool captureCpuIoRegisters = false, Func<int,int,int?>? ioReadWidth=null, bool arithmeticOverflow=false,
        bool zeroDirectPageStack=false,bool captureMode7Arithmetic=false)
    {
        var a = initialAccumulator; var x = initialX; var y = initialY; var narrow = !initialWide; var indexNarrow = false; var carry = false; var zero = false; var negative = false; var dataBank = 0;
        var stack = new Stack<int>(); var resources = new List<OriginalFieldRestoreResource>();
        var multiplyLeft = 0; var product = 0; var overflow = false;
        var dividend = 0; var quotient = 0;
        var wramPort = 0;
        OriginalMode7MultiplyState? mode7=null;
        if (initialState is { } saved)
        {
            pc = saved.ProgramCounter; a = saved.Accumulator; x = saved.X; y = saved.Y; dataBank = saved.DataBank;
            narrow = (saved.Status&32) != 0; indexNarrow = (saved.Status&16) != 0;
            carry = (saved.Status&1) != 0; zero = (saved.Status&2) != 0;
            negative = (saved.Status&128) != 0; overflow = (saved.Status&64) != 0;
            for (var i = saved.Stack.Length-1; i >= 0; i--) stack.Push(saved.Stack[i]);
            multiplyLeft = saved.MultiplyLeft; product = saved.Product;
            dividend = saved.Dividend; quotient = saved.Quotient; wramPort = saved.WramPort;
            mode7=saved.Mode7Multiply;
        }
        void Capture() => captureState?.Invoke(new(pc, a, x, y,
            (narrow?32:0)|(indexNarrow?16:0)|(carry?1:0)|(zero?2:0)|(negative?128:0)|(overflow?64:0),
            dataBank, stack.ToArray(), multiplyLeft, product, dividend, quotient, wramPort,mode7));
        int Mask() => narrow ? 255 : 65535;
        int IndexMask() => indexNarrow ? 255 : 65535;
        int IndexOperand() { var n = indexNarrow ? CodeByte(pc) : CodeWord(pc); pc += indexNarrow ? 1 : 2; return n; }
        int A() => a & Mask();
        // The scene dispatcher patches a five-byte JSL/RTL trampoline at 00:1223.
        int CodeByte(int address) => address is >= 0x1223 and <= 0x1227 ? m.ReadByte(address) : rom.ReadByte(address);
        int CodeWord(int address) => CodeByte(address) | CodeByte(address + 1) << 8;
        int Operand() { var n = narrow ? CodeByte(pc) : CodeWord(pc); pc += narrow ? 1 : 2; return n; }
        int Word() { var n = CodeWord(pc); pc += 2; return n; }
        int Long() { var n = Word() | CodeByte(pc++) << 16; return n; }
        void Flags(int n) { n &= Mask(); zero = n == 0; negative = (n & (narrow ? 128 : 32768)) != 0; }
        void Load(int n) { a = narrow ? (a & 0xFF00) | (n & 255) : n & 65535; Flags(A()); }
        int Read(int address) => (ioReadWidth?.Invoke(address,narrow?1:2)??ioRead?.Invoke(address)) is { } observation ? observation & Mask() :
            captureMode7Arithmetic && address is >=0x2134 and <=0x2136 ?
                ((short)(mode7?.MatrixA??0)*(sbyte)((mode7?.MatrixB??0)>>8)>>(8*(address-0x2134)))&Mask() :
            address == 0x4214 ? quotient & Mask() : address == 0x4215 ? quotient >> 8 :
            address == 0x4216 ? (narrow ? product & 255 : product) : address == 0x4217 ? product >> 8 : narrow ? m.ReadByte(address) : m.ReadWord(address);
        void Add(int value)
        {
            var left=A();var result=left+value+(carry?1:0);
            if(arithmeticOverflow)overflow=(~(left^value)&(left^result)&(narrow?128:32768))!=0;
            carry=result>Mask();Load(result);
        }
        void Subtract(int value)
        {
            var left=A();var result=left-value-(carry?0:1);
            if(arithmeticOverflow)overflow=((left^value)&(left^result)&(narrow?128:32768))!=0;
            carry=result>=0;Load(result);
        }
        int ReadIndex(int address) { var previous = narrow; narrow = indexNarrow; var value = Read(address); narrow = previous; return value; }
        int Bus(int address)
        {
            if(address is >=0x7E0000 and <0x800000)return Read(address-0x7E0000);
            if(((address>>16)&0x7F)<0x40 && (address&65535)<0x2000)return Read(address&65535);
            if(cartridgeRead?.Invoke(address) is{} low)
                return narrow?low&255:(low&255)|((cartridgeRead((address+1)&0xFFFFFF)??throw new InvalidOperationException("Missing cartridge word high byte."))&255)<<8;
            return narrow?rom.ReadByte(address):rom.ReadWord(address);
        }
        bool CartridgeStore(int address,int value)
        {
            if(cartridgeWrite?.Invoke(address,(byte)value)!=true)return false;
            if(!narrow && cartridgeWrite((address+1)&0xFFFFFF,(byte)(value>>8))!=true)
                throw new InvalidOperationException("Missing cartridge word high byte destination.");
            return true;
        }
        var currentInstruction = pc;
        void Write(int address, int n)
        {
            if(captureMode7Arithmetic && address is >=0x211B and <=0x2120)
            {
                void MatrixPort(int port,byte value)
                {
                    var previous=mode7??new(0,0,0);var next=(ushort)(value<<8|previous.Latch);
                    mode7=new(port==0x211B?next:previous.MatrixA,port==0x211C?next:previous.MatrixB,value);
                }
                MatrixPort(address,(byte)n);if(!narrow)MatrixPort(address+1,(byte)(n>>8));
            }
            if (address == 0x4200 && captureNmiRegister && ppuWrite is not null)
            { ppuWrite(address, n & 255); return; }
            if (captureCpuIoRegisters && address is >=0x4200 and <=0x420A && ppuWrite is not null)
            {
                ppuWrite(address,n&255);if(!narrow)ppuWrite(address+1,(n>>8)&255);
                if(address is not(>=0x4202 and <=0x4206))return;
            }
            if (address is >= 0x2180 and <= 0x2183)
            {
                void Port(int port, int value)
                {
                    value &= 255;
                    if (port == 0x2180) { m.WriteByte(wramPort, value); wramPort = (wramPort + 1) & 0x1FFFF; }
                    else if (port == 0x2181) wramPort = (wramPort & 0x1FF00) | value;
                    else if (port == 0x2182) wramPort = (wramPort & 0x100FF) | value << 8;
                    else if (port == 0x2183) wramPort = (wramPort & 65535) | (value & 1) << 16;
                }
                Port(address, n); if (!narrow) Port(address + 1, n >> 8); return;
            }
            if ((address is >= 0x2100 and <= 0x2143 || address is >= 0x4300 and <= 0x437F || address is 0x420B or 0x420C) && ppuWrite is not null)
            { ppuWrite(address, n & 255); if (!narrow) ppuWrite(address + 1, n >> 8 & 255); return; }
            if (address == 0x4202) multiplyLeft = n & 255;
            else if (address == 0x4203) product = multiplyLeft * (n & 255);
            else if (address == 0x4204) dividend = narrow ? (dividend & 0xFF00) | (n & 255) : n & 65535;
            else if (address == 0x4205) dividend = (dividend & 255) | (n & 255) << 8;
            else if (address == 0x4206) { quotient = (n & 255) == 0 ? 65535 : dividend / (n & 255); product = (n & 255) == 0 ? dividend : dividend % (n & 255); }
            else if (narrow) m.WriteByte(address, n); else m.WriteWord(address, n);
            if (address < 0x20000) onWramWrite?.Invoke(currentInstruction, address, n);
        }
        void WriteIndex(int address, int value)
        {
            var previous = narrow; narrow = indexNarrow; Write(address, value); narrow = previous;
        }
        for (var step = 0; step < maxInstructions; step++)
        {
            if (pc == stopBefore || shouldStop?.Invoke(pc) == true) { Capture(); return resources.ToArray(); }
            var at = pc; currentInstruction = at; var op = CodeByte(pc++);
            onInstruction?.Invoke(at, a, x, y, (narrow ? 32 : 0) | (indexNarrow ? 16 : 0) | (carry ? 1 : 0) | (zero ? 2 : 0) | (negative ? 128 : 0) | (overflow ? 64 : 0));
            switch (op)
            {
                // Only the audited native-mode restart header owns these operations.
                // This executor captures NZVC and widths, not hardware I/D/E/S.
                case 0x78 when nativeBootReset && at==0x8000: break;
                case 0xD8 when nativeBootReset && at==0x8001: break;
                case 0xFB when nativeBootReset && at==0x8003 && !carry: carry=false; break;
                case 0x9A when nativeBootReset && at==0x8017 && x==0xFFF && !indexNarrow: stack.Clear(); break;
                case 0xA9: Load(Operand()); break;
                case 0xAD: Load(Read(Word())); break;
                case 0xA5: Load(Read(rom.ReadByte(pc++))); break;
                case 0xB5: Load(Read((rom.ReadByte(pc++) + x) & 65535)); break;
                case 0xBD: Load(Bus((dataBank << 16) | ((Word() + x) & 65535))); break;
                case 0xB9: Load(Bus((dataBank << 16) | ((Word() + y) & 65535))); break;
                case 0xB7: Load(Bus(m.ReadLong(rom.ReadByte(pc++)) + y)); break;
                case 0xB1: Load(Read(m.ReadWord(rom.ReadByte(pc++)) + y)); break;
                case 0xB2: Load(Read(m.ReadWord(rom.ReadByte(pc++)))); break;
                case 0xA7: Load(Bus(m.ReadLong(rom.ReadByte(pc++)))); break;
                case 0xAF: Load(Bus(Long())); break;
                case 0xBF: Load(Bus(Long() + x)); break;
                case 0x8D: Write(Word(), A()); break;
                case 0x85: Write(rom.ReadByte(pc++), A()); break;
                case 0x95: Write((rom.ReadByte(pc++) + x) & 65535, A()); break;
                case 0x92: Write(m.ReadWord(rom.ReadByte(pc++)), A()); break;
                case 0x91: Write((m.ReadWord(rom.ReadByte(pc++)) + y) & 65535, A()); break;
                case 0x87:
                    var directLong = m.ReadLong(rom.ReadByte(pc++));
                    if (directLong >= 0x2000) throw new Exception("Long-indirect write outside supported bank-zero WRAM mirror");
                    Write(directLong, A()); break;
                case 0x97:
                    var indirect = m.ReadLong(rom.ReadByte(pc++)) + y;
                    var destinationAddress = indirect < 0x2000 ? indirect : indirect is >= 0x7E0000 and < 0x800000 ? indirect - 0x7E0000 : -1;
                    if (destinationAddress < 0) throw new Exception($"Indirect write outside WRAM at {at:X6}: {indirect:X6}, X={x:X4}, Y={y:X4}");
                    if (narrow) m.WriteByte(destinationAddress, A()); else m.WriteWord(destinationAddress, A());
                    onWramWrite?.Invoke(currentInstruction, destinationAddress, A());
                    break;
                case 0x99: Write(((Word() + y) & 65535) + (dataBank == 0x7F ? 0x10000 : 0), A()); break;
                case 0x9D: Write(((Word() + x) & 65535) + (dataBank == 0x7F ? 0x10000 : 0), A()); break;
                case 0x9E: Write(Word() + x, 0); break;
                case 0x8F: case 0x9F:
                    var destination = Long() + (op == 0x9F ? x : 0);
                    if(CartridgeStore(destination,A()))break;
                    // 00:C679 writes decompressed bytes through the WRAM data
                    // port using long addressing, including bank-zero mirrors.
                    if (((destination >> 16) & 0x7F) < 0x40 && (destination & 65535) is >= 0x2180 and <= 0x2183)
                    { Write(destination & 65535, A()); break; }
                    var longWram = destination is >= 0x7E0000 and < 0x800000 ? destination - 0x7E0000 :
                        ((destination >> 16) & 0x7F) < 0x40 && (destination & 65535) < 0x2000 ? destination & 65535 : -1;
                    if (longWram < 0) throw new Exception($"Unexpected long write outside WRAM at {at:X6}: {destination:X6}, X={x:X4}, Y={y:X4}");
                    if (narrow) m.WriteByte(longWram, A()); else m.WriteWord(longWram, A());
                    onWramWrite?.Invoke(currentInstruction, longWram, A()); break;
                case 0x9C: Write(Word(), 0); break;
                case 0x64: Write(rom.ReadByte(pc++), 0); break;
                case 0xA0: y = IndexOperand(); zero = y == 0; negative = (y & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0xA2: x = IndexOperand(); zero = x == 0; negative = (x & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0xA6: x = ReadIndex(rom.ReadByte(pc++)); zero = x == 0; negative = (x & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0xA4: y = ReadIndex(rom.ReadByte(pc++)); zero = y == 0; negative = (y & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0xAE: { var address = Word(); x = address == 0x4216 ? product & IndexMask() : ReadIndex(address); zero = x == 0; negative = (x & (indexNarrow ? 128 : 32768)) != 0; break; }
                case 0xBE: { var address = (dataBank << 16) | ((Word() + y) & 65535); var width = narrow; narrow = false; x = Bus(address); narrow = width; zero = x == 0; negative = x >= 32768; break; }
                case 0xAC: { y = ReadIndex(Word()); zero = y == 0; negative = (y & (indexNarrow ? 128 : 32768)) != 0; break; }
                case 0xBC: { var address = (dataBank << 16) | ((Word() + x) & 65535); var width = narrow; narrow = false; y = Bus(address); narrow = width; zero = y == 0; negative = y >= 32768; break; }
                case 0x86: WriteIndex(rom.ReadByte(pc++), x); break;
                case 0x8C: WriteIndex(Word(), y); break;
                case 0x8E: WriteIndex(Word(), x); break;
                case 0x84: WriteIndex(rom.ReadByte(pc++), y); break;
                case 0xC8: y = (y + 1) & IndexMask(); zero = y == 0; negative = (y & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0xE8: x = (x + 1) & IndexMask(); zero = x == 0; negative = (x & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0xCA: x = (x - 1) & IndexMask(); zero = x == 0; negative = (x & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0x88: y = (y - 1) & IndexMask(); zero = y == 0; negative = (y & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0xAA: x = a & IndexMask(); zero = x == 0; negative = (x & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0xA8: y = a & IndexMask(); zero = y == 0; negative = (y & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0x98: Load(y); break;
                case 0x8A: Load(x); break;
                case 0x9B: y = x; zero = y == 0; negative = (y & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0xBB: x = y; zero = x == 0; negative = (x & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0xDA: stack.Push(x); break;
                case 0xFA: x = stack.Pop() & IndexMask(); zero = x == 0; negative = (x & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0x5A: stack.Push(y); break;
                case 0x7A: y = stack.Pop() & IndexMask(); zero = y == 0; negative = (y & (indexNarrow ? 128 : 32768)) != 0; break;
                case 0xEA: break;
                case 0x08: stack.Push((narrow ? 32 : 0) | (indexNarrow ? 16 : 0) | (carry ? 1 : 0) | (zero ? 2 : 0) | (negative ? 128 : 0) | (overflow ? 64 : 0)); break;
                case 0x28:
                    var status = stack.Pop(); narrow = (status & 32) != 0; indexNarrow = (status & 16) != 0; carry = (status & 1) != 0; zero = (status & 2) != 0; negative = (status & 128) != 0; overflow = (status & 64) != 0; break;
                case 0x48: stack.Push(A()); break;
                case 0x68:
                    if ((at == 0x05DFEB && CodeByte(pc) == 0x68 && CodeByte(pc + 1) == 0x68) ||
                        (at == 0x05A90A && CodeByte(pc) == 0x68) ||
                        (at is 0x00A9B5 or 0x00BB98 && CodeByte(pc) == 0x68))
                    {
                        // These source exits discard a JSL/JSR return by
                        // popping its bytes; the executor stores one address.
                        stack.Pop(); pc += at is 0x00A9B5 or 0x00BB98 or 0x05A90A ? 1 : 2;
                    }
                    else Load(stack.Pop());
                    break;
                case 0xAB:
                    dataBank = stack.Pop();
                    if (dataBank is not (0 or 0x13 or 0x16 or 0x17 or 0x7E or 0x7F) && !(dataBank==0x70 && cartridgeRead is not null)) throw new Exception($"Unexpected data bank {dataBank:X4} at {at:X6}");
                    zero = dataBank == 0; negative = dataBank >= 128; break;
                case 0x8B: stack.Push(dataBank); break;
                case 0x0B when zeroDirectPageStack: stack.Push(0); break;
                case 0x2B when zeroDirectPageStack:
                    if(stack.Pop()!=0)throw new InvalidOperationException("The scoped source NMI requires direct page zero.");
                    zero=true;negative=false;break;
                case 0x4B: stack.Push((pc >> 16)&255); break;
                case 0x54:
                    var destinationBank = rom.ReadByte(pc++); var sourceBank = rom.ReadByte(pc++);
                    var sourceLowBank = (sourceBank & 0x7F) < 0x40;
                    if (destinationBank is not (0 or 0x7E or 0x7F) && !(destinationBank==0x70 && cartridgeWrite is not null) ||
                        !sourceLowBank && sourceBank is not (0x7E or 0x7F) && !(sourceBank==0x70 && cartridgeRead is not null))
                        throw new Exception($"Unsupported block-move bank at {at:X6}: {sourceBank:X2}:{x:X4} -> {destinationBank:X2}:{y:X4}");
                    for (var i = 0; i <= a; i++)
                    {
                        if (sourceLowBank && x is >= 0x2000 and < 0x8000 ||
                            destinationBank == 0 && y >= 0x2000)
                            throw new Exception($"Block move outside WRAM/ROM at {at:X6}: {sourceBank:X2}:{x:X4} -> {destinationBank:X2}:{y:X4}");
                        var moved=sourceBank==0x70?cartridgeRead!((sourceBank<<16)|x)??throw new InvalidOperationException("Missing cartridge move source."):
                            sourceLowBank && x >= 0x8000 ? rom.ReadByte((sourceBank<<16)|x) : m.ReadByte(x + (sourceBank == 0x7F ? 0x10000 : 0));
                        if(destinationBank==0x70)
                        {if(cartridgeWrite!((destinationBank<<16)|y,(byte)moved)!=true)throw new InvalidOperationException("Missing cartridge move destination.");}
                        else m.WriteByte(y + (destinationBank == 0x7F ? 0x10000 : 0),moved);
                        x = (x + 1) & 65535; y = (y + 1) & 65535;
                    }
                    a = 65535; dataBank = destinationBank; break;
                case 0xEB: a = (a >> 8) | ((a & 255) << 8); zero = (a & 255) == 0; negative = (a & 128) != 0; break;
                case 0x29: Load(A() & Operand()); break;
                case 0x2D: Load(A() & Read(Word())); break;
                case 0x09: Load(A() | Operand()); break;
                case 0x0D: Load(A() | Read(Word())); break;
                case 0x0F: Load(A() | Bus(Long())); break;
                case 0x0A: { var n = A(); carry = (n & (narrow ? 128 : 32768)) != 0; Load(n << 1); break; }
                case 0x06: { var address = rom.ReadByte(pc++); var n = Read(address); carry = (n & (narrow ? 128 : 32768)) != 0; n = n << 1 & Mask(); Write(address, n); Flags(n); break; }
                case 0x0E: { var address = Word(); var n = Read(address); carry = (n & (narrow ? 128 : 32768)) != 0; n = n << 1 & Mask(); Write(address, n); Flags(n); break; }
                case 0x2A: { var n = A(); var previous = carry; carry = (n & (narrow ? 128 : 32768)) != 0; Load(n << 1 | (previous ? 1 : 0)); break; }
                case 0x26: { var address = rom.ReadByte(pc++); var n = Read(address); var previous = carry; carry = (n & (narrow ? 128 : 32768)) != 0; n = (n << 1 | (previous ? 1 : 0)) & Mask(); Write(address, n); Flags(n); break; }
                case 0x2E: { var address = Word(); var n = Read(address); var previous = carry; carry = (n & (narrow ? 128 : 32768)) != 0; n = (n << 1 | (previous ? 1 : 0)) & Mask(); Write(address, n); Flags(n); break; }
                case 0x25: Load(A() & Read(rom.ReadByte(pc++))); break;
                case 0x3D: Load(A() & Bus((dataBank << 16) | ((Word() + x) & 65535))); break;
                case 0x3F: Load(A() & Bus(Long() + x)); break;
                case 0x1F: Load(A() | Bus(Long() + x)); break;
                case 0x1D: Load(A() | Bus((dataBank << 16) | ((Word() + x) & 65535))); break;
                case 0x19: Load(A() | Bus((dataBank << 16) | ((Word() + y) & 65535))); break;
                case 0x45: Load(A() ^ Read(rom.ReadByte(pc++))); break;
                case 0x4D: Load(A() ^ Read(Word())); break;
                case 0x57: Load(A() ^ Bus(m.ReadLong(rom.ReadByte(pc++)) + y)); break;
                case 0x49: Load(A() ^ Operand()); break;
                case 0x24: { var n = Read(rom.ReadByte(pc++)); zero = (A() & n) == 0; negative = (n & (narrow ? 128 : 32768)) != 0; overflow = (n & (narrow ? 64 : 16384)) != 0; break; }
                case 0x2C: { var n = Read(Word()); zero = (A() & n) == 0; negative = (n & (narrow ? 128 : 32768)) != 0; overflow = (n & (narrow ? 64 : 16384)) != 0; break; }
                case 0x3C: { var n = Bus((dataBank << 16) | ((Word() + x) & 65535)); zero = (A() & n) == 0; negative = (n & (narrow ? 128 : 32768)) != 0; overflow = (n & (narrow ? 64 : 16384)) != 0; break; }
                case 0x89: zero = (A() & Operand()) == 0; break;
                case 0x04:
                    // TSB direct page preserves N/V/C and tests the old memory bits.
                    // The original selector9 route reaches this byte with M16;
                    // retain that width instead of forcing the nearby M8 decoding.
                    var testSetAddress = rom.ReadByte(pc++); var testSetValue = Read(testSetAddress);
                    zero = (A() & testSetValue) == 0; Write(testSetAddress, testSetValue | A()); break;
                case 0x05: Load(A() | Read(rom.ReadByte(pc++))); break;
                case 0x4A: { var n = A(); carry = (n & 1) != 0; Load(n >> 1); break; }
                case 0x6A: { var n = A(); var high = carry ? (narrow ? 128 : 32768) : 0; carry = (n & 1) != 0; Load((n >> 1) | high); break; }
                case 0x6E: { var address = Word(); var n = Read(address); var high = carry ? (narrow ? 128 : 32768) : 0; carry = (n & 1) != 0; n = (n >> 1) | high; Write(address, n); Flags(n); break; }
                case 0x66: { var address = rom.ReadByte(pc++); var n = Read(address); var high = carry ? (narrow ? 128 : 32768) : 0; carry = (n & 1) != 0; n = (n >> 1) | high; Write(address, n); Flags(n); break; }
                case 0x46: { var address = rom.ReadByte(pc++); var n = Read(address); carry = (n & 1) != 0; n >>= 1; Write(address, n); Flags(n); break; }
                case 0x4E: { var address = Word(); var n = Read(address); carry = (n & 1) != 0; n >>= 1; Write(address, n); Flags(n); break; }
                case 0xC9: { var n = Operand(); carry = A() >= n; Flags(A() - n); break; }
                case 0xC5: { var n = Read(rom.ReadByte(pc++)); carry = A() >= n; Flags(A() - n); break; }
                case 0xD5: { var n = Read((rom.ReadByte(pc++) + x) & 65535); carry = A() >= n; Flags(A() - n); break; }
                case 0xCD: { var n = Read(Word()); carry = A() >= n; Flags(A() - n); break; }
                case 0xCF: { var n = Bus(Long()); carry = A() >= n; Flags(A() - n); break; }
                case 0xDD: { var n = Bus((dataBank << 16) | ((Word() + x) & 65535)); carry = A() >= n; Flags(A() - n); break; }
                case 0xDF: { var n = Bus((Long() + x) & 0xFFFFFF); carry = A() >= n; Flags(A() - n); break; }
                case 0xD9: { var n = Bus((dataBank << 16) | ((Word() + y) & 65535)); carry = A() >= n; Flags(A() - n); break; }
                case 0xC0: { var n = IndexOperand(); carry = y >= n; zero = y == n; negative = ((y - n) & (indexNarrow ? 128 : 32768)) != 0; break; }
                case 0xCC: { var n = ReadIndex(Word()); carry = y >= n; zero = y == n; negative = ((y - n) & (indexNarrow ? 128 : 32768)) != 0; break; }
                case 0xC4: { var n = ReadIndex(rom.ReadByte(pc++)); carry = y >= n; zero = y == n; negative = ((y - n) & (indexNarrow ? 128 : 32768)) != 0; break; }
                case 0x18: carry = false; break;
                case 0x38: carry = true; break;
                case 0x69: { Add(Operand()); break; }
                case 0x6D: { Add(Read(Word())); break; }
                case 0x6F: { Add(Bus(Long())); break; }
                case 0x7D: { Add(Read(Word() + x)); break; }
                case 0x79: { Add(Bus((dataBank << 16) | ((Word() + y) & 65535))); break; }
                case 0x7F: { Add(Bus(Long() + x)); break; }
                case 0x65: { Add(Read(rom.ReadByte(pc++))); break; }
                case 0xE9: { Subtract(Operand()); break; }
                case 0xE5: { Subtract(Read(rom.ReadByte(pc++))); break; }
                case 0xED: { Subtract(Read(Word())); break; }
                case 0xFD: { Subtract(Bus((dataBank << 16) | ((Word() + x) & 65535))); break; }
                case 0xF9: { Subtract(Bus((dataBank << 16) | ((Word() + y) & 65535))); break; }
                case 0xF7: { Subtract(Bus(m.ReadLong(rom.ReadByte(pc++)) + y)); break; }
                case 0xFF: { Subtract(Bus(Long() + x)); break; }
                case 0xEF: { Subtract(Bus(Long())); break; }
                case 0xEE: { var address = Word(); var n = (Read(address) + 1) & Mask(); Write(address, n); Flags(n); break; }
                case 0xFE: { var address = (Word() + x) & 65535; var n = (Read(address) + 1) & Mask(); Write(address, n); Flags(n); break; }
                case 0xCE: { var address = Word(); var n = (Read(address) - 1) & Mask(); Write(address, n); Flags(n); break; }
                case 0xDE: { var address = (Word() + x) & 65535; var n = (Read(address) - 1) & Mask(); Write(address, n); Flags(n); break; }
                case 0x3A: Load(A() - 1); break;
                case 0x1A: Load(A() + 1); break;
                case 0xC6: { var address = rom.ReadByte(pc++); var n = (Read(address) - 1) & Mask(); Write(address, n); Flags(n); break; }
                case 0xE6: { var address = rom.ReadByte(pc++); var n = (Read(address) + 1) & Mask(); Write(address, n); Flags(n); break; }
                case 0xF6: { var address = (rom.ReadByte(pc++) + x) & 255; var n = (Read(address) + 1) & Mask(); Write(address, n); Flags(n); break; }
                case 0xC2: case 0xE2:
                    var mask = rom.ReadByte(pc++);
                    if ((mask & ~0x30) != 0) throw new Exception($"Unexpected status change at {at:X6}: {op:X2} {mask:X2}");
                    if ((mask & 32) != 0) narrow = op == 0xE2;
                    if ((mask & 16) != 0)
                    {
                        indexNarrow = op == 0xE2;
                        if (indexNarrow) { x &= 255; y &= 255; }
                    }
                    break;
                case 0x4C: pc = (pc & 0xFF0000) | rom.ReadWord(pc); break;
                case 0x6C:
                    // JMP (absolute) reads a bank-zero word, retaining the program bank.
                    var jumpPointer=Word();var jumpNarrow=narrow;narrow=false;var indirectJumpTarget=Bus(jumpPointer);narrow=jumpNarrow;
                    pc=(pc&0xFF0000)|indirectJumpTarget;break;
                case 0x5C:
                    var tail = Long();
                    if (serviceCall?.Invoke(tail) != true) { pc = tail; break; }
                    if (stack.Count == 0) { Capture(); onReturn?.Invoke(carry); registersAtReturn?.Invoke(a, x, y); return resources.ToArray(); }
                    pc = stack.Pop(); break;
                case 0xFC: case 0x7C:
                    var jumpTable = Word(); var jumpTarget = (pc & 0xFF0000) | rom.ReadWord((pc & 0xFF0000) + ((jumpTable + x) & 65535));
                    if (op == 0xFC) stack.Push(pc);
                    pc = jumpTarget; break;
                case 0x80: { var delta = (sbyte)rom.ReadByte(pc++); pc += delta; break; }
                case 0xE0: { var n = IndexOperand(); carry = x >= n; zero = x == n; negative = ((x - n) & (indexNarrow ? 128 : 32768)) != 0; break; }
                case 0xE4: { var n = ReadIndex(rom.ReadByte(pc++)); carry = x >= n; zero = x == n; negative = ((x - n) & (indexNarrow ? 128 : 32768)) != 0; break; }
                case 0xEC: { var n = ReadIndex(Word()); carry = x >= n; zero = x == n; negative = ((x - n) & (indexNarrow ? 128 : 32768)) != 0; break; }
                case 0x22:
                    var target = Long();
                    if (serviceCall?.Invoke(target) == true) break;
                    if (target == 0x0087F9)
                    {
                        resources.Add(new((byte)A()));
                        if (executeResourceLists) { stack.Push(pc); pc = target; }
                    }
                    else if (target == 0x008954 && !executePaletteResources) resources.Add(new((byte)A(), y));
                    else { stack.Push(pc); pc = target; }
                    break;
                case 0x20:
                    var subroutine = Word();
                    if (serviceCall?.Invoke((pc & 0xFF0000) | subroutine) == true) break;
                    // IDA83:B6A5/B786/CB81: recruitment facing and script49's native47 story gate.
                    // Execute838000 with its real JSR bytes, retaining flags and pointers.
                    if(subroutine==0x8000 && at==0x03B6A5 && m.ReadByte(0x1A0)==5 && m.ReadByte(0x1648)>=128 &&
                        (A()==0 && m.ReadByte(0x1D8) is >=6 and <=9 || A()==0x47 && m.ReadByte(0x1D8)==0x49))
                    {
                        if(rom.ReadWord(pc+A()*2)!=(A()==0?0xB786:0xCB81))throw new Exception("Unexpected original Earth story native target.");
                        stack.Push(((pc-1)>>8)&255);stack.Push((pc-1)&255);pc=0x038000;break;
                    }
                    // IDA83:A3C4/A3D0/A6E4: original interior dialogue/shop phase tables.
                    if(subroutine==0x8000 && at is 0x03A3C4 or 0x03A3D0 or 0x03A6E4)
                    {
                        int[] callbacks=at switch
                        {
                            0x03A3C4=>[0xA3CD,0xA6E1,0xAB4D],
                            0x03A3D0=>[0xA3E3,0xA3F3,0xA421,0xA427,0xA48F,0xA578,0xA66B,0xA6BA],
                            _=>[0xA6FD,0xA71E,0xA73B,0xA854,0xA889,0xA6FD,0xA8E0,0xA8F7,0xA9C1,0xA9CB,0xA9FB]
                        };
                        if((uint)A()>=callbacks.Length || rom.ReadWord(pc+A()*2)!=callbacks[A()])
                            throw new Exception($"Unmapped original shop dispatch at{at:X6}, selector{A():X2}.");
                        stack.Push(((pc-1)>>8)&255);stack.Push((pc-1)&255);pc=0x038000;break;
                    }
                    if(subroutine==0xBF44 && at==0x019848)
                    {
                        // IDA81:9845: once Run is disabled, the original
                        // three-entry menu has Atk, Item and Menu. Preserve
                        // BF44's original flags and inline JSR return.
                        if(A()>2)throw new Exception("Unmapped three-entry battle menu selection.");
                        stack.Push(((pc-1)>>8)&255);stack.Push((pc-1)&255);pc=0x01BF44;break;
                    }
                    if(subroutine==0xBF44 && at==0x01EB76)
                    {
                        // IDA81:EB73: Escape has only EB7F/EB96/DDCF.
                        // Its field use must retain BF44's real registers,
                        // flags and inline return before starting script48.
                        if(A()>2)throw new Exception("Unmapped Escape item phase.");
                        stack.Push(((pc-1)>>8)&255);stack.Push((pc-1)&255);pc=0x01BF44;break;
                    }
                    if(subroutine==0xBF44 && at is 0x01DE13 or 0x01DE7F or 0x01E01E or 0x01E1D6 or 0x01E069 or 0x01E127 or 0x01ECAD or 0x01ECF0)
                    {
                        // IDA81:DE10: raw01's four phases select a living
                        // target, restore up to50HP and consume the item.
                        if(at==0x01DE13 && A()>3)throw new Exception("Unmapped raw01 healing phase.");
                        // IDA81:DE7C: raw03 uses DE8A/DEA6/DD54/DDCF to
                        // select a KI target, restore it and consume the item.
                        if(at==0x01DE7F && A()>3)throw new Exception("Unmapped raw03 KI recovery phase.");
                        // IDA81:E01B: Korin's four HP/KI restoration and consumption phases.
                        // Execute BF44 itself, including its flags and inline JSR return.
                        if(at==0x01E01E && A()>3)throw new Exception("Unmapped Korin restoration phase.");
                        // IDA81:E1D3 has six Shenron phases. Its original
                        // E04D restoration loop and party iteration recover
                        // each actor before the shared item teardown.
                        if(at==0x01E1D6 && A()>5)throw new Exception("Unmapped Shenron recovery phase.");
                        // IDA81:E066 has exactly four phases: E074 grants
                        // the selected actor's card flags, DD54 waits for
                        // acknowledgement, DDCF consumes, E0AB refuses reuse.
                        if(at==0x01E069 && A()>3)throw new Exception("Unmapped raw09 card-affinity phase.");
                        // IDA81:E124: ChiChi has E130/E0C3/DDCF phases.
                        // E130 converts only the selected real compact card to KI.
                        if(at==0x01E127 && A()>2)throw new Exception("Unmapped ChiChi card-conversion phase.");
                        // IDA81:ECED: Joker28 has ECF9/E0C3/DDCF phases;
                        // execute the original8/8/class7 conversion and teardown.
                        if(at==0x01ECF0 && A()>2)throw new Exception("Unmapped Joker card-conversion phase.");
                        // IDA81:8C7A substitutes1B for Launch09 when RNG2F&3==0.
                        // ECAA has four original ECB8/ECC2/ECD7/DDCF phases.
                        if(at==0x01ECAD && A()>3)throw new Exception("Unmapped Launch alternate effect phase.");
                        stack.Push(((pc-1)>>8)&255);stack.Push((pc-1)&255);pc=0x01BF44;break;
                    }
                    // IDA83:AD68/8000 and81:A3F6/BF44: Dodoria's earned
                    // actor path/native09 flight use the original inline dispatcher.
                    // IDA83:EA7D -> EE2A restores Goku for map14; EA7F -> EE73
                    // is the actual map15 ship-training-room reconstruction entry.
                    // IDA83:EA75 -> ED9C restores Namek on map10(hex),16(decimal),
                    // after the earned final ship-training return.
                    // IDA83:B74A/B74C/B74E -> CD10/CD2E/CDC5: script45 native51
                    // advances the travel day, native52 awards weighted training growth,
                    // and native53 prepares its counters. Execute the original dispatcher.
                    // IDA83:D555 -> D579: original training script45 battle-entry RTL.
                    // IDA83:B716 -> C63A: script45's earned day-five native37
                    // requests scene06/fade82 using the original dispatcher.
                    // IDA83:D563 -> DA99: Piccolo script4C training-entry callback.
                    // IDA83:B6FA -> C214: native29 preserves the Namek
                    // roster/party records and orders the actual Goku party.
                    // IDA83:B71A/B71C map NPC37 native39/3A to C66E/C695.
                    // Execute original fusion flag/camera and actual BP retention/roster
                    // routines with838000 pointers/flags; never assign a power multiplier.
                    // Execute03:8000 itself before its original callbacks.
                    // IDA83:B766 -> D063: script2F native5F uses the original
                    // dispatcher after the earned Ginyu introduction. Adjacent mapped
                    // native60/61 atD09C/D0AC remove items and restore objects;
                    // native5C atD003 restores the original scripted encounter metadata.
                    // IDA83:EA52's map16 entry selects EE74, which prepares
                    // script35 after cinematic12. Execute838000 itself for
                    // its pointers, byte accumulator and word index flags.
                    // IDA83:E0A4 dispatches battle-introduction phases0..4
                    // through the same original838000 inline table.
                    if(subroutine==0x8000 && at is 0x03DAAD or 0x03D4C8 && A()==0x43 && m.ReadByte(0x1D8)==0x43 &&
                        m.ReadByte(0x1DB)==3 && m.ReadByte(0x1D6)==0 && m.ReadByte(0xEA3)==0x1B)
                    {
                        // IDA83:DB36/D551: the ordinary King Kai duel uses
                        // DB50's real introduction and D8C7's encounter1B return.
                        // Run838000 itself, retaining its inline return/flags.
                        if(rom.ReadWord(pc+0x43*2)!=(at==0x03DAAD?0xDB50:0xD8C7))
                            throw new Exception("Unexpected original King Kai duel restore target.");
                        stack.Push(((pc-1)>>8)&255);stack.Push((pc-1)&255);pc=0x038000;break;
                    }
                    if (subroutine == 0x8000 && (at is 0x03AD6B or 0x03ADFE or 0x03D92E or 0x03E0A4 || at == 0x03B6A5 && A() is 9 or 0x29 or 0x37 or 0x39 or 0x3A or 0x51 or 0x52 or 0x53 or 0x5C or 0x5F or 0x60 or 0x61 || at==0x03B6A5 && m.ReadByte(0x1D8) is 0x3E or 0x40 && A()==0x12 || at==0x03B6A5 && m.ReadByte(0x1D8)==0x3C && A() is 0x33 or 0x38 or 0x5A or 0x5D or 0x5E or 0x65 or 0x66 || at==0x03EA52 && A() is 0x10 or 0x14 or 0x15 or 0x16 || at==0x03D4C8 && A() is 0x45 or 0x4C || at is 0x03DAAD or 0x03D4C8 && A() is 0x3C or 0x3D or 0x3E or 0x3F && m.ReadByte(0x1D8)==A() || at is 0x03DAAD or 0x03D4C8 && A()==0x40 && m.ReadByte(0x1D8)==0x40 || m.ReadByte(0x1D8)==0x40 && (at is 0x03DA4E or 0x03E217 && A()<=1 || at==0x03B6A5 && A()==0x3C) || m.ReadByte(0x1D8)==0x3F && (at is 0x03DC52 or 0x03DA28 or 0x03C73A or 0x03E153 || at==0x03B6A5 && A() is 0x3B or 0x12)) ||
                        subroutine == 0xBF44 && at is 0x01A3F9 or 0x01EBE7 or 0x01D767 or 0x01DB55 or 0x01E2A8 or 0x01EC54)
                    {
                        // IDA83:DB30 maps script40 introduction to the actual DB50 callback.
                        if(at is 0x03DAAD or 0x03D4C8 && A()==0x40 && rom.ReadWord(pc+0x40*2)!=(at==0x03DAAD?0xDB50:0xDA4B))
                            throw new Exception("Unexpected original40 introduction target.");
                        // IDA83:DA51/E21A: script40 phase tables retain the original838000 flags and callback return.
                        if(at is 0x03DA4E or 0x03E217 && (A()>1 || rom.ReadWord(pc+A()*2)!=(at==0x03E217?0xE21E:A()==0?0xDA55:0xDA63)))
                            throw new Exception("Unexpected original40 phase callback target.");
                        if(at==0x03B6A5 && m.ReadByte(0x1D8)==0x40 && A()==0x3C && rom.ReadWord(pc+0x3C*2)!=0xC7D1)
                            throw new Exception("Unexpected original40 native3C target.");
                        // IDA83:DB2A/D545: first3D chase uses realDB50/D9D7 callbacks.
                        if(at is 0x03DAAD or 0x03D4C8 && A()==0x3D && rom.ReadWord(pc+0x3D*2)!=(at==0x03DAAD?0xDB50:0xD9D7))
                            throw new Exception("Unexpected original3D chase dispatch target.");
                        // IDA83:DB2E/D549 maps3F toDC4F/DA25. Their inline
                        // phase tables and native3B use the actual838000 helper.
                        if(at is 0x03DAAD or 0x03D4C8 && A()==0x3F && rom.ReadWord(pc+0x3F*2)!=(at==0x03DAAD?0xDC4F:0xDA25))
                            throw new Exception("Unexpected original3F battle dispatch target.");
                        if(at is 0x03DC52 or 0x03DA28 or 0x03C73A or 0x03E153)
                        {
                            if(A()>4)throw new Exception("Unmapped original3F callback phase.");
                            var expected=(at,A()) switch
                            {
                                // IDA83:E156: actual header callback table,executed through838000.
                                (0x03E153,0)=>0xE160,(0x03E153,1)=>0xE183,(0x03E153,2)=>0xE187,
                                (0x03E153,3)=>0xE190,(0x03E153,_)=>0xE1C8,
                                (0x03DC52,0)=>0xDC5F,(0x03DC52,1)=>0xDC67,(0x03DC52,2)=>0xDC74,
                                (0x03DC52,_)=>0xDC94,
                                (0x03DA28,0 or 1)=>0xDA35,(0x03DA28,2)=>0xDA43,(0x03DA28,_)=>0xDA4A,
                                (_,0)=>0xC747,(_,1 or 3)=>0xC788,(_,2)=>0xC7A0,_=>0xC7C0
                            };
                            if(rom.ReadWord(pc+A()*2)!=expected)throw new Exception("Unexpected original3F phase table target.");
                        }
                        if(at==0x03B6A5 && m.ReadByte(0x1D8) is 0x3F or 0x40 && A()==0x12 && rom.ReadWord(pc+0x12*2)!=0xBA71)
                            throw new Exception("Unexpected original3F native12 target.");
                        if(at==0x03B6A5 && A()==0x3B && rom.ReadWord(pc+0x3B*2)!=0xC727)
                            throw new Exception("Unexpected original native3B target.");
                        if(at==0x03AD6B && A()>2 || at==0x03ADFE && A()>3 || at is 0x03D92E or 0x03E0A4 && A()>4 || at==0x01A3F9 && A()>6)
                            throw new Exception($"Unmapped Dodoria story phase at{at:X6}:{A():X2}.");
                        // IDA81:EBE4..EBED: D. Radar has two original phases;
                        // execute BF44 itself with the original inline JSR return.
                        if(at==0x01EBE7 && A()>1)throw new Exception("Unmapped original D. Radar phase.");
                        // IDA81:D764..D7B4: dialogue callback0E flashes fixed color
                        // through phases D770/D782/D7AD. Run the actual BF44,
                        // original timer, PPU writes and consumed inline return.
                        if(at==0x01D767 && A()>2)throw new Exception("Unmapped original dialogue color-flash phase.");
                        // IDA81:DB52..DB81: final training dialogue's two sound
                        // phases DB5C/DB6B execute the original BF44 inline return.
                        if(at==0x01DB55 && A()>1)throw new Exception("Unmapped original training dialogue sound phase.");
                        // IDA81:E2A5 item0F uses eleven original phases,
                        // including its earned all-card Ki wish. Execute BF44
                        // and the immutable table rather than assigning cards.
                        if(at==0x01E2A8 && A()>10)throw new Exception("Unmapped original wish-card phase.");
                        // Original01:EC51 Turtle runs EC5D/EC7C/DDCF.
                        // Execute its real card swap, flash and consumption.
                        if(at==0x01EC54 && A()>2)throw new Exception("Unmapped original Turtle-card phase.");
                        stack.Push(((pc-1)>>8)&255);stack.Push((pc-1)&255);
                        pc=(pc&0xFF0000)|subroutine;break;
                    }
                    if(subroutine==0xBF44 && at==0x01D6F4)
                    {
                        // IDA81:D6F1: message event0D's five healing phases.
                        // Execute BF44 itself with the actual inline JSR return;
                        // original D718 restores HP/KI and D701..D75B own fades.
                        if((A()&255)>4)throw new Exception("Unmapped original healing phase.");
                        stack.Push(((pc-1)>>8)&255);stack.Push((pc-1)&255);pc=0x01BF44;break;
                    }
                    if (subroutine == 0xBF44 && at is 0x01A4F2 or 0x0188AB or 0x018A8F or 0x0190C7 or 0x01939E or 0x01A2CA or 0x01A32D or 0x01C311 or 0x01D0A9 or 0x01DC63 or 0x01EB76 or 0x01A1DD or 0x019921 or 0x01980D or 0x01DE49 or 0x01DFCF or 0x01E152 or 0x01A3F9 or 0x01A427 or 0x01DF06 or 0x01DED0 or 0x01EB4B or 0x01ED31 or 0x01D438 or 0x0196D0 or 0x0189CA or 0x018F84)
                    {
                        // IDA 81:96CD..970D: Save confirmation, slot write, acknowledgement.
                        if (at == 0x0196D0 && A() > 2) throw new Exception("Unmapped Save menu phase.");
                        // IDA81:89C7/8F81: seven original takeoff/landing phases.
                        if (at is 0x0189CA or 0x018F84 && (A()&255)>6)throw new Exception("Unmapped original flight phase.");
                        // Item04 (Puar): 01:DECD's four original KI phases.
                        if (at == 0x01DED0 && A() > 3) throw new Exception("Unmapped Puar KI phase.");
                        // Item14 (Moon): confirmation, original C35 bit3, consumption.
                        if (at == 0x01EB4B && A() > 2) throw new Exception("Unmapped Moon phase.");
                        // Item1D (Piccolo): five original card-change menu phases.
                        if (at == 0x01ED31 && A() > 4) throw new Exception("Unmapped Piccolo card phase.");
                        // IDA81:D43B..D4A2 holds52 original dialogue callbacks. Keep
                        // the four historical shortcut forms; execute other callbacks
                        // through actual BF44 with its two-byte inline JSR return.
                        if(at==0x01D438 && (A()&255) is not(0 or 2 or 0x32 or 0x0C))
                        {
                            // Callback33 at D4A1 selects DBD6 (STZ1BC/JMPD56B),
                            // used by the earned first-Frieza caption16.
                            if((A()&255)>51)throw new Exception($"Unmapped dialogue callback {A():X2}.");
                            stack.Push(((pc-1)>>8)&255);stack.Push((pc-1)&255);pc=0x01BF44;break;
                        }
                        // This source helper consumes its JSR return and dispatches through the inline table.
                        var index = (A() * 2) & 255; narrow = true; x &= 255; y = (index + 2) & 255;
                        m.WriteWord(0x2A, pc - 1); m.WriteByte(0x2C, 1);
                        m.WriteWord(0x2D, rom.ReadWord(pc + index));
                        if (at == 0x0196D0) { indexNarrow = false; carry = false; Load(m.ReadByte(0x2E)); }
                        if (at is 0x0189CA or 0x018F84) { indexNarrow=false;carry=false;Load(m.ReadByte(0x2E)); }
                        if (at == 0x01D438 && index is 0 or 4)indexNarrow=false;
                        if (at == 0x01D438 && index is 0 or 4 or 0x18) { carry = false; Load(m.ReadByte(0x2E)); }
                        pc = 0x010000 | m.ReadWord(0x2D);
                    }
                    else if (subroutine == 0x8000 && at == 0x0388CA)
                    {
                        // 03:8000 consumes its return and writes the dispatch pointer.
                        var index = (A() * 2) & 255; narrow = true; x &= 255; y = (index + 2) & 255;
                        m.WriteWord(0x2A, pc - 1); m.WriteByte(0x2C, 3);
                        m.WriteWord(0x2D, rom.ReadWord(pc + index)); pc = 0x030000 | m.ReadWord(0x2D);
                    }
                    else if (subroutine == 0x8000)
                    {
                        // IDA83:E817/E8B0: Continue setup has two phases and
                        // slot control has five. Retain838000's actual flags.
                        var continueDispatch=at is 0x03E814 or 0x03E8AD;
                        if(at==0x03E814 && A()>1 || at==0x03E8AD && A()>4)throw new Exception("Unmapped original Continue phase.");
                        if (at == 0x03F5FD && A() > 3) throw new Exception("Unmapped cave boulder phase.");
                        if(at is 0x03B0C9 or 0x03B116)narrow=true; // Original03:8000 starts SEP30 before selecting the inline target.
                        if(at is 0x03DAAD or 0x03D4C8 or 0x03DCC1 or 0x03DB77 or 0x03DDB0 && (A()&255)==0)narrow=true;
                        if(at==0x03B0C9 && A()>2 || at==0x03B116 && A()>3)throw new Exception("Unmapped original scripted movement phase.");
                        if(at==0x03BF62 && A()>2)throw new Exception("Unmapped original Guru-house lift phase.");
                        if(at==0x03C295 && A()>6)throw new Exception("Unmapped original cave victory dialogue phase.");
                        if(at==0x03D149 && A()>1)throw new Exception("Unmapped original Guru flash phase.");
                        if(at==0x03BFF6 && A()>3)throw new Exception("Unmapped original post-Guru story phase.");
                        if(at==0x03C0D7 && A()>1 || at==0x03C11F && A()>2)throw new Exception("Unmapped original post-Zarbon story phase.");
                        if(at==0x03F887 && A()>4)throw new Exception("Unmapped original script34 summoning restore phase.");
                        if(at==0x03C2F7 && A()>1)throw new Exception("Unmapped original native30 encounter phase.");
                        if (A() is < 1 or > 4 && !(at == 0x03EA52 && A() is 0 or 5 or 7 or 9 or 0x0B or 0x18) &&
                            !(at == 0x039599 && A() is >= 0 and <= 3) &&
                            !(at == 0x03CBA9 && A() is 0 or 1) &&
                            !(at == 0x03D692 && A() is >= 0 and <= 11) &&
                            !(at == 0x03DAAD && A() is 0x11 or 0x19 or 0x1A or 0x28 or 0x2E or 0x2F or 0x30 or 0x31 or 0x32 or 0x33 or 0x34 or 0x36 or 0x37 or 0x38 or 0x3A or 0x3B or 0x4C) &&
                            !(at is 0x03DAAD or 0x03D4C8 or 0x03DCC1 or 0x03DB77 or 0x03DDB0 && A()==0) &&
                            !(at == 0x03DB77 && A() is 5 or 6 or 7 or 10 or 11) &&
                            !(at == 0x03DDB0 && A() is 5 or 6 or 7 or 10 or 11) &&
                            !(at == 0x03DCC1 && A() == 8) &&
                            !(at == 0x03DFA2 && A() is >= 0 and <= 3) &&
                            !(at == 0x03DFE8 && A() is >= 0 and <= 5) &&
                            !(at == 0x03B6A5 && A() is 7 or >= 9 and <= 12 or >= 0x0F and <= 0x12 or 0x13 or 0x14 or 0x17 or 0x18 or 0x19 or 0x1A or 0x1B or 0x1C or 0x1D or 0x1F or 0x20 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 or 0x2A or 0x2D or 0x2E or 0x38 or 0x42 or 0x49 or 0x4B or 0x4C or 0x4D or 0x4F or 0x50 or 0x55 or 0x58 or 0x59 or 0x5A or 0x5B or 0x5D or 0x63 or 0x65 or 0x67 or 0x69 or 0x6A or 0x6B or 0x6D or 0x35 or 0x36) &&
                            !(at == 0x03BA81 && A() is >= 0 and <= 4) &&
                            !(at == 0x03BE09 && A() is >= 0 and <= 6) &&
                            !(at == 0x03BF62 && A() is >= 0 and <= 2) &&
                            !(at == 0x03BFF6 && A() is >= 0 and <= 3) &&
                            !(at == 0x03C0D7 && A() is 0 or 1) &&
                            !(at == 0x03C11F && A() is >= 0 and <= 2) &&
                            !(at == 0x03C295 && A() is >= 0 and <= 6) &&
                            !(at == 0x03D149 && A() is 0 or 1) &&
                            !(at == 0x03BD59 && A() is 0 or 1) &&
                            !(at == 0x03B3DE && A() == 0) &&
                            !(at == 0x03B116 && A() == 0) &&
                            !(at == 0x03B0C9 && A() == 0) &&
                            !(at == 0x03F5FD && A() is >= 0 and <= 3) &&
                            !(at == 0x03D4C8 && A() is 0x11 or 0x19 or 0x1A or 0x28 or 0x2E or 0x2F or 0x30 or 0x31 or 0x32 or 0x33 or 0x34 or 0x36 or 0x37 or 0x38 or 0x3A or 0x3B or 0x43 or 0x4C) &&
                            !(at == 0x03CC39 && A() is >= 0 and <= 2) &&
                            !(at == 0x03F887 && A() == 0) &&
                            !(at == 0x03C2F7 && A() is 0 or 1) &&
                            !(at == 0x03B6A5 && A() is 0x2F or 0x30 or 0x32 or 0x33 or 0x34 or 0x62 or 0x68) &&
                            !(at is 0x03C474 or 0x03C4D9 && A() is >=0 and <=1) && !continueDispatch)
                            throw new Exception($"Unmapped restore dispatch at {at:X6}, selector {A():X2}");
                        var selector = A(); var mappedTarget = rom.ReadWord(pc + selector * 2);
                        // IDA83:EA85 -> EEE2 (map18/script3B). Preserve838000's
                        // REP10 and target-high-byte flags for this real map callback.
                        if(at==0x03EA52 && selector==0x18 && mappedTarget!=0xEEE2)throw new Exception("Unexpected original map18 initializer callback.");
                        var saiyanDispatch = at is 0x03DB77 or 0x03DDB0 or 0x03DCC1 or 0x03DFA2 or 0x03DFE8 ||
                            // IDA83:DAAD/D4C8 also maps western cave script28 to
                            // common palette setup DB50 and battle RTL D579.
                            // Script2E uses83:DB0C -> DBD8 (locked intro EC)
                            // and83:D527 -> D8B8; execute their actual ROM flags.
                            // Script2F uses83:DB0E -> DB50 and83:D529 -> D579.
                            // Script30 uses83:DB10 -> DB50 and83:D52B -> D579.
                            // Script32 uses83:DB14 -> DBE3 and83:D52F -> D8DB.
                            // IDA83:DB16/D531: script33 maps to DB50/D8F5.
                            // IDA83:DB18/D533 maps script34 to DB50/D8D2.
                            // IDA83:DB1C/D537: script36 selects DC04/D8B8;
                            // execute the original intro flag and party setup.
                            // Encounter51 follows the actual original introduction.
                            // Preserve the original03:8000 pointer/accumulator flags.
                            // IDA83:DB1E/D539 maps earned NPC5C script37 to DB50/D579.
                            // IDA83:DB20/D53B maps script38 to DB50/D579.
                            // IDA83:DB24/D53F maps earned post-fusion3A to DC21/D92B;
                            // D92E executes838000 for five real battle/camera phases.
                            // Exact IDA83:DB26/D541: map18's script3B selects
                            // the existing common palette DB50 and RTL D579.
                            at is 0x03DAAD or 0x03D4C8 && selector is 0x11 or 0x19 or 0x1A or 0x28 or 0x2E or 0x2F or 0x30 or 0x31 or 0x32 or 0x33 or 0x34 or 0x36 or 0x37 or 0x38 or 0x3A or 0x3B or 0x4C;
                        var movementDispatch=at is 0x03B0C9 or 0x03B116 || at is 0x03DAAD or 0x03D4C8 or 0x03DCC1 or 0x03DB77 or 0x03DDB0 && selector==0;
                        // IDA83:B772 maps native65 to D144, whose inline phase
                        // table atD14C selects D150/D16F. B75C/B75E map
                        // native5A/5B to CF8C/CFBA; execute the actual ROM.
                        // IDA83:B776 maps native67 to D1BF. Its post-Piccolo
                        // party preparation executes with the actual dispatcher flags.
                        // IDA83:EA52 selects83:ECEF for map0B and retains the
                        // original03:8000 accumulator, carry and index flags.
                        // IDA83:B6E2 maps native1D to BEA0 (LDA04/JMPBC33),
                        // removing the type4 Dragon Ball after earned script1D dialogue.
                        // IDA03:B6E8 maps native20 to BEB8, the original cave
                        // switch-order routine; retain the actual03:8000 flags.
                        // IDA83:B6E6 maps fairy native1F to BEAE (OR0183,164F);
                        // native07 maps to B824 (scene00 reconstruction). Execute
                        // their ROM instructions with actual03:8000 flags/pointers.
                        // Inline table83:B6A8 gives native22 atB6EC -> BF5D
                        // with lift phases BF6B/BF91/BFB4 (table atBF65), and
                        // native23 atB6EE -> BFBD returning to house3F,
                        // native24 atB6F0 -> BFD3:
                        // house3F/scene01/fadeA1/type03 request. Execute the
                        // actual ROM callback with03:8000's pointer/flags.
                        // IDA83:B6F2 maps native25 to BFF1. Its actual inline
                        // phase tableBFF9 selects C001/C04C/C0A3/C0AA.
                        // IDA83:B6F4/B6F6 map native26/27 to C0D2/C11A.
                        // Their phase tables C0DA/C122 restore map10 and
                        // prepare the original five-actor scene08 request.
                        // IDA83:B72C maps Escape native42 to CA2D; execute the real fade/request routine.
                        // IDA83:B752 maps native55 to CE25: scan live enemy HP
                        // in slots20/40, clear the corresponding173 story bit
                        // and complete the original native callback via93FA.
                        // IDA83:B762 maps native5D to D012.
                        // Execute original camera/spawn writes
                        // with the actual03:8000 table pointers and flags.
                        // IDA83:B6FC maps native2A to C229, which calls the
                        // original E4D1/E419 roster services after cinematic11.
                        // Preserve03:8000's actual pointer and register flags.
                        // IDA83:B702/B704 map native2D/2E to C27D/C290.
                        // C295 dispatches phases0..6 through C2A6/C2C7/C2D9;
                        // execute the original messages, counters and actor cleanup.
                        // IDA83:B77E/B782 maps script38 native6B/6D to
                        // D2AB/D2D0: restore original party coordinates and flags.
                        // IDA83:B712/B714 native35/36 -> C522/C5D2 owns
                        // Piccolo party restoration and original roster ordering.
                        var arrivalDispatch = at == 0x03EA52 && selector is 9 or 0x0B or 0x18 || at == 0x03B6A5 && selector is 7 or 0x13 or 0x14 or 0x17 or 0x18 or 0x19 or 0x1A or 0x1B or 0x1C or 0x1D or 0x1F or 0x20 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 or 0x2A or 0x2D or 0x2E or 0x42 or 0x49 or 0x4C or 0x4D or 0x55 or 0x58 or 0x59 or 0x5A or 0x5B or 0x5D or 0x63 or 0x65 or 0x67 or 0x69 or 0x6A or 0x6B or 0x6D or 0x35 or 0x36 || at is 0x03BA81 or 0x03BD59 or 0x03F5FD or 0x03BE09 or 0x03BF62 or 0x03BFF6 or 0x03C0D7 or 0x03C11F or 0x03C295 or 0x03D149;
                        // IDA83:F88A gives script34 restore phases0..4:
                        // F894/F97D/F9A8/F9A9/F9CC. Use actual838000 flags,
                        // direct-page pointers and REP10 index width.
                        var summoningDispatch=at==0x03F887 && selector<=4;
                        // IDA83:B706 maps native2F to C2E2's scene08 request;
                        // B76C maps62 to D0CA's actual actor/camera preparation.
                        // B708 maps30 to C2F2; C2F7 phases0/1 select C2FE/C32B.
                        // Preserve838000's pointers, flags and REP10 for each.
                        // IDA83:B778 maps earned script34 native68 to D250:
                        // execute original item21..27 removal and the recorded
                        // six-round bonus flag, with838000's REP10/flags.
                        // IDA83:B70C/B70E/B710 map the post-victory32/33/34
                        // callbacks to C46F/C4B2/C4D4. C474/C4D9 select their
                        // original two phases; execute actual message, party
                        // scan and timed color/actor effects with838000 flags.
                        var summoningRequestDispatch=at==0x03B6A5 && (selector is 0x2F or 0x30 or 0x32 or 0x33 or 0x34 or 0x62 or 0x68 ||
                            selector==0x12 && m.ReadByte(0x1D8)==0x34 && m.ReadWord(0x1DC)==153 && m.ReadByte(0x1A0)==11 && m.ReadByte(0x1E5)==17) || at is 0x03C2F7 or 0x03C474 or 0x03C4D9 && selector<=1;
                        if (at is 0x03EA52 or 0x039599 or 0x03CBA9 or 0x03D692 || saiyanDispatch || arrivalDispatch || movementDispatch || summoningDispatch || summoningRequestDispatch || continueDispatch)
                        {
                            // Actual 03:8000 leaves the inline return/table pointers in direct page.
                            var index = (A() * 2) & 255; narrow = true; x &= 255; y = (index + 2) & 255;
                            m.WriteWord(0x2A, pc - 1); m.WriteByte(0x2C, 3);
                            m.WriteWord(0x2D, rom.ReadWord(pc + index));
                            // 03:8000's ASL sets carry; its final byte LDA leaves
                            // the target high byte in A and supplies N/Z before JMP.
                            if (saiyanDispatch || arrivalDispatch) { carry = (selector & 128) != 0; Load(mappedTarget >> 8); }
                            if(at==0x03EA52 && selector==0x18)indexNarrow=false;
                            if(movementDispatch || summoningDispatch || summoningRequestDispatch || continueDispatch){indexNarrow=false;carry=(selector&128)!=0;Load(mappedTarget>>8);}
                        }
                        pc = 0x030000 | mappedTarget;
                    }
                    else if (subroutine == 0xBF44) throw new Exception($"Unlisted inline dispatcher caller {at:X6}, selector {A():X2}");
                    else { stack.Push(pc); pc = (pc & 0xFF0000) | subroutine; }
                    break;
                case 0xF0: case 0xD0: case 0x10: case 0x30: case 0x90: case 0xB0: case 0x50: case 0x70:
                    var distance = (sbyte)rom.ReadByte(pc++);
                    if (op switch { 0xF0 => zero, 0xD0 => !zero, 0x10 => !negative, 0x30 => negative, 0x90 => !carry, 0x50 => !overflow, 0x70 => overflow, _ => carry }) pc += distance;
                    break;
                case 0x60: case 0x6B:
                    if (stack.Count == 0) { Capture(); onReturn?.Invoke(carry); registersAtReturn?.Invoke(a, x, y); return resources.ToArray(); }
                    pc = stack.Pop(); break;
                default: throw new Exception($"Unexpected restore opcode {op:X2} at {at:X6}");
            }
        }
        throw new Exception($"Story restoration exceeded the bounded instruction count at {pc:X6}, stack {stack.Count}, A={A():X4}, X={x:X4}, Y={y:X4}");
    }
}

