namespace DbzLotss.RemakeCore.Content.Effects;

public static class ImpactActorProfileTierTable
{
    private const byte ForcedLaneSentinel = 0x20;

    private static readonly byte[] ProfileCodeTable =
    {
        0x10, 0x11, 0x12, 0x13, 0x15, 0x16, 0x17, 0x10, 0x10,
        0x10, 0x10, 0x10, 0x18, 0x19, 0x14, 0x1A, 0x1B
    };

    private static readonly (byte ActorClass, byte ProfileCode)[][] Profiles =
    {
        new (byte ActorClass, byte ProfileCode)[]
        {
            (0x02, 0x02), (0x06, 0x05), (0x08, 0x87), (0x09, 0x02),
            (0x0E, 0x02), (0x0F, 0x02), (0x1B, 0x02), (0x1C, 0x02),
            (0x35, 0x02), (0x36, 0x03), (0x13, 0x87), (0x2F, 0x87)
        },
        new (byte ActorClass, byte ProfileCode)[]
        {
            (0x01, 0x01)
        },
        new (byte ActorClass, byte ProfileCode)[]
        {
            (0x02, 0x02), (0x08, 0x87), (0x09, 0x02), (0x0E, 0x02),
            (0x0F, 0x02), (0x13, 0x87), (0x1B, 0x02), (0x1C, 0x02),
            (0x1D, 0x02), (0x2F, 0x87), (0x35, 0x02), (0x36, 0x03)
        }
    };

    public static byte Resolve(byte profileId, byte actorClass, out bool forcesLane10)
    {
        var profileCode = FindProfileCode(profileId, actorClass);
        return MapProfileCode(profileCode, out forcesLane10);
    }

    public static byte MapProfileCode(byte profileCode, out bool forcesLane10)
    {
        if ((profileCode & 0x80) != 0)
        {
            forcesLane10 = true;
            return ForcedLaneSentinel;
        }

        forcesLane10 = false;
        var index = profileCode & 0x1F;
        return index < ProfileCodeTable.Length
            ? ProfileCodeTable[index]
            : ForcedLaneSentinel;
    }

    private static byte FindProfileCode(byte profileId, byte actorClass)
    {
        if (profileId >= Profiles.Length)
        {
            return 0xFF;
        }

        foreach (var entry in Profiles[profileId])
        {
            if (entry.ActorClass == actorClass)
            {
                return entry.ProfileCode;
            }
        }

        // 05:DE69/DE83/DE87 end with FF followed by the ordinary fallback code.
        // A missing actor class uses that byte; only an explicit high-bit code forces lane ten.
        return profileId == 1 ? (byte)3 : (byte)0;
    }
}
