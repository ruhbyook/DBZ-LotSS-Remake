using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

internal static class PcEffectOuterDrawingChecks
{
    internal static object Run(byte[] rom)
    {
        var source = new OriginalEffectData(rom);
        IEffectGraphicsData native = new OfflineReader(source);
        var checks = 0;
        var rows = new List<object>();
        var successes = new Dictionary<string, int>();
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        void Pair(string service, Action<EffectVmMemory> prepare,
            Func<EffectVmMemory, object> original, Func<EffectVmMemory, object> converted)
        {
            var initial = new byte[0x20000];
            for (var offset = 0x9000; offset < 0x10000; offset++) initial[offset] = (byte)((offset * 29) ^ (offset >> 4));
            initial.AsSpan(0x400, 0x220).Fill(0xA5);
            var template = new EffectVmMemory(initial);
            template.WriteWord(0x55, 0);
            template.WriteByte(0x715, 255);
            template.WriteWord(0x2F, 1);
            template.WriteWord(0x31, 59557);
            prepare(template);
            var left = new EffectVmMemory(template.Bytes.Span);
            var right = new EffectVmMemory(template.Bytes.Span);
            var expected = Capture(() => original(left));
            var observed = Capture(() => converted(right));
            Check(expected.Error == observed.Error, service + " changed source exception behavior.");
            Check(expected.Json == observed.Json, service + " changed output/count/ordered register writes.");
            Check(left.Bytes.Span.SequenceEqual(right.Bytes.Span), service + " changed private visual memory.");
            if (expected.Error is null) successes[service] = successes.GetValueOrDefault(service) + 1;
            rows.Add(new { Service = service, MatchingException = expected.Error, FullVisualBytesCompared = 0x20000 });
        }

        foreach (var kind in new[] { 0, 1, 0x80 })
            foreach (var timer in new[] { 0, 1, 2, 255 })
                Pair("HitMarker", m => { m.WriteByte(0x1552, kind); m.WriteByte(0x1553, timer); m.WriteWord(0x1554, 100); m.WriteWord(0x1556, 112); },
                    m => new OriginalHitMarkerAnimation(source, m).ExecuteTick(), m => new EffectHitMarkerAnimation(native, m).ExecuteTick());

        foreach (var group in new[] { 0, 8, 16 })
            foreach (var code in new[] { 0x80, 0xA0, 0xA8 })
                foreach (var delay in new[] { 0, 1, 2 })
                    foreach (var mirror in new[] { 0, 64 })
                        Pair("Object", m => { var at = 0x1558 + group; m.WriteByte(at, code); m.WriteByte(at + 1, delay); m.WriteWord(at + 2, 100); m.WriteWord(at + 4, 112); m.WriteByte(at + 6, mirror); },
                            m => new OriginalObjectAnimation(source, m).ExecuteTick(group), m => new EffectObjectAnimation(native, m).ExecuteTick(group));
        foreach (var group in new[] { 0, 8, 16 })
            Pair("Object95", m => { m.WriteByte(0x1540, 0x95); m.WriteByte(0x1558, 0x80); m.WriteWord(0x155A, 100); m.WriteWord(0x155C, 112); },
                m => new OriginalObjectAnimation(source, m).ExecuteTick(group), m => new EffectObjectAnimation(native, m).ExecuteTick(group));
        Pair("ObjectInvalidGroup", _ => { }, m => new OriginalObjectAnimation(source, m).ExecuteTick(1), m => new EffectObjectAnimation(native, m).ExecuteTick(1));

        Pair("TimedTemplate", _ => { }, m => { new OriginalTimedObjectAnimation(source, m).InitializeTemplate(); return 106; },
            m => { new EffectTimedObjectAnimation(native, m).InitializeTemplate(); return 106; });
        foreach (var index in new[] { 0, 10, 11, 20 })
            foreach (var timer in new[] { 0, 1, 0xFE, 0xFF })
                foreach (var side in new[] { 0, 1 })
                    foreach (var scale in new[] { 0x14, 0x15, 0x23, 0x31 })
                        Pair("TimedObject", m =>
                        {
                            m.WriteByte(0x1570, 0x80);
                            for (var record = 0; record < 21; record++) m.WriteByte(0x1571 + record * 5, 0xFF);
                            var at = 0x1571 + index * 5;
                            m.WriteByte(at, timer); m.WriteWord(at + 1, 100); m.WriteWord(at + 3, 112);
                            m.WriteByte(0x14C2, side); m.WriteByte(0x1D6, side == 0 ? 0 : 0x60); m.WriteByte(0x14CC, scale);
                        }, m => new OriginalTimedObjectAnimation(source, m).ExecuteTick(), m => new EffectTimedObjectAnimation(native, m).ExecuteTick());

        foreach (var control in new[] { 0, 0x80, 0x81, 0x82, 0x83, 1, 2, 3 })
            for (var clock = 0; clock < 8; clock++)
                Pair("ActorPulse", m =>
                {
                    m.WriteByte(0x153B, control); m.WriteByte(0x153C, control == 0x81 ? 0x83 : control);
                    m.WriteByte(0x4F, clock);
                    for (var at = 0; at < 64; at += 2)
                    {
                        var colour = at == 0 ? 0 : at == 2 ? 0x8000 : (at * 977) & 0x7FFF;
                        m.WriteWord(0x320 + at, colour); m.WriteWord(0x1701 + at, colour ^ 0x4210);
                    }
                }, m => new OriginalActorPalettePulse(source, m).ExecuteTick(), m => new EffectActorPalettePulse(native, m).ExecuteTick());

