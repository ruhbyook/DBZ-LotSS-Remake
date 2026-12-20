namespace DbzLotss.RemakeCore.Battle.Power;

public static class CardBattlePower
{
    private static readonly byte[] OriginalCardAttributesById =
    {
        0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07,
        0x08, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F,
        0x89, 0x8F, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17,
        0x18, 0x19, 0x1A, 0x1B, 0x1C, 0x1D, 0x1E, 0x1F,
        0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27,
        0x28, 0x29, 0x2A, 0x2B, 0x2C, 0x2D, 0x2E, 0x2F,
        0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37,
        0x38, 0x00, 0x00, 0x00, 0x00, 0x01, 0x01, 0x09,
        0x0F, 0x0A, 0x09, 0x0A, 0x0B, 0x0C, 0x0D, 0x0B,
        0x0C, 0x0D, 0x0F, 0x0F, 0x89, 0x89, 0x35, 0x8F,
        0x0F, 0x02, 0x02, 0x53, 0x54, 0x55, 0x56, 0x57,
        0x58, 0x59, 0x5A, 0x5B, 0x5C, 0x5D, 0x5E, 0x5F,
        0x60, 0x61, 0x62, 0x35, 0x37, 0x65, 0x66, 0x67,
        0x38, 0x11, 0x21, 0x11, 0x11, 0x11, 0x11, 0x11,
        0x23, 0x13, 0x11, 0x11, 0x11, 0x21, 0x23, 0x11,
        0x23, 0x11, 0x11, 0x12, 0x11, 0x21, 0x24, 0x22
    };

    public static long CalculateEffectiveBattlePower(BattleRecord record, Func<byte, bool>? isSpecialCard = null)
    {
        ArgumentNullException.ThrowIfNull(record);

        return ApplyFavoriteStyleBonus(
            record.BaseBattlePower,
            record.CardId,
            record.Mode,
            record.FavoriteCardStyle,
            isSpecialCard);
    }

    public static long ApplyFavoriteStyleBonus(
        long baseBattlePower,
        byte cardId,
        byte currentCardStyle,
        byte favoriteCardStyle,
        Func<byte, bool>? isSpecialCard = null)
    {
        var normalizedBaseBattlePower = Math.Max(0, baseBattlePower);
        var normalizedCardId = NormalizeCardId(cardId);
        var special = isSpecialCard?.Invoke(normalizedCardId) ?? false;

        if (!special && (currentCardStyle == 7 || currentCardStyle == favoriteCardStyle))
        {
            return normalizedBaseBattlePower + normalizedBaseBattlePower / 4;
        }

        return normalizedBaseBattlePower;
    }

    public static byte NormalizeCardId(byte cardId)
    {
        return (byte)(cardId & 0x7F);
    }

    public static byte GetOriginalCardAttribute(byte cardId)
    {
        return OriginalCardAttributesById[NormalizeCardId(cardId)];
    }

    public static byte GetOriginalCardClass(byte cardId)
    {
        return (byte)(GetOriginalCardAttribute(cardId) & 0x7F);
    }

    public static bool IsSpecialCardAttribute(byte attribute)
    {
        return (attribute & 0x80) != 0;
    }

    public static byte ExtractPackedCardStyle(byte packedStyles, byte cardId)
    {
        return (byte)(((cardId & 1) == 0 ? packedStyles >> 4 : packedStyles) & 0x0F);
    }
}
