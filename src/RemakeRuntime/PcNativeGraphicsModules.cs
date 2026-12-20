using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcContent
{
    private readonly Dictionary<string, PcNativeBattleGraphics> nativeGraphicsModules = new(StringComparer.OrdinalIgnoreCase);
    private readonly object nativeGraphicsModuleLock = new();

    private IEnumerable<PcNativeBattleGraphicsAsset> NativeGraphicsDescriptors()
        => (Data.NativeBattleGraphics is { } current ? new[] { current } : Array.Empty<PcNativeBattleGraphicsAsset>())
            .Concat(Data.RetainedNativeBattleGraphics ?? []);

    private PcNativeBattleGraphics? LoadCurrentNativeBattleGraphics()
    {
        var descriptors = NativeGraphicsDescriptors().ToArray();
        if (descriptors.Any(asset => asset is null))
            throw new InvalidDataException("Missing retained native graphics descriptor.");
        foreach (var asset in descriptors) asset.Validate();
        if (descriptors.Select(asset => asset.Sha256).Distinct(StringComparer.OrdinalIgnoreCase).Count() != descriptors.Length ||
            descriptors.Select(asset => asset.Entry).Distinct(StringComparer.OrdinalIgnoreCase).Count() != descriptors.Length)
            throw new InvalidDataException("Duplicate native graphics module identity or entry.");
        // Validate retained bytes at archive-open time. Their decoded programs
        // are instantiated lazily only when a saved continuation needs them.
        foreach (var asset in Data.RetainedNativeBattleGraphics ?? []) _ = asset.ReadVerified(Read);
        return Data.NativeBattleGraphics is { } current ? ResolveNativeBattleGraphics(current.Sha256) : null;
    }

    internal PcNativeBattleGraphics ResolveNativeBattleGraphics(string sha256)
    {
        if (sha256 is not { Length: 64 } || sha256.Any(character => !Uri.IsHexDigit(character)))
            throw new InvalidDataException("Invalid saved native graphics module identity.");
        lock (nativeGraphicsModuleLock)
        {
            if (nativeGraphicsModules.TryGetValue(sha256, out var loaded)) return loaded;
            var descriptor = NativeGraphicsDescriptors().SingleOrDefault(asset =>
                asset.Sha256.Equals(sha256, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("The saved native graphics module is not retained in this content.");
            var module = descriptor.Load(Read);
            if (Data.BattleUi?.Results is { } results)
                module.InterfaceData = new PcSession.BattleMessageResources(
                    new EffectGraphicsData(results.Resources, [new(0x088000, Data.BattleUi.Font)]), module.Data);
            nativeGraphicsModules.Add(descriptor.Sha256, module);
            return module;
        }
    }
}
