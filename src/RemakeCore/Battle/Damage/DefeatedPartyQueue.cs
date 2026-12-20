namespace DbzLotss.RemakeCore.Battle.Damage;

public static class DefeatedPartyQueue
{
    public const byte FallbackActorId = 0x52;

    private static readonly byte[] ActorIds =
    {
        0x09,
        0x01,
        0x0F,
        0x0A,
        0x0B,
        0x0C,
        0x0D
    };

    public static int Reset()
    {
        return 0;
    }

    public static int GetBitForActor(byte actorId)
    {
        for (var index = 0; index < ActorIds.Length; index++)
        {
            if (ActorIds[index] == actorId)
            {
                return 1 << index;
            }
        }

        return 0;
    }

    public static int QueueActor(int currentBits, byte actorId)
    {
        return currentBits | GetBitForActor(actorId);
    }

    public static bool ShouldBranchCommand62(int defeatedBits)
    {
        return defeatedBits != 0;
    }

    public static DefeatedPartyVisualActors SelectVisualActors(int defeatedBits)
    {
        var remaining = defeatedBits;
        var first = TakeFirstQueuedActor(ref remaining) ?? FallbackActorId;
        var second = TakeFirstQueuedActor(ref remaining) ?? FallbackActorId;
        return new DefeatedPartyVisualActors(first, second, remaining);
    }

    private static byte? TakeFirstQueuedActor(ref int defeatedBits)
    {
        for (var index = 0; index < ActorIds.Length; index++)
        {
            var bit = 1 << index;
            if ((defeatedBits & bit) != 0)
            {
                defeatedBits &= ~bit;
                return ActorIds[index];
            }
        }

        return null;
    }
}
