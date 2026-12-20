namespace DbzLotss.RemakeCore.Battle.Actions;

public static class ActionVariantExpander
{
    public static ActionVariantResult Expand(byte selector, byte contextValue, byte spiritBombState = 0)
    {
        if (selector == 0x35)
        {
            return (spiritBombState & 0x8F) >= 0x85
                ? new ActionVariantResult(0x36, selector, 1)
                : new ActionVariantResult(0x35, selector, 0);
        }

        return selector switch
        {
            0x38 => contextValue < 6
                ? Encoded(selector, 0x02, 0)
                : Encoded(selector, 0x03, 1),
            0x39 => contextValue < 4
                ? Encoded(selector, 0x02, 0)
                : contextValue < 7
                    ? Encoded(selector, 0x03, 1)
                    : Encoded(selector, 0x0A, 2),
            0x3A => contextValue < 4
                ? Encoded(selector, 0x06, 0)
                : contextValue < 7
                    ? Encoded(selector, 0x07, 1)
                    : Encoded(selector, 0x08, 2),
            0x3B => contextValue < 6
                ? Encoded(selector, 0x0E, 0)
                : Encoded(selector, 0x0F, 1),
            0x3C => contextValue < 6
                ? Encoded(selector, 0x15, 0)
                : Encoded(selector, 0x16, 1),
            0x3D => contextValue < 6
                ? Encoded(selector, 0x17, 0)
                : Encoded(selector, 0x18, 1),
            0x3E => contextValue < 6
                ? Encoded(selector, 0x13, 0)
                : Encoded(selector, 0x37, 1),
            _ => new ActionVariantResult(selector, selector, 0)
        };
    }

    private static ActionVariantResult Encoded(byte selector, byte actionId, int sideDataIndexDelta)
    {
        return new ActionVariantResult(actionId, (byte)(selector | 0x80), sideDataIndexDelta);
    }
}
