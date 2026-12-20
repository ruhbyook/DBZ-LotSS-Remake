using System.Security.Cryptography;
using System.Text.Json;
using System.Runtime.InteropServices;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Offline palette projection over one actual, source-qualified drawing pass.
// The published sidecar contains resolved images, palette words and lookups.
public static class PcOrdinaryBarrageBackgroundReference
{
    public sealed record Result(
        PcSkillPaletteFrame[] Frames,
        PcSkillPaletteImage[] Images,
        byte[][] Palettes,
        PcMotionClip Motion,
        string[] SourceFrameHashes,
        object Evidence);

    public static Result Build(
        OriginalEffectData source,
        OriginalBattleGraphics graphics,
        JsonElement context,
        int action,
        int hits,
        int rank,
        int modifier,
        Func<byte[], int, int, byte[]?, byte[], string> texture,
        PcSkillClip basisClip)
    {
        var groupedExplosion = action == 28;
        var selectedStatus = action == 49;
        if (selectedStatus)
            PcPsychoBeamReference.ValidateInput(context,
                new BattleResultState(hits, rank, context.GetProperty("RawDamage").GetInt32()), modifier);
        else if (groupedExplosion)
        {
            var result = new BattleResultState(hits, rank, context.GetProperty("RawDamage").GetInt32());
            PcGroupedExplosionReference.ValidateInput(context, result);
            if (modifier != context.GetProperty("EffectiveModifier").GetInt32())
                throw new InvalidDataException("Grouped palette projection changed its observed modifier.");
        }
        else
        {
            if (action == 1) PcSyougekihaReference.ValidateInput(context, hits, rank, modifier);
            else PcOrdinaryBarrageReference.ValidateInput(context, action, hits, rank, modifier);
            if (!context.TryGetProperty("EffectEntryAfterHeader", out var entry) || !entry.GetBoolean() ||
                action == 3 && (!context.TryGetProperty("SelectedBarrage", out var selected) || !selected.GetBoolean()) ||
                (action is 1 or 7) && (!context.TryGetProperty("SourceRecipe", out var recipe) ||
                    recipe.GetString() != "ordinary-selected-phase2-after-header-1"))
                throw new InvalidDataException("Expected the qualified selected-skill post-header phase2 context.");
        }

        var actorRecord = selectedStatus ? PcPsychoBeamReference.Selected(context, false) :
            groupedExplosion ? PcGroupedExplosionReference.Selected(context, false) :
            action == 1 ? PcSyougekihaReference.Selected(context, false) : PcOrdinaryBarrageReference.Selected(context, false, action);
        var enemyRecord = selectedStatus ? PcPsychoBeamReference.Selected(context, true) :
            groupedExplosion ? PcGroupedExplosionReference.Selected(context, true) :
            action == 1 ? PcSyougekihaReference.Selected(context, true) : PcOrdinaryBarrageReference.Selected(context, true, action);
        var player = actorRecord.GetProperty("CardId").GetInt32();
        var enemy = enemyRecord.GetProperty("CardId").GetInt32();
        var clock4F = context.GetProperty("SourceClock4F").GetInt32();
        var clock51 = context.GetProperty("SourceClock51").GetInt32();
        var rawDamage = context.GetProperty("RawDamage").GetInt32();
        var actualEntryPhase = clock51 & 255;
        if (clock4F is < 0 or > 65535 || clock51 is < 0 or > 65535 || rawDamage is < 0 or > 0xFFFFFF)
            throw new InvalidDataException("Selected palette projection changed the captured result or clocks.");

        var dynamic = new PcSkillLayerReference(clipArenaHudRow: true);
        var complete = new PcSkillLayerReference(ownsAllBackgrounds: true, clipArenaHudRow: true);
        var frames = new List<PcSkillPaletteFrame>();
        var images = new Dictionary<string, PcSkillPaletteImage>(StringComparer.Ordinal);
        var palettes = new List<byte[]>();
        var paletteLookup = new Dictionary<string, int>(StringComparer.Ordinal);
        var sourceHashes = new List<string>();
        var geometryHashes = new List<string>();
        var dynamicHashes = new List<string>();
        var bodyPaletteHashes = new List<string[]>();
        var copies = new List<object>();
        var handlers = new HashSet<int>();
        var objPalettes = new HashSet<int>();
        var visibilityReuseEqual = true;
        var nonbodyGeometryReuseEqual = true;
        var shadowsReuseEqual = true;
        var columns = new byte[] { 255, 255 };
        var uploaded = new bool[2];
        var masks = new int?[2];
        byte[][]? paletteHistory = null;
        var ownsBackdrop = false;
        var paletteTicks = 0;
        var baselinePaletteChecks = 0;
        var paletteScratch = new EffectVmMemory(new byte[0x20000]);
        var paletteAnimation = new OriginalPaletteAnimation(source, paletteScratch);

        string Image(byte[] pixels, int width, int height, byte[]? priority, byte[] indices)
        {
            if (indices.Length != width * height || pixels.Length != indices.Length * 4)
                throw new InvalidDataException("Indexed source texture dimensions disagree.");
            var id = texture(pixels, width, height, priority, indices);
            if (images.TryGetValue(id, out var retained))
            {
                if (!retained.Indices.SequenceEqual(indices))
                    throw new InvalidDataException("Indexed source image identity changed its color indices.");
            }
            else images.Add(id, new PcSkillPaletteImage(id, indices));
            return id;
        }

        void VerifyIndexedPixels(byte[] pixels, byte[] indices, ReadOnlySpan<byte> palette)
        {
            for (var at = 0; at < indices.Length; at++)
            {
                if (pixels[at * 4 + 3] == 0) continue;
                var color = indices[at] * 2;
                var rgb = palette[color] | palette[color + 1] << 8;
                for (var channel = 0; channel < 3; channel++)
                {
                    var value = rgb >> (channel * 5) & 31;
                    if (pixels[at * 4 + channel] != (byte)(value << 3 | value >> 2))
                        throw new InvalidDataException("Source RGBA does not match its resolved CGRAM index.");
                }
            }
        }

        void Palette(int frame, EffectVmMemory memory, OriginalPaletteTick tick)
        {
            dynamic.Palette(frame, memory, tick);
            complete.Palette(frame, memory, tick);
            if (tick.BackgroundUpdated) ownsBackdrop = true;
            if (paletteHistory is null)
                throw new InvalidDataException("The source palette service ran before its initial capture.");

            // The callback observes the completed source service. Reconstitute
            // its input flash counter, then replay its existing pure handler.
            var flash = memory.ReadByte(0x153D);
            if (tick.Flashed && flash != 255) flash++;
            var elapsed = (memory.ReadByte(0x51) - actualEntryPhase) & 255;
            for (var phase = 0; phase < 256; phase++)
            {
                // This memory belongs only to the projection. Copy every
                // source byte before each variant, including WRAM mirrors.
                var scratch = MemoryMarshal.AsMemory(paletteScratch.Bytes).Span;
                memory.Bytes.Span.CopyTo(scratch);
                paletteHistory[phase].CopyTo(scratch.Slice(0x200, 512));
                paletteScratch.WriteByte(0x51, (phase + elapsed) & 255);
                paletteScratch.WriteByte(0x153D, flash);
                var projected = paletteAnimation.ExecuteTick();
                if (projected.BackgroundUpdated != tick.BackgroundUpdated || projected.Flashed != tick.Flashed ||
                    projected.Copies.Count != tick.Copies.Count)
                    throw new InvalidDataException("Entry clock changed the source palette service ownership.");
                for (var at = 0; at < tick.Copies.Count; at++)
                {
                    var original = tick.Copies[at];
                    var replacement = projected.Copies[at];
                    if (replacement.Tier != original.Tier || replacement.Lane != original.Lane ||
                        replacement.Handler != original.Handler || replacement.Destination != original.Destination ||
                        replacement.Length != original.Length)
                        throw new InvalidDataException("Entry clock changed the source palette copy layout.");
                }
                scratch.Slice(0x200, 512).CopyTo(paletteHistory[phase]);
            }
            foreach (var copy in tick.Copies)
            {
                handlers.Add(copy.Handler);
                if (action == 3) continue;
                var start = copy.Destination;
                var end = start + copy.Length;
                if (!(start >= 0x200 && end <= 0x300 || start >= 0x3E0 && end <= 0x400))
                    throw new NotSupportedException("A reached51 palette handler writes another OBJ bank; qualify its phase projection first.");
            }
            copies.Add(new
            {
                BeforeCapture = frame,
                Clock51 = memory.ReadWord(0x51),
                tick.Copies,
                tick.BackgroundUpdated,
                tick.Flashed
            });
            paletteTicks++;
        }

        void Capture(int frame, EffectVmMemory memory, OriginalVideoMemory video, int frontEnd, int actorEnd, int backEnd)
        {
            if (frame != frames.Count || (uint)frame >= basisClip.Motion.Frames.Length)
                throw new InvalidDataException("Palette projection changed the retained movie clock.");
            if (memory.ReadByte(0x1480) < 128 || memory.ReadByte(0x14A0) < 128)
                throw new NotSupportedException("Selected palette projection requires a qualified auxiliary-body plan.");
            if ((memory.ReadByte(0x1420) != player && memory.ReadByte(0x1420) != 128) ||
                (memory.ReadByte(0x1460) != enemy && memory.ReadByte(0x1460) != 128))
                throw new InvalidDataException("Selected palette projection changed a body identity.");
            if (memory.ReadWord(0x4F) != ((clock4F + frame) & 65535) ||
                memory.ReadWord(0x51) != ((clock51 + frame) & 65535))
                throw new InvalidDataException("The actual geometry pass changed its captured source clocks.");

            if (frame == 0 && (action is 1 or 7 or 28 or 49) && (memory.ReadByte(0x1429) != 0 || memory.ReadByte(0x1469) != 0))
                throw new InvalidDataException("The selected1/7 drawing pass did not enter after its header fade completed.");

            paletteHistory ??= Enumerable.Range(0, 256).Select(_ => video.Cgram.ToArray()).ToArray();
            var actual = video.Cgram.Span;
            var baseline = PaletteForCapture(paletteHistory[actualEntryPhase], actual);
            if (!baseline.AsSpan(0, 256).SequenceEqual(actual[..256]) ||
                !baseline.AsSpan(480, 32).SequenceEqual(actual.Slice(480, 32)))
                throw new InvalidDataException($"Source palette replay differs at actual phase/frame{frame}.");
            baselinePaletteChecks++;

            var visual = basisClip.Visuals.Frames[frame];
            var hidden = new[] { memory.ReadByte(0x1420) == 128, memory.ReadByte(0x1460) == 128 };
            for (var side = 0; side < 2; side++)
            {
                if (!uploaded[side]) continue;
                var mask = masks[side] ?? 65535;
                if ((mask & 255) != (mask >> 8))
                    throw new NotSupportedException("Selected body fade requires its existing indexed-body owner.");
                columns[side] = (byte)mask;
            }
            var leftColumns = hidden[0] ? (byte)0 : columns[0];
            var rightColumns = hidden[1] ? (byte)0 : columns[1];
            var visibilityEqual = visual.LeftColumns == leftColumns && visual.RightColumns == rightColumns;
            visibilityReuseEqual &= visibilityEqual;
            if (action == 3 && !visibilityEqual || visual.TerrainMask != dynamic.TerrainMask(memory))
                throw new InvalidDataException("Selected clock palette changed retained body or terrain visibility.");

            var indexed = dynamic.IndexedOverlay(memory, video);
            var plain = dynamic.Overlay(memory, video);
            var reference = dynamic.Reference(memory, video);
            if (!indexed.Pixels.SequenceEqual(plain.Pixels) || !indexed.Depth.SequenceEqual(plain.Depth) ||
                !indexed.Pixels.SequenceEqual(reference))
                throw new InvalidDataException("Indexed dynamic layers differ from the existing source renderers.");
            VerifyIndexedPixels(indexed.Pixels, indexed.Indices, actual);
            var overlay = indexed.Depth.Any(value => value != 0)
                ? Image(indexed.Pixels, 256, 128, indexed.Depth, indexed.Indices) : null;
            var front = Range(0, frontEnd);
            var back = Range(actorEnd, backEnd);
            var nonbodyEqual = SameGeometry(front, basisClip.Effects[frame].Front) && SameGeometry(back, basisClip.Effects[frame].Back);
            nonbodyGeometryReuseEqual &= nonbodyEqual;
            if (action == 3 && !nonbodyEqual)
                throw new InvalidDataException("Selected clock palette changed retained nonbody sprite geometry.");

            var phase = memory.ReadByte(0x1506);
            var effect = memory.ReadByte(0xB7);
            var shadowsEnabled = effect != 0x12;
            if ((phase & 3) == 1 && effect < 0x70)
                shadowsEnabled &= effect == 0x1F ? memory.ReadByte(0x14C1) is 0x13 or 0x17 :
                    effect < 0x15 || effect is 0x1A or 0x1B;
            var shadows = new PcShadowState(shadowsEnabled, !hidden[0] && memory.ReadByte(0x1429) == 0,
                !hidden[1] && memory.ReadByte(0x1469) == 0);
            shadowsReuseEqual &= basisClip.Effects[frame].Shadows == shadows;
            if (action == 3 && basisClip.Effects[frame].Shadows != shadows)
                throw new InvalidDataException("Selected palette projection changed retained source shadows.");

            var color = actual[0] | actual[1] << 8;
            byte Expand(int value) => (byte)((value & 31) << 3 | (value & 31) >> 2);
            var fill = ownsBackdrop ? new PcBattleBackdrop(Expand(color), Expand(color >> 5), Expand(color >> 10)) : null;
            if ((visual.Fills[0] is not null) != ownsBackdrop)
                throw new InvalidDataException("Selected palette projection changed backdrop ownership timing.");
            var phases = new int[256];
            for (var initial = 0; initial < 256; initial++)
            {
                var colors = PaletteForCapture(paletteHistory[initial], actual);
                var key = Hash(colors);
                if (!paletteLookup.TryGetValue(key, out var at))
                {
                    at = palettes.Count;
                    palettes.Add(colors);
                    paletteLookup.Add(key, at);
                }
                phases[initial] = at;
            }
            frames.Add(new PcSkillPaletteFrame(new PcContinuationColor(overlay, fill), front, back, phases)
            {
                Body = action == 3 ? null : new PcSkillPaletteBody(leftColumns, rightColumns, shadows)
            });
            sourceHashes.Add(Hash(complete.Reference(memory, video, actors: true, fill: true)));
            dynamicHashes.Add(Hash(reference));
            bodyPaletteHashes.Add([Hash(actual.Slice(288, 32)), Hash(actual.Slice(320, 32))]);
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var (at, count) in new[] { (0x1420, 32), (0x1460, 32), (0x33, 4), (0x400, 544), (0x200, 512), (0x17D7, 16) })
                digest.AppendData(memory.Bytes.Span.Slice(at, count));
            geometryHashes.Add(Convert.ToHexString(digest.GetHashAndReset()));

            PcEffectSprite[] Range(int start, int end)
            {
                if (start < 0 || end < start || end > 512 || ((start | end) & 3) != 0)
                    throw new InvalidDataException("Invalid selected source nonbody OAM range.");
                var sprites = new List<PcEffectSprite>();
                for (var at = start; at < end; at += 4)
                {
                    var high = memory.ReadByte(0x600 + (at >> 4)) >> ((at & 12) >> 1);
                    var x = memory.ReadByte(0x400 + at) | ((high & 1) << 8);
                    if (x >= 256) x -= 512;
                    var flags = memory.ReadByte(0x403 + at);
                    var size = (high & 2) != 0 ? 16 : 8;
                    var character = memory.ReadByte(0x402 + at);
                    var sprite = PcBattleEffectReference.IndexedTexture(video, character, flags, size);
                    var plain = PcBattleEffectReference.Texture(video, character, flags, size);
                    if (!sprite.Pixels.SequenceEqual(plain))
                        throw new InvalidDataException("Indexed effect texture differs from its source decoder.");
                    if (!Enumerable.Range(0, size * size).Any(pixel => sprite.Pixels[pixel * 4 + 3] != 0)) continue;
                    var objPalette = (flags >> 1) & 7;
                    objPalettes.Add(objPalette);
                    if (action == 3 && objPalette != 7)
                        throw new NotSupportedException("This selected source profile needs another nonbody OBJ palette admission.");
                    VerifyIndexedPixels(sprite.Pixels, sprite.Indices, video.Cgram.Span);
                    var image = Image(sprite.Pixels, size, size, null, sprite.Indices);
                    sprites.Add(new PcEffectSprite(image, x, memory.ReadByte(0x401 + at),
                        (flags & 64) != 0, (flags & 128) != 0) { Depth = (byte)(3 + ((flags >> 4) & 3) * 3) });
                }
                return sprites.ToArray();
            }
        }

