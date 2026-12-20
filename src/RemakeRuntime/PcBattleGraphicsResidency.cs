using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

// Save DTO ownership stays in Runtime. Core receives owned private graphics state.
public sealed record PcBattleGraphicsResidency(string ModuleSha256, byte[] Memory,
    byte[] Vram, byte[] Cgram, byte[] Oam, byte VramControl, ushort VramAddress,
    byte HdmaEnable, EffectOamPortState OamPorts, byte[] Screens, byte[] Tiles)
{
    public static PcBattleGraphicsResidency Capture(string moduleSha256,
        EffectBattleGraphicsResidency graphics)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        var video = graphics.CreateVideo();
        return new(moduleSha256, graphics.CreateMemory().Bytes.ToArray(),
            video.Vram.ToArray(), video.Cgram.ToArray(), video.Oam.ToArray(),
            video.VramControl, video.VramWordAddress, video.HdmaEnable,
            video.OamPorts.State, graphics.CopyScreens(), graphics.CopyTiles());
    }

    internal EffectBattleGraphicsResidency Graphics()
    {
        if (Memory is null || Memory.Length != 0x20000 || Vram is null || Vram.Length != 65536 ||
            Cgram is null || Cgram.Length != 512 || Oam is null || Oam.Length != 544 ||
            Screens is null || Screens.Length != 4 || Tiles is null || Tiles.Length != 4 ||
            Tiles.Any(value => value > 7) || OamPorts is null)
            throw new InvalidDataException("Invalid saved battle graphics residency.");
        return new EffectBattleGraphicsResidency(Memory, Vram, Cgram, Oam,
            VramControl, VramAddress, HdmaEnable, OamPorts, Screens, Tiles);
    }

    internal PcBattleGraphicsResidency OwnedCopy() => Capture(ModuleSha256, Graphics());
    internal string Identity() => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)));
}

public sealed record PcNativeGraphicsPlayback(PcBattleGraphicsResidency Entry,
    PcBattleGraphicsResidency? Exit, int NativeFrames, string? UnavailableReason)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeInteractiveGraphics? Interactive { get; init; }
}

public sealed record PcNativeHeaderPlayback(string ModuleSha256, string RequestSha256,
    PcBattleGraphicsResidency Current, ushort EntryClock4F, ushort EntryClock51, int Steps = 0)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte Confirm { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte Cancel { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FirstTurn { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeSharedZoomState? SharedZoom { get; init; }
}

public sealed partial class PcBattleState
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleGraphicsResidency? NativeGraphicsResidency { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NativeGraphicsResidencyUnavailable { get; set; }
}