        foreach (var offset in new[] { 0, 16 })
            foreach (var state in Enumerable.Range(0, 6))
                foreach (var variant in Enumerable.Range(0, 4))
                    foreach (var lane in new[] { 1, 2, 3, 4, 0x10, 0x11 })
                        foreach (var side in new[] { 0, 1 })
                            Pair("Background", m =>
                            {
                                m.WriteByte(0x1507 + offset, state); m.WriteByte(0x1508 + offset, variant);
                                m.WriteByte(0x150A + offset, lane); m.WriteByte(0x14C2, side);
                                m.WriteWord(0x150B + offset, 12); m.WriteWord(0x150D + offset, 20);
                                m.WriteByte(0x150F + offset, side == 0 ? 0 : 64); m.WriteByte(0x1511 + offset, side);
                            }, m => new OriginalBackgroundAnimation(source, m).ExecuteTick(offset), m => new EffectBackgroundAnimation(native, m).ExecuteTick(offset));
        Pair("BackgroundInvalid", m => m.WriteByte(0x1507, 6), m => new OriginalBackgroundAnimation(source, m).ExecuteTick(0),
            m => new EffectBackgroundAnimation(native, m).ExecuteTick(0));

        foreach (var identity in new[] { 0, 1, 9, 13, 53, 56, 59, 66, 80, 97 })
            foreach (var y in new[] { 72, 104, 112, 115, 116, 456, 65535 })
                foreach (var near in new[] { false, true })
                    foreach (var effect in new[] { 0, 0x12, 0x1F, 0x22 })
                        Pair("Shadows", m =>
                        {
                            m.WriteByte(0xB0, near ? 4 : 0); m.WriteByte(0xB7, effect); m.WriteByte(0x1506, effect == 0x22 ? 1 : 3);
                            m.WriteByte(0x14C1, 0x13);
                            foreach (var actor in new[] { 0x1400, 0x1440 })
                            {
                                m.WriteByte(actor + 0x20, identity); m.WriteByte(actor + 0x34, source.ReadByte(0x1ECB09 + identity * 4));
                                m.WriteWord(actor + 0x24, actor == 0x1400 ? 100 : 180); m.WriteWord(actor + 0x26, y);
                            }
                        }, m => new OriginalActorShadows(source, m).ExecuteTick(), m => new EffectActorShadows(native, m).ExecuteTick());

        foreach (var enabled in new[] { false, true })
            foreach (var clock in new[] { 0, 15, 16, 63, 64, 254, 255 })
                foreach (var alternate in new[] { 0, 1 })
                    foreach (var held in new[] { 0, 0x80 })
                        foreach (var flags in new[] { 0, 64 })
                            Pair("AuxiliaryActor", m =>
                            {
                                m.WriteByte(0x1D6, enabled ? 0x80 : 0); m.WriteByte(0x1E7, 2);
                                m.WriteByte(0x4F, clock); m.WriteByte(0x50, alternate); m.WriteByte(0x15FA, held);
                                m.WriteByte(0x1481, 3); m.WriteByte(0x1482, flags); m.WriteWord(0x1484, flags == 0 ? 191 : 64);
                            }, m => new OriginalAuxiliaryActorAnimation(m).ExecuteTick(), m => new EffectAuxiliaryActorAnimation(m).ExecuteTick());

        foreach (var presentation in new[] { 0, 0x80 })
            foreach (var flags in new[] { 0, 1, 2, 4, 8, 0x24, 0x28, 0x40, 0x80, 0xC0 })
                foreach (var step in new[] { 0, 1, 0x101, 65535 })
                    foreach (var clock in new[] { 0, 1, 4, 7 })
                        foreach (var effect in new[] { 0x10, 0x16, 0x32 })
                            Pair("Camera", m =>
                            {
                                m.WriteByte(0x1D6, presentation); m.WriteByte(0x14FF, flags); m.WriteWord(0x1500, step);
                                m.WriteByte(0x4F, clock); m.WriteByte(0xB7, effect); m.WriteByte(0x14FE, 1);
                                m.WriteWord(0x17E5, 0x112); m.WriteWord(0x17DB, 0xFFFF); m.WriteWord(0x17DF, 0xFFFF);
                            }, m => new OriginalBattleCamera(m).ExecuteTick(), m => new EffectBattleCamera(m).ExecuteTick());
        foreach (var service in new[] { "HitMarker", "Object", "Object95", "TimedTemplate", "TimedObject", "ActorPulse", "Background", "Shadows", "AuxiliaryActor", "Camera" })
            Check(successes.GetValueOrDefault(service) > 0, "No successful source/Core fixture covered " + service);
        return new { Passed = true, Checks = checks, ServiceFixtures = rows.Count, SuccessfulFixtures = successes,
            Cases = rows, FullVisualMemoryBytesPerFixture = 0x20000,
            OfflineOriginalGraphicsReaderUsedOnlyByTestAdapter = true, CameraWrapperSharesExistingQualifiedCoreMotion = true,
            ActualGameplayCommands = 0, SyntheticPrivateGraphicsFixtures = true, GameWindowOpened = false, AudioDeviceOpened = false };
    }

    private static (string Json, string? Error) Capture(Func<object> execute)
    {
        try { return (JsonSerializer.Serialize(execute()), null); }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException or ArgumentOutOfRangeException)
        { return ("null", error.GetType().FullName + " " + error.Message); }
    }

    private sealed class OfflineReader(OriginalEffectData source) : IEffectGraphicsData
    {
        public byte ReadByte(int resourceAddress) => source.ReadByte(resourceAddress);
        public int ReadWord(int resourceAddress) => source.ReadWord(resourceAddress);
        public int ImpactResourcePointer(byte tier)
        {
            var pointer = 0x05E0B1 + ReadByte(0x1D92B2 + tier) * 3;
            return ReadWord(pointer) | ReadByte(pointer + 2) << 16;
        }
    }
}
