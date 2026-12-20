using DbzLotss.RemakeCore.Content.Effects;

internal static class BodySwitchAppearanceChecks
{
    internal static void Run()
    {
        foreach (var activeSide in new[] { 0, 1 })
        foreach (var caster in new int?[] { null, 49, 98 })
        foreach (var effect in new[] { 0x4D, 0x28 })
        foreach (var stage in new[] { 0, 1, 2, 128 })
        foreach (var selectedSide in new[] { 0, 1 })
        {
            var state = new EffectVmControlState
            {
                CurrentActorSlotPointer = selectedSide == 0 ? 0x1400 : 0x1440,
                PresentationSide14C2 = activeSide, CurrentEffectIdB7 = effect,
                BodySwitchState15F1 = stage, BodySwitchCasterIdentity = caster,
                ActorGraphicsFamilyLookup = id => (byte)(id == 98 ? 0 : 27)
            };
            var changed = caster == 98 && effect == 0x4D && stage != 2 && activeSide == selectedSide;
            EffectVmPoseCommandExecutor.Execute(new byte[] { 0x44, 49 }, 0, state);
            if (state.CurrentActorState20 != (changed ? 98 : 49))
                throw new InvalidOperationException("Body Change changed the wrong appearance or source observer.");
            foreach (var pose in new[] { 5, 28, 29 })
            {
                EffectVmPoseCommandExecutor.Execute(new byte[] { 3, (byte)pose }, 0, state);
                var expected = changed ? pose switch { 28 => 23, 29 => 37, _ => pose } : pose;
                if (state.CurrentActorPose21 != (expected | 0x80))
                    throw new InvalidOperationException("Body Change used the wrong body-specific native pose.");
            }
        }
    }
}
