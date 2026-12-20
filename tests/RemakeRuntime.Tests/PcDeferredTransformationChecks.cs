using System.Reflection;
using System.Runtime.ExceptionServices;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcDeferredTransformationChecks
{
    public static object Run()
    {
        var checks = 0;
        void Check(bool value, string why)
        {
            checks++;
            if (!value) throw new InvalidOperationException(why);
        }
        void Invalid(Action action, string why)
        {
            try { action(); }
            catch (InvalidDataException) { checks++; return; }
            throw new InvalidOperationException(why);
        }

        var goodLoads = 0;
        var decoded = Clip();
        var good = Deferred(() => { goodLoads++; return decoded; });
        var goodData = Data(good, deferred: true);
        PcTransformationData.Validate(goodData);
        Check(goodLoads == 0, "Transformation registration preserves deferred clip loading");
        var frames = good.Motion.Frames;
        Check(goodLoads == 1 && ReferenceEquals(frames, decoded.Motion.Frames),
            "First transformation access validates and publishes the original decoded arrays once");
        Check(ReferenceEquals(good.Effects, decoded.Effects) && ReferenceEquals(good.Visuals, decoded.Visuals) && goodLoads == 1,
            "All transformation getters reuse the same fully checked clip");
        frames[0] = frames[0] with { LeftX = 17 };
        Check(good.Motion.Frames[0].LeftX == 17 && decoded.Motion.Frames[0].LeftX == 17,
            "Existing caller-visible mutable frame arrays remain shared with the decoded clip");
        var replacement = new PcMotionClip { Frames = [Frame() with { RightX = 29 }] };
        good.Motion = replacement;
        Check(ReferenceEquals(good.Motion, replacement) && good.Motion.Frames[0].RightX == 29 && goodLoads == 1,
            "Existing deferred setter behavior remains intact");

        var badLoads = 0;
        var bad = Deferred(() => { badLoads++; return Clip(leftColumns: 1); });
        PcTransformationData.Validate(Data(bad, deferred: true));
        Check(badLoads == 0, "Malformed specialized layers remain unmaterialized at deferred registration");
        Invalid(() => _ = bad.Motion, "First Motion access must reject invalid transformation columns");
        Invalid(() => _ = bad.Visuals, "A rejected transformation cannot be published through a different getter");
        Check(badLoads == 1, "The existing Lazy retains the specialized validation failure");
        Invalid(() => PcTransformationData.Validate(Data(Clip(leftColumns: 1), deferred: false)),
            "The eager default rejects the same malformed transformation layers immediately");

        var badCountLoads = 0;
        var badCount = Deferred(() => { badCountLoads++; return Clip(effects: false); });
        PcTransformationData.Validate(Data(badCount, deferred: true));
        Invalid(() => _ = badCount.Effects, "First Effects access must retain the exact transformation duration check");
        Check(badCountLoads == 1, "Malformed duration invokes its factory once");

        var alreadyLoads = 0;
        var already = Deferred(() => { alreadyLoads++; return Clip(leftColumns: 1); });
        _ = already.Motion;
        Invalid(() => PcTransformationData.Validate(Data(already, deferred: true)),
            "A clip loaded before owner registration validates immediately");
        Check(alreadyLoads == 1, "Late specialized validation never reloads an already materialized clip");

        var sharedPriority = new byte[] { 0 };
        var visualData = VisualData(sharedPriority);
        VisualValidate(visualData);
        Check(true, "Shared valid fighter masks retain all original visual validation");
        sharedPriority[0] = 1;
        Invalid(() => VisualValidate(visualData), "A later call must revalidate mutated shared mask bytes");
        sharedPriority[0] = 0;
        VisualValidate(visualData);
        Check(true, "The mask predicate cache is local to each validation call");
        visualData.Images[1] = visualData.Images[1] with { Columns = null };
        Invalid(() => VisualValidate(visualData),
            "A repeated shared priority mask never skips another image's required Columns check");
        visualData.Images[1] = visualData.Images[1] with { Columns = [0], Priority = null };
        Invalid(() => VisualValidate(visualData), "Every fighter still needs its own priority reference");

        return new
        {
            Passed = true, Checks = checks, DeferredFactoryCallsAtRegistration = 0,
            GoodFactoryCalls = goodLoads, RejectedFactoryCalls = badLoads,
            SpecializedValidationBeforePublish = true, EagerDefaultPreserved = true,
            MutableArraysPreserved = true, SharedMaskMutationRechecked = true,
            ExistingAssetsChanged = false, GameWindowOpened = false, AudioDeviceOpened = false
        };
    }

    private static PcGameData Data(PcSkillClip clip, bool deferred)
    {
        var bank = new PcSkillAnimationData { Clips = [clip] };
        typeof(PcSkillAnimationData).GetProperty("DeferredClipValidation",
            BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(bank, deferred);
        return new()
        {
            BattleArtwork = new() { Skills = bank },
            Transformations = new()
            {
                Players = [0],
                Tracks = [new(53, 54, 0, 0), new(55, 56, 0, 0)]
            }
        };
    }

    private static PcSkillClip Deferred(Func<PcSkillClip> load)
    {
        var constructor = typeof(PcSkillClip).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance,
            binder: null, types: [typeof(int), typeof(Func<PcSkillClip>)], modifiers: null)!;
        return (PcSkillClip)constructor.Invoke([1, load]);
    }

    private static PcSkillClip Clip(byte leftColumns = 0, bool effects = true)
        => new()
        {
            Motion = new() { Frames = [Frame()] },
            Effects = effects ? [new([], [])] : [],
            Visuals = new() { Frames = [new([null], [null], leftColumns, 0, false, false)] }
        };

    private static PcMotionFrame Frame() => new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static PcGameData VisualData(byte[] sharedPriority)
        => new()
        {
            Images =
            [
                new("actors/a", "images/a", 1, 1, 0, 0, new string('0', 64), sharedPriority, [0]),
                new("actors/b", "images/b", 1, 1, 0, 0, new string('0', 64), sharedPriority, [0])
            ],
            BattleArtwork = new()
            {
                Motion = new()
                {
                    Clips = [new() { Frames = [Frame()] }],
                    Tracks = [new(0, false, false, 0, false, 0, 0) { Visuals = 0 }],
                    Effects = [new() { Frames = [new([], [])] }],
                    Visuals = new()
                    {
                        PaletteStyles = new byte[106], StyleCount = 1,
                        Clips = [new() { Frames = [new([null], [null], 0, 0, false, false)] }]
                    }
                }
            }
        };

    private static void VisualValidate(PcGameData data)
    {
        var method = typeof(PcBattleVisualData).GetMethod("Validate", BindingFlags.NonPublic | BindingFlags.Static)!;
        try { method.Invoke(null, [data]); }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(error.InnerException).Throw();
        }
    }
}