        var motion = PcPhysicalMotionReference.Build(source, action + 31, false, groupedExplosion || selectedStatus,
            hits == 0 ? 0 : 1 + Math.Min(3, rank),
            groupedExplosion || selectedStatus ? context.GetProperty("Flags").GetInt32() : PcOrdinaryBarrageReference.Flags(context),
            graphics: graphics, skill: true, playerIdentity: player, enemyIdentity: enemy,
            resultOverride: new BattleResultState(hits, rank, rawDamage),
            ordinaryBarrage: action is 1 or 28 or 49 ? null : context, syougekiha: action == 1 ? context : null,
            groupedExplosion: groupedExplosion ? context : null,
            selectedStatus: selectedStatus ? context : null, selectedStatusModifier: selectedStatus ? modifier : 0,
            ordinaryBarrageModifier: action is 1 or 28 or 49 ? 0 : modifier,
            observeDisplay: (_, lane, tick) =>
            {
                if (lane is not (0 or 2)) return;
                uploaded[lane / 2] = tick.Display.UploadedBytes.HasValue;
                masks[lane / 2] = tick.Fade.Mask;
            },
            observeWrites: (frame, writes) => { dynamic.Writes(frame, writes); complete.Writes(frame, writes); },
            observePalette: Palette,
            observeEffects: Capture);
        var motionReuseEqual = motion.Frames.SequenceEqual(basisClip.Motion.Frames);
        if (!motion.Cues.SequenceEqual(basisClip.Motion.Cues) ||
            frames.Count != basisClip.Motion.Frames.Length || baselinePaletteChecks != frames.Count)
        {
            var firstMotionDifference = Enumerable.Range(0, Math.Min(motion.Frames.Length, basisClip.Motion.Frames.Length))
                .FirstOrDefault(index => motion.Frames[index] != basisClip.Motion.Frames[index], -1);
            throw new InvalidDataException($"Selected clock palette projection differs: motion={motion.Frames.SequenceEqual(basisClip.Motion.Frames)}, cues={motion.Cues.SequenceEqual(basisClip.Motion.Cues)}, frames={frames.Count}/{basisClip.Motion.Frames.Length}, baseline={baselinePaletteChecks}, firstMotion={firstMotionDifference}, sourceCues={JsonSerializer.Serialize(motion.Cues)}, retainedCues={JsonSerializer.Serialize(basisClip.Motion.Cues)}.");
        }

