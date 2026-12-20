using System.Buffers.Binary;
using System.Security.Cryptography;

namespace DbzLotss.RemakeRuntime;

public enum PcCartridgeSlotStatus { NoSignature, Corrupt, Valid, RecoveredFromBackup }

public sealed class PcCartridgeSlot
{
    private readonly byte[]? payload;
    public int Number { get; }
    public PcCartridgeSlotStatus Status { get; }
    public bool PrimaryChecksumValid { get; }
    public bool BackupChecksumValid { get; }
    public bool SelectedSignatureValid { get; }
    public bool RecoveredFromBackup => Status == PcCartridgeSlotStatus.RecoveredFromBackup;
    public bool Readable => payload is not null && SelectedSignatureValid;
    public int? Map => Readable ? ProgressByte(0x1A0) : null;
    public int? Script => Readable ? ProgressByte(0x1D8) : null;
    public int? LeaderIdentity => Readable && ProgressByte(0x190) < 13 ? ProgressByte(0x190) : null;
    public int? LeaderActorId => LeaderIdentity is { } identity ? payload![identity * 32 + 1] : null;
    public int? LeaderLevel => LeaderIdentity is { } identity ? payload![identity * 32 + 2] : null;
    public string? Issue => Status switch {
        PcCartridgeSlotStatus.NoSignature => "The primary slot has no original game signature.",
        PcCartridgeSlotStatus.Corrupt => "Neither the primary slot nor its backup has a valid checksum.",
        _ when !SelectedSignatureValid => "The checksum-selected backup has no original game signature.",
        _ => null };

    internal PcCartridgeSlot(int number, PcCartridgeSlotStatus status, bool primaryValid, bool backupValid, byte[]? selected)
    {
        Number = number; Status = status; PrimaryChecksumValid = primaryValid; BackupChecksumValid = backupValid;
        payload = selected; SelectedSignatureValid = selected is not null && PcCartridgeSlots.HasSignature(selected);
    }
    // Returns a detached cartridge data block, never an owned live machine or
    // the caller's battery buffer. Native import consumes named fields only.
    public byte[] CopyPayload() => Readable ? (byte[])payload!.Clone() : throw new InvalidDataException(Issue);
    internal byte ProgressByte(int address)
    {
        var offset = address is >=0x2800 and <0x2BF0 ? address - 0x2800 :
            address is >=0x100 and <0x1FE ? 0x3F0 + address - 0x100 : -1;
        if (payload is null || offset < 0) throw new ArgumentOutOfRangeException(nameof(address), "This field is not persisted in an original slot.");
        return payload[offset];
    }
    internal int ProgressWord(int address) => ProgressByte(address) | ProgressByte(address + 1) << 8;
    internal int ProgressLong(int address) => ProgressWord(address) | ProgressByte(address + 2) << 16;
}

public sealed class PcCartridgeImage
{
    public string SourceSha256 { get; }
    public IReadOnlyList<PcCartridgeSlot> Slots { get; }
    internal PcCartridgeImage(string hash, PcCartridgeSlot[] slots) { SourceSha256 = hash; Slots = Array.AsReadOnly(slots); }
    public PcCartridgeSlot Slot(int number) => number is >=1 and <=3 ? Slots[number - 1] : throw new ArgumentOutOfRangeException(nameof(number));
}

// The original8KiB battery format only. No ROM, CPU, bus, firmware, file writes
// or reference-game dependency. Fresh IDA receipts pin83:E556/E6E1/E70E/E7F2.
public static class PcCartridgeSlots
{
    public const int ImageSize = 8192;
    public const int SlotCount = 3;
    public const int SlotStride = 0x500;
    public const int PayloadSize = 0x4F0;
    private static ReadOnlySpan<byte> Signature => [0xFE, 0xDC, 0xBA, 0x98, 0x76, 0x54, 0x32, 0x10];
    internal static bool HasSignature(ReadOnlySpan<byte> slot) => slot.Slice(0x3E0, 8).SequenceEqual(Signature);
    private static bool ChecksumValid(ReadOnlySpan<byte> slot)
    {
        var sum = 0;
        for (var at = 0; at < 0x4EE; at += 2) sum = (sum + BinaryPrimitives.ReadUInt16LittleEndian(slot.Slice(at, 2))) & 65535;
        return sum == BinaryPrimitives.ReadUInt16LittleEndian(slot.Slice(0x4EE, 2));
    }
    public static PcCartridgeImage Decode(ReadOnlySpan<byte> image)
    {
        if (image.Length != ImageSize) throw new InvalidDataException("Original cartridge slots require exactly8192 bytes.");
        var slots = new PcCartridgeSlot[SlotCount];
        for (var i = 0; i < SlotCount; i++)
        {
            var root = 0x100 + i * SlotStride;
            var primary = image.Slice(root, PayloadSize); var backup = image.Slice(root + 0x1000, PayloadSize);
            var primaryValid = ChecksumValid(primary); var backupValid = ChecksumValid(backup);
            // 03:E70E admits only a PRIMARY signature before E78D tries either
            // checksum. Never resurrect an unsigned slot solely from backup.
            var status = !HasSignature(primary) ? PcCartridgeSlotStatus.NoSignature : primaryValid ? PcCartridgeSlotStatus.Valid :
                backupValid ? PcCartridgeSlotStatus.RecoveredFromBackup : PcCartridgeSlotStatus.Corrupt;
            var selected = status == PcCartridgeSlotStatus.Valid ? primary.ToArray() :
                status == PcCartridgeSlotStatus.RecoveredFromBackup ? backup.ToArray() : null;
            // Source clears damaged regions and may copy backup into primary.
            // Import reports that decision; it never repairs the input file.
            slots[i] = new(i + 1, status, primaryValid, backupValid, selected);
        }
        return new(Convert.ToHexString(SHA256.HashData(image)).ToLowerInvariant(), slots);
    }
}
