using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

    internal sealed class OriginalFieldSourceBus(OriginalEffectData data, EffectVmMemory memory,
        OriginalVideoMemory video, byte[]? restoredDma = null, int restoredCgramAddress = 0)
    {
        internal List<OriginalVideoRegisterWrite> Writes { get; } = [];
        private readonly byte[] dma = restoredDma is { Length: 0x80 } ? restoredDma.ToArray() : new byte[0x80];
        private int cgramAddress = restoredCgramAddress;
        internal byte[] CaptureDma() => dma.ToArray();
        internal int CgramAddress => cgramAddress;
        // A resource helper has already performed its video transfers. Retain
        // its register trace and DMA configuration without replaying those transfers.
        internal void RecordCompletedResource(IReadOnlyList<OriginalVideoRegisterWrite> writes)
        {
            foreach(var write in writes)
            {
                Writes.Add(write);
                if(write.Address is >=0x4300 and <0x4380)dma[write.Address-0x4300]=write.Value;
            }
        }
        internal void Port(int address, int value)
        {
            Writes.Add(new(address, (byte)value));
            if (address is >= 0x4300 and < 0x4380) { dma[address - 0x4300] = (byte)value; return; }
            switch (address)
            {
                case 0x420C: video.HdmaEnable = (byte)value; break;
                case 0x2115: video.SetVramAddress(video.VramWordAddress, (byte)value); break;
                case 0x2116: video.SetVramAddress((ushort)((video.VramWordAddress & 0xFF00) | value), video.VramControl); break;
                case 0x2117: video.SetVramAddress((ushort)((video.VramWordAddress & 255) | value << 8), video.VramControl); break;
                case 0x2118: case 0x2119: video.WriteVramPort(address == 0x2119, (byte)value); break;
                case 0x2121: cgramAddress = (value & 255) * 2; break;
                case 0x2122: WriteCgram((byte)value); break;
                case 0x420B:
                    for (var channel = 0; channel < 8; channel++)
                    {
                        if ((value & (1 << channel)) == 0) continue;
                        var offset = channel * 16; var control = dma[offset]; var length = dma[offset + 5] | dma[offset + 6] << 8;
                        var source = dma[offset + 2] | dma[offset + 3] << 8; var bank = dma[offset + 4];
                        if (control == 0 && dma[offset + 1] == 4 && length == 0x220 && source == 0x400 && bank == 0)
                        { video.UploadOam(memory.Bytes.Span.Slice(0x400, 0x220)); continue; }
                          if (control == 0 && dma[offset + 1] == 0x22 && length == 0x200 && source == 0x200 && bank == 0)
                          { video.UploadPalette(memory.Bytes.Span.Slice(0x200, 0x200)); cgramAddress = 0; continue; }
                          if (control == 0 && dma[offset + 1] == 0x22 && length > 0)
                          {
                              for (var i = 0; i < length; i++)
                              {
                                  var sourceAddress = (source + i) & 0xFFFF;
                                  var next = bank is 0x7E or 0x7F ?
                                      (byte)memory.ReadByte((bank == 0x7F ? 0x10000 : 0) + sourceAddress) :
                                      bank == 0 && sourceAddress < 0x8000 ? (byte)memory.ReadByte(sourceAddress) :
                                      data.ReadByte((bank << 16) | sourceAddress);
                                  WriteCgram(next);
                              }
                              cgramAddress &= 0x1FF;
                              continue;
                          }
                          if (control == 0 && dma[offset + 1] is 0x18 or 0x19 && length > 0 && bank is 0 or 0x7E or 0x7F)
                          {
                              for (var i = 0; i < length; i++)
                                  video.WriteVramPort(dma[offset + 1] == 0x19,
                                      bank == 0 && source >= 0x8000 ? data.ReadByte(source + i) :
                                      (byte)memory.ReadByte((bank == 0x7F ? 0x10000 : 0) + source + i));
                              continue;
                          }
                          Check(control is 1 or 8 or 9 && dma[offset + 1] == 0x18 && length > 0 && bank is 0 or 0x7E or 0x7F,
                              $"Unsupported source resource DMA: channel {channel}, control {control:X2}, target {dma[offset + 1]:X2}, length {length:X4}, source {bank:X2}:{source:X4}.");
                        for (var i = 0; i < length; i++)
                            video.WriteVramPort(control != 8 && (i & 1) != 0,
                                bank == 0 && source >= 0x8000 ? data.ReadByte(source + (control is 8 or 9 ? 0 : i)) :
                                (byte)memory.ReadByte((bank == 0x7F ? 0x10000 : 0) + source + (control is 8 or 9 ? 0 : i)));
                    }
                    break;
            }
        }
        internal bool Resource(int target)
        {
            if (target == 0x00C559) new OriginalGraphicsResourceLoader(data, memory).LoadRaw(memory.ReadLong(0x83));
            else if (target == 0x00C68C) new OriginalGraphicsResourceLoader(data, memory).LoadPlanar(memory.ReadLong(0x83), 0x9000);
            else if (target == 0x00C5ED)
            {
                var pointer = memory.ReadLong(0x83); var length = data.ReadWord(pointer);
                var destination = memory.ReadLong(0x86) - 0x7E0000;
                if (destination < 0 || destination + length > 0x20000 || length > 0x7000 || length % 16 != 0)
                    throw new InvalidDataException("Invalid source resource destination.");
                memory.WriteWord(0x89, length);
                var scratch = memory.Bytes.Slice(0x9000, length).ToArray();
                var bytes = OriginalGraphicsDecompressor.Decode(data.ReadByte, pointer, scratch, state: memory, planar: false);
                for (var i = 0; i < length; i++)
                { memory.WriteByte(0x9000 + i, bytes[i]); memory.WriteByte(destination + i, bytes[i]); }
            }
            else if (target == 0x00C707)
            {
                var destination = memory.ReadLong(0x86) - 0x7E0000;
                var length = memory.ReadWord(0x89);
                memory.WriteWord(0x8D, memory.ReadWord(0x86) + length);
                for (var i = 0; i < length; i += 16)
                {
                    var block = memory.Bytes.Slice(destination + i, 16).ToArray();
                    for (var row = 0; row < 8; row++)
                    {
                        memory.WriteByte(destination + i + row * 2, block[row]);
                        memory.WriteByte(destination + i + row * 2 + 1, block[row + 8]);
                        memory.WriteByte(0x95 + row * 2, block[row]);
                        memory.WriteByte(0x96 + row * 2, block[row + 8]);
                    }
                }
            }
            else if (target == 0x008324) Writes.AddRange(new OriginalVideoTransfers(data, memory, video).ExecuteBlankingUpload().RegisterWrites);
            else return false;
            return true;
        }
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        private void WriteCgram(byte value)
        {
            // The physical CGRAM byte pointer is nine bits. Keep restored
            // legacy512 unchanged until a write,then advance its equivalent0.
            video.WriteCgramByte(cgramAddress & 0x1FF,value);
            cgramAddress=(cgramAddress+1)&0x1FF;
        }
    }