        return new(frames.ToArray(), images.Values.ToArray(), palettes.ToArray(), motion, sourceHashes.ToArray(), new
        {
            Frames = frames.Count,
            EntryClockPhases = 256,
            ActualEntryPhase = actualEntryPhase,
            ActualClock4F = clock4F,
            ActualClock51 = clock51,
            ActualPhasePaletteChecks = baselinePaletteChecks,
            PaletteTicks = paletteTicks,
            SourcePaletteHandlers = handlers.Order().ToArray(),
            SourcePaletteCopies = copies,
            DrawGeometryPaletteHashes = geometryHashes,
            DynamicLayerHashes = dynamicHashes,
            BodyPaletteHashes = bodyPaletteHashes,
            MotionReuseEqual = motionReuseEqual,
            SidecarOwnsMotion = true,
            GeometryEntryPhase = clock4F & 7,
            CuesEqual = true,
            VisibilityEqual = visibilityReuseEqual,
            NonbodyGeometryEqual = nonbodyGeometryReuseEqual,
            ShadowsEqual = shadowsReuseEqual,
            SourceBodyMetadataAdded = action is 1 or 7 or 28 or 49,
            NonbodyObjPalettes = objPalettes.Order().ToArray(),
            FixedOtherObjPaletteBanks = objPalettes.Where(palette => palette != 7).Order().ToArray(),
            Palette51WritesOutsideBgAndObj7 = false,
            SourceGeometryPasses = 1,
            PaletteProjectionOnly = action == 3,
            ActorPulseSuppressed = false,
            BodyPicturesAdded = 0,
            CompleteArenaPicturesAdded = 0,
            OriginalCpuExecuted = false
        });
    }

    private static byte[] PaletteForCapture(byte[] history, ReadOnlySpan<byte> actual)
    {
        var colors = actual.ToArray();
        history.AsSpan(0, 256).CopyTo(colors);
        history.AsSpan(480, 32).CopyTo(colors.AsSpan(480));
        for (var at = 1; at < colors.Length; at += 2) colors[at] &= 127;
        return colors;
    }

    private static bool SameGeometry(PcEffectSprite[] first, PcEffectSprite[] second)
        => first.Length == second.Length && first.Zip(second).All(pair =>
            pair.First.X == pair.Second.X && pair.First.Y == pair.Second.Y &&
            pair.First.Mirror == pair.Second.Mirror && pair.First.Flip == pair.Second.Flip &&
            pair.First.Depth == pair.Second.Depth);

    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
