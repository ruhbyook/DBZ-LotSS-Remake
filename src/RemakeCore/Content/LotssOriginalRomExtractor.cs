using System.Text;
using System.Text.Json.Serialization;

namespace DbzLotss.RemakeCore.Content;

public static class LotssOriginalRomExtractor
{
    public const int BattlerCount = 105;
    public const int ItemCount = 47;
    public const int EncounterGroupCount = 112;
    public const int MapEncounterTableCount = 26;
    public const int MapEncounterTableLength = 64;
    public const int LevelCurveEntryLength = 0x0B;
    public const int MinimumActionCount = 72;

    private const int ActionMetadataCount = 72;
    private const int ActionEffectBaseId = 0x1F;
    private const int SpiritBombChargeActionIndex = 0x35;
    private const int SpiritBombChargedEffectId = 0x54;
    private const int SpiritBombUnchargedEffectId = 0x59;
    private const int ActionKiCostOffset = 0x01884B;
    private const int ActionVisualIdOffset = 0x0E8E3A;
    private const int ActionPropertyFlagsOffset = 0x0E8FAB;
    private const int CardSetupActorWordOffset = 0x06829E;
    private const int CardSetupValueProfileOffset = 0x0E8CD0;
    private const int CardSetupValueProfileCount = 5;
    private const int CardSetupValueProfileLength = 32;
    private const int CardSetupStyleTableOffset = 0x0E8D70;
    private const int CardSetupStyleTableLength = 16;

    private const int ItemFlagsOffset = 0x00C584;
    private const int ItemPriceOffset = 0x00CB8B;
    private const int ItemUseScriptPointerOffset = 0x00DC1E;
    private const int ItemScriptBankIndex = 1;
    private const int MaxItemUseScriptStates = 64;
    private const int MaxItemUseHandlerScanLength = 192;
    private const int ShopSelectorKeyOffset = 0x01982F;
    private const int ShopInventoryPointerOffset = 0x019851;
    private const int ShopInventoryCount = 34;
    private const int ShopInventoryBankIndex = 3;
    private const int MaxShopInventoryLength = 64;

    private const int BattlerBaseOffset = 0x013214;
    private const int BattlerRecordLength = 0x0E;
    private const int BattlerSkillPointerOffset = 0x0137D2;
    private const int BattlerSkillBankIndex = 2;

    private const int LevelCountOffset = 0x01850E;
    private const int EncounterGroupOffset = 0x013F0B;
    private const int EncounterGroupLength = 5;
    private const int MapEncounterPointerOffset = 0x0156EA;
    private const int MapEncounterBankIndex = 2;

    private const int MessageSelectorToControlStateOffset = 0x00B50A;
    private const int MessageControlDispatcherOffset = 0x0088A8;
    private const int MessageSelectorDispatcherOffset = 0x00A4EB;
    private const int MessageQueueHelperOffset = 0x00A48F;
    private const int MessageControlStateHandlerPointerOffset = 0x0088AE;
    private const int MessageControlStateHandlerCount = 31;
    private const int MessageSelectorHandlerPointerOffset = 0x00A4F5;
    private const int MessageSelectorHandlerCount = 80;
    private const int SupportDispatcherOffset = 0x00BF44;
    private const int MessageFlowHandlerScanLength = 96;

    private static readonly string[] CharacterCurveIds =
    {
        "original.curve.00",
        "original.curve.01",
        "original.curve.02",
        "original.curve.03",
        "original.curve.04",
        "original.curve.05",
        "original.curve.06",
        "original.curve.07",
        "original.curve.08",
        "original.curve.09",
        "original.curve.10",
        "original.curve.11"
    };

    private static readonly int[] CharacterCurveOffsets =
    {
        0x014155,
        0x014365,
        0x014575,
        0x014785,
        0x014995,
        0x014BA5,
        0x014DB5,
        0x014FC5,
        0x0135F0,
        0x0135FE,
        0x01360C,
        0x0151D5
    };

    private static readonly byte[] SupportDispatchSignature = { 0xAD, 0x3C, 0x07, 0x20, 0x44, 0xBF };
    private static readonly byte[] SupportDispatchCall = { 0x20, 0x44, 0xBF };
    private static readonly byte[] SupportStateIncrement = { 0xEE, 0x3C, 0x07 };
    private static readonly byte[] PuarEventFlagBit3Set = { 0xAD, 0x35, 0x0C, 0x09, 0x08 };
    private static readonly byte[] KaioEventFlagBit5Set = { 0xAD, 0x35, 0x0C, 0x09, 0x20 };

    private static readonly MechanicSiteDefinition[] ActionMetadataSiteDefinitions =
    {
        Site(
            0x0187C5,
            "action KI affordability reader",
            "reader",
            new[] { "$10 selected raw action id", "$83:884B action KI cost table", "$00 scratch cost" },
            "Loads the selected raw action id, indexes the 72-byte KI cost table, and stores the cost into direct-page scratch for the affordability gate.",
            "Use the extracted KI table as the action affordability cost; do not infer costs from presentation scripts or names.",
            0xDA, 0xA9, 0x00, 0xEB, 0xA5, 0x10, 0xAA, 0xBF, 0x4B, 0x88, 0x03, 0x85, 0x00, 0x64, 0x01, 0xFA, 0x6B),
        Site(
            0x02AB0A,
            "action visual id reader",
            "reader",
            new[] { "$0012,Y active raw action id", "$1D:8E3A action visual id table", "$14E0 visual/script id" },
            "Reads the active slot raw action id, indexes the 72-byte visual-id table, and stages the resulting presentation/script id.",
            "Keep visual ids as metadata/tags for renderer binding; they are not gameplay costs or damage scale.",
            0xB9, 0x12, 0x00, 0xF0, 0x31, 0xAA, 0xBF, 0x3A, 0x8E, 0x1D, 0x8D, 0xE0, 0x14, 0x9C, 0xE1, 0x14),
        Site(
            0x02BDAF,
            "action property flag consumer",
            "consumer",
            new[] { "$0012,Y active raw action id", "$1D:8FAB action property flags", "$14CC", "$14CD", "$10" },
            "Indexes the 72-byte action property flag table; bit $04 forces $14CC=1, while clear bit $20 can seed $10/$14CD when $14CD is zero.",
            "Preserve raw property flags as action side metadata until each flag has a remake-side mechanic mapping.",
            0x20, 0xB2, 0xB6, 0xA9, 0x00, 0xEB, 0xB9, 0x12, 0x00, 0xAA, 0xBF, 0xAB, 0x8F, 0x1D, 0x29, 0x04)
    };

    private static readonly MechanicSiteDefinition[] ActionEffectBridgeSiteDefinitions =
    {
        Site(
            0x0288A6,
            "standard action-to-effect bridge",
            "bridge",
            new[] { "$0012,Y active raw action id", "$B7 current effect id", "$0C37 Spirit Bomb charge flag" },
            "Skips raw action zero; otherwise adds $1F to the raw action id and calls the effect-id setter. Raw action $35 can branch from effect $54 to $59 when the charge-state bit is clear.",
            "Generate one remake effect hook per nonzero raw action id using raw+$1F, and preserve the $35 alternate effect id as conditional metadata.",
            0x20, 0xB2, 0xB6, 0xB9, 0x12, 0x00, 0xF0, 0x11, 0x18, 0x69, 0x1F, 0xC9, 0x54, 0xD0, 0x07, 0x2C, 0x37, 0x0C, 0x70, 0x02, 0xA9, 0x59, 0x20, 0x8F, 0xC9),
        Site(
            0x02C98F,
            "effect-id setter and effect work-state reset",
            "helper",
            new[] { "A incoming effect id", "$B7 current effect id", "$B0/$B8/$B9 effect work state", "$1433..$1568 effect scratch fields" },
            "Stores the incoming effect id in $B7, handles a small set of special effect ids, and clears effect work-state fields before effect processing continues.",
            "Treat $B7 as the selected original effect id; attach remake behavior to the generated effect hook instead of visual-id metadata.",
            0x85, 0xB7, 0xC9, 0x1E, 0xF0, 0x10, 0xA5, 0xB7, 0xC9, 0x12, 0xF0, 0x08, 0xC9, 0x15, 0xF0, 0x04, 0xC9, 0x17, 0xD0, 0x02, 0x64, 0xB0, 0x64, 0xB8, 0x64, 0xB9, 0x9C, 0x33, 0x14, 0x9C, 0x73, 0x14)
    };

    private static readonly EffectClassificationDefinition[] ActionEffectClassificationDefinitions =
    {
        EffectClass(
            0x23,
            "status",
            new[] { "original.effect.status_counter", "original.status_bit.01" },
            0x02A584,
            "effect $23/$3E status-bit handler",
            "Effects $23 and $3E share the status-counter path and call the status helper with bit $01 when the status gate at $152C is set.",
            0x20, 0xB2, 0xB6, 0xA5, 0xB7, 0xC9, 0x23, 0xF0, 0x04, 0xC9, 0x3E, 0xD0, 0x15, 0xAD, 0x2C, 0x15),
        EffectClass(
            0x2A,
            "presentation",
            new[] { "original.effect.result_phase", "original.presentation_flag.40", "original.special_result_if_card.37" },
            0x02A5A3,
            "effect $2A result phase handler",
            "Effect $2A sets battle phase $B6=4, selects presentation flag $1527=$40, and can return result $3E when active slot card byte +$01 is $37.",
            0xC9, 0x2A, 0xD0, 0x1A, 0xA2, 0x40, 0x00, 0xA9, 0x04, 0x85, 0xB6, 0x20, 0xB2, 0xB6, 0xB9, 0x01, 0x00, 0xA0, 0xFF, 0xFF),
        EffectClass(
            0x2B,
            "stat-modifier",
            new[] { "original.effect.defense_debuff", "original.once_per_target_gate.152a", "original.defense_scale.75_percent" },
            0x02A7AC,
            "effect $2B defense debuff handler",
            "Effect $2B uses the $152A once-per-target bitfield keyed by $14C3>>4, then changes opposing slot defense scale +$17 to floor(def/2)+floor(def/4).",
            0xC9, 0x2B, 0xD0, 0x35, 0xA9, 0x00, 0xEB, 0xAD, 0xC3, 0x14, 0x4A, 0x4A, 0x4A, 0x4A, 0xAA, 0xC2, 0x20, 0xBF, 0x88, 0xA9, 0x05),
        EffectClass(
            0x28,
            "presentation",
            new[] { "original.effect.staged_result_force", "original.result_state.14cc_14cd_14cf", "original.presentation_counter.14e8_gate" },
            0x02A394,
            "effect $28 staged-result force",
            "Effect $28 forces $14CC=$14CD=3 and low result word $14CF=$FFFF when the presentation counter $14E8 equals 2.",
            0xC9, 0x28, 0xD0, 0x16, 0xAD, 0xE8, 0x14, 0xC9, 0x02, 0xD0, 0x0F, 0xA9, 0x03, 0x8D, 0xCC, 0x14, 0x8D, 0xCD, 0x14, 0xA0, 0xFF, 0xFF, 0x8C, 0xCF, 0x14, 0x60),
        EffectClass(
            0x3E,
            "status",
            new[] { "original.effect.status_counter", "original.status_bit.01" },
            0x02A584,
            "effect $23/$3E status-bit handler",
            "Effects $23 and $3E share the status-counter path and call the status helper with bit $01 when the status gate at $152C is set.",
            0x20, 0xB2, 0xB6, 0xA5, 0xB7, 0xC9, 0x23, 0xF0, 0x04, 0xC9, 0x3E, 0xD0, 0x15, 0xAD, 0x2C, 0x15),
        EffectClass(
            0x39,
            "status",
            new[] { "original.effect.status_counter", "original.status_bit.02" },
            0x02A5F7,
            "effect $39 status-bit handler",
            "Effect $39 uses the same status helper path with status bit $02 when the status gate at $152C is set.",
            0xC9, 0x39, 0xD0, 0x17, 0xAD, 0x2C, 0x15, 0xF0, 0x09, 0xA9, 0x01, 0x85, 0x00, 0xA9, 0x02, 0x20, 0x0D, 0xA9),
        EffectClass(
            0x5F,
            "resource",
            new[] { "original.effect.zero_active_ki", "original.presentation_flag.40", "original.battle_phase.05" },
            0x02A5C1,
            "effect $5F active KI clear handler",
            "Effect $5F sets battle phase $B6=5, selects the active battle slot, clears active KI bytes +$05 and +$06, and exits through presentation flag $1527=$40.",
            0xC9, 0x5F, 0xD0, 0x18, 0xA9, 0x05, 0x85, 0xB6, 0x20, 0xB2, 0xB6, 0xA9, 0x00, 0x99, 0x05, 0x00, 0x99, 0x06, 0x00),
        EffectClass(
            0x3D,
            "transform",
            new[] { "original.effect.copy_slot_20_to_card", "original.effect.bp_x10", "original.calls.1c806c" },
            0x02A612,
            "effect $3D/$5A transform-style handler",
            "Effects $3D and $5A copy active slot byte +$20 into +$01, stage active battle power, multiply it by 10 through $1C:806C, and write the result back to the active record.",
            0xC9, 0x5A, 0xF0, 0x04, 0xC9, 0x3D, 0xD0, 0x3E, 0xB9, 0x20, 0x00, 0x99, 0x01, 0x00, 0xC2, 0x20, 0xB9, 0x07, 0x00),
        EffectClass(
            0x40,
            "status",
            new[] { "original.effect.mass_control", "original.control_bits.70" },
            0x02A776,
            "effect $40 mass control-bit handler",
            "Effect $40 walks player, opponent, and active target records and ORs $70 into battle-record control byte +$18.",
            0xC9, 0x40, 0xD0, 0x32, 0xA0, 0x00, 0x00, 0xB9, 0x18, 0x0B, 0x09, 0x70, 0x99, 0x18, 0x0B),
        EffectClass(
            0x41,
            "status",
            new[] { "original.effect.status_counter", "original.status_bit.04" },
            0x02A650,
            "effect $41 status-bit handler",
            "Effect $41 computes a small RNG-driven counter and calls the status helper with bit $04.",
            0xC9, 0x41, 0xD0, 0x1A, 0xA9, 0x01, 0x85, 0x00, 0xA5, 0x2F, 0x29, 0x03, 0xD0, 0x02, 0xE6, 0x00, 0xA9, 0x04, 0x20, 0x0D, 0xA9),
        EffectClass(
            0x44,
            "presentation",
            new[] { "original.effect.result_tuple", "original.no_stat_write", "original.effect.power_up_ki_defense_prepass" },
            0x02A676,
            "effect $44 result tuple handler",
            "Effect $44 selects the common result tuple X=$0000/Y=$0050 and jumps to the shared result exit without a local stat write in this handler. The separate $85:A34A prepass boosts a random active $0Exx record's Defense by 20, clamped to $FF.",
            0xC9, 0x44, 0xD0, 0x09, 0xA2, 0x00, 0x00, 0xA0, 0x50, 0x00, 0x4C, 0x07, 0xA9),
        EffectClass(
            0x4C,
            "resource",
            new[] { "original.effect.drain_ki" },
            0x02A7E5,
            "effect $4C KI drain handler",
            "Effect $4C gates on the staged hit state, indexes an RNG/divisor table from $2F, and transfers KI through the active source/target records.",
            0xC9, 0x4C, 0xD0, 0x6A, 0xAD, 0xCC, 0x14, 0xF0, 0x64, 0xA2, 0x00, 0x00, 0xAD, 0xCD, 0x14, 0xC9, 0x02),
        EffectClass(
            0x4B,
            "stat-modifier",
            new[] { "original.effect.bp_boost_once", "original.once_per_target_gate.1529" },
            0x02A700,
            "effect $4B once-per-target BP boost handler",
            "Effect $4B uses the $1529 once-per-target bitfield keyed by $14C5>>4, then adds floor(BP/2) to the active record's BP, halving again to floor(BP/4) when the active card byte +$01 equals $2F. The result is clamped to the 24-bit BP ceiling $FFFFFF.",
            0xC9, 0x4B, 0xD0, 0x72, 0xA9, 0x00, 0xEB, 0xAD, 0xC5, 0x14, 0x4A, 0x4A, 0x4A, 0x4A, 0xAA, 0xBF, 0x88, 0xA9, 0x05, 0x2D, 0x29, 0x15, 0xD0, 0x50),
        EffectClass(
            0x52,
            "transform",
            new[] { "original.effect.kaioken_state", "original.kaioken_card.3a", "original.kaioken_state_flag.0c36" },
            0x02A87B,
            "effect $52 Kaioken state handler",
            "Effect $52 sets battle phase $B6=3, writes the Kaioken card byte $3A to the active slot card field +$01, and sets the Kaioken state sentinel $0C36=$80 before exiting through the shared result tuple.",
            0xC9, 0x52, 0xD0, 0x17, 0xA9, 0x03, 0x85, 0xB6, 0xA9, 0x3A, 0x99, 0x01, 0x00, 0xA9, 0x80, 0x8D, 0x36, 0x0C, 0xA2, 0x00, 0x00, 0xA0, 0xFF, 0xFF),
        EffectClass(
            0x4E,
            "custom",
            new[] { "original.effect.drain_hp" },
            0x02A6BA,
            "effect $4E HP drain handler",
            "Effect $4E gates on the staged hit state, subtracts a quarter of target HP, and adds the drained value through the active records.",
            0xC9, 0x4E, 0xD0, 0x42, 0xAD, 0xCC, 0x14, 0xF0, 0x34, 0xAD, 0xCD, 0x14, 0xC9, 0x02, 0x90, 0x2D),
        EffectClass(
            0x50,
            "status",
            new[] { "original.effect.status_counter", "original.status_bit.08" },
            0x02A853,
            "effect $50 status-bit handler",
            "Effect $50 uses RNG bit $2F bit0 as a short counter and calls the status helper with bit $08.",
            0xC9, 0x50, 0xD0, 0x24, 0xAD, 0xCC, 0x14, 0xD0, 0x05, 0x9C, 0xCD, 0x14, 0x80, 0x11, 0xA5, 0x2F, 0x29, 0x01, 0x1A),
        EffectClass(
            0x5A,
            "transform",
            new[] { "original.effect.copy_slot_20_to_card", "original.effect.bp_x10", "original.calls.1c806c" },
            0x02A612,
            "effect $3D/$5A transform-style handler",
            "Effects $3D and $5A copy active slot byte +$20 into +$01, stage active battle power, multiply it by 10 through $1C:806C, and write the result back to the active record.",
            0xC9, 0x5A, 0xF0, 0x04, 0xC9, 0x3D, 0xD0, 0x3E, 0xB9, 0x20, 0x00, 0x99, 0x01, 0x00, 0xC2, 0x20, 0xB9, 0x07, 0x00),
        EffectClass(
            0x36,
            "presentation",
            new[] { "original.effect.kienzan_flag_27", "original.kienzan_flag.1527.20" },
            0x02A5DD,
            "effect $36/$37/$5E Kienzan flag $1527 handler",
            "Effects $36 and $37 unconditionally write $20 into the Kienzan presentation flag $1527; effect $5E shares the write but is gated by the active slot card byte +$01 equal to $21.",
            0xC9, 0x36, 0xF0, 0x0F, 0xC9, 0x37, 0xF0, 0x0B, 0xC9, 0x5E, 0xD0, 0x0E, 0xB9, 0x01, 0x00, 0xC9, 0x21, 0xD0, 0x06, 0xA2, 0x20),
        EffectClass(
            0x37,
            "presentation",
            new[] { "original.effect.kienzan_flag_27", "original.kienzan_flag.1527.20" },
            0x02A5DD,
            "effect $36/$37/$5E Kienzan flag $1527 handler",
            "Effects $36 and $37 unconditionally write $20 into the Kienzan presentation flag $1527; effect $5E shares the write but is gated by the active slot card byte +$01 equal to $21.",
            0xC9, 0x36, 0xF0, 0x0F, 0xC9, 0x37, 0xF0, 0x0B, 0xC9, 0x5E, 0xD0, 0x0E, 0xB9, 0x01, 0x00, 0xC9, 0x21, 0xD0, 0x06, 0xA2, 0x20),
        EffectClass(
            0x5E,
            "presentation",
            new[] { "original.effect.kienzan_flag_27", "original.kienzan_flag.1527.20", "original.gate_card.21" },
            0x02A5DD,
            "effect $36/$37/$5E Kienzan flag $1527 handler",
            "Effects $36 and $37 unconditionally write $20 into the Kienzan presentation flag $1527; effect $5E shares the write but is gated by the active slot card byte +$01 equal to $21.",
            0xC9, 0x36, 0xF0, 0x0F, 0xC9, 0x37, 0xF0, 0x0B, 0xC9, 0x5E, 0xD0, 0x0E, 0xB9, 0x01, 0x00, 0xC9, 0x21, 0xD0, 0x06, 0xA2, 0x20),
        EffectClass(
            0x32,
            "presentation",
            new[] { "original.effect.kienzan_flag_28", "original.kienzan_flag.1528.80" },
            0x02A8BD,
            "effect $32/$56/$51 Kienzan flag $1528 handler",
            "Effects $32 and $56 set the Kienzan presentation flag $1528=$80; effect $51 first sets $1527=$20 before falling through to the same $1528=$80 write.",
            0xC9, 0x32, 0xF0, 0x0D, 0xC9, 0x56, 0xF0, 0x09, 0xC9, 0x51, 0xD0, 0x0B, 0xA9, 0x20, 0x8D, 0x27, 0x15, 0xA9, 0x80, 0x8D, 0x28, 0x15, 0x60),
        EffectClass(
            0x56,
            "presentation",
            new[] { "original.effect.kienzan_flag_28", "original.kienzan_flag.1528.80" },
            0x02A8BD,
            "effect $32/$56/$51 Kienzan flag $1528 handler",
            "Effects $32 and $56 set the Kienzan presentation flag $1528=$80; effect $51 first sets $1527=$20 before falling through to the same $1528=$80 write.",
            0xC9, 0x32, 0xF0, 0x0D, 0xC9, 0x56, 0xF0, 0x09, 0xC9, 0x51, 0xD0, 0x0B, 0xA9, 0x20, 0x8D, 0x27, 0x15, 0xA9, 0x80, 0x8D, 0x28, 0x15, 0x60),
        EffectClass(
            0x51,
            "presentation",
            new[] { "original.effect.kienzan_flag_27", "original.effect.kienzan_flag_28", "original.kienzan_flag.1527.20", "original.kienzan_flag.1528.80" },
            0x02A8BD,
            "effect $32/$56/$51 Kienzan flag $1528 handler",
            "Effects $32 and $56 set the Kienzan presentation flag $1528=$80; effect $51 first sets $1527=$20 before falling through to the same $1528=$80 write.",
            0xC9, 0x32, 0xF0, 0x0D, 0xC9, 0x56, 0xF0, 0x09, 0xC9, 0x51, 0xD0, 0x0B, 0xA9, 0x20, 0x8D, 0x27, 0x15, 0xA9, 0x80, 0x8D, 0x28, 0x15, 0x60),
        EffectClass(
            0x5B,
            "presentation",
            new[] { "original.effect.presentation_counter", "original.presentation_counter.14e8", "original.battle_phase.02", "original.result_tuple.0000_0044" },
            0x02A8D4,
            "effect $5B presentation counter handler",
            "Effect $5B increments the presentation counter at $14E8, sets battle phase $B6=2, and exits through the shared result tuple X=$0000/Y=$0044.",
            0xC9, 0x5B, 0xD0, 0x10, 0xEE, 0xE8, 0x14, 0xA9, 0x02, 0x85, 0xB6, 0xA2, 0x00, 0x00, 0xA0, 0x44, 0x00, 0x4C, 0x07, 0xA9)
    };

    private static readonly MechanicSiteDefinition[] CardSetupSiteDefinitions =
    {
        Site(
            0x0294A1,
            "card setup helper entry and actor setup word load",
            "helper",
            new[] { "actor id", "$0D:829E actor setup words", "$02:B214 battler favorite/default mode" },
            "Saves the actor id, loads a two-byte setup word from actor*2, and indexes battler data at actor*14.",
            "Drive card setup from actor id through actor setup data and battler favorite/default mode.",
            0xDA, 0x48, 0x48, 0xA9, 0x00, 0xEB, 0x68, 0x0A, 0xAA, 0xC2, 0x20, 0xBF, 0x9E, 0x82, 0x0D, 0x85, 0x03),
        Site(
            0x0294D0,
            "card setup word decode",
            "helper",
            new[] { "setup low byte", "setup high byte", "attack profile", "defense profile", "mode seed" },
            "Decodes a packed setup word into separate card attack profile, card defense profile, and action-mode seed fields.",
            "Keep attack profile, defense profile, and mode seed as separate card setup inputs.",
            0xA5, 0x03, 0x29, 0xF0, 0xD0, 0x18, 0xA5, 0x03, 0x29, 0x0F, 0x85, 0x02, 0xA5, 0x04, 0x29, 0xF0),
        Site(
            0x0294EE,
            "card attack profile lookup",
            "helper",
            new[] { "$2F/$30 attack RNG stream", "$1D:8CD0 value profile table", "$00 card attack" },
            "Advances the attack RNG stream, combines the low five bits with the attack profile offset, and reads the card attack value.",
            "Roll card attack from the selected 32-entry profile using the $2F/$30 RNG stream.",
            0x22, 0xA3, 0x82, 0x00, 0xA9, 0x00, 0xEB, 0xA5, 0x2F, 0x29, 0x1F, 0x05, 0x00, 0xAA, 0xBF, 0xD0, 0x8C, 0x1D),
        Site(
            0x029502,
            "card defense profile lookup",
            "helper",
            new[] { "$31/$32 defense RNG stream", "$1D:8CD0 value profile table", "$01 card defense" },
            "Advances the defense RNG stream, combines the low five bits with the defense profile offset, and reads the card defense value.",
            "Roll card defense independently from attack using the $31/$32 RNG stream.",
            0x22, 0xB5, 0x82, 0x00, 0xA9, 0x00, 0xEB, 0xA5, 0x31, 0x29, 0x1F, 0x05, 0x01, 0xAA, 0xBF, 0xD0, 0x8C, 0x1D),
        Site(
            0x029516,
            "card style table lookup",
            "helper",
            new[] { "$31/$32 style RNG stream", "$1D:8D70 style table", "$03 style candidate" },
            "Advances the defense/style RNG stream again and maps the low four bits through the 16-entry style table.",
            "Use the style candidate as the base generated mode before seed-specific policy adjustments.",
            0x22, 0xB5, 0x82, 0x00, 0xA9, 0x00, 0xEB, 0xA5, 0x31, 0x29, 0x0F, 0xAA, 0xBF, 0x70, 0x8D, 0x1D),
        Site(
            0x029528,
            "card mode seed 0/1/2 policy",
            "helper",
            new[] { "mode seed", "$2F", "generated mode 5" },
            "Seeds 1 and 2 can force generated mode 5 based on $2F thresholds; seed 0 keeps the style candidate.",
            "Model generated mode 5 as a card setup policy result, not as a concrete action id.",
            0xA5, 0x02, 0xF0, 0x24, 0xC9, 0x03, 0xB0, 0x14, 0xC9, 0x01, 0xD0, 0x04, 0xA5, 0x2F, 0x30, 0x18),
        Site(
            0x029544,
            "card mode seed 3/default policy",
            "helper",
            new[] { "mode seed", "style candidate", "default mode", "$2F" },
            "Seed 3 rerolls until the style differs from default; seed 5 and higher seeds can fall back to the battler default mode.",
            "Preserve seed-specific distinction between style candidate, reroll, forced mode 5, and default-mode fallback.",
            0xA5, 0x02, 0xC9, 0x03, 0xD0, 0x0A, 0xA5, 0x03, 0xC5, 0x05, 0xF0, 0xC6, 0xA5, 0x03, 0x80, 0x12),
        Site(
            0x02A056,
            "player-side battle record card setup caller",
            "caller",
            new[] { "$0Bxx +$14", "$0Bxx +$15", "$0Bxx +$16", "$0Bxx +$18", "$0Bxx +$1B" },
            "Calls the shared card setup helper and stores attack, defense, and generated mode into the player-side battle record.",
            "Run card setup before action selection and set the favorite/style flag when generated mode is 7 or matches +$1B.",
            0xB9, 0x01, 0x0B, 0x22, 0xA1, 0x94, 0x05, 0xA5, 0x00, 0x99, 0x14, 0x0B, 0xA5, 0x01, 0x99, 0x15, 0x0B),
        Site(
            0x02A0C6,
            "opponent-side battle record card setup caller",
            "caller",
            new[] { "$0Exx +$14", "$0Exx +$15", "$0Exx +$16", "$0Exx +$18", "$0Exx +$1B" },
            "Calls the shared card setup helper and stores attack, defense, and generated mode into the opponent-side battle record.",
            "Mirror the same card setup policy for opponent-side battle records.",
            0xB9, 0x01, 0x0E, 0x22, 0xA1, 0x94, 0x05, 0xA5, 0x00, 0x99, 0x14, 0x0E, 0xA5, 0x01, 0x99, 0x15, 0x0E),
        Site(
            0x0E8B6B,
            "scripted support card payload caller",
            "caller",
            new[] { "actor id $53", "$14D8 pending attack/defense", "$14DA pending mode" },
            "Calls the same card setup helper for the scripted support payload and stores attack/defense plus generated mode.",
            "Use the shared card setup policy for scripted support payloads as well as normal battle records.",
            0xA9, 0x53, 0x22, 0xA1, 0x94, 0x05, 0xA4, 0x00, 0x8C, 0xD8, 0x14, 0xA5, 0x02, 0x8D, 0xDA, 0x14),
        Site(
            0x0002A3,
            "card attack RNG stream update",
            "rng helper",
            new[] { "$2F/$30" },
            "Updates the attack RNG stream as old*5+$0011 in 16-bit mode.",
            "Use this RNG update before card attack profile lookup.",
            0xC2, 0x20, 0xA5, 0x2F, 0x0A, 0x0A, 0x18, 0x65, 0x2F, 0x18, 0x69, 0x11, 0x00, 0x85, 0x2F),
        Site(
            0x0002B5,
            "card defense/style RNG stream update",
            "rng helper",
            new[] { "$31/$32" },
            "Updates the defense/style RNG stream as old*5+$0011 in 16-bit mode.",
            "Use this RNG update before card defense and style table lookup.",
            0xC2, 0x20, 0xA5, 0x31, 0x0A, 0x0A, 0x18, 0x65, 0x31, 0x18, 0x69, 0x11, 0x00, 0x85, 0x31)
    };

    private static readonly ItemUseHandlerPatternDefinition[] ItemUseHandlerPatternDefinitions =
    {
        ItemPattern("returns to caller", new[] { "return" }, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), 0x6B),
        ItemPattern("reads selected actor current HP", new[] { "hp" }, new[] { "$0B03 selected actor current HP" }, Array.Empty<string>(), Array.Empty<string>(), 0xBD, 0x03, 0x0B),
        ItemPattern("writes selected actor current HP", new[] { "hp" }, Array.Empty<string>(), new[] { "$0B03 selected actor current HP" }, Array.Empty<string>(), 0x9D, 0x03, 0x0B),
        ItemPattern("reads selected actor max HP", new[] { "hp" }, new[] { "$0B0A selected actor max HP" }, Array.Empty<string>(), Array.Empty<string>(), 0xBD, 0x0A, 0x0B),
        ItemPattern("reads selected actor current KI", new[] { "ki" }, new[] { "$0B05 selected actor current KI" }, Array.Empty<string>(), Array.Empty<string>(), 0xBD, 0x05, 0x0B),
        ItemPattern("writes selected actor current KI", new[] { "ki" }, Array.Empty<string>(), new[] { "$0B05 selected actor current KI" }, Array.Empty<string>(), 0x9D, 0x05, 0x0B),
        ItemPattern("reads selected actor max KI", new[] { "ki" }, new[] { "$0B0C selected actor max KI" }, Array.Empty<string>(), Array.Empty<string>(), 0xBD, 0x0C, 0x0B),
        ItemPattern("reads selected actor BP low word", new[] { "battle_power" }, new[] { "$0B07 selected actor BP low word" }, Array.Empty<string>(), Array.Empty<string>(), 0xBD, 0x07, 0x0B),
        ItemPattern("writes selected actor BP low word", new[] { "battle_power" }, Array.Empty<string>(), new[] { "$0B07 selected actor BP low word" }, Array.Empty<string>(), 0x9D, 0x07, 0x0B),
        ItemPattern("reads selected actor BP high byte", new[] { "battle_power" }, new[] { "$0B09 selected actor BP high byte" }, Array.Empty<string>(), Array.Empty<string>(), 0xBD, 0x09, 0x0B),
        ItemPattern("writes selected actor BP high byte", new[] { "battle_power" }, Array.Empty<string>(), new[] { "$0B09 selected actor BP high byte" }, Array.Empty<string>(), 0x9D, 0x09, 0x0B),
        ItemPattern("writes temp target HP", new[] { "hp", "staged_value" }, Array.Empty<string>(), new[] { "$0740 staged HP value" }, Array.Empty<string>(), 0x8D, 0x40, 0x07),
        ItemPattern("writes temp target KI", new[] { "ki", "staged_value" }, Array.Empty<string>(), new[] { "$0742 staged KI value" }, Array.Empty<string>(), 0x8D, 0x42, 0x07),
        ItemPattern("writes staged BP low word", new[] { "battle_power", "staged_value" }, Array.Empty<string>(), new[] { "$0744 staged BP low word" }, Array.Empty<string>(), 0x8D, 0x44, 0x07),
        ItemPattern("writes staged BP high byte", new[] { "battle_power", "staged_value" }, Array.Empty<string>(), new[] { "$0746 staged BP high byte" }, Array.Empty<string>(), 0x8D, 0x46, 0x07),
        ItemPattern("reads selected actor index", new[] { "target_selection" }, new[] { "$0748 selected actor index" }, Array.Empty<string>(), Array.Empty<string>(), 0xAC, 0x48, 0x07),
        ItemPattern("loads selected actor index", new[] { "target_selection" }, new[] { "$0748 selected actor index" }, Array.Empty<string>(), Array.Empty<string>(), 0xAE, 0x48, 0x07),
        ItemPattern("increments support state", new[] { "state_machine" }, Array.Empty<string>(), new[] { "$073C state index" }, Array.Empty<string>(), 0xEE, 0x3C, 0x07),
        ItemPattern("clears support state", new[] { "state_machine" }, Array.Empty<string>(), new[] { "$073C state index" }, Array.Empty<string>(), 0x9C, 0x3C, 0x07),
        ItemPattern("increments support substate", new[] { "state_machine" }, Array.Empty<string>(), new[] { "$073D substate/timer" }, Array.Empty<string>(), 0xEE, 0x3D, 0x07),
        ItemPattern("clears support substate", new[] { "state_machine" }, Array.Empty<string>(), new[] { "$073D substate/timer" }, Array.Empty<string>(), 0x9C, 0x3D, 0x07),
        ItemPattern("reads item script counter", new[] { "state_machine" }, new[] { "$0D62 item script counter" }, Array.Empty<string>(), Array.Empty<string>(), 0xAD, 0x62, 0x0D),
        ItemPattern("writes item script counter", new[] { "state_machine" }, Array.Empty<string>(), new[] { "$0D62 item script counter" }, Array.Empty<string>(), 0x8D, 0x62, 0x0D),
        ItemPattern("increments item script counter", new[] { "state_machine" }, Array.Empty<string>(), new[] { "$0D62 item script counter" }, Array.Empty<string>(), 0xEE, 0x62, 0x0D),
        ItemPattern("clears item script counter", new[] { "state_machine" }, Array.Empty<string>(), new[] { "$0D62 item script counter" }, Array.Empty<string>(), 0x9C, 0x62, 0x0D),
        ItemPattern("writes message selector", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D66 message selector" }, Array.Empty<string>(), 0x8D, 0x66, 0x0D),
        ItemPattern("clears message selector", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D66 message selector" }, Array.Empty<string>(), 0x9C, 0x66, 0x0D),
        ItemPattern("writes message wait marker", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D67 message wait marker" }, Array.Empty<string>(), 0x8D, 0x67, 0x0D),
        ItemPattern("clears message-progress byte", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D60 message/progress byte" }, Array.Empty<string>(), 0x9C, 0x60, 0x0D),
        ItemPattern("sets support flag bit6", new[] { "scripted_support" }, new[] { "$0C35 scripted support flags" }, new[] { "$0C35 bit6" }, Array.Empty<string>(), 0xAD, 0x35, 0x0C, 0x09, 0x40),
        ItemPattern("sets support flag bit3", new[] { "scripted_support" }, new[] { "$0C35 scripted support flags" }, new[] { "$0C35 bit3" }, Array.Empty<string>(), 0xAD, 0x35, 0x0C, 0x09, 0x08),
        ItemPattern("sets support flag bit2", new[] { "scripted_support" }, new[] { "$0C35 scripted support flags" }, new[] { "$0C35 bit2" }, Array.Empty<string>(), 0xAD, 0x35, 0x0C, 0x09, 0x04),
        ItemPattern("sets support flag bit7", new[] { "scripted_support" }, new[] { "$0C35 scripted support flags" }, new[] { "$0C35 bit7" }, Array.Empty<string>(), 0xAD, 0x35, 0x0C, 0x09, 0x80),
        ItemPattern("writes support flags", new[] { "scripted_support" }, Array.Empty<string>(), new[] { "$0C35 scripted support flags" }, Array.Empty<string>(), 0x8D, 0x35, 0x0C),
        ItemPattern("writes card/status byte 1", new[] { "status_or_card_state" }, Array.Empty<string>(), new[] { "$0143 selected actor card/status byte" }, Array.Empty<string>(), 0x99, 0x43, 0x01),
        ItemPattern("writes card/status byte 2", new[] { "status_or_card_state" }, Array.Empty<string>(), new[] { "$0144 selected actor card/status byte" }, Array.Empty<string>(), 0x99, 0x44, 0x01),
        ItemPattern("writes card/status byte 3", new[] { "status_or_card_state" }, Array.Empty<string>(), new[] { "$0145 selected actor card/status byte" }, Array.Empty<string>(), 0x99, 0x45, 0x01),
        ItemPattern("calls target/display gate helper", new[] { "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:F165" }, 0x22, 0x65, 0xF1, 0x01),
        ItemPattern("calls support threshold helper", new[] { "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:F150" }, 0x22, 0x50, 0xF1, 0x01),
        ItemPattern("calls support queue helper", new[] { "message_flow", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:BE70" }, 0x22, 0x70, 0xBE, 0x01),
        ItemPattern("calls support finalize helper", new[] { "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:BEAD" }, 0x22, 0xAD, 0xBE, 0x01),
        ItemPattern("calls shared item cleanup helper", new[] { "cleanup", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:8BC1" }, 0x22, 0xC1, 0x8B, 0x01),
        ItemPattern("calls token compaction helper", new[] { "event_token", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:C639" }, 0x22, 0x39, 0xC6, 0x01),
        ItemPattern("calls animation/progress helper", new[] { "presentation", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:F46F" }, 0x22, 0x6F, 0xF4, 0x01),
        ItemPattern("calls message/control setup helper", new[] { "message_flow", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:B6BF" }, 0x22, 0xBF, 0xB6, 0x01),
        ItemPattern("calls selection refresh helper", new[] { "target_selection", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$00:8A28" }, 0x22, 0x28, 0x8A, 0x00)
    };

    private static readonly ItemUseHandlerPatternDefinition[] MessageFlowHandlerPatternDefinitions =
    {
        MessagePattern("returns to caller", new[] { "return" }, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), 0x6B),
        MessagePattern("calls queue helper 01:A48F", new[] { "message_flow", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:A48F" }, 0x22, 0x8F, 0xA4, 0x01),
        MessagePattern("reads message control state", new[] { "message_flow" }, new[] { "$0D5F control state" }, Array.Empty<string>(), Array.Empty<string>(), 0xAD, 0x5F, 0x0D),
        MessagePattern("writes message control state", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D5F control state" }, Array.Empty<string>(), 0x8D, 0x5F, 0x0D),
        MessagePattern("clears message control state", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D5F control state" }, Array.Empty<string>(), 0x9C, 0x5F, 0x0D),
        MessagePattern("reads message progress byte", new[] { "message_flow" }, new[] { "$0D60 progress byte" }, Array.Empty<string>(), Array.Empty<string>(), 0xAD, 0x60, 0x0D),
        MessagePattern("writes message progress byte", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D60 progress byte" }, Array.Empty<string>(), 0x8D, 0x60, 0x0D),
        MessagePattern("clears message progress byte", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D60 progress byte" }, Array.Empty<string>(), 0x9C, 0x60, 0x0D),
        MessagePattern("reads message selector", new[] { "message_flow" }, new[] { "$0D66 selector" }, Array.Empty<string>(), Array.Empty<string>(), 0xAD, 0x66, 0x0D),
        MessagePattern("writes message selector", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D66 selector" }, Array.Empty<string>(), 0x8D, 0x66, 0x0D),
        MessagePattern("clears message selector", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D66 selector" }, Array.Empty<string>(), 0x9C, 0x66, 0x0D),
        MessagePattern("reads message wait marker", new[] { "message_flow" }, new[] { "$0D67 wait marker" }, Array.Empty<string>(), Array.Empty<string>(), 0xAD, 0x67, 0x0D),
        MessagePattern("writes message wait marker", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D67 wait marker" }, Array.Empty<string>(), 0x8D, 0x67, 0x0D),
        MessagePattern("clears message wait marker", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D67 wait marker" }, Array.Empty<string>(), 0x9C, 0x67, 0x0D),
        MessagePattern("reads message queue cursor low", new[] { "message_flow" }, new[] { "$0D7D queue cursor low" }, Array.Empty<string>(), Array.Empty<string>(), 0xAD, 0x7D, 0x0D),
        MessagePattern("reads message queue cursor high", new[] { "message_flow" }, new[] { "$0D7E queue cursor high" }, Array.Empty<string>(), Array.Empty<string>(), 0xAD, 0x7E, 0x0D),
        MessagePattern("writes message queue cursor", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D7D/$0D7E queue cursor" }, Array.Empty<string>(), 0x8D, 0x7D, 0x0D),
        MessagePattern("writes message queue cursor", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D7D/$0D7E queue cursor" }, Array.Empty<string>(), 0x8D, 0x7E, 0x0D),
        MessagePattern("reads message substate 0x62", new[] { "message_flow" }, new[] { "$0D62 state" }, Array.Empty<string>(), Array.Empty<string>(), 0xAD, 0x62, 0x0D),
        MessagePattern("increments message substate 0x68", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D68 substate" }, Array.Empty<string>(), 0xEE, 0x68, 0x0D),
        MessagePattern("clears message substate 0x68", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D68 substate" }, Array.Empty<string>(), 0x9C, 0x68, 0x0D),
        MessagePattern("reads message substate 0x68", new[] { "message_flow" }, new[] { "$0D68 substate" }, Array.Empty<string>(), Array.Empty<string>(), 0xAD, 0x68, 0x0D),
        MessagePattern("reads message helper marker 0x70BE", new[] { "message_flow", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:70BE" }, 0x22, 0x70, 0xBE, 0x01),
        MessagePattern("calls helper 01:1EB6", new[] { "message_flow", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:B61E" }, 0x22, 0x1E, 0xB6, 0x01),
        MessagePattern("calls helper 01:7AB6", new[] { "message_flow", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:B67A" }, 0x22, 0x7A, 0xB6, 0x01),
        MessagePattern("calls helper 01:BB89", new[] { "message_flow", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$01:BB89" }, 0x22, 0xBB, 0x89, 0x01),
        MessagePattern("calls helper 04:B685", new[] { "message_flow", "helper_call" }, Array.Empty<string>(), Array.Empty<string>(), new[] { "$04:B685" }, 0x22, 0xB6, 0x85, 0x04),
        MessagePattern("writes message context byte $0D7C", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$0D7C context" }, Array.Empty<string>(), 0x8D, 0x7C, 0x0D),
        MessagePattern("reads message context byte $0D7C", new[] { "message_flow" }, new[] { "$0D7C context" }, Array.Empty<string>(), Array.Empty<string>(), 0xAD, 0x7C, 0x0D),
        MessagePattern("writes queue marker 7E:4800", new[] { "message_flow" }, Array.Empty<string>(), new[] { "$7E4800" }, Array.Empty<string>(), 0x8D, 0x00, 0x48, 0x7E),
        MessagePattern("reads queue marker 7E:4800", new[] { "message_flow" }, new[] { "$7E4800" }, Array.Empty<string>(), Array.Empty<string>(), 0xAD, 0x00, 0x48, 0x7E)
    };

    private static readonly MechanicSiteDefinition[] BattleEventTokenSiteDefinitions =
    {
        Site(
            0x0E8A85,
            "battle token scan helper",
            "helper",
            new[] { "$01B2", "$0100 token ids" },
            "Scans the compact event-token list for a token id, advancing by two bytes per entry.",
            "Implement token presence by scanning token ids only; companion bytes belong to lifetime/compaction.",
            0x85, 0x11, 0xAD, 0xB2, 0x01, 0xF0, 0x13),
        Site(
            0x0E8AA2,
            "battle quick-add helper",
            "helper",
            new[] { "$01B2", "$0100 token ids" },
            "Appends a token id at $0100 + $01B2*2 and increments $01B2 without initializing the companion byte.",
            "Use this as a one-shot battle trigger enqueue, not a full event-record allocation.",
            0x48, 0xA9, 0x00, 0xEB, 0xAD, 0xB2, 0x01),
        Site(
            0x0E8AB3,
            "matched token consume helper",
            "helper",
            new[] { "$0101 companion byte", "$01B2" },
            "Clears the matched token companion byte and jumps to the shared compaction helper.",
            "Consume by invalidating the matched entry, then compacting the token list.",
            0xA9, 0x00, 0x9F, 0x01, 0x01, 0x1D),
        Site(
            0x00C639,
            "shared token compaction helper",
            "helper",
            new[] { "$01B2", "$0100/$0101 entries", "$7E:2BA0 metadata" },
            "Finds zero companion bytes, shifts later token entries and parallel metadata left, then decrements $01B2.",
            "Model token deletion as compact-list removal with parallel metadata shifting.",
            0xA2, 0x00, 0x00, 0xBD, 0x01, 0x01, 0xD0, 0x03),
        Site(
            0x00C671,
            "general event-token add helper",
            "helper",
            new[] { "$1640 token id", "$0100/$0101 entries", "$01B2" },
            "Adds a full event token and writes the companion byte from the event-token companion table or special case.",
            "Keep this separate from battle quick-add tokens because it initializes lifetime state.",
            0xA9, 0x00, 0xEB, 0xAD, 0xB2, 0x01, 0x0A),
        Site(
            0x0E8B46,
            "$0C35 token queue and Yajirobe payload setup",
            "producer",
            new[] { "$0C35", "$14D8", "$14DA", "token $12", "token $14" },
            "Bit3 queues token $14 and clears pending payload; bit6 queues token $12, clears bit6, and computes actor $53 card payload.",
            "Represent $12/$14 as queued scripted support triggers and keep $14D8/$14DA as pending payload state.",
            0xAD, 0x35, 0x0C, 0x29, 0x08, 0xF0, 0x06, 0xA9, 0x14, 0x22, 0xA2, 0x8A, 0x1D),
        Site(
            0x0E8B7C,
            "Yajirobe support actor install",
            "consumer",
            new[] { "$14D8", "$14DA", "$0C73", "$1414/$1416/$1418", "$01B2" },
            "Installs a scripted support actor when the pending card payload passes side/threshold checks, then consumes the queued token.",
            "Install the support actor from pending payload state and clear $14D8 after installation.",
            0xAD, 0xD8, 0x14, 0xF0, 0x5A, 0xA5, 0x04, 0xF0, 0x17),
        Site(
            0x0284E5,
            "Gohan static template branch",
            "consumer",
            new[] { "$0C35", "$0C42", "$1400 actor slot", "$B6" },
            "When $0C35 bits4/5 equal $20, promotes the flag state, sets $0C42 bit6, installs a static actor template, and requests presentation state.",
            "Handle this as a scripted template install, not a normal selected action.",
            0xAD, 0x35, 0x0C, 0x29, 0x30, 0xC9, 0x20),
        Site(
            0x02850F,
            "Gohan reserve-record token consumer",
            "consumer",
            new[] { "$0C35", "token $14", "$0Bxx source record", "$1400 actor slot" },
            "Consumes $0C35 bit3, copies the matching live reserve record into $1400, scans/consumes token $14, and stages presentation state.",
            "Treat token $14 as the pending reserve-record injection trigger.",
            0xAD, 0x35, 0x0C, 0x29, 0x08, 0xF0, 0x47),
        Site(
            0x02A30B,
            "Body Switch token $18 prepass",
            "consumer",
            new[] { "token $18", "$15F1", "$14CC", "$14CD" },
            "Scans for token $18 and consumes it as a one-shot Body Switch removal/guard trigger.",
            "Keep token $18 separate from support tokens $12/$14.",
            0xA9, 0x18, 0x22, 0x85, 0x8A, 0x1D),
        Site(
            0x00EA74,
            "story writer for $0C35 bit6",
            "producer",
            new[] { "$0C35 bit6", "$0C73", "$073C" },
            "Queues the support-injection flag, writes $0C73 from a progress-indexed table, and advances story/progress state $073C.",
            "Story code should queue support state and leave battle-side code to install the actor.",
            0xAD, 0x35, 0x0C, 0x09, 0x40, 0x8D, 0x35, 0x0C),
        Site(
            0x00EB58,
            "story writer for $0C35 bit3",
            "producer",
            new[] { "$0C35 bit3", "$073C" },
            "Sets the reserve-record injection flag and advances story/progress state $073C.",
            "Use bit3 as the queued reserve-copy trigger.",
            0xAD, 0x35, 0x0C, 0x09, 0x08, 0x8D, 0x35, 0x0C),
        Site(
            0x00EC9D,
            "story writer for $0C35 bit5",
            "producer",
            new[] { "$0C35 bit5" },
            "Sets the first-stage template injection flag before returning through a story helper.",
            "Use bit5 as the staged template trigger feeding the bits4/5 promotion branch.",
            0xAD, 0x35, 0x0C, 0x09, 0x20, 0x8D, 0x35, 0x0C),
        Site(
            0x036835,
            "battle reset clears scripted support flags",
            "reset",
            new[] { "$0C35", "$0C42" },
            "Battle-record reset clears scripted support flags $0C35 and $0C42 along with related battle globals.",
            "Clear pending scripted support flags at battle setup/reset.",
            0xE2, 0x20, 0x9C, 0x40, 0x0C, 0x9C, 0x36, 0x0C),
        Site(
            0x025388,
            "direct map/event token $14 producer",
            "producer",
            new[] { "token $14", "$01B2" },
            "A map/event path can write token $14 directly to the current token slot and increment $01B2.",
            "Allow non-battle script code to enqueue the same token $14 trigger without the battle quick-add helper.",
            0xA9, 0x14, 0x9D, 0x00, 0x01, 0xEE, 0xB2, 0x01)
    };

    private static readonly MechanicPatternDefinition[] BattleEventTokenPatternDefinitions =
    {
        Pattern("$0C35 reads", 0xAD, 0x35, 0x0C),
        Pattern("$0C35 writes", 0x8D, 0x35, 0x0C),
        Pattern("$0C35 clears", 0x9C, 0x35, 0x0C),
        Pattern("$0C35 bit3 set", 0x09, 0x08, 0x8D, 0x35, 0x0C),
        Pattern("$0C35 bit5 set", 0x09, 0x20, 0x8D, 0x35, 0x0C),
        Pattern("$0C35 bit6 set", 0x09, 0x40, 0x8D, 0x35, 0x0C),
        Pattern("battle AddToken calls", 0x22, 0xA2, 0x8A, 0x1D),
        Pattern("battle ScanToken calls", 0x22, 0x85, 0x8A, 0x1D),
        Pattern("battle ConsumeToken calls", 0x22, 0xB3, 0x8A, 0x1D),
        Pattern("$01B2 reads", 0xAD, 0xB2, 0x01),
        Pattern("$01B2 increments", 0xEE, 0xB2, 0x01),
        Pattern("$01B2 decrements", 0xCE, 0xB2, 0x01),
        Pattern("$01B2 clears", 0x9C, 0xB2, 0x01),
        Pattern("$14D8 reads", 0xAD, 0xD8, 0x14),
        Pattern("$14D8 writes", 0x8C, 0xD8, 0x14),
        Pattern("$14D8 clears", 0x9C, 0xD8, 0x14)
    };

    private static readonly MechanicSiteDefinition[] ScriptedActorInjectionSiteDefinitions =
    {
        Site(
            0x0284D9,
            "scripted injection dispatcher guard",
            "consumer",
            new[] { "$14D8", "$0C35" },
            "The battle-side dispatcher only enters the local template/reserve branches when no pending Yajirobe payload blocks it.",
            "Resolve pending support payloads before processing local template/reserve branches.",
            0x85, 0x22, 0x0E, 0xB2, 0x05, 0xA5, 0x04, 0x0D, 0xD8, 0x14),
        Site(
            0x0284E5,
            "Gohan static template branch",
            "consumer",
            new[] { "$0C35", "$0C42", "$1400 actor slot", "$B6" },
            "Promotes $0C35 state, sets $0C42 bit6, copies the static template into $1400, and prepares presentation state.",
            "Implement this as a scripted actor install, not a selected action or normal summon.",
            0xAD, 0x35, 0x0C, 0x29, 0x30, 0xC9, 0x20),
        Site(
            0x02850F,
            "Gohan reserve-record branch",
            "consumer",
            new[] { "$0C35 bit3", "$14C3", "$0Bxx source record", "$1400 actor slot" },
            "Clears $0C35 bit3, searches live reserve records for actor id $09, stores the source offset, and copies that record into $1400.",
            "Treat this as pulling a reserve record into the active scripted actor slot.",
            0xAD, 0x35, 0x0C, 0x29, 0x08, 0xF0, 0x47),
        Site(
            0x02853A,
            "reserve token consume and presentation",
            "consumer",
            new[] { "token $14", "$14E0", "$B6", "$14C2" },
            "Scans and consumes token $14, sets presentation state, and clears $14C2 after copying the reserve record.",
            "Token $14 is consumed by the reserve-record install.",
            0x22, 0x85, 0x8A, 0x1D, 0x22, 0xB3, 0x8A, 0x1D),
        Site(
            0x0E8B46,
            "Yajirobe support queue",
            "producer",
            new[] { "$0C35 bit3", "$0C35 bit6", "token $12", "token $14", "$14D8" },
            "Queues token $14 for bit3 or token $12 for bit6 before computing the Yajirobe payload.",
            "Keep reserve token $14 and support token $12 as separate scripted triggers.",
            0xAD, 0x35, 0x0C, 0x29, 0x08, 0xF0, 0x06, 0xA9, 0x14),
        Site(
            0x0E8B6B,
            "Yajirobe card setup payload",
            "producer",
            new[] { "actor id $53", "$14D8", "$14DA" },
            "Runs actor id $53 through the shared card setup helper and stores card/mode outputs as a pending payload.",
            "Generate the support card/mode values through the same helper contract as normal battle records.",
            0xA9, 0x53, 0x22, 0xA1, 0x94, 0x05),
        Site(
            0x0E8B7C,
            "Yajirobe pending payload gate",
            "consumer",
            new[] { "$14D8", "side scratch $03/$04", "comparison source pointer" },
            "Requires nonzero $14D8 and side-dependent threshold checks before copying the support actor template.",
            "Do not install the pending support actor until the same gate accepts the payload.",
            0xAD, 0xD8, 0x14, 0xF0, 0x5A, 0xA5, 0x04),
        Site(
            0x0E8B9C,
            "Yajirobe support actor install",
            "consumer",
            new[] { "$1400 actor slot", "$14D8", "$14DA", "$0C73", "$1414/$1416/$1418" },
            "Copies the support actor template into $1400, overlays pending card/mode fields, and folds $0C73 high bits into slot flags.",
            "Install as a scripted active-slot record with dynamic card/mode fields.",
            0xA2, 0x1F, 0x00, 0xBF, 0xDC, 0x8B, 0x1D, 0x9D, 0x00, 0x14),
        Site(
            0x0E8BC6,
            "Yajirobe token consume and payload clear",
            "consumer",
            new[] { "$01B2", "$14D8", "$14C2", "side scratch $03" },
            "Consumes the most recent queued token, clears pending $14D8, clears $14C2, and returns with Y=-1.",
            "Clear the pending payload after support installation so it cannot repeat.",
            0xAD, 0xB2, 0x01, 0x3A, 0x0A, 0xAA, 0x22, 0xB3, 0x8A, 0x1D),
        Site(
            0x0294A1,
            "shared card setup helper",
            "helper",
            new[] { "input actor id", "output $00/$01/$02" },
            "Derives card attack, defense, and mode tuple for an actor id using the shared actor setup path.",
            "Use the same helper contract for scripted support payloads and normal battle-record setup.",
            0xDA, 0x48, 0x48, 0xA9, 0x00, 0xEB, 0x68),
        Site(
            0x00EA74,
            "story writer for Yajirobe support",
            "producer",
            new[] { "$0C35 bit6", "$0C73", "$073C" },
            "Sets $0C35 bit6, writes $0C73 from a progress-indexed table, then advances story/progress index $073C.",
            "Story code should queue the support flag and companion high-bit source, leaving actor installation to battle code.",
            0xAD, 0x35, 0x0C, 0x09, 0x40, 0x8D, 0x35, 0x0C),
        Site(
            0x00EB58,
            "story writer for Gohan reserve injection",
            "producer",
            new[] { "$0C35 bit3", "$073C" },
            "Sets the reserve-record injection flag and advances story/progress index $073C.",
            "Use bit3 as the queued reserve-copy trigger.",
            0xAD, 0x35, 0x0C, 0x09, 0x08, 0x8D, 0x35, 0x0C),
        Site(
            0x00EC9D,
            "story writer for Gohan template injection",
            "producer",
            new[] { "$0C35 bit5" },
            "Sets the first-stage template injection flag before returning through a story helper.",
            "Use bit5 as the staged template trigger feeding the promotion branch.",
            0xAD, 0x35, 0x0C, 0x09, 0x20, 0x8D, 0x35, 0x0C),
        Site(
            0x036835,
            "battle reset clears injection flags",
            "reset",
            new[] { "$0C35", "$0C42" },
            "Battle reset clears scripted support flags $0C35 and $0C42 along with related battle globals.",
            "Clear pending scripted injection flags at battle setup/reset.",
            0xE2, 0x20, 0x9C, 0x40, 0x0C, 0x9C, 0x36, 0x0C)
    };

    private static readonly MechanicPatternDefinition[] ScriptedActorInjectionPatternDefinitions =
    {
        Pattern("$0C35 reads", 0xAD, 0x35, 0x0C),
        Pattern("$0C35 writes", 0x8D, 0x35, 0x0C),
        Pattern("$0C35 clears", 0x9C, 0x35, 0x0C),
        Pattern("$0C42 reads", 0xAD, 0x42, 0x0C),
        Pattern("$0C42 writes", 0x8D, 0x42, 0x0C),
        Pattern("$0C42 clears", 0x9C, 0x42, 0x0C),
        Pattern("$0C73 reads", 0xAD, 0x73, 0x0C),
        Pattern("$0C73 writes", 0x8D, 0x73, 0x0C),
        Pattern("$14D8 reads", 0xAD, 0xD8, 0x14),
        Pattern("$14D8 writes", 0x8C, 0xD8, 0x14),
        Pattern("$14D8 clears", 0x9C, 0xD8, 0x14),
        Pattern("$14DA writes", 0x8D, 0xDA, 0x14),
        Pattern("$1414 payload writes", 0x8C, 0x14, 0x14),
        Pattern("$1416 mode writes", 0x8D, 0x16, 0x14),
        Pattern("$1418 flag writes", 0x8D, 0x18, 0x14),
        Pattern("ComputeCardSetup calls", 0x22, 0xA1, 0x94, 0x05),
        Pattern("Yajirobe actor setup", 0xA9, 0x53, 0x22, 0xA1, 0x94, 0x05),
        Pattern("Gohan record search", 0xA9, 0x09, 0x20, 0x95, 0xAE),
        Pattern("token $12 add", 0xA9, 0x12, 0x22, 0xA2, 0x8A, 0x1D),
        Pattern("token $14 add", 0xA9, 0x14, 0x22, 0xA2, 0x8A, 0x1D),
        Pattern("token $14 scan", 0xA9, 0x14, 0x22, 0x85, 0x8A, 0x1D)
    };

    private static readonly MechanicSiteDefinition[] EconomySiteDefinitions =
    {
        Site(
            0x0197C5,
            "shop inventory list builder",
            "loader",
            new[] { "$01BD selector", "$83:982F selector keys", "$83:9851 inventory pointers", "$7E:2220 shop item list", "$7E:2261 item count" },
            "Matches the current shop/event selector against a 34-entry key table, follows the matching bank-$83 pointer, and copies item ids until $FF.",
            "Build shop inventories from selector-keyed item-id lists; keep flags/prices as item-table lookups rather than duplicating them per shop.",
            0xA9, 0x03, 0x85, 0x02, 0xA2, 0x00, 0x00, 0xBF, 0x2F, 0x98, 0x03, 0xCD, 0xBD, 0x01),
        Site(
            0x00CACB,
            "item price display lookup",
            "reader",
            new[] { "$0D7C active item/context", "$81:CB8B item price table", "$7E:2BA1 special-case price source" },
            "Loads the display price for the active item/context, with a special case for context $0F, and rejects $FF as not purchasable.",
            "Use the extracted item price table for normal display and handle $FF as a priceless/not-directly-purchasable marker.",
            0xA9, 0x00, 0xEB, 0xAD, 0x7C, 0x0D, 0xAA, 0xC9, 0x0F, 0xD0, 0x0A),
        Site(
            0x01A92C,
            "shop buy debit flow",
            "consumer",
            new[] { "$0D7C active item/context", "$81:CB8B item price table", "$B401 currency word", "$B201 inventory count", "$7E:2220 shop item list" },
            "Loads the active item price, formats the display digits, subtracts the price from the currency word, rejects insufficient funds, then appends the selected item to inventory.",
            "Implement buying as an atomic price-table debit plus inventory append, with an insufficient-currency branch before inventory mutation.",
            0xA9, 0x00, 0xEB, 0xAD, 0x7C, 0x0D, 0xAA, 0xBF, 0x8B, 0xCB, 0x01, 0x8D, 0xB2, 0x07),
        Site(
            0x01A790,
            "shop sell refund flow",
            "consumer",
            new[] { "$0D7C active item/context", "$81:CB8B item price table", "$B401 currency word", "$B201 inventory count" },
            "Loads the active item price, adds it to the currency word, caps the result at 999, removes the selected inventory entry, and refreshes shop state.",
            "Implement selling as price-table refund with a 999 currency cap and compact/remove the sold inventory entry.",
            0xA9, 0x00, 0xEB, 0xAD, 0x7C, 0x0D, 0xAA, 0xBF, 0x8B, 0xCB, 0x01, 0x8D, 0xB2, 0x07)
    };

    private static readonly MechanicSiteDefinition[] CampaignVmSiteDefinitions =
    {
        Site(
            0x01D300,
            "bank-$83 campaign/event branch hub",
            "dispatcher",
            new[] { "$164B", "$01D8", "$01A1", "$01A0" },
            "Branches story/event flow by progress and local state values, including $01A0 values $05/$09/$0B/$10/$16/$18.",
            "Treat bank $83 as campaign/event phase logic that can drive message-control state as a side effect.",
            0x8D, 0x27, 0x00, 0xAD, 0x4B, 0x16),
        Site(
            0x01D378,
            "external message/control producer",
            "producer",
            new[] { "$0D5F", "$0D60", "$0D66", "$0D67" },
            "Sets control state $0D5F=$03, increments $0D60, seeds selector $0D66=$08, and sets wait marker $0D67=$80.",
            "Model this as a campaign/event producer that enters the reusable message-control machinery.",
            0xA9, 0x03, 0x8D, 0x5F, 0x0D, 0xEE, 0x60, 0x0D),
        Site(
            0x01DF7F,
            "message queue boundary reset",
            "reset",
            new[] { "$0D67", "$0D7D", "$0D7E" },
            "Clears the wait marker and message queue cursor bytes, then clears a related $0170 bit.",
            "Use this as a verified campaign-flow/message boundary reset.",
            0x9C, 0x67, 0x0D, 0x9C, 0x7D, 0x0D, 0x9C, 0x7E, 0x0D)
    };

    private static readonly byte[] MessageControlDispatcherSignature = { 0xAD, 0x5F, 0x0D, 0x20, 0x44, 0xBF };
    private static readonly byte[] MessageSelectorHandlerDispatcherSignature = { 0xAD, 0x66, 0x0D, 0x20, 0x44, 0xBF };
    private static readonly byte[] CampaignPhaseDispatcherSignature = { 0xAD, 0x61, 0x16, 0x20, 0x00, 0x80 };
    private static readonly byte[] CampaignSubphaseDispatcherSignature = { 0xAD, 0x62, 0x16, 0x20, 0x00, 0x80 };
    private static readonly byte[] CampaignMessageProducerSignature = { 0xA9, 0x03, 0x8D, 0x5F, 0x0D, 0xEE, 0x60, 0x0D };
    private static readonly byte[] MessageQueueBoundaryResetSignature = { 0x9C, 0x67, 0x0D, 0x9C, 0x7D, 0x0D, 0x9C, 0x7E, 0x0D };

    private static readonly VmPointerTableDefinition[] CampaignVmPointerTableDefinitions =
    {
        PointerTable("bank-$83 $1661 phase dispatcher at $83:D68F", "$1661", 0x01D695, 12, 3),
        PointerTable("bank-$83 $1661 phase dispatcher at $83:D92B", "$1661", 0x01D931, 5, 3),
        PointerTable("bank-$83 $1661 phase dispatcher at $83:DA25", "$1661", 0x01DA2B, 5, 3),
        PointerTable("bank-$83 $1661 phase dispatcher at $83:DA4B", "$1661", 0x01DA51, 2, 3),
        PointerTable("bank-$83 $1661 phase dispatcher at $83:DA6C", "$1661", 0x01DA72, 2, 3),
        PointerTable("bank-$83 $1661 phase dispatcher at $83:DB74", "$1661", 0x01DB7A, 12, 3),
        PointerTable("bank-$83 $1661 phase dispatcher at $83:DC4F", "$1661", 0x01DC55, 5, 3),
        PointerTable("bank-$83 $1661 phase dispatcher at $83:DDAD", "$1661", 0x01DDB3, 12, 3),
        PointerTable("bank-$83 $1661 phase dispatcher at $83:E0A1", "$1661", 0x01E0A7, 5, 3),
        PointerTable("bank-$83 $1661 phase dispatcher at $83:E150", "$1661", 0x01E156, 5, 3),
        PointerTable("bank-$83 $1661 phase dispatcher at $83:E214", "$1661", 0x01E21A, 2, 3),
        PointerTable("bank-$83 $1662 subphase dispatcher at $83:DDE2", "$1662", 0x01DDE8, 9, 3),
        PointerTable("bank-$83 $1662 subphase dispatcher at $83:DF9F", "$1662", 0x01DFA5, 4, 3),
        PointerTable("bank-$83 $1662 subphase dispatcher at $83:DFE5", "$1662", 0x01DFEB, 6, 3),
        PointerTable("bank-$83 $1662 subphase dispatcher at $83:E017", "$1662", 0x01E01D, 7, 3)
    };

    private static readonly MechanicPatternDefinition[] CampaignStateAccessPatternDefinitions =
    {
        Pattern("$01A0 reads", 0xAD, 0xA0, 0x01),
        Pattern("$01A0 writes", 0x8D, 0xA0, 0x01),
        Pattern("$01A0 clears", 0x9C, 0xA0, 0x01),
        Pattern("$01A1 reads", 0xAD, 0xA1, 0x01),
        Pattern("$01A1 writes", 0x8D, 0xA1, 0x01),
        Pattern("$01A1 clears", 0x9C, 0xA1, 0x01),
        Pattern("$01D7 reads", 0xAD, 0xD7, 0x01),
        Pattern("$01D7 writes", 0x8D, 0xD7, 0x01),
        Pattern("$01D8 reads", 0xAD, 0xD8, 0x01),
        Pattern("$01D8 writes", 0x8D, 0xD8, 0x01),
        Pattern("$071B reads", 0xAD, 0x1B, 0x07),
        Pattern("$071B writes", 0x8D, 0x1B, 0x07),
        Pattern("$071B clears", 0x9C, 0x1B, 0x07),
        Pattern("$0C40 reads", 0xAD, 0x40, 0x0C),
        Pattern("$0C40 writes", 0x8D, 0x40, 0x0C),
        Pattern("$0C40 increments", 0xEE, 0x40, 0x0C),
        Pattern("$1661 reads", 0xAD, 0x61, 0x16),
        Pattern("$1661 writes", 0x8D, 0x61, 0x16),
        Pattern("$1661 increments", 0xEE, 0x61, 0x16),
        Pattern("$1661 clears", 0x9C, 0x61, 0x16),
        Pattern("$1662 reads", 0xAD, 0x62, 0x16),
        Pattern("$1662 writes", 0x8D, 0x62, 0x16),
        Pattern("$1662 increments", 0xEE, 0x62, 0x16),
        Pattern("$1662 clears", 0x9C, 0x62, 0x16),
        Pattern("$1663 reads", 0xAD, 0x63, 0x16),
        Pattern("$1663 writes", 0x8D, 0x63, 0x16),
        Pattern("$1663 increments", 0xEE, 0x63, 0x16),
        Pattern("$1663 clears", 0x9C, 0x63, 0x16),
        Pattern("$1664 reads", 0xAD, 0x64, 0x16),
        Pattern("$1664 writes", 0x8D, 0x64, 0x16),
        Pattern("$1664 increments", 0xEE, 0x64, 0x16),
        Pattern("$1664 clears", 0x9C, 0x64, 0x16),
        Pattern("$1665 reads", 0xAD, 0x65, 0x16),
        Pattern("$1665 writes", 0x8D, 0x65, 0x16),
        Pattern("$1665 increments", 0xEE, 0x65, 0x16),
        Pattern("$1665 clears", 0x9C, 0x65, 0x16),
        Pattern("$0D5F reads", 0xAD, 0x5F, 0x0D),
        Pattern("$0D5F writes", 0x8D, 0x5F, 0x0D),
        Pattern("$0D60 reads", 0xAD, 0x60, 0x0D),
        Pattern("$0D60 writes", 0x8D, 0x60, 0x0D),
        Pattern("$0D60 increments", 0xEE, 0x60, 0x0D),
        Pattern("$0D66 reads", 0xAD, 0x66, 0x0D),
        Pattern("$0D66 writes", 0x8D, 0x66, 0x0D),
        Pattern("$0D66 clears", 0x9C, 0x66, 0x0D),
        Pattern("$0D67 reads", 0xAD, 0x67, 0x0D),
        Pattern("$0D67 writes", 0x8D, 0x67, 0x0D),
        Pattern("$0D67 clears", 0x9C, 0x67, 0x0D),
        Pattern("$0D7D reads", 0xAD, 0x7D, 0x0D),
        Pattern("$0D7D writes", 0x8D, 0x7D, 0x0D),
        Pattern("$0D7D clears", 0x9C, 0x7D, 0x0D),
        Pattern("$0D7E reads", 0xAD, 0x7E, 0x0D),
        Pattern("$0D7E writes", 0x8D, 0x7E, 0x0D),
        Pattern("$0D7E clears", 0x9C, 0x7E, 0x0D)
    };

    private static readonly CampaignBranchRuleDefinition[] CampaignBranchRuleDefinitions =
    {
        BranchRule(
            0x01D30B,
            "$01D8 equals $48",
            "$01D8",
            0x48,
            0x01D4A6,
            "When $164B is nonnegative and $01D8 is $48, the bank-$83 branch hub jumps to the $83:D4A6 event path.",
            0xAD, 0xD8, 0x01, 0xC9, 0x48, 0xD0, 0x03, 0x4C, 0xA6, 0xD4),
        BranchRule(
            0x01D315,
            "$01A1 negative",
            "$01A1",
            null,
            0x01D483,
            "If $01A1 has its high bit set, the hub jumps to the $83:D483 event path before testing $01A0.",
            0xAD, 0xA1, 0x01, 0x10, 0x03, 0x4C, 0x83, 0xD4),
        BranchRule(
            0x01D31D,
            "$01A0 equals $05",
            "$01A0",
            0x05,
            0x01D348,
            "Case $05 enters the path that can seed message/control state at $83:D378.",
            0xAD, 0xA0, 0x01, 0xC9, 0x05, 0xF0, 0x24),
        BranchRule(
            0x01D324,
            "$01A0 equals $09",
            "$01A0",
            0x09,
            0x01D3B9,
            "Case $09 jumps to the $83:D3B9 event path.",
            0xC9, 0x09, 0xD0, 0x03, 0x4C, 0xB9, 0xD3),
        BranchRule(
            0x01D32B,
            "$01A0 equals $0B",
            "$01A0",
            0x0B,
            0x01D3CE,
            "Case $0B jumps to the $83:D3CE event path.",
            0xC9, 0x0B, 0xD0, 0x03, 0x4C, 0xCE, 0xD3),
        BranchRule(
            0x01D332,
            "$01A0 equals $10",
            "$01A0",
            0x10,
            0x01D40A,
            "Case $10 jumps to the $83:D40A event path.",
            0xC9, 0x10, 0xD0, 0x03, 0x4C, 0x0A, 0xD4),
        BranchRule(
            0x01D339,
            "$01A0 equals $16",
            "$01A0",
            0x16,
            0x01D42D,
            "Case $16 jumps to the $83:D42D event path.",
            0xC9, 0x16, 0xD0, 0x03, 0x4C, 0x2D, 0xD4),
        BranchRule(
            0x01D340,
            "$01A0 equals $18",
            "$01A0",
            0x18,
            0x01D473,
            "Case $18 jumps to the $83:D473 event path.",
            0xC9, 0x18, 0xD0, 0x03, 0x4C, 0x73, 0xD4)
    };

    private static readonly CampaignBranchTargetDefinition[] CampaignBranchTargetDefinitions =
    {
        BranchTarget(
            0x01D348,
            "$01A0 == $05",
            "Seeds the message/control system after optional progress checks: can call a helper on $0173 bit5, requires $01D7 negative, promotes $1665 from 1 to 4, clears $0725, sets DP $27, and starts selector $08 through control state $03.",
            new[] { "$0173 bit5", "$01D7", "$1665" },
            new[] { "$118D = 8", "$1665 = 4", "$0725 = 0", "$0027 = 1", "$0D5F = 3", "$0D60++", "$0D66 = 8", "$0D67 = $80" },
            new[] { "$03:D38B when $0173 bit5 is set", "$00:89AC with Y=$00A2" },
            0xAD, 0x73, 0x01, 0x29, 0x20, 0xF0, 0x04),
        BranchTarget(
            0x01D3B9,
            "$01A0 == $09",
            "Clears $1084 only when $1648 is negative, $01D8 equals $1A, and $164F is negative.",
            new[] { "$1648", "$01D8", "$164F" },
            new[] { "$1084 = 0" },
            Array.Empty<string>(),
            0xAD, 0x48, 0x16, 0x10, 0x0F, 0xAD, 0xD8, 0x01),
        BranchTarget(
            0x01D3CE,
            "$01A0 == $0B",
            "When $1648 is negative and $01D8 equals $1C, stages two 16-bit position/state words, writes presentation byte $01BC=$C1, clears $1000/$1180, and sets DP $27=5.",
            new[] { "$1648", "$01D8" },
            new[] { "$01A2 = $0A88", "$01A4 = $0B40", "$01BC = $C1", "$1000 = 0", "$1180 = 0", "$0027 = 5" },
            Array.Empty<string>(),
            0xAD, 0x48, 0x16, 0x10, 0x24, 0xAD, 0xD8, 0x01),
        BranchTarget(
            0x01D40A,
            "$01A0 == $10",
            "If $1648 is negative and $01D8 equals $2E, increments $01A3. Otherwise, when $0171 bit6 is clear, calls a helper with $36 and marks indexed $1186,Y with $82.",
            new[] { "$1648", "$01D8", "$0171 bit6" },
            new[] { "$01A3++", "$1186,Y = $82" },
            new[] { "$03:BC53 with A=$36" },
            0xAD, 0x48, 0x16, 0x10, 0x0A, 0xAD, 0xD8, 0x01),
        BranchTarget(
            0x01D42D,
            "$01A0 == $16",
            "Handles two $01D8 cases: $35 adds $00C0 to $01A4 and sets DP $27=5; $37 plus $1228=$1A calls a helper, clears staged bytes, increments $01A3, and sets DP $27=5.",
            new[] { "$1648", "$01D8", "$1228" },
            new[] { "$01A4 += $00C0", "$0027 = 5", "$1228 = 0", "$01D9 = 0", "$01DC = 0", "$01DD = 0", "$01A3++" },
            new[] { "$03:F7DE with A=$3A" },
            0xAD, 0x48, 0x16, 0x10, 0x1A, 0xAD, 0xD8, 0x01),
        BranchTarget(
            0x01D473,
            "$01A0 == $18",
            "When $0171 bit0 is set, writes $01D3=$16 and calls the bank-$00 helper at $00:F987.",
            new[] { "$0171 bit0" },
            new[] { "$01D3 = $16" },
            new[] { "$00:F987" },
            0xAD, 0x71, 0x01, 0x4A, 0x90, 0x09),
        BranchTarget(
            0x01D483,
            "$01A1 high bit set",
            "Can increment $01A3 when $1648 is negative and $01D8 equals $34; can also mark $1186=$82 when $01BD equals $32 and $0170 bit2 is set.",
            new[] { "$1648", "$01D8", "$01BD", "$0170 bit2" },
            new[] { "$01A3++", "$1186 = $82" },
            Array.Empty<string>(),
            0xAD, 0x48, 0x16, 0x10, 0x0A, 0xAD, 0xD8, 0x01),
        BranchTarget(
            0x01D4A6,
            "$01D8 == $48",
            "Sets direct-page work byte $27 to 5 and writes presentation/control byte $01BC=$E1.",
            Array.Empty<string>(),
            new[] { "$0027 = 5", "$01BC = $E1" },
            Array.Empty<string>(),
            0xA9, 0x05, 0x85, 0x27, 0xA9, 0xE1, 0x8D, 0xBC, 0x01)
    };

    private static readonly CampaignPhaseHandlerDefinition[] CampaignPhaseHandlerDefinitions =
    {
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D68F",
            "$1661",
            new[] { 10, 11 },
            0x01D6AD,
            "Initializes a campaign/message phase from long WRAM position fields, seeds $7E4800 with $2122, clears message cursor/wait/progress bytes, and calls the bank-$81 message helpers.",
            new[] { "$0C40", "$166E", "$7E:2AE1", "$7E:2AE6", "$7E:2AE8" },
            new[] { "$0EA1 = $80", "$166E++", "$0C40 from $7E:2AE1 when unset", "$01A6 = $7E:2AE6 - $8000", "$01A8 = $7E:2AE8 - $7800", "$0D7D = 0", "$7E4800 = $2122", "$0D62 = 0", "$0D67 = 0", "$0D60 = 0" },
            new[] { "$01:B65D", "$01:B6BF" },
            0xA9, 0x80, 0x8D, 0xA1, 0x0E, 0xEE, 0x6E, 0x16),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D68F",
            "$1661",
            new[] { 0, 1, 9 },
            0x01D6FF,
            "When $0C40 is clear, stages fixed position words, calls the placement helper, clears DP scratch $33/$35, sets $0D59, and resets the message cursor/wait bytes.",
            new[] { "$0C40" },
            new[] { "$01A6 = $04A8", "$01A8 = $041C", "$0033 = 0", "$0035 = 0", "$0D59 = 1", "$0D7D = 0", "$0D7E = 0", "$0D67 = 0" },
            new[] { "$03:FB68" },
            0xAD, 0x40, 0x0C, 0xD0, 0x27, 0xA0, 0xA8, 0x04),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D68F",
            "$1661",
            new[] { 2 },
            0x01D72C,
            "Runs phase helper calls when $1664 is nonnegative and $0C40 is clear, then always invokes the shared phase/message refresh helpers.",
            new[] { "$1664", "$0C40" },
            Array.Empty<string>(),
            new[] { "$03:B301", "$03:D80F", "$03:B7F4", "$03:D6FF", "$03:B7BD" },
            0xAD, 0x64, 0x16, 0x30, 0x11, 0xAD, 0x40, 0x0C),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D68F",
            "$1661",
            new[] { 3 },
            0x01D74B,
            "Checks helper $03:D4B0 with A=1, can fall into the common setup path when $0C40 is zero, can mark $1664 negative after $0C40 reaches 3, and clears message wait/cursor state.",
            new[] { "$0C40", "$1664" },
            new[] { "$1662 = 0", "$1663 = 0", "$1664 = $80", "$0D89 = 0", "$0D67 = 0", "$0D7D = 0", "$7E4800 = $2122" },
            new[] { "$03:D4B0 with A=1", "$03:B7BD" },
            0xA9, 0x01, 0x22, 0xB0, 0xD4, 0x03, 0x90, 0x31),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D68F",
            "$1661",
            new[] { 4 },
            0x01D785,
            "Runs the main phase update helper, optionally runs the $0C40-clear/$1664-nonnegative setup helpers, then refreshes message/phase state.",
            new[] { "$0C40", "$1664" },
            Array.Empty<string>(),
            new[] { "$03:B301", "$03:D80F", "$03:B7F4", "$03:D6FF", "$03:B7BD" },
            0x22, 0x01, 0xB3, 0x03, 0xAD, 0x40, 0x0C, 0xD0),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D68F",
            "$1661",
            new[] { 5 },
            0x01D7A4,
            "Runs phase helper $03:D74D with A=3, refreshes setup/display helpers, and clears nested subphase bytes when $0C40 reaches 3.",
            new[] { "$0C40" },
            new[] { "$1662 = 0", "$1663 = 0" },
            new[] { "$03:B301", "$03:D74D with A=3", "$03:D80F", "$03:B7BD" },
            0x22, 0x01, 0xB3, 0x03, 0xA9, 0x03, 0x22, 0x4D, 0xD7, 0x03),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D68F",
            "$1661",
            new[] { 6 },
            0x01D7C4,
            "Runs phase/display helpers. If $0C40 reaches 7 it marks $1664 negative and clears $1663; otherwise it resets message wait/cursor state, seeds $7E4800, and calls $00:8324.",
            new[] { "$0C40" },
            new[] { "$1664 = $80", "$1663 = 0", "$0D67 = 0", "$0D7D = 0", "$7E4800 = $2122" },
            new[] { "$03:B301", "$03:D80F", "$03:B7BD", "$00:8324" },
            0x22, 0x01, 0xB3, 0x03, 0x22, 0x0F, 0xD8, 0x03),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D68F",
            "$1661",
            new[] { 7 },
            0x01D7F6,
            "If $1664 is negative, calls the shared $03:D742 phase helper.",
            new[] { "$1664" },
            Array.Empty<string>(),
            new[] { "$03:D742" },
            0xAD, 0x64, 0x16, 0x10, 0x04, 0x22, 0x42, 0xD7, 0x03),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D68F",
            "$1661",
            new[] { 8 },
            0x01D800,
            "Runs the display/state helper and clears nested subphase byte $1663 after $0C40 reaches 3.",
            new[] { "$0C40" },
            new[] { "$1663 = 0" },
            new[] { "$03:B7BD" },
            0x22, 0xBD, 0xB7, 0x03, 0xAD, 0x40, 0x0C, 0xC9, 0x03),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D92B",
            "$1661",
            new[] { 0 },
            0x01D93B,
            "Stages paired position words, sets message/control byte $0D59, and when $0EA3 equals $54 advances $1661, clears $0C40, runs a phase helper, and queues selector text/helper id $010F.",
            new[] { "$0EA3" },
            new[] { "$01A2 = $0240", "$01AA = $0240", "$01A6 = $0240 - $8000", "$01A4 = $0288", "$01AC = $0288", "$01A8 = $0288 - $7800", "$0D59 = 1", "$1661++", "$0C40 = 0" },
            new[] { "$03:D9B1", "$00:89AC with Y=$010F", "$83:D579 local jump" },
            0xC2, 0x20, 0xA9, 0x40, 0x02, 0x8D, 0xA2, 0x01),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D92B",
            "$1661",
            new[] { 1 },
            0x01D97F,
            "When $0C40 equals 1, calls a selector/check helper with A=1, conditionally queues helper id $0111, and advances $1661 through one or two increments before the local phase jump.",
            new[] { "$0C40", "$0170,X", "DP $11" },
            new[] { "$1661++" },
            new[] { "$03:AEAC with A=1", "$03:D9B1", "$00:89AC with Y=$0111", "$83:D579 local jump" },
            0xAD, 0x40, 0x0C, 0xC9, 0x01, 0xD0, 0x1E),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D92B",
            "$1661",
            new[] { 2, 3 },
            0x01D9A7,
            "No-op phase entries that return immediately.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:D92B",
            "$1661",
            new[] { 4 },
            0x01D9A8,
            "Seeds message/control state: sets $0EA1, writes selector $0D66=$20, runs bank-$81 message helpers and $00:8324, queues helper id $0110, advances $0D60, and clears wait/flag bytes.",
            Array.Empty<string>(),
            new[] { "$0EA1 = $80", "$0D66 = $20", "$0D60++", "$0D67 = 0", "$0D89 = 0" },
            new[] { "$01:B6BF", "$01:B61E", "$01:B72B", "$01:B67A", "$00:8324", "$00:89AC with Y=$0110" },
            0xA9, 0x80, 0x8D, 0xA1, 0x0E, 0x22, 0xBF, 0xB6, 0x01),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DA25",
            "$1661",
            new[] { 0, 1 },
            0x01DA35,
            "Seeds message/control state by setting $0EA1=$80, runs the bank-$81 message helper, then calls $00:8324 before returning.",
            Array.Empty<string>(),
            new[] { "$0EA1 = $80" },
            new[] { "$01:B6BF", "$00:8324" },
            0xA9, 0x80, 0x8D, 0xA1, 0x0E, 0x22, 0xBF, 0xB6, 0x01, 0x22, 0x24, 0x83, 0x00, 0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DA25",
            "$1661",
            new[] { 2 },
            0x01DA43,
            "Runs campaign helper $03:D9B1, then jumps to the shared $83:DC74 party/entity scan routine.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            new[] { "$03:D9B1", "$83:DC74 shared party/entity scan" },
            0x22, 0xB1, 0xD9, 0x03, 0x4C, 0x74, 0xDC),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DA25",
            "$1661",
            new[] { 3, 4 },
            0x01DA4A,
            "No-op phase entries that return immediately.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DA4B",
            "$1661",
            new[] { 0 },
            0x01DA55,
            "Clears map/event latch $071B, sets direct-page work byte $27 to 5, clears $0EA1, and advances the $0C40 phase counter.",
            Array.Empty<string>(),
            new[] { "$071B = 0", "$0027 = 5", "$0EA1 = 0", "$0C40++" },
            Array.Empty<string>(),
            0x9C, 0x1B, 0x07, 0xA9, 0x05, 0x85, 0x27, 0x9C, 0xA1, 0x0E, 0xEE, 0x40, 0x0C, 0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DA4B",
            "$1661",
            new[] { 1 },
            0x01DA63,
            "Clears selector $0D66, then jumps to shared reset path $83:D7E0, which clears wait/cursor state, seeds $7E4800, and calls $00:8324.",
            Array.Empty<string>(),
            new[] { "$0D66 = 0", "$0D67 = 0 via $83:D7E0", "$0D7D = 0 via $83:D7E0", "$7E4800 = $2122 via $83:D7E0" },
            new[] { "$83:D7E0 shared reset", "$00:8324 via $83:D7E0" },
            0x9C, 0x66, 0x0D, 0x4C, 0xE0, 0xD7),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DA6C",
            "$1661",
            new[] { 0 },
            0x01D579,
            "No-op phase entry that returns immediately.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DA6C",
            "$1661",
            new[] { 1 },
            0x01DA76,
            "Runs helper $03:D9B1, checks $10C5, queues helper id $014B and calls $06:E837 when below $0A, otherwise calls $03:A636 and queues helper id $014C.",
            new[] { "$10C5" },
            Array.Empty<string>(),
            new[] { "$03:D9B1", "$00:89AC with Y=$014B", "$06:E837", "$03:A636", "$00:89AC with Y=$014C" },
            0x22, 0xB1, 0xD9, 0x03, 0xAD, 0xC5, 0x10, 0xC9, 0x0A, 0xB0, 0x0C, 0xA0, 0x4B, 0x01, 0x22, 0xAC, 0x89, 0x00),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DB74",
            "$1661",
            new[] { 0, 2, 3 },
            0x01DB92,
            "If $1664 is negative, writes $0025=5 and returns; otherwise runs display/helper $03:B7F4, queues helper id $0098, and advances $0D60.",
            new[] { "$1664" },
            new[] { "$0025 = 5 when $1664 is negative", "$0D60++" },
            new[] { "$03:B7F4", "$00:89AC with Y=$0098" },
            0xAD, 0x64, 0x16, 0x10, 0x06, 0xA9, 0x05, 0x8D, 0x25, 0x00, 0x6B, 0x22, 0xF4, 0xB7, 0x03),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DB74",
            "$1661",
            new[] { 1, 8 },
            0x01DB50,
            "Advances the message progress byte $0D60, queues helper id $0000, and returns.",
            Array.Empty<string>(),
            new[] { "$0D60++" },
            new[] { "$00:89AC with Y=$0000" },
            0xEE, 0x60, 0x0D, 0xA0, 0x00, 0x00, 0x22, 0xAC, 0x89, 0x00, 0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DB74",
            "$1661",
            new[] { 4, 5 },
            0x01DBAC,
            "If $1662 is negative, writes $0025=5 and returns; otherwise runs display/helper $03:B7F4, queues helper id $0099, and advances $0D60.",
            new[] { "$1662" },
            new[] { "$0025 = 5 when $1662 is negative", "$0D60++" },
            new[] { "$03:B7F4", "$00:89AC with Y=$0099" },
            0xAD, 0x62, 0x16, 0x10, 0x06, 0xA9, 0x05, 0x8D, 0x25, 0x00, 0x6B, 0x22, 0xF4, 0xB7, 0x03),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DB74",
            "$1661",
            new[] { 6, 7 },
            0x01DBC6,
            "Writes direct-page work byte $25 to 5 and returns.",
            Array.Empty<string>(),
            new[] { "$0025 = 5" },
            Array.Empty<string>(),
            0xA9, 0x05, 0x8D, 0x25, 0x00, 0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DB74",
            "$1661",
            new[] { 9, 10, 11 },
            0x01DBCC,
            "No-op phase entries that return immediately.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DC4F",
            "$1661",
            new[] { 0 },
            0x01DC5F,
            "Queues helper id $0117 and returns.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            new[] { "$00:89AC with Y=$0117" },
            0xA0, 0x17, 0x01, 0x22, 0xAC, 0x89, 0x00, 0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DC4F",
            "$1661",
            new[] { 1 },
            0x01DC67,
            "Queues helper id $0118, writes $0D60=1, and returns.",
            Array.Empty<string>(),
            new[] { "$0D60 = 1" },
            new[] { "$00:89AC with Y=$0118" },
            0xA0, 0x18, 0x01, 0x22, 0xAC, 0x89, 0x00, 0xA9, 0x01, 0x8D, 0x60, 0x0D, 0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DC4F",
            "$1661",
            new[] { 2 },
            0x01DC74,
            "Scans entity slots at $0B00/$0B1C, calls $00:8AF1 while walking the slot range, queues helper id $0119 when it finds slot type $0B, and sets $0D60=1 through the shared tail.",
            new[] { "$0B00,Y", "$0B1C,Y" },
            new[] { "$0D60 = 1" },
            new[] { "$00:8AF1", "$00:89AC with Y=$0119" },
            0xA0, 0x00, 0x00, 0xB9, 0x00, 0x0B, 0x10, 0x07, 0xB9, 0x1C, 0x0B, 0xC9, 0x0B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DC4F",
            "$1661",
            new[] { 3, 4 },
            0x01DC94,
            "No-op phase entries that return immediately.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DDAD",
            "$1661",
            new[] { 0, 1 },
            0x01DDCB,
            "No-op phase entries that return immediately.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DDAD",
            "$1661",
            new[] { 2 },
            0x01DDCC,
            "No-op phase entry that returns immediately.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DDAD",
            "$1661",
            new[] { 3 },
            0x01DDCD,
            "Calls helper $03:D4B0 with A=1, waits for $0C40 to reach 3, sets $0D89=$80, then dispatches nested $1662 through the $83:DDE2 subphase table.",
            new[] { "$0C40", "$1662" },
            new[] { "$0D89 = $80" },
            new[] { "$03:D4B0 with A=1", "$83:DDE2 nested $1662 dispatcher" },
            0xA9, 0x01, 0x22, 0xB0, 0xD4, 0x03, 0xB0, 0x01, 0x6B, 0xAD, 0x40, 0x0C, 0xC9, 0x03, 0x90, 0xF8),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DDAD",
            "$1661",
            new[] { 4 },
            0x01DF91,
            "No-op phase entry that returns immediately.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DDAD",
            "$1661",
            new[] { 5 },
            0x01DF92,
            "Waits for $0C40 to reach 3, sets $0D89=$80, then dispatches nested $1662 through the $83:DF9F subphase table.",
            new[] { "$0C40", "$1662" },
            new[] { "$0D89 = $80" },
            new[] { "$83:DF9F nested $1662 dispatcher" },
            0xAD, 0x40, 0x0C, 0xC9, 0x03, 0xB0, 0x01, 0x6B, 0xA9, 0x80, 0x8D, 0x89, 0x0D, 0xAD, 0x62, 0x16, 0x20, 0x00, 0x80),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DDAD",
            "$1661",
            new[] { 6 },
            0x01DFD8,
            "Waits for $0C40 to reach 7, sets $0D89=$80, then dispatches nested $1662 through the $83:DFE5 subphase table.",
            new[] { "$0C40", "$1662" },
            new[] { "$0D89 = $80" },
            new[] { "$83:DFE5 nested $1662 dispatcher" },
            0xAD, 0x40, 0x0C, 0xC9, 0x07, 0xB0, 0x01, 0x6B, 0xA9, 0x80, 0x8D, 0x89, 0x0D, 0xAD, 0x62, 0x16, 0x20, 0x00, 0x80),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DDAD",
            "$1661",
            new[] { 7, 9 },
            0x01E009,
            "No-op phase entries that return immediately.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DDAD",
            "$1661",
            new[] { 8 },
            0x01E00A,
            "Waits for $0C40 to reach 3, sets $0D89=$80, then dispatches nested $1662 through the $83:E017 subphase table.",
            new[] { "$0C40", "$1662" },
            new[] { "$0D89 = $80" },
            new[] { "$83:E017 nested $1662 dispatcher" },
            0xAD, 0x40, 0x0C, 0xC9, 0x03, 0xB0, 0x01, 0x6B, 0xA9, 0x80, 0x8D, 0x89, 0x0D, 0xAD, 0x62, 0x16, 0x20, 0x00, 0x80),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DDAD",
            "$1661",
            new[] { 10 },
            0x01E093,
            "Seeds the next story gate by setting $01D7=$80 and writing $01D2/$01E2 to 1.",
            Array.Empty<string>(),
            new[] { "$01D7 = $80", "$01D2 = 1", "$01E2 = 1" },
            Array.Empty<string>(),
            0xA9, 0x80, 0x8D, 0xD7, 0x01, 0xA9, 0x01, 0x8D, 0xD2, 0x01, 0x8D, 0xE2, 0x01, 0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:DDAD",
            "$1661",
            new[] { 11 },
            0x01E098,
            "Seeds the next story gate by writing $01D2/$01E2 to 1.",
            Array.Empty<string>(),
            new[] { "$01D2 = 1", "$01E2 = 1" },
            Array.Empty<string>(),
            0xA9, 0x01, 0x8D, 0xD2, 0x01, 0x8D, 0xE2, 0x01, 0x6B),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DDE2",
            "$1662",
            new[] { 0 },
            0x01DDFA,
            "Two-step subphase sequence gated by $1663: first calls $03:B7D7, stages message/control words, and increments $1663; second stages the follow-up words, clears $1663, and advances $1662.",
            new[] { "$1663" },
            new[] { "$0D75 = $C0/$C1", "$0D7A = $1000/$1080", "$0D01 = 9", "$0D05 = 1", "$1663++ or 0", "$1662++" },
            new[] { "$03:B7D7" },
            0xAD, 0x63, 0x16, 0xD0, 0x1E, 0x22, 0xD7, 0xB7, 0x03, 0xA9, 0xC0, 0x8D, 0x75, 0x0D, 0xA0, 0x00, 0x10, 0x8C, 0x7A, 0x0D),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DDE2",
            "$1662",
            new[] { 1 },
            0x01DE3A,
            "Runs setup helper $03:B7CB, stages $0D00=$A1, queues helper id $0093, advances $1662, writes selector $0D66=$1E, then may advance $1662 again after $03:D4B0 with A=6.",
            Array.Empty<string>(),
            new[] { "$0D00 = $A1", "$1662++", "$0D66 = $1E" },
            new[] { "$03:B7CB", "$00:89AC with Y=$0093", "$03:D4B0 with A=6" },
            0x22, 0xCB, 0xB7, 0x03, 0xA9, 0xA1, 0x8D, 0x00, 0x0D, 0xA0, 0x93, 0x00, 0x22, 0xAC, 0x89, 0x00),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DDE2",
            "$1662",
            new[] { 2 },
            0x01DE5E,
            "When $071B is nonnegative, runs setup helper $03:B7C7, stages $0D00/$0D04, queues helper id $0094, and advances $1662.",
            new[] { "$071B" },
            new[] { "$0D00 = 0", "$0D04 = $AD", "$1662++" },
            new[] { "$03:B7C7", "$00:89AC with Y=$0094" },
            0xAD, 0x1B, 0x07, 0x30, 0x16, 0x22, 0xC7, 0xB7, 0x03, 0x9C, 0x00, 0x0D, 0xA9, 0xAD, 0x8D, 0x04, 0x0D),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DDE2",
            "$1662",
            new[] { 3 },
            0x01DE7A,
            "When $071B is nonnegative, writes staged event/entity bytes at $121B/$121C/$121E, sets $0024 and $01DA, advances $1662, and clears $1663.",
            new[] { "$071B" },
            new[] { "$121B = 0", "$121C = 3", "$121E = 2", "$0024 = $8C", "$01DA = $80", "$1662++", "$1663 = 0" },
            Array.Empty<string>(),
            0xAD, 0x1B, 0x07, 0x30, 0x1D, 0x9C, 0x1B, 0x12, 0xA9, 0x03, 0x8D, 0x1C, 0x12, 0xA9, 0x02, 0x8D, 0x1E, 0x12),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DDE2",
            "$1662",
            new[] { 4 },
            0x01DE9D,
            "Two-step subphase sequence gated by $1663: first clears $0D04, calls $03:DE03, and increments $1663; second stages follow-up message/control words, clears $1663, and advances $1662.",
            new[] { "$1663" },
            new[] { "$0D04 = 0", "$0D75 = $C1", "$0D7A = $1080", "$0D05 = 0", "$0D06 = $20C8", "$1663++ or 0", "$1662++" },
            new[] { "$03:DE03" },
            0xAD, 0x63, 0x16, 0xD0, 0x0B, 0x9C, 0x04, 0x0D, 0x22, 0x03, 0xDE, 0x03, 0xEE, 0x63, 0x16, 0x6B),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DDE2",
            "$1662",
            new[] { 5 },
            0x01DEC8,
            "Two-step subphase sequence gated by $1663: first runs $03:B7C7, queues helper id $008F, sets $0D66=$1E, and increments $1663; second waits for $071B nonnegative, advances $1662, and clears $1663.",
            new[] { "$1663", "$071B" },
            new[] { "$0D00 = $A1", "$0D66 = $1E", "$1663++ or 0", "$1662++" },
            new[] { "$03:B7C7", "$00:89AC with Y=$008F" },
            0xAD, 0x63, 0x16, 0xD0, 0x19, 0x22, 0xC7, 0xB7, 0x03, 0xA9, 0xA1, 0x8D, 0x00, 0x0D, 0xA0, 0x8F, 0x00),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DDE2",
            "$1662",
            new[] { 6 },
            0x01DEF2,
            "Two-step subphase sequence gated by $1663: first runs $03:B7C7, stages $0D00/$0D04, queues helper id $0090, and increments $1663; second waits for $071B nonnegative, advances $1662, clears $1663/$01D2/$01E2, and calls $03:C8A7 while preserving $1648.",
            new[] { "$1663", "$071B", "$1648" },
            new[] { "$0D00 = 0", "$0D04 = $AD", "$1663++ or 0", "$1662++", "$01D2 = 0", "$01E2 = 0" },
            new[] { "$03:B7C7", "$00:89AC with Y=$0090", "$03:C8A7" },
            0xAD, 0x63, 0x16, 0xD0, 0x17, 0x22, 0xC7, 0xB7, 0x03, 0x9C, 0x00, 0x0D, 0xA9, 0xAD, 0x8D, 0x04, 0x0D),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DDE2",
            "$1662",
            new[] { 7 },
            0x01DF31,
            "Two-step subphase sequence gated by $1663: first stages message/control words and increments $1663; second runs $03:B7F0, queues helper id $0095, clears $1663, and advances $1662.",
            new[] { "$1663" },
            new[] { "$0D75 = $C0", "$0D7A = $1000", "$0D01 = $0F", "$0D02 = $E0C8", "$1663++ or 0", "$0D00 = $A1", "$1662++" },
            new[] { "$03:B7F0", "$00:89AC with Y=$0095" },
            0xAD, 0x63, 0x16, 0xD0, 0x1A, 0xA9, 0xC0, 0x8D, 0x75, 0x0D, 0xA0, 0x00, 0x10, 0x8C, 0x7A, 0x0D),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DDE2",
            "$1662",
            new[] { 8 },
            0x01DF67,
            "When $071B is nonnegative, completes the nested phase by clearing $0D89/$1662/$1664, advancing $1661, running bank-$81 helper $01:B65D, clearing wait/cursor bytes, and clearing bit1 of $0170.",
            new[] { "$071B", "$0170" },
            new[] { "$0D89 = 0", "$1662 = 0", "$1664 = 0", "$1661++", "$0D67 = 0", "$0D7D = 0", "$0D7E = 0", "$0170 bit1 cleared" },
            new[] { "$01:B65D" },
            0xAD, 0x1B, 0x07, 0x30, 0x24, 0x9C, 0x89, 0x0D, 0x9C, 0x62, 0x16, 0x9C, 0x64, 0x16, 0xEE, 0x61, 0x16),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DF9F",
            "$1662",
            new[] { 0 },
            0x01DDFA,
            "Shared subphase handler also used by $83:DDE2: a two-step $1663-gated message/control sequence that advances $1662 after the follow-up stage.",
            new[] { "$1663" },
            new[] { "$0D75 = $C0/$C1", "$0D7A = $1000/$1080", "$0D01 = 9", "$0D05 = 1", "$1663++ or 0", "$1662++" },
            new[] { "$03:B7D7" },
            0xAD, 0x63, 0x16, 0xD0, 0x1E, 0x22, 0xD7, 0xB7, 0x03, 0xA9, 0xC0, 0x8D, 0x75, 0x0D, 0xA0, 0x00, 0x10, 0x8C, 0x7A, 0x0D),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DF9F",
            "$1662",
            new[] { 1 },
            0x01DE3A,
            "Shared subphase handler also used by $83:DDE2: queues helper id $0093, writes $0D66=$1E, and advances $1662 once or twice depending on $03:D4B0.",
            Array.Empty<string>(),
            new[] { "$0D00 = $A1", "$1662++", "$0D66 = $1E" },
            new[] { "$03:B7CB", "$00:89AC with Y=$0093", "$03:D4B0 with A=6" },
            0x22, 0xCB, 0xB7, 0x03, 0xA9, 0xA1, 0x8D, 0x00, 0x0D, 0xA0, 0x93, 0x00, 0x22, 0xAC, 0x89, 0x00),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DF9F",
            "$1662",
            new[] { 2 },
            0x01DE5E,
            "Shared subphase handler also used by $83:DDE2: when $071B is nonnegative, stages $0D00/$0D04, queues helper id $0094, and advances $1662.",
            new[] { "$071B" },
            new[] { "$0D00 = 0", "$0D04 = $AD", "$1662++" },
            new[] { "$03:B7C7", "$00:89AC with Y=$0094" },
            0xAD, 0x1B, 0x07, 0x30, 0x16, 0x22, 0xC7, 0xB7, 0x03, 0x9C, 0x00, 0x0D, 0xA9, 0xAD, 0x8D, 0x04, 0x0D),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DF9F",
            "$1662",
            new[] { 3 },
            0x01DFAD,
            "When $071B is nonnegative, stages event/entity bytes at $121B/$121C/$121E, sets $0024/$01DA, clears $1663/$1662/$0D89, and jumps $1661 to phase 6.",
            new[] { "$071B" },
            new[] { "$121B = 0", "$121C = 4", "$121E = 2", "$0024 = $8C", "$01DA = $80", "$1663 = 0", "$1662 = 0", "$0D89 = 0", "$1661 = 6" },
            Array.Empty<string>(),
            0xAD, 0x1B, 0x07, 0x30, 0x25, 0x9C, 0x1B, 0x12, 0xA9, 0x04, 0x8D, 0x1C, 0x12, 0xA9, 0x02, 0x8D, 0x1E, 0x12),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DFE5",
            "$1662",
            new[] { 0 },
            0x01DE7A,
            "Shared subphase handler also used by $83:DDE2: when $071B is nonnegative, stages event/entity bytes, advances $1662, and clears $1663.",
            new[] { "$071B" },
            new[] { "$121B = 0", "$121C = 3", "$121E = 2", "$0024 = $8C", "$01DA = $80", "$1662++", "$1663 = 0" },
            Array.Empty<string>(),
            0xAD, 0x1B, 0x07, 0x30, 0x1D, 0x9C, 0x1B, 0x12, 0xA9, 0x03, 0x8D, 0x1C, 0x12, 0xA9, 0x02, 0x8D, 0x1E, 0x12),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DFE5",
            "$1662",
            new[] { 1 },
            0x01DE9D,
            "Shared subphase handler also used by $83:DDE2: a two-step $1663-gated sequence that calls $03:DE03, then stages follow-up words and advances $1662.",
            new[] { "$1663" },
            new[] { "$0D04 = 0", "$0D75 = $C1", "$0D7A = $1080", "$0D05 = 0", "$0D06 = $20C8", "$1663++ or 0", "$1662++" },
            new[] { "$03:DE03" },
            0xAD, 0x63, 0x16, 0xD0, 0x0B, 0x9C, 0x04, 0x0D, 0x22, 0x03, 0xDE, 0x03, 0xEE, 0x63, 0x16, 0x6B),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DFE5",
            "$1662",
            new[] { 2 },
            0x01DEC8,
            "Shared subphase handler also used by $83:DDE2: queues helper id $008F, sets $0D66=$1E, then waits for $071B nonnegative before advancing $1662.",
            new[] { "$1663", "$071B" },
            new[] { "$0D00 = $A1", "$0D66 = $1E", "$1663++ or 0", "$1662++" },
            new[] { "$03:B7C7", "$00:89AC with Y=$008F" },
            0xAD, 0x63, 0x16, 0xD0, 0x19, 0x22, 0xC7, 0xB7, 0x03, 0xA9, 0xA1, 0x8D, 0x00, 0x0D, 0xA0, 0x8F, 0x00),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DFE5",
            "$1662",
            new[] { 3 },
            0x01DEF2,
            "Shared subphase handler also used by $83:DDE2: queues helper id $0090, then waits for $071B nonnegative before clearing $01D2/$01E2 and calling $03:C8A7.",
            new[] { "$1663", "$071B", "$1648" },
            new[] { "$0D00 = 0", "$0D04 = $AD", "$1663++ or 0", "$1662++", "$01D2 = 0", "$01E2 = 0" },
            new[] { "$03:B7C7", "$00:89AC with Y=$0090", "$03:C8A7" },
            0xAD, 0x63, 0x16, 0xD0, 0x17, 0x22, 0xC7, 0xB7, 0x03, 0x9C, 0x00, 0x0D, 0xA9, 0xAD, 0x8D, 0x04, 0x0D),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DFE5",
            "$1662",
            new[] { 4 },
            0x01DF31,
            "Shared subphase handler also used by $83:DDE2: stages message/control words, then queues helper id $0095 and advances $1662.",
            new[] { "$1663" },
            new[] { "$0D75 = $C0", "$0D7A = $1000", "$0D01 = $0F", "$0D02 = $E0C8", "$1663++ or 0", "$0D00 = $A1", "$1662++" },
            new[] { "$03:B7F0", "$00:89AC with Y=$0095" },
            0xAD, 0x63, 0x16, 0xD0, 0x1A, 0xA9, 0xC0, 0x8D, 0x75, 0x0D, 0xA0, 0x00, 0x10, 0x8C, 0x7A, 0x0D),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:DFE5",
            "$1662",
            new[] { 5 },
            0x01DFF7,
            "When $071B is nonnegative, calls helper $03:DF6C and clears bit3 of $0170.",
            new[] { "$071B", "$0170" },
            new[] { "$0170 bit3 cleared" },
            new[] { "$03:DF6C" },
            0xAD, 0x1B, 0x07, 0x30, 0x0C, 0x22, 0x6C, 0xDF, 0x03, 0xAD, 0x70, 0x01, 0x29, 0xF7, 0x8D, 0x70, 0x01, 0x6B),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:E017",
            "$1662",
            new[] { 0 },
            0x01E02B,
            "Two-step subphase sequence gated by $1663: first calls $03:DE03 and increments $1663; second clears $1663, advances $1662, runs $03:B7C7, queues helper id $0093, writes $0D00/$0D66, and seeds $7E4800=$FFFF.",
            new[] { "$1663" },
            new[] { "$1663++ or 0", "$1662++", "$0D00 = $A1", "$0D66 = $20", "$7E4800 = $FFFF" },
            new[] { "$03:DE03", "$03:B7C7", "$00:89AC with Y=$0093" },
            0xAD, 0x63, 0x16, 0xD0, 0x08, 0x22, 0x03, 0xDE, 0x03, 0xEE, 0x63, 0x16, 0x6B, 0x9C, 0x63, 0x16, 0xEE, 0x62, 0x16, 0x22),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:E017",
            "$1662",
            new[] { 1 },
            0x01E05F,
            "When $071B is nonnegative, clears $1663 and advances $1662.",
            new[] { "$071B" },
            new[] { "$1663 = 0", "$1662++" },
            Array.Empty<string>(),
            0xAD, 0x1B, 0x07, 0x30, 0x06, 0x9C, 0x63, 0x16, 0xEE, 0x62, 0x16, 0x6B),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:E017",
            "$1662",
            new[] { 2 },
            0x01DE7A,
            "Shared subphase handler also used by $83:DDE2: when $071B is nonnegative, stages event/entity bytes, advances $1662, and clears $1663.",
            new[] { "$071B" },
            new[] { "$121B = 0", "$121C = 3", "$121E = 2", "$0024 = $8C", "$01DA = $80", "$1662++", "$1663 = 0" },
            Array.Empty<string>(),
            0xAD, 0x1B, 0x07, 0x30, 0x1D, 0x9C, 0x1B, 0x12, 0xA9, 0x03, 0x8D, 0x1C, 0x12, 0xA9, 0x02, 0x8D, 0x1E, 0x12),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:E017",
            "$1662",
            new[] { 3 },
            0x01DE9D,
            "Shared subphase handler also used by $83:DDE2: a two-step $1663-gated sequence that calls $03:DE03, then stages follow-up words and advances $1662.",
            new[] { "$1663" },
            new[] { "$0D04 = 0", "$0D75 = $C1", "$0D7A = $1080", "$0D05 = 0", "$0D06 = $20C8", "$1663++ or 0", "$1662++" },
            new[] { "$03:DE03" },
            0xAD, 0x63, 0x16, 0xD0, 0x0B, 0x9C, 0x04, 0x0D, 0x22, 0x03, 0xDE, 0x03, 0xEE, 0x63, 0x16, 0x6B),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:E017",
            "$1662",
            new[] { 4 },
            0x01DEC8,
            "Shared subphase handler also used by $83:DDE2: queues helper id $008F, sets $0D66=$1E, then waits for $071B nonnegative before advancing $1662.",
            new[] { "$1663", "$071B" },
            new[] { "$0D00 = $A1", "$0D66 = $1E", "$1663++ or 0", "$1662++" },
            new[] { "$03:B7C7", "$00:89AC with Y=$008F" },
            0xAD, 0x63, 0x16, 0xD0, 0x19, 0x22, 0xC7, 0xB7, 0x03, 0xA9, 0xA1, 0x8D, 0x00, 0x0D, 0xA0, 0x8F, 0x00),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:E017",
            "$1662",
            new[] { 5 },
            0x01DEF2,
            "Shared subphase handler also used by $83:DDE2: queues helper id $0090, then waits for $071B nonnegative before clearing $01D2/$01E2 and calling $03:C8A7.",
            new[] { "$1663", "$071B", "$1648" },
            new[] { "$0D00 = 0", "$0D04 = $AD", "$1663++ or 0", "$1662++", "$01D2 = 0", "$01E2 = 0" },
            new[] { "$03:B7C7", "$00:89AC with Y=$0090", "$03:C8A7" },
            0xAD, 0x63, 0x16, 0xD0, 0x17, 0x22, 0xC7, 0xB7, 0x03, 0x9C, 0x00, 0x0D, 0xA9, 0xAD, 0x8D, 0x04, 0x0D),
        PhaseHandler(
            "bank-$83 $1662 subphase dispatcher at $83:E017",
            "$1662",
            new[] { 6 },
            0x01E06B,
            "Calls helper $03:DF6C, sets $0024/$01D4, calls $04:85A1 with A=$84, copies $01D3 to $01D5, jumps $1661 to phase 9, sets $01DA=1, and marks $15FA negative.",
            new[] { "$01D3" },
            new[] { "$0024 = $80", "$01D4 = $80", "$01D5 = $01D3", "$1661 = 9", "$01DA = 1", "$15FA = $80" },
            new[] { "$03:DF6C", "$04:85A1 with A=$84" },
            0x22, 0x6C, 0xDF, 0x03, 0xA9, 0x80, 0x8D, 0x24, 0x00, 0x8D, 0xD4, 0x01, 0xA9, 0x84, 0x22, 0xA1, 0x85, 0x04),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:E0A1",
            "$1661",
            new[] { 0, 2 },
            0x01E0B1,
            "No-op phase entries that return immediately.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:E0A1",
            "$1661",
            new[] { 1 },
            0x01E0B2,
            "When $071B is nonnegative, clears $0D89 and returns.",
            new[] { "$071B" },
            new[] { "$0D89 = 0" },
            Array.Empty<string>(),
            0xAD, 0x1B, 0x07, 0x30, 0x03, 0x9C, 0x89, 0x0D, 0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:E0A1",
            "$1661",
            new[] { 3 },
            0x01E0BB,
            "When $071B is nonnegative, iterates roster/entity slots using $01BB and $0190,X, calls placement helpers, then marks $0D89 negative, advances $1661, stages $121B/$121C/$121E, and writes $0E01=1.",
            new[] { "$071B", "$01BB", "$0190,X" },
            new[] { "$01BB++", "$0D89 = $80", "$1661++", "$121B = 2", "$121C = 4", "$121E = 2", "$0024 = $8C", "$0E01 = 1" },
            new[] { "$03:E461", "$03:E10D", "$00:8AF1" },
            0xAD, 0x1B, 0x07, 0x30, 0x4C, 0xA9, 0x00, 0xEB, 0xAD, 0xBB, 0x01, 0xC2, 0x20, 0x0A, 0x0A, 0x0A, 0x0A, 0x0A, 0xA8),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:E0A1",
            "$1661",
            new[] { 4 },
            0x01E130,
            "When $071B is nonnegative, clears $0D89, jumps $1661 to phase 2, sets direct-page staging bytes, writes $0716=$A1, and sets $0E01=$36.",
            new[] { "$071B" },
            new[] { "$0D89 = 0", "$1661 = 2", "$0024 = 2", "$0716 = $A1", "$0025 = 3", "$0E01 = $36" },
            Array.Empty<string>(),
            0xAD, 0x1B, 0x07, 0x30, 0x1A, 0x9C, 0x89, 0x0D, 0xA9, 0x02, 0x8D, 0x61, 0x16, 0xA9, 0x02, 0x85, 0x24),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:E150",
            "$1661",
            new[] { 0 },
            0x01E160,
            "When $071B is nonnegative, stages direct-page/message bytes, writes $01BC=$D1, advances $1661, and seeds $01D2/$01E2 to 1.",
            new[] { "$071B" },
            new[] { "$0024 = 0", "$0716 = $A1", "$0025 = 3", "$01BC = $D1", "$1661++", "$01D2 = 1", "$01E2 = 1" },
            Array.Empty<string>(),
            0xAD, 0x1B, 0x07, 0x30, 0x1D, 0xA9, 0x00, 0x85, 0x24, 0xA9, 0xA1, 0x8D, 0x16, 0x07, 0xA9, 0x03, 0x85, 0x25),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:E150",
            "$1661",
            new[] { 1 },
            0x01E183,
            "Advances $1661 and returns.",
            Array.Empty<string>(),
            new[] { "$1661++" },
            Array.Empty<string>(),
            0xEE, 0x61, 0x16, 0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:E150",
            "$1661",
            new[] { 2 },
            0x01E187,
            "When $071B is nonnegative, advances $1661 and returns.",
            new[] { "$071B" },
            new[] { "$1661++" },
            Array.Empty<string>(),
            0xAD, 0x1B, 0x07, 0x30, 0x03, 0xEE, 0x61, 0x16, 0x6B),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:E150",
            "$1661",
            new[] { 3 },
            0x01E190,
            "Unless $0EA3 is $55, waits for $0C40=4, stages $121F and direct-page byte $24, calls $03:E22E, clears $01B0, records $0C40 at $7E:2AE0, sets bit0 of $0171, and stages $01D4/$01D5.",
            new[] { "$0EA3", "$0C40", "$0171" },
            new[] { "$121F = $19", "$0024 = $87", "$01B0 = 0", "$7E:2AE0 = $0C40", "$0171 bit0 set", "$01D4 = $80", "$01D5 = $16" },
            new[] { "$03:E22E" },
            0xAD, 0xA3, 0x0E, 0xC9, 0x55, 0xF0, 0x30, 0xAD, 0x40, 0x0C, 0xC9, 0x04, 0xD0, 0x29),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:E150",
            "$1661",
            new[] { 4 },
            0x01E1C8,
            "Compares $0C40 with the recorded $7E:2AE0 boundary; after the boundary is reached, calls $03:E22E, clears $01B0, stages $0716/$0025/$0024, sets bit0 of $0171, and clears $1648.",
            new[] { "$0C40", "$7E:2AE0", "$0171" },
            new[] { "$01B0 = 0", "$0716 = $A1", "$0025 = 3", "$0024 = 0", "$0171 bit0 set", "$1648 = 0" },
            new[] { "$03:E22E" },
            0xAD, 0x40, 0x0C, 0xCF, 0xE0, 0x2A, 0x7E, 0x90, 0x1D, 0x22, 0x2E, 0xE2, 0x03),
        PhaseHandler(
            "bank-$83 $1661 phase dispatcher at $83:E214",
            "$1661",
            new[] { 0, 1 },
            0x01E21E,
            "No-op phase entries that return immediately.",
            Array.Empty<string>(),
            Array.Empty<string>(),
            Array.Empty<string>(),
            0x6B)
    };

    public static OriginalRomExtractionReport ExtractFromFile(string romPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(romPath);
        return Extract(File.ReadAllBytes(romPath));
    }

    public static OriginalRomExtractionReport Extract(byte[] romBytes)
    {
        ArgumentNullException.ThrowIfNull(romBytes);

        var reader = new RomReader(romBytes);
        var report = new OriginalRomExtractionReport
        {
            HeaderSize = reader.HeaderSize,
            SourceNote = "Asset-safe mechanics report. It contains offsets, ids, stats, and table relationships read from a user-provided ROM; it does not embed art, audio, dialogue, or raw script byte streams.",
            TableLocations =
            {
                Location("actions.kiCosts", ActionKiCostOffset, ActionMetadataCount, 1, "Raw action id to KI affordability cost table."),
                Location("actions.visualIds", ActionVisualIdOffset, ActionMetadataCount, 1, "Raw action id to presentation/script id table; 0xFF marks no mapped visual."),
                Location("actions.propertyFlags", ActionPropertyFlagsOffset, ActionMetadataCount, 1, "Raw action id to battle property flag byte."),
                Location("cardSetup.actorWords", CardSetupActorWordOffset, BattlerCount, 2, "Bank $0D actor setup words decoded into attack profile, defense profile, and mode seed."),
                Location("cardSetup.valueProfiles", CardSetupValueProfileOffset, CardSetupValueProfileCount, CardSetupValueProfileLength, "Five 32-entry card attack/defense value profiles."),
                Location("cardSetup.styleTable", CardSetupStyleTableOffset, CardSetupStyleTableLength, 1, "Sixteen-entry generated card style/mode table."),
                Location("items.flags", ItemFlagsOffset, ItemCount, 1, "High-to-low item use flag bits."),
                Location("items.prices", ItemPriceOffset, ItemCount, 1, "0xFF marks an item as priceless/not directly purchasable."),
                Location("items.useScriptPointers", ItemUseScriptPointerOffset, ItemCount, 2, "Bank $81 support script pointers."),
                Location("shops.selectorKeys", ShopSelectorKeyOffset, ShopInventoryCount, 1, "Location/event selector keys matched against $01BD before choosing a shop inventory pointer."),
                Location("shops.inventoryPointers", ShopInventoryPointerOffset, ShopInventoryCount, 2, "Bank $83 pointers to 0xFF-terminated original shop item-id lists."),
                Location("battlers.stats", BattlerBaseOffset, BattlerCount, BattlerRecordLength, "Favorite card, level, HP, BP, KI, defense, rage, XP."),
                Location("battlers.skillPointers", BattlerSkillPointerOffset, BattlerCount, 2, "Bank $82 counted skill/action lists."),
                Location("levelCurve.counts", LevelCountOffset, CharacterCurveOffsets.Length, 1, "Character level row count table; contiguous table spans are preferred when exact."),
                Location("encounterGroups", EncounterGroupOffset, EncounterGroupCount, EncounterGroupLength, "Raw five-byte groups; UI slot order is raw[1], raw[2], raw[0], raw[3], raw[4]."),
                Location("mapEncounterPointers", MapEncounterPointerOffset, MapEncounterTableCount, 2, "Bank $82 pointers to 8x8 encounter-group grids."),
                Location("message.selectorToControlState", MessageSelectorToControlStateOffset, 64, 1, "Selector $0D66 to control state $0D5F table."),
                Location("message.controlStateHandlers", MessageControlStateHandlerPointerOffset, MessageControlStateHandlerCount, 2, "Bank $81 inline handler pointer table selected by $0D5F."),
                Location("message.selectorHandlers", MessageSelectorHandlerPointerOffset, MessageSelectorHandlerCount, 2, "Bank $81 inline handler pointer table selected by $0D66.")
            }
        };

        report.Items.AddRange(ReadItems(reader));
        report.ShopInventories.AddRange(ReadShopInventories(reader));
        report.Battlers.AddRange(ReadBattlers(reader));
        report.ActionMetadata = ReadActionMetadata(reader, report.Battlers);
        report.ActionEffects = ReadActionEffectBridge(reader);
        report.CardSetup = ReadCardSetup(reader, report.Battlers);
        report.LevelCurves.AddRange(ReadLevelCurves(reader));
        report.EncounterGroups.AddRange(ReadEncounterGroups(reader));
        report.MapEncounterTables.AddRange(ReadMapEncounterTables(reader));
        report.SupportScripts = ReadSupportScripts(reader, report.Items);
        report.MessageFlow = ReadMessageFlow(reader);
        report.Economy = ReadEconomy(reader);
        report.BattleEventTokens = ReadBattleEventTokens(reader);
        report.ScriptedActorInjection = ReadScriptedActorInjection(reader);
        report.CampaignVm = ReadCampaignVm(reader);

        return report;
    }

    public static ContentPack ExtractContentPackFromFile(
        string romPath,
        string packId = "original.lotss.mechanics",
        string packName = "Original Mechanics Extraction")
    {
        return ToContentPack(ExtractFromFile(romPath), packId, packName);
    }

    public static ContentPack ToContentPack(
        OriginalRomExtractionReport report,
        string packId = "original.lotss.mechanics",
        string packName = "Original Mechanics Extraction")
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(packId);
        ArgumentException.ThrowIfNullOrWhiteSpace(packName);

        var pack = new ContentPack
        {
            Metadata = new ContentPackMetadata
            {
                PackId = packId,
                Name = packName,
                Version = "0.1.0",
                License = "user-provided-rom-required",
                Description = "Generated locally from a user-provided ROM. Replace generic ids, sprites, sounds, and prose with user-owned content before publishing."
            }
        };

        var maxSkillId = report.Battlers
            .SelectMany(battler => battler.SkillIds)
            .Where(skillId => skillId != 0xFF)
            .DefaultIfEmpty(0)
            .Max();
        var actionCount = Math.Max(MinimumActionCount, maxSkillId + 1);
        var actionMetadataByIndex = report.ActionMetadata.Actions.ToDictionary(action => action.Index);
        var actionEffectsByIndex = report.ActionEffects.Actions.ToDictionary(action => action.ActionIndex);
        foreach (var effect in BuildEffectDefinitions(report.ActionEffects))
        {
            pack.Effects.Add(effect);
        }

        for (var actionIndex = 0; actionIndex < actionCount; actionIndex++)
        {
            _ = actionMetadataByIndex.TryGetValue(actionIndex, out var actionMetadata);
            _ = actionEffectsByIndex.TryGetValue(actionIndex, out var actionEffect);
            var action = new ActionDefinition
            {
                Id = ActionId(actionIndex),
                Type = "custom",
                Target = "opponent",
                KiCost = actionMetadata?.KiCost ?? 0,
                SelectorMetadata = actionMetadata?.PropertyFlagsRaw ?? 0,
                Tags = { $"original.action_index.{Hex2(actionIndex)}" }
            };

            if (actionMetadata is not null)
            {
                action.Tags.Add($"original.ki_cost.{actionMetadata.KiCost:D2}");
                action.Tags.Add($"original.property_flags.{Hex2(actionMetadata.PropertyFlagsRaw)}");
                action.Tags.Add($"original.used_by_battlers.{actionMetadata.UsedByBattlerIndexes.Count:D3}");
                if (actionMetadata.VisualId.HasValue)
                {
                    action.Tags.Add($"original.visual_id.{Hex2(actionMetadata.VisualId.Value)}");
                }

                if (actionMetadata.UsedByPlayerBattlers)
                {
                    action.Tags.Add("original.used_by_playable");
                }

                if (actionMetadata.UsedByEnemyBattlers)
                {
                    action.Tags.Add("original.used_by_enemy");
                }
            }

            if (actionEffect?.PrimaryEffectId is int primaryEffectId)
            {
                action.EffectRefs.Add(EffectId(primaryEffectId));
                action.Tags.Add($"original.effect_id.{Hex2(primaryEffectId)}");
                action.Tags.Add($"original.effect_bridge.{actionEffect.BridgeKind}");

                foreach (var alternateEffectId in actionEffect.AlternateEffectIds)
                {
                    action.Tags.Add($"original.alternate_effect_id.{Hex2(alternateEffectId)}");
                }
            }

            pack.Actions.Add(action);
        }

        var cardSetupByActor = report.CardSetup.ActorPolicies.ToDictionary(policy => policy.ActorIndex);
        foreach (var battler in report.Battlers)
        {
            var characterId = BattlerId(battler.Index);
            var cardId = CardId(battler.Index);
            _ = cardSetupByActor.TryGetValue(battler.Index, out var cardSetup);
            var card = new CardDefinition
            {
                Id = cardId,
                Rank = Math.Clamp(battler.FavoriteCard, 0, 99),
                Suit = $"original.mode.{Hex2(battler.FavoriteCard)}",
                BattlePower = (int)Math.Min(int.MaxValue, battler.BattlePower),
                Tags = { $"original.favorite_card.{Hex2(battler.FavoriteCard)}" }
            };

            if (cardSetup is not null)
            {
                card.Tags.Add($"original.card_setup_word.{Hex4(cardSetup.SetupWord)}");
                card.Tags.Add($"original.card_setup_attack_profile.{cardSetup.AttackProfile:D2}");
                card.Tags.Add($"original.card_setup_defense_profile.{cardSetup.DefenseProfile:D2}");
                card.Tags.Add($"original.card_setup_mode_seed.{cardSetup.ModeSeed:D2}");
                card.Tags.Add($"original.card_setup_mode_policy.{cardSetup.ModePolicy}");
            }

            var character = new CharacterDefinition
            {
                Id = characterId,
                Role = battler.Index < 12 ? "playable" : "enemy",
                AttackCount = 1,
                Stats = new StatBlock
                {
                    Hp = battler.Health,
                    Ki = battler.Ki,
                    Attack = Math.Clamp(battler.BattlePower, 0, 999999),
                    Defense = battler.Defense,
                    Speed = Math.Max(1, battler.Level)
                },
                CardRefs = { cardId },
                Tags =
                {
                    $"original.battler_index.{battler.Index:D3}",
                    $"original.rage.{battler.Rage}"
                }
            };

            if (cardSetup is not null)
            {
                character.Tags.Add($"original.card_setup.attack_profile.{cardSetup.AttackProfile:D2}");
                character.Tags.Add($"original.card_setup.defense_profile.{cardSetup.DefenseProfile:D2}");
                character.Tags.Add($"original.card_setup.mode_seed.{cardSetup.ModeSeed:D2}");
                character.Tags.Add($"original.card_setup.mode_policy.{cardSetup.ModePolicy}");
            }

            foreach (var skillId in battler.SkillIds.Where(skillId => skillId != 0xFF).Distinct())
            {
                var actionRef = ActionId(skillId);
                character.ActionRefs.Add(actionRef);
                card.ActionRefs.Add(actionRef);
            }

            pack.Cards.Add(card);
            pack.Characters.Add(character);
        }

        var itemEffectsByScriptState = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in report.Items)
        {
            var price = item.IsPriceless ? 0 : item.Price;
            var itemScript = report.SupportScripts.ItemScripts
                .FirstOrDefault(script => script.Pointer == item.UseScriptPointer);
            var itemEffectRefs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var definition = new ItemDefinition
            {
                Id = ItemId(item.Index),
                Name = $"Item {item.Index:D2}",
                Kind = "custom",
                Price = price,
                SellPrice = price / 2,
                Tags =
                {
                    $"original.item_index.{item.Index:D2}",
                    $"original.flags.{Hex2(item.FlagsRaw)}",
                    $"original.script.{Hex4(item.UseScriptPointer)}"
                }
            };

            if (itemScript is not null)
            {
                definition.Tags.Add($"original.script_states.{itemScript.StateHandlers.Count:D2}");
                foreach (var scriptTag in itemScript.HandlerSummaries
                    .SelectMany(summary => summary.Tags)
                    .Where(tag => !string.Equals(tag, "return", StringComparison.Ordinal))
                    .Distinct()
                    .Order())
                {
                    definition.Tags.Add($"original.script_tag.{scriptTag}");
                }

                if (itemScript.ItemIndexes.Count > 1)
                {
                    definition.Tags.Add($"original.shared_script_items.{itemScript.ItemIndexes.Count:D2}");
                }

                foreach (var summary in itemScript.HandlerSummaries)
                {
                    var effectId = BuildItemUseHandlerEffect(summary, itemEffectsByScriptState, pack);
                    if (!string.IsNullOrWhiteSpace(effectId))
                    {
                        itemEffectRefs.Add(effectId);
                    }
                }
            }

            if (item.IsPriceless)
            {
                definition.Tags.Add("original.priceless");
            }

            foreach (var effectRef in itemEffectRefs.OrderBy(effectRef => effectRef))
            {
                definition.EffectRefs.Add(effectRef);
            }

            pack.Items.Add(definition);
        }

        var priceTableShop = new ShopDefinition
        {
            Id = $"{packId}.shop.price_table",
            Name = "Original Price Table",
            CurrencyName = "zeni",
            Tags = { "original.economy.price_table", "not_a_verified_location_shop" }
        };
        foreach (var item in report.Items.Where(item => !item.IsPriceless))
        {
            priceTableShop.Entries.Add(new ShopEntryDefinition
            {
                ItemRef = ItemId(item.Index),
                Price = item.Price,
                Tags = { $"original.item_index.{item.Index:D2}" }
            });
        }

        pack.Shops.Add(priceTableShop);

        foreach (var shopInventory in report.ShopInventories)
        {
            var shop = new ShopDefinition
            {
                Id = $"{packId}.shop.original.{shopInventory.Index:D2}",
                Name = $"Original Shop {shopInventory.Index:D2}",
                CurrencyName = "zeni",
                Tags =
                {
                    "original.shop_inventory",
                    $"original.shop_index.{shopInventory.Index:D2}",
                    $"original.selector_key.{Hex2(shopInventory.SelectorKey)}",
                    $"original.pointer.{Hex4(shopInventory.Pointer)}"
                }
            };

            foreach (var entry in shopInventory.Entries.Where(entry => entry.ValidItem))
            {
                shop.Entries.Add(new ShopEntryDefinition
                {
                    ItemRef = ItemId(entry.ItemIndex),
                    Price = entry.Price,
                    Tags =
                    {
                        $"original.item_index.{entry.ItemIndex:D2}",
                        $"original.shop_slot.{entry.Slot:D2}",
                        $"original.flags.{Hex2(entry.FlagsRaw)}"
                    }
                });
            }

            pack.Shops.Add(shop);
        }

        foreach (var levelCurve in report.LevelCurves.Where(curve => curve.Levels.Count > 0))
        {
            var characterRef = levelCurve.Index < pack.Characters.Count
                ? BattlerId(levelCurve.Index)
                : "";
            var curve = new LevelCurveDefinition
            {
                Id = levelCurve.Id,
                CharacterRef = characterRef,
                Tags = { $"original.curve_index.{levelCurve.Index:D2}" }
            };
            if (HasNonMonotonicExperience(levelCurve.Levels))
            {
                curve.Tags.Add("original.non_monotonic_experience");
            }

            foreach (var level in levelCurve.Levels)
            {
                curve.Levels.Add(new LevelCurveEntryDefinition
                {
                    Level = level.Level,
                    Experience = level.Experience,
                    BattlePower = level.BattlePower,
                    Rage = level.Rage,
                    Stats = new StatBlock
                    {
                        Hp = level.Health,
                        Ki = level.Ki
                    }
                });
            }

            pack.LevelCurves.Add(curve);
        }

        foreach (var group in report.EncounterGroups)
        {
            var encounter = new EncounterDefinition
            {
                Id = EncounterId(group.Index),
                Name = $"Encounter Group {group.Index:D3}",
                PlayerRefs = { BattlerId(0) },
                Tags = { $"original.group_index.{group.Index:D3}" }
            };

            var seenOpponents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var battlerIndex in group.Slots.Where(slot => slot.HasValue).Select(slot => slot!.Value))
            {
                if (battlerIndex >= 0 && battlerIndex < report.Battlers.Count)
                {
                    var opponentRef = BattlerId(battlerIndex);
                    if (seenOpponents.Add(opponentRef))
                    {
                        encounter.OpponentRefs.Add(opponentRef);
                    }
                    else
                    {
                        if (!encounter.Tags.Contains("original.duplicate_slots_collapsed", StringComparer.OrdinalIgnoreCase))
                        {
                            encounter.Tags.Add("original.duplicate_slots_collapsed");
                        }
                    }
                }
            }

            if (encounter.OpponentRefs.Count == 0)
            {
                encounter.OpponentRefs.Add(BattlerId(0));
                encounter.Tags.Add("original.empty_group_fallback");
            }

            pack.Encounters.Add(encounter);
        }

        foreach (var table in report.MapEncounterTables)
        {
            var tableDefinition = new EncounterTableDefinition
            {
                Id = EncounterTableId(table.Index),
                Name = $"Map Encounter Grid {table.Index:D2}",
                Tags = { $"original.map_table.{table.Index:D2}", $"original.pointer.{Hex4(table.Pointer)}" }
            };

            for (var cell = 0; cell < table.GroupIndexes.Count; cell++)
            {
                var groupIndex = table.GroupIndexes[cell];
                if (groupIndex < 0 || groupIndex >= report.EncounterGroups.Count)
                {
                    continue;
                }

                tableDefinition.Entries.Add(new EncounterTableEntryDefinition
                {
                    EncounterRef = EncounterId(groupIndex),
                    Weight = 1,
                    Tags = { $"original.cell.{cell:D2}" }
                });
            }

            if (tableDefinition.Entries.Count > 0)
            {
                pack.EncounterTables.Add(tableDefinition);
            }

            pack.Maps.Add(CreateMap(table, report.EncounterGroups.Count));
        }

        pack.Campaigns.Add(CreateExtractedCampaign(report, packId));
        pack.Stories.Add(CreateExtractedMessageFlowStory(report.MessageFlow, report.CampaignVm, packId));

        return pack;
    }

    private static IEnumerable<EffectDefinition> BuildEffectDefinitions(OriginalActionEffectBridgeReport actionEffects)
    {
        var effectActions = new SortedDictionary<int, List<int>>();
        var alternateActions = new SortedDictionary<int, List<int>>();
        var classifications = actionEffects.Classifications.ToDictionary(
            classification => classification.EffectId);

        foreach (var action in actionEffects.Actions)
        {
            if (action.PrimaryEffectId is int primaryEffectId)
            {
                AddEffectAction(effectActions, primaryEffectId, action.ActionIndex);
            }

            foreach (var alternateEffectId in action.AlternateEffectIds)
            {
                AddEffectAction(alternateActions, alternateEffectId, action.ActionIndex);
            }
        }

        foreach (var (effectId, actionIndexes) in effectActions)
        {
            _ = classifications.TryGetValue(effectId, out var classification);
            var effect = new EffectDefinition
            {
                Id = EffectId(effectId),
                Kind = classification?.ContentKind ?? "custom",
                Tags =
                {
                    $"original.effect_id.{Hex2(effectId)}",
                    "original.source.action_effect_bridge",
                    $"original.action_count.{actionIndexes.Count:D3}"
                }
            };

            if (classification is not null)
            {
                effect.Tags.Add($"original.effect_class.{classification.ContentKind}");
                effect.Tags.Add($"original.evidence_pc.{classification.EvidencePcOffset:x6}");
                foreach (var tag in classification.Tags)
                {
                    effect.Tags.Add(tag);
                }

                AddVerifiedEffectOperations(effect, classification);
            }

            AddKnownActionBridgeEffectOperations(effect, effectId, actionIndexes);

            foreach (var actionIndex in actionIndexes)
            {
                effect.Tags.Add($"original.action_index.{Hex2(actionIndex)}");
            }

            if (alternateActions.TryGetValue(effectId, out var alternateActionIndexes))
            {
                foreach (var actionIndex in alternateActionIndexes)
                {
                    effect.Tags.Add($"original.alternate_for_action.{Hex2(actionIndex)}");
                }
            }

            AddSpiritBombBridgeOperations(effect, effectId);

            yield return effect;
        }
    }

    private static void AddSpiritBombBridgeOperations(EffectDefinition effect, int effectId)
    {
        switch (effectId)
        {
            case 0x54:
                effect.Operations.Add(new EffectOperation { Op = "runSpiritBombChargeGate" });
                effect.Tags.Add("original.spirit_bomb.effect_54_gate");
                effect.Tags.Add("original.executable_operation.spirit_bomb_charge_gate");
                break;
            case 0x55:
                effect.Operations.Add(new EffectOperation { Op = "clearSpiritBombChargeState" });
                effect.Tags.Add("original.spirit_bomb.effect_55_clear");
                effect.Tags.Add("original.executable_operation.clear_spirit_bomb_charge_state");
                break;
            case 0x59:
                effect.Operations.Add(new EffectOperation { Op = "runSpiritBombChargeProgress" });
                effect.Tags.Add("original.spirit_bomb.effect_59_progress");
                effect.Tags.Add("original.executable_operation.spirit_bomb_charge_progress");
                break;
        }
    }

    private static string? BuildItemUseHandlerEffect(
        OriginalItemUseHandlerSummaryReport summary,
        Dictionary<string, string> itemEffectsByScriptState,
        ContentPack pack)
    {
        var scriptTags = summary.Tags
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(tag => tag.ToLowerInvariant())
            .Where(tag => !string.Equals(tag, "return", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (scriptTags.Count == 0)
        {
            return null;
        }

        var key = $"{summary.ScriptPointer:x4}:{summary.StateIndex:D2}";
        if (itemEffectsByScriptState.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var effect = new EffectDefinition
        {
            Id = ItemUseHandlerEffectId(summary.ScriptPointer, summary.StateIndex),
            Kind = "custom",
            Tags =
            {
                $"original.item_script.{Hex4(summary.ScriptPointer)}",
                $"original.item_state.{summary.StateIndex:D2}",
                $"original.script_index.{summary.StateIndex:D2}"
            }
        };

        foreach (var scriptTag in scriptTags.OrderBy(tag => tag))
        {
            effect.Tags.Add($"original.script_tag.{scriptTag}");
        }

        foreach (var read in summary.Reads.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            AddFactTag(effect.Tags, "original.read", read);
        }

        foreach (var write in summary.Writes.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            AddFactTag(effect.Tags, "original.write", write);
        }

        foreach (var call in summary.Calls.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            AddFactTag(effect.Tags, "original.call", call);
        }

        AddVerifiedItemUseHandlerOperations(effect, summary);
        if (effect.Operations.Any(op => op.Op is "setFlag" or "clearFlag"))
        {
            effect.Kind = "status";
        }

        pack.Effects.Add(effect);
        itemEffectsByScriptState.Add(key, effect.Id);
        return effect.Id;
    }

    private static void AddVerifiedItemUseHandlerOperations(
        EffectDefinition effect,
        OriginalItemUseHandlerSummaryReport summary)
    {
        if (!summary.Tags.Contains("scripted_support", StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        var writes = new HashSet<string>(summary.Writes, StringComparer.OrdinalIgnoreCase);
        var supportFlagOps = new[]
        {
            ("$0C35 bit2", "original.record_flag.0c35.bit2", "set_support_flag_0c35_bit2"),
            ("$0C35 bit3", "original.record_flag.0c35.bit3", "set_support_flag_0c35_bit3"),
            ("$0C35 bit6", "original.record_flag.0c35.bit6", "set_support_flag_0c35_bit6"),
            ("$0C35 bit7", "original.record_flag.0c35.bit7", "set_support_flag_0c35_bit7")
        };

        var anyFlagWrite = false;
        foreach (var supportFlagOp in supportFlagOps)
        {
            if (!writes.Contains(supportFlagOp.Item1))
            {
                continue;
            }

            effect.Operations.Add(new EffectOperation
            {
                Op = "setFlag",
                Target = "self",
                FlagId = supportFlagOp.Item2
            });
            effect.Tags.Add($"original.executable_operation.{supportFlagOp.Item3}");
            anyFlagWrite = true;
        }

        if (!anyFlagWrite && summary.Writes.Any(write => write.Contains("$0C35", StringComparison.OrdinalIgnoreCase)))
        {
            effect.Tags.Add("original.executable_operation.unmapped_support_flag_write");
        }
    }

    private static void AddVerifiedEffectOperations(
        EffectDefinition effect,
        OriginalActionEffectClassificationRecord classification)
    {
        if (classification.EffectId == 0x40 &&
            classification.Tags.Contains("original.control_bits.70", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "setControlBits",
                Target = "all-records",
                Amount = 0x70
            });
            effect.Tags.Add("original.executable_operation.set_control_bits.70");
        }

        if (classification.EffectId == 0x2A &&
            classification.Tags.Contains("original.presentation_flag.40", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "setGlobalCounter",
                FlagId = "original.global_counter.battle_phase_b6",
                Amount = 4
            });
            effect.Tags.Add("original.executable_operation.set_battle_phase_b6_04");
            effect.Operations.Add(new EffectOperation
            {
                Op = "setGlobalFlag",
                FlagId = "original.global_flag.presentation_1527_40"
            });
            effect.Tags.Add("original.executable_operation.set_presentation_flag_1527_40");
            effect.Operations.Add(new EffectOperation
            {
                Op = "setGlobalCounterIfActiveCardEquals",
                Target = "self",
                FlagId = "original.global_counter.effect_result",
                CardId = 0x37,
                Amount = 0x3E
            });
            effect.Tags.Add("original.executable_operation.set_result_3e_when_card_37");
        }

        if (classification.EffectId == 0x2B &&
            classification.Tags.Contains("original.effect.defense_debuff", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "setStatHalfPlusQuarter",
                Target = "target",
                Stat = "defenseScale"
            });
            effect.Tags.Add("original.executable_operation.defense_scale_half_plus_quarter");
        }

        if (classification.EffectId == 0x28 &&
            classification.Tags.Contains("original.effect.staged_result_force", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "runEffect28StagedResultForce"
            });
            effect.Tags.Add("original.executable_operation.effect_28_staged_result_force");
        }

        if (classification.EffectId == 0x41 &&
            classification.Tags.Contains("original.status_bit.04", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "applyStatusCounter",
                Target = "target",
                StatusId = "original.status_bit.04",
                Amount = 1,
                BitMask = 0x04,
                BonusAmount = 1,
                RandomMask = 0x03,
                RandomEquals = 0x00
            });
            effect.Tags.Add("original.executable_operation.status_counter_bit.04");
        }

        if ((classification.EffectId == 0x23 || classification.EffectId == 0x3E) &&
            classification.Tags.Contains("original.status_bit.01", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "applySharedStatusCounter",
                Target = "target",
                StatusId = "original.status_bit.01",
                BitMask = 0x01
            });
            effect.Tags.Add("original.executable_operation.shared_status_counter_bit.01");
        }

        if (classification.EffectId == 0x39 &&
            classification.Tags.Contains("original.status_bit.02", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "applySharedStatusCounter",
                Target = "target",
                StatusId = "original.status_bit.02",
                Amount = 1,
                BitMask = 0x02
            });
            effect.Tags.Add("original.executable_operation.shared_status_counter_bit.02");
        }

        if (classification.EffectId == 0x50 &&
            classification.Tags.Contains("original.status_bit.08", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "applyStatusCounter",
                Target = "target",
                StatusId = "original.status_bit.08",
                Amount = 1,
                BitMask = 0x08,
                BonusAmount = 1,
                RandomMask = 0x01,
                RandomEquals = 0x01
            });
            effect.Tags.Add("original.executable_operation.status_counter_bit.08");
        }

        if ((classification.EffectId == 0x3D || classification.EffectId == 0x5A) &&
            classification.Tags.Contains("original.effect.bp_x10", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "copyQueuedCardAndMultiplyBattlePower",
                Target = "self"
            });
            effect.Tags.Add("original.executable_operation.copy_queued_card_bp_x10");
        }

        if (classification.EffectId == 0x4E &&
            classification.Tags.Contains("original.effect.drain_hp", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "transferHpQuarter",
                Target = "target"
            });
            effect.Tags.Add("original.executable_operation.hp_quarter_transfer");
        }

        if (classification.EffectId == 0x5F &&
            classification.Tags.Contains("original.effect.zero_active_ki", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "modifyKi",
                Target = "self",
                Percent = -100
            });
            effect.Tags.Add("original.executable_operation.zero_active_ki");
            effect.Operations.Add(new EffectOperation
            {
                Op = "setGlobalFlag",
                FlagId = "original.global_flag.copy_1527"
            });
            effect.Tags.Add("original.executable_operation.set_copy_flag_1527");
            effect.Operations.Add(new EffectOperation
            {
                Op = "copyStrongestEligiblePlayerRecord",
                Target = "self"
            });
            effect.Tags.Add("original.executable_operation.copy_strongest_eligible_player_record");
        }

        if (classification.EffectId == 0x44 &&
            classification.Tags.Contains("original.effect.power_up_ki_defense_prepass", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "boostRandomActiveOpponentDefense",
                Amount = 20
            });
            effect.Tags.Add("original.executable_operation.power_up_ki_random_defense_boost");
        }

        if (classification.EffectId == 0x4C &&
            classification.Tags.Contains("original.effect.drain_ki", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "drainKiByDivisorTable",
                Target = "target"
            });
            effect.Tags.Add("original.executable_operation.drain_ki_divisor_table");
        }

        if (classification.EffectId == 0x4B &&
            classification.Tags.Contains("original.effect.bp_boost_once", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "boostBattlePowerHalfOrQuarterOnce",
                Target = "self"
            });
            effect.Tags.Add("original.executable_operation.bp_boost_half_or_quarter_once");
        }

        if (classification.EffectId == 0x52 &&
            classification.Tags.Contains("original.effect.kaioken_state", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "setKaiokenState",
                Target = "self"
            });
            effect.Tags.Add("original.executable_operation.set_kaioken_state");
        }

        // Kienzan / presentation flag writers — modeled with global ops because the original
        // ROM bytes ($1527/$1528/$0C36/$14E8) are encounter-scoped state, not per-record.
        if (classification.Tags.Contains("original.kienzan_flag.1527.20", StringComparer.OrdinalIgnoreCase) &&
            !classification.Tags.Contains("original.gate_card.21", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "setGlobalFlag",
                FlagId = "original.global_flag.kienzan_1527"
            });
            effect.Tags.Add("original.executable_operation.set_kienzan_flag_1527");
        }

        if (classification.EffectId == 0x5E &&
            classification.Tags.Contains("original.kienzan_flag.1527.20", StringComparer.OrdinalIgnoreCase) &&
            classification.Tags.Contains("original.gate_card.21", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "setGlobalFlagIfActiveCardEquals",
                FlagId = "original.global_flag.kienzan_1527",
                CardId = 0x21,
                Target = "self"
            });
            effect.Tags.Add("original.executable_operation.set_kienzan_flag_1527_when_card_21");
        }

        if (classification.Tags.Contains("original.kienzan_flag.1528.80", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "setGlobalFlag",
                FlagId = "original.global_flag.kienzan_1528"
            });
            effect.Tags.Add("original.executable_operation.set_kienzan_flag_1528");
        }

        if (classification.Tags.Contains("original.kienzan_flag.1527.20", StringComparer.OrdinalIgnoreCase) ||
            classification.Tags.Contains("original.kienzan_flag.1528.80", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "runFollowUpPhaseEmitter"
            });
            effect.Tags.Add("original.executable_operation.follow_up_phase_emitter");
        }

        if (classification.EffectId == 0x5B &&
            classification.Tags.Contains("original.effect.presentation_counter", StringComparer.OrdinalIgnoreCase))
        {
            effect.Operations.Add(new EffectOperation
            {
                Op = "incrementGlobalCounter",
                FlagId = "original.global_counter.presentation_14e8",
                Amount = 1
            });
            effect.Tags.Add("original.executable_operation.increment_presentation_counter");
            effect.Operations.Add(new EffectOperation
            {
                Op = "setGlobalCounter",
                FlagId = "original.global_counter.battle_phase_b6",
                Amount = 2
            });
            effect.Tags.Add("original.executable_operation.set_battle_phase_b6_02");
        }
    }

    private static void AddKnownActionBridgeEffectOperations(
        EffectDefinition effect,
        int effectId,
        IReadOnlyCollection<int> actionIndexes)
    {
        if (effectId != 0x2C || !actionIndexes.Contains(0x0D))
        {
            return;
        }

        effect.Operations.Add(new EffectOperation
        {
            Op = "knockOut",
            Target = "self"
        });
        effect.Tags.Add("original.executable_operation.self_destruct_source_ko");
        effect.Operations.Add(new EffectOperation
        {
            Op = "setGlobalCounter",
            FlagId = "original.global_counter.self_destruct_visual_14e4",
            Amount = 0x29
        });
        effect.Tags.Add("original.executable_operation.self_destruct_visual_29");
        effect.Operations.Add(new EffectOperation
        {
            Op = "setGlobalCounter",
            FlagId = "original.global_counter.battle_controller_phase_ab",
            Amount = 0x14
        });
        effect.Tags.Add("original.executable_operation.set_controller_phase_ab_14");
    }

    private static void AddEffectAction(IDictionary<int, List<int>> effectActions, int effectId, int actionIndex)
    {
        if (!effectActions.TryGetValue(effectId, out var actionIndexes))
        {
            actionIndexes = new List<int>();
            effectActions.Add(effectId, actionIndexes);
        }

        if (!actionIndexes.Contains(actionIndex))
        {
            actionIndexes.Add(actionIndex);
        }
    }

    private static bool HasNonMonotonicExperience(IReadOnlyList<OriginalLevelCurveEntry> levels)
    {
        var previous = long.MinValue;
        foreach (var level in levels)
        {
            if (level.Experience < previous)
            {
                return true;
            }

            previous = level.Experience;
        }

        return false;
    }

    private static CampaignDefinition CreateExtractedCampaign(OriginalRomExtractionReport report, string packId)
    {
        var campaign = new CampaignDefinition
        {
            Id = $"{packId}.campaign.extracted_flow",
            Name = "Extracted Table Flow",
            StartScriptRef = $"{packId}.script.start",
            Tags =
            {
                "original.map_encounter_flow_extracted",
                "original.message_flow_tables_extracted",
                "original.battle_event_token_lifecycle_extracted",
                "original.scripted_actor_injection_lifecycle_extracted",
                "original.campaign_vm_dispatchers_extracted",
                $"original.vm_pointer_tables.{report.CampaignVm.KnownPointerTables.Count:D2}",
                $"original.vm_phase_handlers.{report.CampaignVm.PhaseHandlers.Count:D2}",
                $"original.vm_branch_rules.{report.CampaignVm.BranchRules.Count:D2}",
                "event_vm_not_fully_decoded"
            }
        };

        campaign.Scripts.Add(new CampaignScriptDefinition
        {
            Id = $"{packId}.script.start",
            Steps =
            {
                new CampaignStepDefinition
                {
                    Id = $"{packId}.step.start_map",
                    Kind = "moveMap",
                    MapRef = MapId(0),
                    NodeRef = MapNodeId(0, 0),
                    Tags = { "original.starts_from_first_extracted_map_table" }
                },
                new CampaignStepDefinition
                {
                    Id = $"{packId}.step.event_vm_marker",
                    Kind = "custom",
                    Text = "Original campaign/event flow is exposed as structural branch, pointer-table, and phase-handler scripts in this pack. These are not copied dialogue or raw script bytecode.",
                    Tags =
                    {
                        "original.message_selector_queue",
                        "original.support_state_dispatcher",
                        "original.event_token_lifecycle",
                        "original.scripted_actor_injection",
                        "original.campaign_vm_structure",
                        "needs_story_event_vm_decode"
                    }
                }
            }
        });

        campaign.Scripts.Add(CreateBranchRuleScript(report.CampaignVm.BranchRules, packId));
        campaign.Scripts.Add(CreateBranchTargetScript(report.CampaignVm.BranchTargets, packId));

        for (var tableIndex = 0; tableIndex < report.CampaignVm.KnownPointerTables.Count; tableIndex++)
        {
            campaign.Scripts.Add(CreatePointerTableScript(
                report.CampaignVm.KnownPointerTables[tableIndex],
                report.CampaignVm.PhaseHandlers,
                packId,
                tableIndex));
        }

        campaign.Scripts.Add(CreateMessageFlowScript(report.MessageFlow, packId));
        campaign.Scripts.Add(CreateEconomyScript(report.Economy, packId));
        campaign.Scripts.Add(CreateBattleEventTokenScript(report.BattleEventTokens, packId));
        campaign.Scripts.Add(CreateScriptedActorInjectionScript(report.ScriptedActorInjection, packId));
        campaign.Scripts.Add(CreateCampaignVmSignatureScript(report.CampaignVm, packId));
        campaign.Scripts.Add(CreateActionMetadataScript(report.ActionMetadata, packId));
        campaign.Scripts.Add(CreateActionEffectBridgeScript(report.ActionEffects, packId));
        campaign.Scripts.Add(CreateCardSetupScript(report.CardSetup, packId));
        campaign.Scripts.Add(CreateLevelCurveScript(report.LevelCurves, packId));
        campaign.Scripts.Add(CreateSupportScriptSummaryScript(report.SupportScripts, packId));

        return campaign;
    }

    private static CampaignScriptDefinition CreateBranchRuleScript(
        IReadOnlyList<OriginalCampaignBranchRuleReport> rules,
        string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.vm.branch_rules"
        };

        foreach (var rule in rules.OrderBy(rule => rule.SourcePcOffset))
        {
            var step = new CampaignStepDefinition
            {
                Id = $"{packId}.step.vm.branch.{Hex6(rule.SourcePcOffset)}",
                Kind = "custom",
                Text = rule.Mechanic,
                Tags =
                {
                    "original.vm_branch_rule",
                    $"original.pc.{Hex6(rule.SourcePcOffset)}",
                    $"original.target_pc.{Hex6(rule.TargetPcOffset)}",
                    $"original.state.{StateTag(rule.StateByte)}"
                }
            };

            if (rule.MatchValue.HasValue)
            {
                step.Tags.Add($"original.match.{Hex2(rule.MatchValue.Value)}");
            }

            AddFactTag(step.Tags, "original.condition", rule.Condition);
            if (rule.Verified)
            {
                step.Tags.Add("original.verified");
            }

            script.Steps.Add(step);
        }

        return script;
    }

    private static CampaignScriptDefinition CreateBranchTargetScript(
        IReadOnlyList<OriginalCampaignBranchTargetReport> targets,
        string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.vm.branch_targets"
        };

        foreach (var target in targets.OrderBy(target => target.PcOffset))
        {
            var step = new CampaignStepDefinition
            {
                Id = $"{packId}.step.vm.target.{Hex6(target.PcOffset)}",
                Kind = "custom",
                Text = target.Summary,
                Tags =
                {
                    "original.vm_branch_target",
                    $"original.pc.{Hex6(target.PcOffset)}",
                    $"original.reads.{target.Reads.Count:D2}",
                    $"original.writes.{target.Writes.Count:D2}",
                    $"original.calls.{target.Calls.Count:D2}"
                }
            };

            AddFactTags(step.Tags, "original.read", target.Reads);
            AddFactTags(step.Tags, "original.write", target.Writes);
            AddFactTags(step.Tags, "original.call", target.Calls);
            if (target.Verified)
            {
                step.Tags.Add("original.verified");
            }

            script.Steps.Add(step);
        }

        return script;
    }

    private static CampaignScriptDefinition CreatePointerTableScript(
        OriginalVmPointerTableReport table,
        IReadOnlyList<OriginalCampaignPhaseHandlerReport> phaseHandlers,
        string packId,
        int tableIndex)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.vm.table.{tableIndex:D2}"
        };

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = $"{packId}.step.vm.table.{tableIndex:D2}.meta",
            Kind = "custom",
            Text = $"{table.Label}; selected by {table.StateByte}; {table.Handlers.Count} pointer entries.",
            Tags =
            {
                "original.vm_pointer_table",
                $"original.vm_table.{tableIndex:D2}",
                $"original.pc.{Hex6(table.PcOffset)}",
                $"original.state.{StateTag(table.StateByte)}",
                $"original.handlers.{table.Handlers.Count:D2}"
            }
        });

        foreach (var handler in phaseHandlers
            .Where(handler => string.Equals(handler.PointerTableLabel, table.Label, StringComparison.Ordinal))
            .OrderBy(handler => handler.TableIndexes.DefaultIfEmpty(0).Min())
            .ThenBy(handler => handler.PcOffset))
        {
            var firstTableIndex = handler.TableIndexes.DefaultIfEmpty(0).Min();
            var step = new CampaignStepDefinition
            {
                Id = $"{packId}.step.vm.table.{tableIndex:D2}.{firstTableIndex:D2}.{Hex6(handler.PcOffset)}",
                Kind = "custom",
                Text = handler.Summary,
                Tags =
                {
                    "original.vm_phase_handler",
                    $"original.vm_table.{tableIndex:D2}",
                    $"original.pc.{Hex6(handler.PcOffset)}",
                    $"original.state.{StateTag(handler.StateByte)}",
                    $"original.reads.{handler.Reads.Count:D2}",
                    $"original.writes.{handler.Writes.Count:D2}",
                    $"original.calls.{handler.Calls.Count:D2}"
                }
            };

            foreach (var index in handler.TableIndexes)
            {
                step.Tags.Add($"original.table_index.{index:D2}");
            }

            AddFactTags(step.Tags, "original.read", handler.Reads);
            AddFactTags(step.Tags, "original.write", handler.Writes);
            AddFactTags(step.Tags, "original.call", handler.Calls);
            if (handler.Verified)
            {
                step.Tags.Add("original.verified");
            }

            script.Steps.Add(step);
        }

        return script;
    }

    private static CampaignScriptDefinition CreateMessageFlowScript(OriginalMessageFlowReport messageFlow, string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.vm.message_flow"
        };

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = $"{packId}.step.vm.message_flow.meta",
            Kind = "custom",
            Text = "Message flow dispatch and selector/control wiring metadata for message helpers.",
            Tags =
            {
                "original.message_flow",
                $"original.queue_base.{NormalizeTagSuffix(messageFlow.QueueBase, 18)}",
                $"original.selector_byte.{NormalizeTagSuffix(messageFlow.SelectorByte, 18)}",
                $"original.wait_marker_byte.{NormalizeTagSuffix(messageFlow.WaitMarkerByte, 18)}",
                $"original.queue_cursor_low.{NormalizeTagSuffix(messageFlow.QueueCursorLowByte, 18)}",
                $"original.queue_cursor_high.{NormalizeTagSuffix(messageFlow.QueueCursorHighByte, 18)}",
                $"original.control_state_byte.{NormalizeTagSuffix(messageFlow.ControlStateByte, 18)}",
                $"original.message_selector_to_control_state_pc.{Hex6(messageFlow.SelectorToControlStatePcOffset)}",
                $"original.message_control_dispatch_pc.{Hex6(messageFlow.MessageControlDispatcherPcOffset)}",
                $"original.message_selector_dispatch_pc.{Hex6(messageFlow.MessageSelectorDispatcherPcOffset)}",
                $"original.message_queue_helper_pc.{Hex6(messageFlow.MessageQueueHelperPcOffset)}",
                $"original.message_control_handlers.{messageFlow.ControlStateHandlerTable.Handlers.Count:D2}",
                $"original.message_selector_handlers.{messageFlow.SelectorHandlerTable.Handlers.Count:D2}"
            }
        });

        var controlHandlers = messageFlow.ControlStateHandlerTable.Handlers
            .OrderBy(handler => handler.Index)
            .ToList();
        var selectorHandlers = messageFlow.SelectorHandlerTable.Handlers
            .OrderBy(handler => handler.Index)
            .ToList();

        foreach (var handler in controlHandlers)
        {
            var step = new CampaignStepDefinition
            {
                Id = $"{packId}.step.vm.message_flow.control_handler.{handler.Index:D2}",
                Kind = "custom",
                Text = $"control state handler {Hex2(handler.Index)} -> PC 0x{Hex6(handler.PcOffset)} ({DescribeMessageFlowHandler(handler)})",
                Tags =
                {
                    "original.message_flow_control_handler",
                    $"original.handler.{handler.Index:D2}",
                    $"original.message_flow_pc.{Hex6(handler.PcOffset)}",
                    $"original.patterns.{handler.PatternMatches.Count:D2}",
                    $"original.reads.{handler.Reads.Count:D2}",
                    $"original.writes.{handler.Writes.Count:D2}",
                    $"original.calls.{handler.Calls.Count:D2}"
                }
            };
            AddFactTags(step.Tags, "original.pattern", handler.PatternMatches);
            script.Steps.Add(step);

        }

        foreach (var handler in selectorHandlers)
        {
            var step = new CampaignStepDefinition
            {
                Id = $"{packId}.step.vm.message_flow.selector_handler.{handler.Index:D2}",
                Kind = "custom",
                Text = $"selector handler {Hex2(handler.Index)} -> PC 0x{Hex6(handler.PcOffset)} ({DescribeMessageFlowHandler(handler)})",
                Tags =
                {
                    "original.message_flow_selector_handler",
                    $"original.handler.{handler.Index:D2}",
                    $"original.message_flow_pc.{Hex6(handler.PcOffset)}",
                    $"original.patterns.{handler.PatternMatches.Count:D2}",
                    $"original.reads.{handler.Reads.Count:D2}",
                    $"original.writes.{handler.Writes.Count:D2}",
                    $"original.calls.{handler.Calls.Count:D2}"
                }
            };
            AddFactTags(step.Tags, "original.pattern", handler.PatternMatches);
            script.Steps.Add(step);
        }

        for (var index = 0; index < messageFlow.SelectorToControlStates.Count; index++)
        {
            var selectorState = messageFlow.SelectorToControlStates[index];
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = $"{packId}.step.vm.message_flow.selector.{index:D2}",
                Kind = "custom",
                Text = $"Selector {Hex2(index)} routes to control state {Hex2(selectorState)}.",
                Tags =
                {
                    "original.message_selector_entry",
                    $"original.selector.{index:D2}",
                    $"original.control_state.{Hex2(selectorState)}"
                }
            });
        }

        return script;
    }

    private static StoryDefinition CreateExtractedMessageFlowStory(
        OriginalMessageFlowReport messageFlow,
        OriginalCampaignVmReport campaignVm,
        string packId)
    {
        var story = new StoryDefinition
        {
            Id = $"{packId}.story.message_flow",
            Name = "Extracted Message Flow Scaffold",
            StartScriptRef = $"{packId}.story.message_flow.main",
            Tags =
            {
                "original.message_flow",
                "original.story_scaffold",
                "original.story_vm_partial",
                "original.story.not_fully_decoded",
                $"original.message_control_handlers.{messageFlow.ControlStateHandlerTable.Handlers.Count:D2}",
                $"original.message_selector_handlers.{messageFlow.SelectorHandlerTable.Handlers.Count:D2}",
                $"original.message_selector_entries.{messageFlow.SelectorToControlStates.Count:D2}"
            }
        };

        var controlHandlers = messageFlow.ControlStateHandlerTable.Handlers
            .OrderBy(handler => handler.Index)
            .ToList();
        var selectorHandlers = messageFlow.SelectorHandlerTable.Handlers
            .OrderBy(handler => handler.Index)
            .ToList();
        var knownControlStates = controlHandlers.Select(handler => handler.Index).ToHashSet();
        var controlHandlerByIndex = controlHandlers.ToDictionary(handler => handler.Index);
        var controlToSelectors = messageFlow.SelectorToControlStates
            .Select((state, index) => (selector: index, controlState: state))
            .GroupBy(entry => entry.controlState)
            .OrderBy(group => group.Key)
            .ToList();
        var unmappedSelectors = messageFlow.SelectorToControlStates
            .Select((state, index) => (selector: index, controlState: state))
            .Where(entry => !knownControlStates.Contains(entry.controlState))
            .ToList();
        var controlsWithNoSelectorEntries = knownControlStates
            .Except(controlToSelectors.Select(group => group.Key))
            .OrderBy(index => index)
            .ToList();
        var unmappedSelectorHandlers = selectorHandlers
            .Where(handler => handler.Index >= messageFlow.SelectorToControlStates.Count)
            .ToList();
        var queueAwareSelectorHandlers = selectorHandlers
            .Where(handler => handler.Calls.Contains("$01:A48F"))
            .ToList();
        var queueAwareMappedSelectors = queueAwareSelectorHandlers
            .Where(handler => handler.Index < messageFlow.SelectorToControlStates.Count)
            .ToList();
        var controlMutatorHandlers = controlHandlers
            .Where(handler => handler.Writes.Any(value => value.Contains("$0D5F") || value.Contains("$0D60")))
            .ToList();
        var controlTerminatingHandlers = controlHandlers
            .Where(handler => handler.PatternMatches.Contains("returns to caller"))
            .ToList();
        var topInboundControls = controlToSelectors
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key)
            .Take(8)
            .ToList();
        var campaignMessageTargets = campaignVm.BranchTargets
            .Where(target => target.Writes.Any(value => value.Contains("$0D5F") || value.Contains("$0D60") || value.Contains("$0D66") || value.Contains("$0D67")))
            .OrderBy(target => target.PcOffset)
            .ToList();
        var campaignMessagePhaseHandlers = campaignVm.PhaseHandlers
            .Where(handler =>
                handler.Writes.Any(value => value.Contains("$0D") || value.Contains("$7E4800")) ||
                handler.Calls.Any(value => value.Contains("$01:B6") || value.Contains("$01:BF")))
            .OrderBy(handler => handler.PcOffset)
            .ToList();
        var phaseHandlerGroups = campaignVm.PhaseHandlers
            .GroupBy(handler => handler.PointerTableLabel)
            .OrderBy(group => group.Key)
            .ToList();

        var script = new StoryScriptDefinition
        {
            Id = $"{packId}.story.message_flow.main"
        };

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "Original message-flow VM is represented as extracted routing metadata, not decoded runtime scripts."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Control/selector state bytes are {messageFlow.ControlStateByte}/{messageFlow.SelectorByte}; queue base marker is ${messageFlow.QueueBase} at runtime."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Dispatchers: control=0x{Hex6(messageFlow.MessageControlDispatcherPcOffset)}, selector=0x{Hex6(messageFlow.MessageSelectorDispatcherPcOffset)}, queue_helper=0x{Hex6(messageFlow.MessageQueueHelperPcOffset)}."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Message selector table: 64 entries at 0x{Hex6(messageFlow.SelectorToControlStatePcOffset)}."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "IDA lifecycle evidence: 0x018908 is the message-flow front door; its reset path clears $0D5F/$0D60/$0D66/$0D68/$0D69/$0D62/$0D63/$0D6A and seeds $0026=1."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "IDA lifecycle evidence: the active path can seed $0D5F=1/$0D60=1/$0D66=7, or $0D5F=5/$0D60=1 after the queue/input helper succeeds."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "IDA selector dispatcher evidence: 0x01A4EB calls $01:B72B, loads $0D66, then dispatches through the shared $81:BF44 table helper."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "IDA queue evidence: 0x01A48F reads $7E4800+$0D7D, writes non-$FF bytes into $0D66, advances $0D7D, and the sentinel path feeds the $81:B50A selector map."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "IDA context evidence: 0x018AF4 copies compact/menu selection into $0D7C/$0D01, clears $0724/$0733, and seeds $0D75=$90 plus layout state."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Execution phases implied by extracted evidence: control dispatcher -> selector handlers -> next control state."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Selector handling modes: {queueAwareSelectorHandlers.Count} handlers call the queue helper $01:A48F, while {selectorHandlers.Count - queueAwareSelectorHandlers.Count} rely on non-queue paths."
        });

        if (queueAwareMappedSelectors.Count > 0)
        {
            var queueAwareSamples = queueAwareMappedSelectors
                .OrderBy(handler => handler.Index)
                .Take(12)
                .Select(handler => $"s{Hex2(handler.Index)}->c{Hex2(messageFlow.SelectorToControlStates[handler.Index])}");

            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"Queue-aware selectors with static map targets: {string.Join(", ", queueAwareSamples)}"
            });
        }

        if (unmappedSelectorHandlers.Count > 0)
        {
            var unmappedSamples = unmappedSelectorHandlers
                .OrderBy(handler => handler.Index)
                .Take(12)
                .Select(handler => Hex2(handler.Index));

            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"Selectors beyond static map range: {string.Join(", ", unmappedSamples)} (these have no 64-byte table entry)."
            });
        }

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Control-state mutators: {controlMutatorHandlers.Count}. Runtime terminators (handler-pattern 'return'): {controlTerminatingHandlers.Count}."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Top inbound control states from static mapping: {string.Join(", ", topInboundControls.Select(group => $"0x{Hex2(group.Key)}({group.Count()})"))}."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Selector-to-control mapping routes {messageFlow.SelectorToControlStates.Count} entries into {controlToSelectors.Count} unique control states."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Dispatch topology: {controlsWithNoSelectorEntries.Count} control states never receive selector-map entries in the 64-byte table."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Dispatch topology coverage: {controlToSelectors.Count} of {knownControlStates.Count} control handlers are reachable from static selector mapping."
        });

        if (unmappedSelectors.Count > 0)
        {
            var sample = string.Join(
                ", ",
                unmappedSelectors
                    .Take(12)
                    .Select(entry => $"selector {Hex2(entry.selector)} -> state {Hex2(entry.controlState)}"));
            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"Found {unmappedSelectors.Count} selector entries that resolve to control states without direct handler table entries: {sample}{(unmappedSelectors.Count > 12 ? ", ..." : string.Empty)}"
            });
        }

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Control-state handler pointers ({controlHandlers.Count} total):"
        });

        foreach (var handler in controlHandlers)
        {
            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"control state {Hex2(handler.Index)} -> PC 0x{Hex6(handler.PcOffset)} (IDA 0x{Hex6(handler.IdaAddress)}) | {DescribeMessageFlowHandler(handler)}"
            });
        }

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Message selector handler pointers ({selectorHandlers.Count} total):"
        });

        foreach (var handler in selectorHandlers)
        {
            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"selector state {Hex2(handler.Index)} -> PC 0x{Hex6(handler.PcOffset)} (IDA 0x{Hex6(handler.IdaAddress)}) | {DescribeMessageFlowHandler(handler)}"
            });
        }

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "Selector to control-state byte map (full):"
        });

        for (var index = 0; index < messageFlow.SelectorToControlStates.Count; index++)
        {
            var value = messageFlow.SelectorToControlStates[index];
            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"selector 0x{Hex2(index)} -> control state 0x{Hex2(value)}"
            });
        }

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "Control-state reverse map (derived from selector table):"
        });

        foreach (var group in controlToSelectors)
        {
            var selectors = group.Select(entry => Hex2(entry.selector)).ToList();
            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"control state 0x{Hex2(group.Key)} <- selectors {string.Join(", ", selectors)}"
            });
        }

        if (controlsWithNoSelectorEntries.Count > 0)
        {
            var unmappedStateSamples = string.Join(
                ", ",
                controlsWithNoSelectorEntries.Select(state => Hex2(state)).Take(12));

            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"Control states not entered by selector mapping: {unmappedStateSamples}{(controlsWithNoSelectorEntries.Count > 12 ? ", ..." : string.Empty)}"
            });
        }

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "Narrative walkthrough by control state:"
        });

        foreach (var handler in controlHandlers)
        {
            var entrantSelectors = controlToSelectors
                .FirstOrDefault(group => group.Key == handler.Index)?
                .Select(entry => Hex2(entry.selector))
                .ToList()
                ?? new List<string>();

            var selectorContext = entrantSelectors.Count == 0
                ? "no selector entry points to this state"
                : $"entries from selectors {string.Join(", ", entrantSelectors)}";

            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "label",
                Label = $"control_state_{Hex2(handler.Index)}"
            });

            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"Control state 0x{Hex2(handler.Index)} executes handler at 0x{Hex6(handler.PcOffset)}. {selectorContext}."
            });

            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"Role: {InferMessageFlowHandlerRole(handler)}; {DescribeMessageFlowHandler(handler)}"
            });
        }

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "Narrative walkthrough by selector state:"
        });

        var selectorCoverage = selectorHandlers
            .Select(handler => new
            {
                handler.Index,
                handler.PcOffset,
                Reads = handler.Reads.Count + handler.Writes.Count + handler.Calls.Count,
                Handler = handler
            })
            .OrderBy(entry => entry.Index)
            .ToList();

        foreach (var selector in selectorCoverage)
        {
            var mapsToControl = selector.Index < messageFlow.SelectorToControlStates.Count;
            var targetControlState = mapsToControl
                ? messageFlow.SelectorToControlStates[selector.Index]
                : -1;
            var targetState = mapsToControl
                ? Hex2(targetControlState)
                : "??";
            var targetHandler = mapsToControl && controlHandlerByIndex.TryGetValue(targetControlState, out var mappedControlHandler)
                ? mappedControlHandler
                : null;
            var queuePath = selector.Handler.Calls.Contains("$01:A48F")
                ? "queue-aware"
                : "table-driven";
            var routingHint = mapsToControl
                ? $"routes to control candidate 0x{targetState}"
                : "has no 64-entry static route";
            var targetSummary = targetHandler is null
                ? "no decoded control handler"
                : $"control PC 0x{Hex6(targetHandler.PcOffset)}, role {InferMessageFlowHandlerRole(targetHandler)}";

            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "label",
                Label = $"selector_state_{Hex2(selector.Index)}"
            });

            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"Selector state {Hex2(selector.Index)} {routingHint} ({targetSummary}). Mode: {queuePath}. Selector PC 0x{Hex6(selector.PcOffset)}, role {InferMessageFlowHandlerRole(selector.Handler)}, impact: {selector.Reads} observed ops."
            });
        }

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "Campaign/event VM storyline bridge:"
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Campaign VM coverage: {campaignVm.BranchRules.Count} branch rules, {campaignVm.BranchTargets.Count} branch targets, {campaignVm.PhaseHandlers.Count} phase handlers across {campaignVm.KnownPointerTables.Count} pointer tables."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "IDA campaign hub evidence: 0x01D300 tests $01D8=$48, $01A1 negative, and $01A0 cases $05/$09/$0B/$10/$16/$18; case $05 falls into the external message/control producer."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "IDA campaign producer evidence: 0x01D378 writes $0D5F=$03, increments $0D60, writes $0D66=$08, and sets $0D67=$80, so campaign events can enter the reusable message VM directly."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "IDA campaign phase-init evidence: 0x01D6AD seeds $7E4800 with $2122, clears $0D7D/$0D62/$0D67/$0D60, positions the scene from $7E:2AE6/$7E:2AE8, and calls the bank-$81 message helper."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "IDA campaign boundary evidence: 0x01DF7F clears $0D67/$0D7D/$0D7E and clears bit1 in $0170, marking a verified message-queue boundary reset."
        });

        foreach (var rule in campaignVm.BranchRules.OrderBy(rule => rule.SourcePcOffset))
        {
            var match = rule.MatchValue.HasValue
                ? $" match 0x{Hex2(rule.MatchValue.Value)}"
                : string.Empty;

            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"Campaign branch 0x{Hex6(rule.SourcePcOffset)}: {rule.Condition}{match} -> 0x{Hex6(rule.TargetPcOffset)}. {rule.Mechanic}"
            });
        }

        foreach (var target in campaignVm.BranchTargets.OrderBy(target => target.PcOffset))
        {
            var facts = new List<string>();
            if (target.Reads.Count > 0)
            {
                facts.Add($"reads {SummarizeFactList(target.Reads)}");
            }

            if (target.Writes.Count > 0)
            {
                facts.Add($"writes {SummarizeFactList(target.Writes)}");
            }

            if (target.Calls.Count > 0)
            {
                facts.Add($"calls {SummarizeFactList(target.Calls)}");
            }

            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"Campaign target 0x{Hex6(target.PcOffset)} ({target.SourceCondition}): {target.Summary}{(facts.Count > 0 ? $" [{string.Join("; ", facts)}]" : string.Empty)}"
            });
        }

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = $"Message-producing campaign targets: {campaignMessageTargets.Count}; message-boundary or message-helper phase handlers: {campaignMessagePhaseHandlers.Count}."
        });

        foreach (var handler in campaignMessagePhaseHandlers.Take(16))
        {
            var indexes = handler.TableIndexes.Count == 0
                ? "n/a"
                : string.Join(", ", handler.TableIndexes.Select(index => index.ToString("D2")));
            var facts = new List<string>();
            if (handler.Writes.Count > 0)
            {
                facts.Add($"writes {SummarizeFactList(handler.Writes)}");
            }

            if (handler.Calls.Count > 0)
            {
                facts.Add($"calls {SummarizeFactList(handler.Calls)}");
            }

            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"Message-touching phase handler 0x{Hex6(handler.PcOffset)} indexes {indexes}: {handler.Summary}{(facts.Count > 0 ? $" [{string.Join("; ", facts)}]" : string.Empty)}"
            });
        }

        foreach (var group in phaseHandlerGroups)
        {
            var first = group
                .OrderBy(handler => handler.TableIndexes.DefaultIfEmpty(0).Min())
                .ThenBy(handler => handler.PcOffset)
                .First();
            script.Instructions.Add(new StoryInstructionDefinition
            {
                Op = "say",
                Text = $"Campaign phase table '{group.Key}' has {group.Count()} decoded handler landmark(s); first decoded handler at 0x{Hex6(first.PcOffset)} for state {first.StateByte}."
            });
        }

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "say",
            Text = "Decode remains partial: runtime message script bytecode, full per-selector handler logic, and authored scene text are not emitted in this asset-free extraction."
        });

        script.Instructions.Add(new StoryInstructionDefinition
        {
            Op = "end"
        });

        story.Scripts.Add(script);
        return story;
    }

    private static string InferMessageFlowHandlerRole(OriginalVmHandlerPointerReport handler)
    {
        if (handler.PatternMatches.Count == 0 && handler.Calls.Count == 0)
        {
            return "opaque stub";
        }

        var writesMessageControl = handler.Writes.Any(value => value.Contains("$0D5F"));
        var readsMessageControl = handler.Reads.Any(value => value.Contains("$0D5F"));
        var writesMessageSelector = handler.Writes.Any(value => value.Contains("$0D66"));
        var readsMessageSelector = handler.Reads.Any(value => value.Contains("$0D66"));
        var managesQueue = handler.Reads.Any(value => value.Contains("$0D7D") || value.Contains("$0D7E") || value.Contains("$0D67") || value.Contains("$7E:4800"))
            || handler.Writes.Any(value => value.Contains("$0D7D") || value.Contains("$0D7E") || value.Contains("$0D67") || value.Contains("$7E:4800"))
            || handler.Calls.Any(value => value.Contains("$01:70BE") || value.Contains("$01:B61E") || value.Contains("$01:B67A") || value.Contains("$01:BB89") || value.Contains("$04:B685"));
        var updatesProgress = handler.Writes.Any(value => value.Contains("progress"))
            || handler.Reads.Any(value => value.Contains("$0D60"))
            || handler.Writes.Any(value => value.Contains("$0D60"));
        var updatesSubstate = handler.Writes.Any(value => value.Contains("substate")) || handler.Reads.Any(value => value.Contains("substate"));
        var returns = handler.PatternMatches.Any(pattern => pattern.Contains("returns"));

        if (returns)
        {
            return writesMessageSelector || readsMessageSelector ? "selector/control handoff terminator" : "runtime terminator";
        }

        if (managesQueue)
        {
            return "queue-aware state machine handler";
        }

        if (writesMessageSelector || readsMessageSelector)
        {
            return writesMessageControl || readsMessageControl
                ? "control/selector bridge"
                : "selector state router";
        }

        if (writesMessageControl || readsMessageControl)
        {
            return "control-state mutator";
        }

        if (updatesProgress || updatesSubstate)
        {
            return "control progress handler";
        }

        if (handler.Calls.Count > 0)
        {
            return "helper relay";
        }

        return "unclassified bytecode fragment";
    }

    private static string DescribeMessageFlowHandler(OriginalVmHandlerPointerReport handler)
    {
        if (handler.ScanLength <= 0 || string.IsNullOrWhiteSpace(handler.PreviewHex))
        {
            return "no decoded body available";
        }

        var fragments = new List<string>();

        if (handler.PatternMatches.Count > 0)
        {
            fragments.Add($"patterns: {string.Join(", ", handler.PatternMatches)}");
        }

        if (handler.Reads.Count > 0)
        {
            fragments.Add($"reads {SummarizeFactList(handler.Reads)}");
        }

        if (handler.Writes.Count > 0)
        {
            fragments.Add($"writes {SummarizeFactList(handler.Writes)}");
        }

        if (handler.Calls.Count > 0)
        {
            fragments.Add($"calls {SummarizeFactList(handler.Calls)}");
        }

        fragments.Add($"preview({ShortenHex(handler.PreviewHex, 16)})");

        return $"[{string.Join("; ", fragments)}]";
    }

    private static string ShortenHex(string? hex, int byteLimit)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return "n/a";
        }

        var bytes = hex.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (bytes.Length <= byteLimit)
        {
            return string.Join(" ", bytes);
        }

        return string.Join(" ", bytes.Take(byteLimit)) + " ...";
    }

    private static string SummarizeFactList(IReadOnlyList<string> values, int max = 6)
    {
        if (values.Count <= max)
        {
            return string.Join(", ", values);
        }

        var visible = string.Join(", ", values.Take(max));
        return $"{visible}, +{values.Count - max} more";
    }

    private static CampaignScriptDefinition CreateEconomyScript(OriginalEconomyReport economy, string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.mechanics.economy"
        };

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = $"{packId}.step.mechanics.economy.meta",
            Kind = "custom",
            Text = "Economy flow fields and implementation landmarks parsed from the ROM.",
            Tags = { "original.economy" }
        });

        foreach (var field in economy.Fields)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = $"{packId}.step.mechanics.economy.field.{NormalizeTagSuffix(field.Field, 24)}",
                Kind = "custom",
                Text = $"{field.Field}: {field.Meaning}",
                Tags =
                {
                    "original.economy_field",
                    $"original.field.{NormalizeTagSuffix(field.Field, 20)}",
                    $"original.meaning.{NormalizeTagSuffix(field.Meaning, 32)}"
                }
            });
        }

        foreach (var site in economy.Sites)
        {
            script.Steps.Add(CreateSiteStep($"{packId}.step.mechanics.economy.site", site));
        }

        foreach (var rule in economy.ImplementationRules)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = $"{packId}.step.mechanics.economy.rule.{NormalizeTagSuffix(rule, 36)}",
                Kind = "custom",
                Text = $"Economy implementation rule: {rule}",
                Tags =
                {
                    "original.economy_rule",
                    $"original.rule.{NormalizeTagSuffix(rule, 64)}"
                }
            });
        }

        return script;
    }

    private static CampaignScriptDefinition CreateBattleEventTokenScript(
        OriginalBattleEventTokenReport report,
        string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.mechanics.battle_event_tokens"
        };

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = $"{packId}.step.mechanics.battle_event_tokens.meta",
            Kind = "custom",
            Text = "Battle event-token fields and token-role semantics.",
            Tags = { "original.battle_event_token_mechanics" }
        });

        foreach (var field in report.RuntimeFields)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = $"{packId}.step.mechanics.battle_event_tokens.runtime_field.{NormalizeTagSuffix(field.Field, 24)}",
                Kind = "custom",
                Text = $"{field.Field}: {field.Meaning}",
                Tags =
                {
                    "original.runtime_field",
                    $"original.field.{NormalizeTagSuffix(field.Field, 20)}",
                    $"original.meaning.{NormalizeTagSuffix(field.Meaning, 32)}"
                }
            });
        }

        foreach (var role in report.TokenRoles)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = $"{packId}.step.mechanics.battle_event_tokens.role.{NormalizeTagSuffix(role.Token, 12)}",
                Kind = "custom",
                Text = $"Token {role.Token} is used as {role.Meaning}",
                Tags =
                {
                    "original.token_role",
                    $"original.token.{NormalizeTagSuffix(role.Token, 8)}",
                    $"original.meaning.{NormalizeTagSuffix(role.Meaning, 32)}"
                }
            });
        }

        foreach (var site in report.Sites)
        {
            script.Steps.Add(CreateSiteStep($"{packId}.step.mechanics.battle_event_tokens.site", site));
        }

        foreach (var pattern in report.PatternMatches)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = $"{packId}.step.mechanics.battle_event_tokens.pattern.{NormalizeTagSuffix(pattern.Label, 24)}",
                Kind = "custom",
                Text = $"{pattern.Label} ({pattern.Count}) matches",
                Tags =
                {
                    "original.pattern_match",
                    $"original.pattern.{NormalizeTagSuffix(pattern.Label, 20)}",
                    $"original.matches.{pattern.Count:D2}"
                }
            });
        }

        return script;
    }

    private static CampaignScriptDefinition CreateScriptedActorInjectionScript(
        OriginalScriptedActorInjectionReport report,
        string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.mechanics.scripted_actor_injection"
        };

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = $"{packId}.step.mechanics.scripted_actor_injection.meta",
            Kind = "custom",
            Text = "Scripted actor-injection fields and role map extracted from campaign/battle dispatch flow.",
            Tags = { "original.scripted_actor_injection_mechanics" }
        });

        foreach (var field in report.Fields)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = $"{packId}.step.mechanics.scripted_actor_injection.field.{NormalizeTagSuffix(field.Field, 24)}",
                Kind = "custom",
                Text = $"{field.Field}: {field.Meaning}",
                Tags =
                {
                    "original.injection_field",
                    $"original.field.{NormalizeTagSuffix(field.Field, 20)}",
                    $"original.meaning.{NormalizeTagSuffix(field.Meaning, 32)}"
                }
            });
        }

        foreach (var role in report.ActorRoles)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = $"{packId}.step.mechanics.scripted_actor_injection.actor.{NormalizeTagSuffix(role.ActorId, 12)}",
                Kind = "custom",
                Text = $"{role.ActorId} role: {role.Role}",
                Tags =
                {
                    "original.actor_role",
                    $"original.actor.{NormalizeTagSuffix(role.ActorId, 12)}",
                    $"original.role.{NormalizeTagSuffix(role.Role, 24)}"
                }
            });
        }

        foreach (var site in report.Sites)
        {
            script.Steps.Add(CreateSiteStep($"{packId}.step.mechanics.scripted_actor_injection.site", site));
        }

        foreach (var pattern in report.PatternMatches)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = $"{packId}.step.mechanics.scripted_actor_injection.pattern.{NormalizeTagSuffix(pattern.Label, 24)}",
                Kind = "custom",
                Text = $"{pattern.Label} ({pattern.Count}) matches",
                Tags =
                {
                    "original.pattern_match",
                    $"original.pattern.{NormalizeTagSuffix(pattern.Label, 20)}",
                    $"original.matches.{pattern.Count:D2}"
                }
            });
        }

        return script;
    }

    private static CampaignScriptDefinition CreateCampaignVmSignatureScript(OriginalCampaignVmReport report, string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.vm.signatures"
        };

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = $"{packId}.step.vm.signatures.meta",
            Kind = "custom",
            Text = "Campaign VM dispatch/signature metadata derived from verified structural offsets.",
            Tags =
            {
                "original.campaign_vm_signatures",
                $"original.message_control_dispatch.{report.MessageControlDispatcherSignatures.Count:D2}",
                $"original.message_selector_dispatch.{report.MessageSelectorHandlerDispatcherSignatures.Count:D2}",
                $"original.phase_dispatchers.{report.PhaseDispatcherSignatures.Count:D2}",
                $"original.subphase_dispatchers.{report.SubphaseDispatcherSignatures.Count:D2}",
                $"original.message_producer.{report.MessageProducerSignatures.Count:D2}"
            }
        });

        void AddOffsetSteps(string idPrefix, string tag, IReadOnlyList<OriginalRomOffsetReport> offsets)
        {
            for (var index = 0; index < offsets.Count; index++)
            {
                var offset = offsets[index];
                script.Steps.Add(new CampaignStepDefinition
                {
                    Id = $"{packId}.step.vm.{idPrefix}.{index:D2}",
                    Kind = "custom",
                    Text = $"{tag}: PC {Hex6(offset.PcOffset)} (IDA {Hex6(offset.IdaAddress)}).",
                    Tags = { "original.offset", tag.Replace(' ', '_'), $"original.pc.{Hex6(offset.PcOffset)}", $"original.ida.{Hex6(offset.IdaAddress)}" }
                });
            }
        }

        AddOffsetSteps("message_control_dispatch", "message control dispatcher", report.MessageControlDispatcherSignatures);
        AddOffsetSteps("message_selector_dispatch", "message selector dispatcher", report.MessageSelectorHandlerDispatcherSignatures);
        AddOffsetSteps("phase_dispatch", "phase dispatcher", report.PhaseDispatcherSignatures);
        AddOffsetSteps("subphase_dispatch", "subphase dispatcher", report.SubphaseDispatcherSignatures);
        AddOffsetSteps("message_producer", "message producer", report.MessageProducerSignatures);
        AddOffsetSteps("message_queue_reset", "message queue boundary reset", report.MessageQueueBoundaryResetSignatures);

        foreach (var pattern in report.StateAccessPatterns)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = $"{packId}.step.vm.state_pattern.{NormalizeTagSuffix(pattern.Label, 24)}",
                Kind = "custom",
                Text = $"{pattern.Label} at {pattern.Count} offsets.",
                Tags =
                {
                    "original.state_access_pattern",
                    $"original.pattern.{NormalizeTagSuffix(pattern.Label, 20)}",
                    $"original.matches.{pattern.Count:D2}"
                }
            });
        }

        return script;
    }

    private static CampaignStepDefinition CreateSiteStep(string prefix, OriginalMechanicSiteReport site)
    {
        var id = BuildStepId(prefix, $"label.{site.Label}.{Hex6(site.PcOffset)}");
        var step = new CampaignStepDefinition
        {
            Id = id,
            Kind = "custom",
            Text = $"{site.Label} ({site.Kind}): {site.Mechanic}",
            Tags =
            {
                "original.mechanic_site",
                $"original.site.{NormalizeTagSuffix(site.Label, 24)}",
                $"original.pc.{Hex6(site.PcOffset)}",
                $"original.ida.{Hex6(site.IdaAddress)}",
                $"original.kind.{NormalizeTagSuffix(site.Kind, 20)}",
                $"original.signature.{site.SignatureLength}",
                $"original.remake_rule.{NormalizeTagSuffix(site.RemakeRule, 30)}"
            }
        };

        foreach (var field in site.Fields)
        {
            step.Tags.Add($"original.field.{NormalizeTagSuffix(field, 20)}");
        }

        if (site.Verified)
        {
            step.Tags.Add("original.verified");
        }

        return step;
    }

    private static CampaignScriptDefinition CreateActionMetadataScript(
        OriginalActionMetadataReport report,
        string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.mechanics.action_metadata"
        };

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = BuildStepId($"{packId}.step.mechanics.action_metadata", "meta"),
            Kind = "custom",
            Text = "Action metadata table extracted from ROM action bank.",
            Tags = { "original.action_metadata" }
        });

        foreach (var action in report.Actions.OrderBy(action => action.Index))
        {
            var step = new CampaignStepDefinition
            {
                Id = BuildStepId(
                    $"{packId}.step.mechanics.action_metadata",
                    $"{Hex2(action.Index)}"),
                Kind = "custom",
                Text = $"Action {Hex2(action.Index)} ki={action.KiCost} visual={action.VisualIdRaw} flags=0x{action.PropertyFlagsRaw:x2}",
                Tags =
                {
                    "original.action_metadata_entry",
                    $"original.action.{Hex2(action.Index)}",
                    $"original.action_ki.{action.KiCost:D3}",
                    $"original.visual.{action.VisualIdRaw:x2}"
                }
            };

            if (action.UsedByPlayerBattlers)
            {
                step.Tags.Add("original.used_by_player");
            }

            if (action.UsedByEnemyBattlers)
            {
                step.Tags.Add("original.used_by_enemy");
            }

            if (action.VisualId.HasValue)
            {
                step.Tags.Add($"original.visual_id.{action.VisualId.Value:x2}");
            }

            foreach (var bit in action.PropertyFlagBits)
            {
                step.Tags.Add($"original.property_flag.{bit:D2}");
            }

            foreach (var actorIndex in action.UsedByBattlerIndexes)
            {
                step.Tags.Add($"original.used_by_battler.{actorIndex:D2}");
            }

            script.Steps.Add(step);
        }

        foreach (var rule in report.ImplementationRules)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = BuildStepId($"{packId}.step.mechanics.action_metadata.rule", rule),
                Kind = "custom",
                Text = $"Implementation rule: {rule}",
                Tags = { "original.implementation_rule", $"original.rule.{NormalizeTagSuffix(rule, 48)}" }
            });
        }

        foreach (var site in report.Sites.OrderBy(site => site.PcOffset))
        {
            script.Steps.Add(CreateSiteStep($"{packId}.step.mechanics.action_metadata.site", site));
        }

        return script;
    }

    private static CampaignScriptDefinition CreateActionEffectBridgeScript(
        OriginalActionEffectBridgeReport report,
        string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.mechanics.action_effect_bridge"
        };

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = BuildStepId($"{packId}.step.mechanics.action_effect_bridge", "meta"),
            Kind = "custom",
            Text = "Action-to-effect bridge table extracted from ROM.",
            Tags = { "original.action_effect_bridge" }
        });

        foreach (var action in report.Actions.OrderBy(action => action.ActionIndex))
        {
            var bridgeStepId = BuildStepId(
                $"{packId}.step.mechanics.action_effect_bridge.action",
                $"{action.ActionIndex:D2}");
            var parts = new List<string>
            {
                $"kind={action.BridgeKind}"
            };

            if (!string.IsNullOrWhiteSpace(action.Condition))
            {
                parts.Add($"condition={action.Condition}");
            }

            if (action.PrimaryEffectId.HasValue)
            {
                parts.Add($"primary=original.effect.{Hex2(action.PrimaryEffectId.Value)}");
            }

            if (action.AlternateEffectIds.Count > 0)
            {
                parts.Add($"alternate_count={action.AlternateEffectIds.Count}");
            }

            var bridgeStep = new CampaignStepDefinition
            {
                Id = bridgeStepId,
                Kind = "custom",
                Text = $"Action {Hex2(action.ActionIndex)} bridge: {string.Join(", ", parts)}",
                Tags =
                {
                    "original.action_effect_bridge_entry",
                    $"original.action.{Hex2(action.ActionIndex)}",
                    $"original.bridge_kind.{NormalizeTagSuffix(action.BridgeKind, 24)}"
                }
            };

            if (!string.IsNullOrWhiteSpace(action.Condition))
            {
                bridgeStep.Tags.Add($"original.bridge_condition.{NormalizeTagSuffix(action.Condition, 48)}");
            }

            if (action.PrimaryEffectId.HasValue)
            {
                bridgeStep.Tags.Add($"original.primary_effect.{Hex2(action.PrimaryEffectId.Value)}");
            }

            for (var alternateIndex = 0; alternateIndex < action.AlternateEffectIds.Count; alternateIndex++)
            {
                var alternateId = action.AlternateEffectIds[alternateIndex];
                bridgeStep.Tags.Add($"original.alternate_effect.{alternateIndex:D1}.original.effect.{Hex2(alternateId)}");
            }

            script.Steps.Add(bridgeStep);
        }

        foreach (var classification in report.Classifications.OrderBy(classification => classification.EffectId))
        {
            var classificationStep = new CampaignStepDefinition
            {
                Id = BuildStepId(
                    $"{packId}.step.mechanics.action_effect_bridge.classification",
                    $"{classification.EffectId:D2}"),
                Kind = "custom",
                Text = $"Effect {Hex2(classification.EffectId)} classified as {classification.ContentKind} from {classification.Mechanic}.",
                Tags =
                {
                    "original.effect_classification",
                    $"original.effect.{Hex2(classification.EffectId)}",
                    $"original.content_kind.{NormalizeTagSuffix(classification.ContentKind, 24)}",
                    $"original.pc.{Hex6(classification.EvidencePcOffset)}",
                    $"original.ida.{Hex6(classification.EvidenceIdaAddress)}"
                }
            };

            if (!string.IsNullOrWhiteSpace(classification.Label))
            {
                classificationStep.Tags.Add($"original.label.{NormalizeTagSuffix(classification.Label, 48)}");
            }

            foreach (var tag in classification.Tags)
            {
                classificationStep.Tags.Add(tag);
            }

            script.Steps.Add(classificationStep);
        }

        foreach (var site in report.Sites.OrderBy(site => site.PcOffset))
        {
            script.Steps.Add(CreateSiteStep($"{packId}.step.mechanics.action_effect_bridge.site", site));
        }

        foreach (var rule in report.ImplementationRules)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = BuildStepId($"{packId}.step.mechanics.action_effect_bridge.rule", rule),
                Kind = "custom",
                Text = $"Implementation rule: {rule}",
                Tags = { "original.implementation_rule", $"original.rule.{NormalizeTagSuffix(rule, 48)}" }
            });
        }

        return script;
    }

    private static CampaignScriptDefinition CreateCardSetupScript(OriginalCardSetupReport report, string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.mechanics.card_setup"
        };

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = BuildStepId($"{packId}.step.mechanics.card_setup", "meta"),
            Kind = "custom",
            Text = "Card setup tables and actor policy data extracted from ROM.",
            Tags = { "original.card_setup" }
        });

        foreach (var profile in report.ValueProfiles.OrderBy(profile => profile.Index))
        {
            var profileStep = new CampaignStepDefinition
            {
                Id = BuildStepId($"{packId}.step.mechanics.card_setup.profile", $"{profile.Index:D2}"),
                Kind = "custom",
                Text = $"Card profile {profile.Index} at {Hex6(profile.PcOffset)} ({profile.Entries.Count} entries).",
                Tags =
                {
                    "original.card_profile",
                    $"original.profile.{profile.Index:D2}",
                    $"original.pc.{Hex6(profile.PcOffset)}",
                    $"original.ida.{Hex6(profile.IdaAddress)}",
                    $"original.entries.{profile.Entries.Count:D2}"
                }
            };

            for (var entryIndex = 0; entryIndex < profile.Entries.Count; entryIndex++)
            {
                profileStep.Tags.Add($"original.profile_entry.{entryIndex:D2}.v{profile.Entries[entryIndex]:D2}");
            }

            script.Steps.Add(profileStep);
        }

        var styleStep = new CampaignStepDefinition
        {
            Id = BuildStepId($"{packId}.step.mechanics.card_setup", "style_table"),
            Kind = "custom",
            Text = $"Card style table at {Hex6(report.StyleTable.PcOffset)} ({report.StyleTable.Entries.Count} entries).",
            Tags =
            {
                "original.card_style_table",
                $"original.pc.{Hex6(report.StyleTable.PcOffset)}",
                $"original.ida.{Hex6(report.StyleTable.IdaAddress)}",
                $"original.entries.{report.StyleTable.Entries.Count:D2}"
            }
        };

        for (var entryIndex = 0; entryIndex < report.StyleTable.Entries.Count; entryIndex++)
        {
            styleStep.Tags.Add($"original.style_entry.{entryIndex:D2}.v{report.StyleTable.Entries[entryIndex]:X2}");
        }

        script.Steps.Add(styleStep);

        foreach (var policy in report.ActorPolicies.OrderBy(policy => policy.ActorIndex))
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = BuildStepId($"{packId}.step.mechanics.card_setup.actor_policy", $"{policy.ActorIndex:D2}"),
                Kind = "custom",
                Text = $"Actor {policy.ActorIndex} mode policy: {policy.ModePolicy} seed {policy.ModeSeed}.",
                Tags =
                {
                    "original.card_setup_actor_policy",
                    $"original.actor.{policy.ActorIndex:D2}",
                    $"original.pc.{Hex6(policy.PcOffset)}",
                    $"original.ida.{Hex6(policy.IdaAddress)}",
                    $"original.mode_seed.{policy.ModeSeed:X2}",
                    $"original.default_mode.{policy.DefaultMode:X2}"
                }
            });
        }

        foreach (var rule in report.ImplementationRules)
        {
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = BuildStepId($"{packId}.step.mechanics.card_setup.rule", rule),
                Kind = "custom",
                Text = $"Implementation rule: {rule}",
                Tags = { "original.implementation_rule", $"original.rule.{NormalizeTagSuffix(rule, 48)}" }
            });
        }

        foreach (var site in report.Sites.OrderBy(site => site.PcOffset))
        {
            script.Steps.Add(CreateSiteStep($"{packId}.step.mechanics.card_setup.site", site));
        }

        return script;
    }

    private static CampaignScriptDefinition CreateLevelCurveScript(
        IReadOnlyList<OriginalLevelCurveRecord> levelCurves,
        string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.mechanics.level_curves"
        };

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = BuildStepId($"{packId}.step.mechanics.level_curves", "meta"),
            Kind = "custom",
            Text = "Character level curve points extracted from ROM.",
            Tags = { "original.level_curves" }
        });

        foreach (var curve in levelCurves.OrderBy(curve => curve.Index))
        {
            var curveStep = new CampaignStepDefinition
            {
                Id = BuildStepId($"{packId}.step.mechanics.level_curves", $"curve_{curve.Index:D2}"),
                Kind = "custom",
                Text = $"Level curve for {curve.Id} at {Hex6(curve.PcOffset)} ({curve.CountByte} bytes).",
                Tags =
                {
                    "original.level_curve",
                    $"original.curve.{curve.Index:D2}",
                    $"original.level_curve_id.{NormalizeTagSuffix(curve.Id, 24)}",
                    $"original.pc.{Hex6(curve.PcOffset)}",
                    $"original.ida.{Hex6(curve.IdaAddress)}"
                }
            };

            script.Steps.Add(curveStep);

            for (var levelIndex = 0; levelIndex < curve.Levels.Count; levelIndex++)
            {
                var entry = curve.Levels[levelIndex];
                script.Steps.Add(new CampaignStepDefinition
                {
                    Id = BuildStepId(
                        $"{packId}.step.mechanics.level_curves.point",
                        $"{curve.Index:D2}.{entry.Level:D3}"),
                    Kind = "custom",
                    Text = $"Level {entry.Level}: hp={entry.Health} ki={entry.Ki} bp={entry.BattlePower} exp={entry.Experience} rage={entry.Rage}",
                    Tags =
                    {
                        "original.level_curve_point",
                        $"original.curve.{curve.Index:D2}",
                        $"original.level.{entry.Level}",
                        $"original.exp.{entry.Experience}",
                        $"original.bp.{entry.BattlePower}"
                    }
                });
            }
        }

        return script;
    }

    private static CampaignScriptDefinition CreateSupportScriptSummaryScript(
        OriginalSupportScriptReport report,
        string packId)
    {
        var script = new CampaignScriptDefinition
        {
            Id = $"{packId}.script.mechanics.support_scripts"
        };

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = BuildStepId($"{packId}.step.mechanics.support_scripts", "meta"),
            Kind = "custom",
            Text = "Item-support script handler and dispatcher metadata.",
            Tags = { "original.support_scripts" }
        });

        script.Steps.Add(new CampaignStepDefinition
        {
            Id = BuildStepId($"{packId}.step.mechanics.support_scripts", "signatures"),
            Kind = "custom",
            Text = $"Support dispatcher signatures: {report.DispatchSignatureCount}",
            Tags =
            {
                "original.support_signature",
                $"original.dispatch_signatures.{report.DispatchSignatureCount:D2}",
                $"original.inline_calls.{report.InlineDispatcherCallPcOffsets.Count:D2}",
                $"original.state_increments.{report.StateIncrementPcOffsets.Count:D2}",
                $"original.puar_calls.{report.PuarEventFlagBit3PcOffsets.Count:D2}",
                $"original.kaio_calls.{report.KaioEventFlagBit5PcOffsets.Count:D2}"
            }
        });

        for (var index = 0; index < report.DispatchSignaturePcOffsets.Count; index++)
        {
            var pcOffset = report.DispatchSignaturePcOffsets[index];
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = BuildStepId($"{packId}.step.mechanics.support_scripts.signature", $"{index:D2}"),
                Kind = "custom",
                Text = $"Dispatcher signature {index}: PC {Hex6(pcOffset)}",
                Tags = { "original.support_dispatch_signature", $"original.pc.{Hex6(pcOffset)}", $"original.signature_index.{index:D2}" }
            });
        }

        for (var index = 0; index < report.ItemScripts.Count; index++)
        {
            var itemScript = report.ItemScripts[index];
            script.Steps.Add(new CampaignStepDefinition
            {
                Id = BuildStepId(
                    $"{packId}.step.mechanics.support_scripts.item_script",
                    $"{itemScript.Pointer:x4}.{index:D2}"),
                Kind = "custom",
                Text = $"Item support script pointer {Hex4(itemScript.Pointer)} (state_count={itemScript.StateHandlers.Count}).",
                Tags =
                {
                    "original.item_support_script",
                    $"original.pointer.{Hex4(itemScript.Pointer)}",
                    $"original.pc.{Hex6(itemScript.PcOffset)}",
                    $"original.ida.{Hex6(itemScript.IdaAddress)}",
                    $"original.handler_count.{itemScript.StateHandlers.Count:D2}"
                }
            });
        }

        return script;
    }

    private static string BuildStepId(string prefix, string suffix)
    {
        if (prefix.Length > 91)
        {
            prefix = NormalizeTagSuffix(prefix, 70);
        }

        var maxSuffixLength = Math.Max(4, 96 - (prefix.Length + 1));
        var compactSuffix = NormalizeTagSuffix(suffix, maxSuffixLength);
        var id = $"{prefix}.{compactSuffix}";
        if (id.Length <= 96 && compactSuffix.Length <= maxSuffixLength)
        {
            return id;
        }

        return $"{prefix}.{NormalizeTagSuffix(compactSuffix, 4)}";
    }

    private static void AddFactTags(List<string> tags, string prefix, IEnumerable<string> facts)
    {
        foreach (var fact in facts)
        {
            AddFactTag(tags, prefix, fact);
        }
    }

    private static void AddFactTag(List<string> tags, string prefix, string fact)
    {
        if (string.IsNullOrWhiteSpace(fact))
        {
            return;
        }

        var tag = $"{prefix}.{NormalizeTagSuffix(fact, 96 - prefix.Length - 1)}";
        if (!tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
        {
            tags.Add(tag);
        }
    }

    private static string NormalizeTagSuffix(string value, int maxLength)
    {
        var builder = new StringBuilder();
        var lastWasSeparator = false;

        foreach (var raw in value)
        {
            var ch = char.ToLowerInvariant(raw);
            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                builder.Append(ch);
                lastWasSeparator = false;
                continue;
            }

            if (!lastWasSeparator && builder.Length > 0)
            {
                builder.Append('.');
                lastWasSeparator = true;
            }
        }

        while (builder.Length > 0 && builder[^1] == '.')
        {
            builder.Length--;
        }

        if (builder.Length == 0)
        {
            builder.Append("unknown");
        }

        if (builder.Length > maxLength)
        {
            builder.Length = maxLength;
            while (builder.Length > 0 && builder[^1] == '.')
            {
                builder.Length--;
            }
        }

        return builder.ToString();
    }

    private static MapDefinition CreateMap(OriginalMapEncounterTable table, int encounterGroupCount)
    {
        var map = new MapDefinition
        {
            Id = MapId(table.Index),
            Name = $"Map Encounter Grid {table.Index:D2}",
            StartNodeRef = MapNodeId(0, 0),
            Tags = { $"original.map_table.{table.Index:D2}" }
        };

        for (var y = 0; y < 8; y++)
        {
            for (var x = 0; x < 8; x++)
            {
                var cell = y * 8 + x;
                var groupIndex = table.GroupIndexes[cell];
                map.Nodes.Add(new MapNodeDefinition
                {
                    Id = MapNodeId(x, y),
                    Name = $"Cell {x},{y}",
                    Kind = groupIndex >= 0 && groupIndex < encounterGroupCount ? "battle" : "story",
                    X = x,
                    Y = y,
                    EncounterRef = groupIndex >= 0 && groupIndex < encounterGroupCount ? EncounterId(groupIndex) : "",
                    Tags = { $"original.group.{groupIndex:D3}" }
                });

                if (x < 7)
                {
                    map.Routes.Add(new MapRouteDefinition
                    {
                        FromNodeRef = MapNodeId(x, y),
                        ToNodeRef = MapNodeId(x + 1, y),
                        Label = "east"
                    });
                }

                if (y < 7)
                {
                    map.Routes.Add(new MapRouteDefinition
                    {
                        FromNodeRef = MapNodeId(x, y),
                        ToNodeRef = MapNodeId(x, y + 1),
                        Label = "south"
                    });
                }
            }
        }

        return map;
    }

    private static IEnumerable<OriginalItemRecord> ReadItems(RomReader reader)
    {
        for (var index = 0; index < ItemCount; index++)
        {
            var price = reader.ReadByte(ItemPriceOffset + index);
            var flags = reader.ReadByte(ItemFlagsOffset + index);
            var pointer = reader.ReadUInt16(ItemUseScriptPointerOffset + index * 2);
            var scriptPc = LoRomPointerToPc(ItemScriptBankIndex, pointer);

            yield return new OriginalItemRecord
            {
                Index = index,
                Price = price == 0xFF ? 0 : price,
                PriceRaw = price,
                IsPriceless = price == 0xFF,
                FlagsRaw = flags,
                UsableInBattle = (flags & 0x80) != 0,
                UsableOnField = (flags & 0x40) != 0,
                UsableByEvent = (flags & 0x20) != 0,
                DisplayCardsWindow = (flags & 0x10) != 0,
                DisplayAlliesWindow = (flags & 0x08) != 0,
                UnknownFlag = (flags & 0x04) != 0,
                CheckHpKiIsNotMax = (flags & 0x02) != 0,
                NeverUsable = (flags & 0x01) != 0,
                UseScriptPointer = pointer,
                UseScriptPcOffset = scriptPc,
                UseScriptIdaAddress = LoRomPcToIda(scriptPc)
            };
        }
    }

    private static IEnumerable<OriginalShopInventoryRecord> ReadShopInventories(RomReader reader)
    {
        for (var index = 0; index < ShopInventoryCount; index++)
        {
            var selectorKey = reader.ReadByte(ShopSelectorKeyOffset + index);
            var pointer = reader.ReadUInt16(ShopInventoryPointerOffset + index * 2);
            var pcOffset = LoRomPointerToPc(ShopInventoryBankIndex, pointer);
            var record = new OriginalShopInventoryRecord
            {
                Index = index,
                SelectorKey = selectorKey,
                Pointer = pointer,
                PcOffset = pcOffset,
                IdaAddress = LoRomPcToIda(pcOffset)
            };

            for (var slot = 0; slot < MaxShopInventoryLength; slot++)
            {
                var itemIndex = reader.ReadByte(pcOffset + slot);
                if (itemIndex == 0xFF)
                {
                    record.Terminated = true;
                    break;
                }

                var validItem = itemIndex >= 0 && itemIndex < ItemCount;
                var priceRaw = validItem ? reader.ReadByte(ItemPriceOffset + itemIndex) : 0xFF;
                var flagsRaw = validItem ? reader.ReadByte(ItemFlagsOffset + itemIndex) : 0;
                record.Entries.Add(new OriginalShopInventoryEntry
                {
                    Slot = slot,
                    ItemIndex = itemIndex,
                    Price = priceRaw == 0xFF ? 0 : priceRaw,
                    PriceRaw = priceRaw,
                    IsPriceless = priceRaw == 0xFF,
                    FlagsRaw = flagsRaw,
                    ValidItem = validItem
                });
            }

            yield return record;
        }
    }

    private static OriginalActionMetadataReport ReadActionMetadata(
        RomReader reader,
        IReadOnlyList<OriginalBattlerRecord> battlers)
    {
        var usedByAction = Enumerable
            .Range(0, ActionMetadataCount)
            .ToDictionary(index => index, _ => new List<int>());

        foreach (var battler in battlers)
        {
            foreach (var skillId in battler.SkillIds
                .Where(skillId => skillId >= 0 && skillId < ActionMetadataCount)
                .Distinct())
            {
                usedByAction[skillId].Add(battler.Index);
            }
        }

        var report = new OriginalActionMetadataReport
        {
            Note = "Asset-safe raw action metadata. Names, animation bytecode, and raw visual scripts are not emitted.",
            Sites = ReadMechanicSites(reader, ActionMetadataSiteDefinitions),
            ImplementationRules =
            {
                "Use actions.kiCosts as the affordability gate for raw action ids.",
                "Use battler counted action lists as generated card action refs when creating a one-card-per-battler content pack.",
                "Treat actions.visualIds and actions.propertyFlags as renderer/mechanic metadata until individual ids or flags are mapped by higher-level remake code."
            }
        };

        for (var index = 0; index < ActionMetadataCount; index++)
        {
            var visualIdRaw = reader.ReadByte(ActionVisualIdOffset + index);
            var propertyFlags = reader.ReadByte(ActionPropertyFlagsOffset + index);
            var usedByBattlers = usedByAction[index];
            report.Actions.Add(new OriginalActionMetadataRecord
            {
                Index = index,
                KiCost = reader.ReadByte(ActionKiCostOffset + index),
                VisualIdRaw = visualIdRaw,
                VisualId = visualIdRaw == 0xFF ? null : visualIdRaw,
                PropertyFlagsRaw = propertyFlags,
                PropertyFlagBits = ToFlagBits(propertyFlags),
                UsedByBattlerIndexes = usedByBattlers,
                UsedByPlayerBattlers = usedByBattlers.Any(battlerIndex => battlerIndex < 12),
                UsedByEnemyBattlers = usedByBattlers.Any(battlerIndex => battlerIndex >= 12)
            });
        }

        return report;
    }

    private static OriginalActionEffectBridgeReport ReadActionEffectBridge(RomReader reader)
    {
        var report = new OriginalActionEffectBridgeReport
        {
            Note = "Asset-safe action/effect bridge data. It emits raw action ids, derived effect ids, and verified bridge sites, but no animation scripts or action names.",
            Sites = ReadMechanicSites(reader, ActionEffectBridgeSiteDefinitions),
            Classifications = ReadEffectClassifications(reader, ActionEffectClassificationDefinitions),
            ImplementationRules =
            {
                "Raw action zero suppresses effect setup.",
                "Every other raw action id maps to the standard original effect id raw+$1F before the effect-id setter stores it in $B7.",
                "Raw action $35 can select alternate effect $59 instead of standard effect $54 based on the original charge-state bit at $0C37.",
                "Only attach concrete remake operations when a handler classification is verified; unclassified effects remain stable custom hooks.",
                "Attach remake gameplay behavior to generated effect ids; keep visual ids as presentation metadata only."
            }
        };

        for (var actionIndex = 0; actionIndex < ActionMetadataCount; actionIndex++)
        {
            int? primaryEffectId = actionIndex == 0 ? null : actionIndex + ActionEffectBaseId;
            var record = new OriginalActionEffectBridgeRecord
            {
                ActionIndex = actionIndex,
                PrimaryEffectId = primaryEffectId,
                BridgeKind = primaryEffectId.HasValue ? "standard_action_plus_1f" : "none"
            };

            if (actionIndex == SpiritBombChargeActionIndex)
            {
                record.PrimaryEffectId = SpiritBombChargedEffectId;
                record.AlternateEffectIds.Add(SpiritBombUnchargedEffectId);
                record.BridgeKind = "spirit_bomb_charge_branch";
                record.Condition = "$0C37 bit6 selects standard $54; clear bit branches to $59.";
            }

            report.Actions.Add(record);
        }

        return report;
    }

    private static List<OriginalActionEffectClassificationRecord> ReadEffectClassifications(
        RomReader reader,
        IReadOnlyList<EffectClassificationDefinition> definitions)
    {
        return definitions
            .Select(definition =>
            {
                var actual = reader.ReadBytes(definition.PcOffset, definition.Signature.Length);
                return new OriginalActionEffectClassificationRecord
                {
                    EffectId = definition.EffectId,
                    ContentKind = definition.ContentKind,
                    Tags = definition.Tags.ToList(),
                    EvidencePcOffset = definition.PcOffset,
                    EvidenceIdaAddress = LoRomPcToIda(definition.PcOffset),
                    Label = definition.Label,
                    Mechanic = definition.Mechanic,
                    SignatureLength = definition.Signature.Length,
                    Verified = actual.AsSpan().SequenceEqual(definition.Signature)
                };
            })
            .ToList();
    }

    private static OriginalCardSetupReport ReadCardSetup(
        RomReader reader,
        IReadOnlyList<OriginalBattlerRecord> battlers)
    {
        var report = new OriginalCardSetupReport
        {
            Note = "Asset-safe card setup metadata. It emits numeric setup words, profile distributions, style table values, and verified helper sites, but no card art or prose.",
            Sites = ReadMechanicSites(reader, CardSetupSiteDefinitions),
            ImplementationRules =
            {
                "Decode each actor setup word into attack profile, defense profile, and mode seed before battle-record card setup.",
                "Use $2F/$30 for card attack and $31/$32 for card defense plus style; both streams advance as old*5+$0011.",
                "Treat generated mode 5 as an action-mode policy result and feed it into the action selector; it is not a concrete action id."
            }
        };

        for (var profileIndex = 0; profileIndex < CardSetupValueProfileCount; profileIndex++)
        {
            var pcOffset = CardSetupValueProfileOffset + profileIndex * CardSetupValueProfileLength;
            var entries = reader.ReadBytes(pcOffset, CardSetupValueProfileLength).Select(value => (int)value).ToList();
            report.ValueProfiles.Add(new OriginalCardSetupValueProfileRecord
            {
                Index = profileIndex,
                PcOffset = pcOffset,
                IdaAddress = LoRomPcToIda(pcOffset),
                Entries = entries,
                Distribution = BuildDistribution(entries)
            });
        }

        var styleEntries = reader.ReadBytes(CardSetupStyleTableOffset, CardSetupStyleTableLength)
            .Select(value => (int)value)
            .ToList();
        report.StyleTable = new OriginalCardSetupStyleTableRecord
        {
            PcOffset = CardSetupStyleTableOffset,
            IdaAddress = LoRomPcToIda(CardSetupStyleTableOffset),
            Entries = styleEntries,
            Distribution = BuildDistribution(styleEntries)
        };

        for (var actorIndex = 0; actorIndex < BattlerCount; actorIndex++)
        {
            var pcOffset = CardSetupActorWordOffset + actorIndex * 2;
            var setupWord = reader.ReadUInt16(pcOffset);
            var lowByte = setupWord & 0xFF;
            var highByte = (setupWord >> 8) & 0xFF;
            var usesPackedProfileNibbles = (lowByte & 0xF0) == 0;
            var attackProfile = usesPackedProfileNibbles ? (highByte >> 4) & 0x0F : 0;
            var defenseProfile = usesPackedProfileNibbles ? highByte & 0x0F : 0;
            var modeSeed = usesPackedProfileNibbles ? lowByte & 0x0F : 0;
            var defaultMode = actorIndex < battlers.Count ? battlers[actorIndex].FavoriteCard : 0;

            report.ActorPolicies.Add(new OriginalCardSetupActorPolicyRecord
            {
                ActorIndex = actorIndex,
                PcOffset = pcOffset,
                IdaAddress = LoRomPcToIda(pcOffset),
                SetupWord = setupWord,
                LowByte = lowByte,
                HighByte = highByte,
                UsesPackedProfileNibbles = usesPackedProfileNibbles,
                AttackProfile = attackProfile,
                DefenseProfile = defenseProfile,
                ProfilesValid = attackProfile < CardSetupValueProfileCount && defenseProfile < CardSetupValueProfileCount,
                ModeSeed = modeSeed,
                ModePolicy = GetModePolicy(modeSeed, usesPackedProfileNibbles),
                DefaultMode = defaultMode
            });
        }

        return report;
    }

    private static IEnumerable<OriginalBattlerRecord> ReadBattlers(RomReader reader)
    {
        for (var index = 0; index < BattlerCount; index++)
        {
            var offset = BattlerBaseOffset + index * BattlerRecordLength;
            var skillPointer = reader.ReadUInt16(BattlerSkillPointerOffset + index * 2);
            var skillPc = LoRomPointerToPc(BattlerSkillBankIndex, skillPointer);
            var skillCount = reader.ReadByte(skillPc);
            var skillIds = new List<int>();
            for (var skillIndex = 0; skillIndex < skillCount; skillIndex++)
            {
                skillIds.Add(reader.ReadByte(skillPc + 1 + skillIndex));
            }

            yield return new OriginalBattlerRecord
            {
                Index = index,
                FavoriteCard = reader.ReadByte(offset),
                Level = reader.ReadByte(offset + 1),
                Health = reader.ReadUInt16(offset + 2),
                BattlePower = reader.ReadUInt24(offset + 4),
                Ki = reader.ReadUInt16(offset + 7),
                Defense = reader.ReadByte(offset + 9),
                Rage = reader.ReadByte(offset + 10),
                Experience = reader.ReadUInt24(offset + 11),
                SkillPointer = skillPointer,
                SkillPcOffset = skillPc,
                SkillIdaAddress = LoRomPcToIda(skillPc),
                SkillIds = skillIds
            };
        }
    }

    private static IEnumerable<OriginalLevelCurveRecord> ReadLevelCurves(RomReader reader)
    {
        var sortedOffsets = CharacterCurveOffsets
            .Distinct()
            .Order()
            .ToArray();

        for (var index = 0; index < CharacterCurveOffsets.Length; index++)
        {
            var offset = CharacterCurveOffsets[index];
            var countByte = reader.ReadByte(LevelCountOffset + index);
            var rowCount = ResolveLevelRowCount(offset, countByte, sortedOffsets);
            var curve = new OriginalLevelCurveRecord
            {
                Index = index,
                Id = CharacterCurveIds[index],
                PcOffset = offset,
                IdaAddress = LoRomPcToIda(offset),
                CountByte = countByte
            };

            for (var levelIndex = 0; levelIndex < rowCount; levelIndex++)
            {
                var entryOffset = offset + levelIndex * LevelCurveEntryLength;
                curve.Levels.Add(new OriginalLevelCurveEntry
                {
                    Level = levelIndex + 1,
                    BattlePower = reader.ReadUInt24(entryOffset),
                    Experience = reader.ReadUInt24(entryOffset + 3),
                    Health = reader.ReadUInt16(entryOffset + 6),
                    Ki = reader.ReadUInt16(entryOffset + 8),
                    Rage = reader.ReadByte(entryOffset + 10)
                });
            }

            yield return curve;
        }
    }

    private static int ResolveLevelRowCount(
        int offset,
        int countByte,
        IReadOnlyList<int> sortedOffsets)
    {
        for (var index = 0; index < sortedOffsets.Count; index++)
        {
            if (sortedOffsets[index] != offset || index + 1 >= sortedOffsets.Count)
            {
                continue;
            }

            var delta = sortedOffsets[index + 1] - offset;
            if (delta > 0 &&
                delta % LevelCurveEntryLength == 0 &&
                delta / LevelCurveEntryLength is > 0 and <= 64)
            {
                return delta / LevelCurveEntryLength;
            }
        }

        return countByte;
    }

    private static IEnumerable<OriginalEncounterGroupRecord> ReadEncounterGroups(RomReader reader)
    {
        for (var index = 0; index < EncounterGroupCount; index++)
        {
            var offset = EncounterGroupOffset + index * EncounterGroupLength;
            var raw = new[]
            {
                reader.ReadByte(offset),
                reader.ReadByte(offset + 1),
                reader.ReadByte(offset + 2),
                reader.ReadByte(offset + 3),
                reader.ReadByte(offset + 4)
            };
            var slots = new[]
            {
                NormalizeEncounterSlot(raw[1]),
                NormalizeEncounterSlot(raw[2]),
                NormalizeEncounterSlot(raw[0]),
                NormalizeEncounterSlot(raw[3]),
                NormalizeEncounterSlot(raw[4])
            };

            yield return new OriginalEncounterGroupRecord
            {
                Index = index,
                PcOffset = offset,
                IdaAddress = LoRomPcToIda(offset),
                RawSlots = raw.ToList(),
                Slots = slots.ToList()
            };
        }
    }

    private static IEnumerable<OriginalMapEncounterTable> ReadMapEncounterTables(RomReader reader)
    {
        for (var index = 0; index < MapEncounterTableCount; index++)
        {
            var pointer = reader.ReadUInt16(MapEncounterPointerOffset + index * 2);
            var tablePc = LoRomPointerToPc(MapEncounterBankIndex, pointer);
            var groups = new List<int>();
            for (var cell = 0; cell < MapEncounterTableLength; cell++)
            {
                groups.Add(reader.ReadByte(tablePc + cell));
            }

            yield return new OriginalMapEncounterTable
            {
                Index = index,
                Pointer = pointer,
                PcOffset = tablePc,
                IdaAddress = LoRomPcToIda(tablePc),
                Width = 8,
                Height = 8,
                GroupIndexes = groups
            };
        }
    }

    private static OriginalSupportScriptReport ReadSupportScripts(
        RomReader reader,
        IReadOnlyList<OriginalItemRecord> items)
    {
        return new OriginalSupportScriptReport
        {
            SharedDispatcherPcOffset = SupportDispatcherOffset,
            SharedDispatcherIdaAddress = LoRomPcToIda(SupportDispatcherOffset),
            DispatchSignaturePcOffsets = FindPattern(reader.Payload, SupportDispatchSignature),
            InlineDispatcherCallPcOffsets = FindPattern(reader.Payload, SupportDispatchCall),
            StateIncrementPcOffsets = FindPattern(reader.Payload, SupportStateIncrement),
            PuarEventFlagBit3PcOffsets = FindPattern(reader.Payload, PuarEventFlagBit3Set),
            KaioEventFlagBit5PcOffsets = FindPattern(reader.Payload, KaioEventFlagBit5Set),
            ItemScripts = ReadItemUseScripts(reader, items)
        };
    }

    private static List<OriginalItemUseScriptRecord> ReadItemUseScripts(
        RomReader reader,
        IReadOnlyList<OriginalItemRecord> items)
    {
        var records = items
            .GroupBy(item => item.UseScriptPointer)
            .OrderBy(group => group.Key)
            .Select(group =>
            {
                var pointer = group.Key;
                var pcOffset = LoRomPointerToPc(ItemScriptBankIndex, pointer);
                var dispatcherVerified = reader
                    .ReadBytes(pcOffset, SupportDispatchSignature.Length)
                    .AsSpan()
                    .SequenceEqual(SupportDispatchSignature);
                var record = new OriginalItemUseScriptRecord
                {
                    Pointer = pointer,
                    PcOffset = pcOffset,
                    IdaAddress = LoRomPcToIda(pcOffset),
                    DispatcherVerified = dispatcherVerified,
                    ItemIndexes = group.Select(item => item.Index).Order().ToList()
                };

                if (!dispatcherVerified)
                {
                    return record;
                }

                var tableOffset = pcOffset + SupportDispatchSignature.Length;
                var firstHandlerPointer = reader.ReadUInt16(tableOffset);
                var firstHandlerPcOffset = LoRomPointerToPc(ItemScriptBankIndex, firstHandlerPointer);
                var tableLength = firstHandlerPcOffset - tableOffset;
                if (tableLength <= 0 ||
                    tableLength % 2 != 0 ||
                    tableLength / 2 > MaxItemUseScriptStates)
                {
                    return record;
                }

                for (var index = 0; index < tableLength / 2; index++)
                {
                    var handlerPointer = reader.ReadUInt16(tableOffset + index * 2);
                    var handlerPcOffset = LoRomPointerToPc(ItemScriptBankIndex, handlerPointer);
                    record.StateHandlers.Add(new OriginalVmHandlerPointerReport
                    {
                        Index = index,
                        Pointer = handlerPointer,
                        PcOffset = handlerPcOffset,
                        IdaAddress = LoRomPcToIda(handlerPcOffset)
                    });
                }

                return record;
            })
            .ToList();

        var boundaries = records
            .Select(record => record.PcOffset)
            .Concat(records.SelectMany(record => record.StateHandlers.Select(handler => handler.PcOffset)))
            .Where(pcOffset => pcOffset >= 0 && pcOffset < reader.Payload.Length)
            .Distinct()
            .Order()
            .ToList();

        foreach (var record in records.Where(record => record.DispatcherVerified))
        {
            foreach (var handler in record.StateHandlers)
            {
                record.HandlerSummaries.Add(AnalyzeItemUseHandler(reader, record.Pointer, handler, boundaries));
            }
        }

        return records;
    }

    private static OriginalItemUseHandlerSummaryReport AnalyzeItemUseHandler(
        RomReader reader,
        int scriptPointer,
        OriginalVmHandlerPointerReport handler,
        IReadOnlyList<int> boundaries)
    {
        var nextBoundary = boundaries.FirstOrDefault(pcOffset => pcOffset > handler.PcOffset);
        var boundedLength = nextBoundary > handler.PcOffset
            ? nextBoundary - handler.PcOffset
            : MaxItemUseHandlerScanLength;
        var scanLength = Math.Clamp(
            Math.Min(boundedLength, reader.Payload.Length - handler.PcOffset),
            0,
            MaxItemUseHandlerScanLength);
        var bytes = scanLength > 0
            ? reader.ReadBytes(handler.PcOffset, scanLength)
            : Array.Empty<byte>();
        var summary = new OriginalItemUseHandlerSummaryReport
        {
            ScriptPointer = scriptPointer,
            StateIndex = handler.Index,
            Pointer = handler.Pointer,
            PcOffset = handler.PcOffset,
            IdaAddress = handler.IdaAddress,
            ScanLength = scanLength
        };

        foreach (var definition in ItemUseHandlerPatternDefinitions)
        {
            var matches = FindPattern(bytes, definition.Pattern);
            if (matches.Count == 0)
            {
                continue;
            }

            summary.PatternMatches.Add(definition.Label);
            summary.Tags.AddRange(definition.Tags);
            summary.Reads.AddRange(definition.Reads);
            summary.Writes.AddRange(definition.Writes);
            summary.Calls.AddRange(definition.Calls);
        }

        summary.PatternMatches = summary.PatternMatches.Distinct().Order().ToList();
        summary.Tags = summary.Tags.Distinct().Order().ToList();
        summary.Reads = summary.Reads.Distinct().Order().ToList();
        summary.Writes = summary.Writes.Distinct().Order().ToList();
        summary.Calls = summary.Calls.Distinct().Order().ToList();
        return summary;
    }

    private static OriginalMessageFlowReport ReadMessageFlow(RomReader reader)
    {
        var selectorStates = new List<int>();
        for (var index = 0; index < 64; index++)
        {
            selectorStates.Add(reader.ReadByte(MessageSelectorToControlStateOffset + index));
        }

        var report = new OriginalMessageFlowReport
        {
            QueueBase = "7e4800",
            SelectorByte = "0d66",
            WaitMarkerByte = "0d67",
            QueueCursorLowByte = "0d7d",
            QueueCursorHighByte = "0d7e",
            ControlStateByte = "0d5f",
            SelectorToControlStatePcOffset = MessageSelectorToControlStateOffset,
            SelectorToControlStateIdaAddress = LoRomPcToIda(MessageSelectorToControlStateOffset),
            MessageControlDispatcherPcOffset = MessageControlDispatcherOffset,
            MessageControlDispatcherIdaAddress = LoRomPcToIda(MessageControlDispatcherOffset),
            MessageSelectorDispatcherPcOffset = MessageSelectorDispatcherOffset,
            MessageSelectorDispatcherIdaAddress = LoRomPcToIda(MessageSelectorDispatcherOffset),
            MessageQueueHelperPcOffset = MessageQueueHelperOffset,
            MessageQueueHelperIdaAddress = LoRomPcToIda(MessageQueueHelperOffset),
            ControlStateHandlerTable = ReadPointerTable(
                reader,
                "message control-state handlers",
                "$0D5F",
                MessageControlStateHandlerPointerOffset,
                MessageControlStateHandlerCount,
                1),
            SelectorHandlerTable = ReadPointerTable(
                reader,
                "message selector handlers",
                "$0D66",
                MessageSelectorHandlerPointerOffset,
                MessageSelectorHandlerCount,
                1),
            SelectorToControlStates = selectorStates
        };

        AnalyzeMessageFlowHandlers(reader, report.ControlStateHandlerTable, report.SelectorHandlerTable);
        return report;
    }

    private static void AnalyzeMessageFlowHandlers(
        RomReader reader,
        params OriginalVmPointerTableReport[] tables)
    {
        var boundaries = tables
            .SelectMany(table => table.Handlers.Select(handler => handler.PcOffset))
            .Where(pcOffset => pcOffset >= 0 && pcOffset < reader.Payload.Length)
            .Distinct()
            .OrderBy(pcOffset => pcOffset)
            .ToList();

        foreach (var table in tables)
        {
            foreach (var handler in table.Handlers.OrderBy(handler => handler.Index))
            {
                if (handler.PcOffset < 0 || handler.PcOffset >= reader.Payload.Length)
                {
                    handler.ScanLength = 0;
                    handler.PreviewHex = string.Empty;
                    handler.PatternMatches.Clear();
                    handler.Reads.Clear();
                    handler.Writes.Clear();
                    handler.Calls.Clear();
                    continue;
                }

                var nextBoundary = boundaries.FirstOrDefault(pcOffset => pcOffset > handler.PcOffset);
                var boundedLength = nextBoundary > handler.PcOffset
                    ? nextBoundary - handler.PcOffset
                    : MessageFlowHandlerScanLength;
                var maxAvailableLength = Math.Max(0, reader.Payload.Length - handler.PcOffset);
                var scanLength = Math.Clamp(Math.Min(boundedLength, maxAvailableLength), 0, MessageFlowHandlerScanLength);

                var bytes = scanLength > 0
                    ? reader.ReadBytes(handler.PcOffset, scanLength)
                    : Array.Empty<byte>();

                handler.ScanLength = scanLength;
                handler.PreviewHex = BytesToHex(bytes);

                handler.PatternMatches.Clear();
                handler.Reads.Clear();
                handler.Writes.Clear();
                handler.Calls.Clear();

                foreach (var definition in MessageFlowHandlerPatternDefinitions)
                {
                    var matches = FindPattern(bytes, definition.Pattern);
                    if (matches.Count == 0)
                    {
                        continue;
                    }

                    handler.PatternMatches.Add(definition.Label);
                    handler.Reads.AddRange(definition.Reads);
                    handler.Writes.AddRange(definition.Writes);
                    handler.Calls.AddRange(definition.Calls);
                }

                handler.PatternMatches = handler.PatternMatches.Distinct().Order().ToList();
                handler.Reads = handler.Reads.Distinct().Order().ToList();
                handler.Writes = handler.Writes.Distinct().Order().ToList();
                handler.Calls = handler.Calls.Distinct().Order().ToList();
            }
        }
    }

    private static OriginalEconomyReport ReadEconomy(RomReader reader)
    {
        return new OriginalEconomyReport
        {
            Fields =
            {
                new OriginalMechanicFieldReport { Field = "$0D7C", Meaning = "active item or shop context used to index price records" },
                new OriginalMechanicFieldReport { Field = "$01BD", Meaning = "shop/event selector matched against the shop inventory selector-key table" },
                new OriginalMechanicFieldReport { Field = "$7E:2220", Meaning = "runtime shop item-id list populated from a selected original shop table" },
                new OriginalMechanicFieldReport { Field = "$7E:2261", Meaning = "runtime count of copied shop inventory entries" },
                new OriginalMechanicFieldReport { Field = "$B401", Meaning = "currency word debited/refunded by buy and sell flows" },
                new OriginalMechanicFieldReport { Field = "$B201", Meaning = "inventory count updated by buy and sell flows" }
            },
            Sites = ReadMechanicSites(reader, EconomySiteDefinitions),
            ImplementationRules =
            {
                "Resolve original shop contents by matching $01BD to the selector-key table at $83:982F and reading the corresponding pointer from $83:9851.",
                "Treat shop inventory rows as item ids only; prices and usability flags come from the shared item tables at $81:CB8B and $81:C584.",
                "Buying debits the currency word before appending the item and must branch cleanly on insufficient currency.",
                "Selling refunds the item price, caps currency at 999, then removes the selected inventory entry."
            }
        };
    }

    private static OriginalBattleEventTokenReport ReadBattleEventTokens(RomReader reader)
    {
        return new OriginalBattleEventTokenReport
        {
            RuntimeFields =
            {
                new OriginalMechanicFieldReport { Field = "$01B2", Meaning = "compact token count" },
                new OriginalMechanicFieldReport { Field = "$0100+$n*2", Meaning = "token id byte" },
                new OriginalMechanicFieldReport { Field = "$0101+$n*2", Meaning = "companion/lifetime byte" },
                new OriginalMechanicFieldReport { Field = "$7E:2BA0", Meaning = "parallel metadata shifted with compacted token entries" },
                new OriginalMechanicFieldReport { Field = "$0C35", Meaning = "scripted support/injection flags" },
                new OriginalMechanicFieldReport { Field = "$14D8/$14DA", Meaning = "pending support-card setup payload" }
            },
            TokenRoles =
            {
                new OriginalTokenRoleReport { Token = "$12", Meaning = "pending support actor injection" },
                new OriginalTokenRoleReport { Token = "$14", Meaning = "pending reserve-record or active-slot injection" },
                new OriginalTokenRoleReport { Token = "$18", Meaning = "Body Switch one-shot/removal guard" }
            },
            Sites = ReadMechanicSites(reader, BattleEventTokenSiteDefinitions),
            PatternMatches = ReadMechanicPatterns(reader, BattleEventTokenPatternDefinitions),
            ImplementationRules =
            {
                "Represent battle event tokens as compact entries with separate id and companion/lifetime fields.",
                "Battle quick-add writes only the token id. General event add writes both id and companion/lifetime.",
                "Token consumption clears the matched companion/lifetime byte and then compacts the token list and parallel metadata.",
                "Use $0C35 bit3 for reserve-record injection, bit5 for staged template injection, and bit6 for support-card injection.",
                "Use $14D8/$14DA as a pending support-card payload and clear $14D8 after actor installation.",
                "Treat tokens $12/$14/$18 as scripted battle triggers, not normal action ids or effect ids."
            }
        };
    }

    private static OriginalScriptedActorInjectionReport ReadScriptedActorInjection(RomReader reader)
    {
        return new OriginalScriptedActorInjectionReport
        {
            Fields =
            {
                new OriginalMechanicFieldReport { Field = "$0C35 bit3", Meaning = "queued reserve-record injection" },
                new OriginalMechanicFieldReport { Field = "$0C35 bit5", Meaning = "staged static-template injection trigger" },
                new OriginalMechanicFieldReport { Field = "$0C35 bit6", Meaning = "queued support-card actor injection" },
                new OriginalMechanicFieldReport { Field = "$0C42 bit6", Meaning = "companion flag set by static-template promotion" },
                new OriginalMechanicFieldReport { Field = "$0C73", Meaning = "high-bit source folded into injected support actor flags" },
                new OriginalMechanicFieldReport { Field = "$14D8/$14DA", Meaning = "pending support card attack/defense word and mode byte" }
            },
            ActorRoles =
            {
                new OriginalActorRoleReport { ActorId = "$09", Role = "static template and reserve-record injection source" },
                new OriginalActorRoleReport { ActorId = "$53", Role = "scripted support actor with dynamic card setup payload" }
            },
            Sites = ReadMechanicSites(reader, ScriptedActorInjectionSiteDefinitions),
            PatternMatches = ReadMechanicPatterns(reader, ScriptedActorInjectionPatternDefinitions),
            ImplementationRules =
            {
                "Keep scripted actor injection separate from normal action selection and damage effects.",
                "Resolve pending support payloads before local template/reserve-record branches when the dispatcher guard blocks them.",
                "Run support actor id $53 through the shared card setup helper and store outputs in $14D8/$14DA until installation.",
                "Install support actors by copying the scripted template, then overlaying dynamic card/mode fields and high-bit flags.",
                "Consume the queued trigger and clear $14D8 after support installation to prevent repeat injection.",
                "Clear $0C35/$0C42 at battle setup/reset."
            }
        };
    }

    private static OriginalCampaignVmReport ReadCampaignVm(RomReader reader)
    {
        return new OriginalCampaignVmReport
        {
            Note = "Asset-safe structural metadata for message/control and bank-$83 campaign/event phase dispatchers. Handler addresses are emitted, but raw script bodies and dialogue are not.",
            MessageControlDispatcherSignatures = ToOffsetReports(FindPattern(reader.Payload, MessageControlDispatcherSignature)),
            MessageSelectorHandlerDispatcherSignatures = ToOffsetReports(FindPattern(reader.Payload, MessageSelectorHandlerDispatcherSignature)),
            PhaseDispatcherSignatures = ToOffsetReports(FindPattern(reader.Payload, CampaignPhaseDispatcherSignature)),
            SubphaseDispatcherSignatures = ToOffsetReports(FindPattern(reader.Payload, CampaignSubphaseDispatcherSignature)),
            MessageProducerSignatures = ToOffsetReports(FindPattern(reader.Payload, CampaignMessageProducerSignature)),
            MessageQueueBoundaryResetSignatures = ToOffsetReports(FindPattern(reader.Payload, MessageQueueBoundaryResetSignature)),
            KnownSites = ReadMechanicSites(reader, CampaignVmSiteDefinitions),
            KnownPointerTables = ReadPointerTables(reader, CampaignVmPointerTableDefinitions),
            StateAccessPatterns = ReadMechanicPatterns(reader, CampaignStateAccessPatternDefinitions),
            BranchRules = ReadCampaignBranchRules(reader, CampaignBranchRuleDefinitions),
            BranchTargets = ReadCampaignBranchTargets(reader, CampaignBranchTargetDefinitions),
            PhaseHandlers = ReadCampaignPhaseHandlers(reader, CampaignPhaseHandlerDefinitions)
        };
    }

    private static List<OriginalCampaignPhaseHandlerReport> ReadCampaignPhaseHandlers(
        RomReader reader,
        IReadOnlyList<CampaignPhaseHandlerDefinition> definitions)
    {
        return definitions
            .Select(definition =>
            {
                var actual = reader.ReadBytes(definition.PcOffset, definition.Signature.Length);
                return new OriginalCampaignPhaseHandlerReport
                {
                    PointerTableLabel = definition.PointerTableLabel,
                    StateByte = definition.StateByte,
                    TableIndexes = definition.TableIndexes.ToList(),
                    PcOffset = definition.PcOffset,
                    IdaAddress = LoRomPcToIda(definition.PcOffset),
                    Summary = definition.Summary,
                    Reads = definition.Reads.ToList(),
                    Writes = definition.Writes.ToList(),
                    Calls = definition.Calls.ToList(),
                    SignatureLength = definition.Signature.Length,
                    Verified = actual.AsSpan().SequenceEqual(definition.Signature)
                };
            })
            .ToList();
    }

    private static List<OriginalCampaignBranchTargetReport> ReadCampaignBranchTargets(
        RomReader reader,
        IReadOnlyList<CampaignBranchTargetDefinition> definitions)
    {
        return definitions
            .Select(definition =>
            {
                var actual = reader.ReadBytes(definition.PcOffset, definition.Signature.Length);
                return new OriginalCampaignBranchTargetReport
                {
                    PcOffset = definition.PcOffset,
                    IdaAddress = LoRomPcToIda(definition.PcOffset),
                    SourceCondition = definition.SourceCondition,
                    Summary = definition.Summary,
                    Reads = definition.Reads.ToList(),
                    Writes = definition.Writes.ToList(),
                    Calls = definition.Calls.ToList(),
                    SignatureLength = definition.Signature.Length,
                    Verified = actual.AsSpan().SequenceEqual(definition.Signature)
                };
            })
            .ToList();
    }

    private static List<OriginalCampaignBranchRuleReport> ReadCampaignBranchRules(
        RomReader reader,
        IReadOnlyList<CampaignBranchRuleDefinition> definitions)
    {
        return definitions
            .Select(definition =>
            {
                var actual = reader.ReadBytes(definition.PcOffset, definition.Signature.Length);
                return new OriginalCampaignBranchRuleReport
                {
                    SourcePcOffset = definition.PcOffset,
                    SourceIdaAddress = LoRomPcToIda(definition.PcOffset),
                    Condition = definition.Condition,
                    StateByte = definition.StateByte,
                    MatchValue = definition.MatchValue,
                    TargetPcOffset = definition.TargetPcOffset,
                    TargetIdaAddress = LoRomPcToIda(definition.TargetPcOffset),
                    Mechanic = definition.Mechanic,
                    SignatureLength = definition.Signature.Length,
                    Verified = actual.AsSpan().SequenceEqual(definition.Signature)
                };
            })
            .ToList();
    }

    private static List<OriginalVmPointerTableReport> ReadPointerTables(
        RomReader reader,
        IReadOnlyList<VmPointerTableDefinition> definitions)
    {
        return definitions
            .Select(definition => ReadPointerTable(
                reader,
                definition.Label,
                definition.StateByte,
                definition.PcOffset,
                definition.Count,
                definition.BankIndex))
            .ToList();
    }

    private static List<OriginalMechanicSiteReport> ReadMechanicSites(
        RomReader reader,
        IReadOnlyList<MechanicSiteDefinition> definitions)
    {
        return definitions.Select(definition => ReadMechanicSite(reader, definition)).ToList();
    }

    private static OriginalMechanicSiteReport ReadMechanicSite(
        RomReader reader,
        MechanicSiteDefinition definition)
    {
        var actual = reader.ReadBytes(definition.PcOffset, definition.Signature.Length);
        return new OriginalMechanicSiteReport
        {
            PcOffset = definition.PcOffset,
            IdaAddress = LoRomPcToIda(definition.PcOffset),
            Label = definition.Label,
            Kind = definition.Kind,
            Fields = definition.Fields.ToList(),
            Mechanic = definition.Mechanic,
            RemakeRule = definition.RemakeRule,
            SignatureLength = definition.Signature.Length,
            Verified = actual.AsSpan().SequenceEqual(definition.Signature)
        };
    }

    private static List<OriginalMechanicPatternReport> ReadMechanicPatterns(
        RomReader reader,
        IReadOnlyList<MechanicPatternDefinition> definitions)
    {
        return definitions
            .Select(definition => new OriginalMechanicPatternReport
            {
                Label = definition.Label,
                PatternHex = BytesToHex(definition.Pattern),
                PcOffsets = FindPattern(reader.Payload, definition.Pattern)
            })
            .ToList();
    }

    private static OriginalVmPointerTableReport ReadPointerTable(
        RomReader reader,
        string label,
        string stateByte,
        int tablePcOffset,
        int count,
        int bankIndex)
    {
        var table = new OriginalVmPointerTableReport
        {
            Label = label,
            StateByte = stateByte,
            PcOffset = tablePcOffset,
            IdaAddress = LoRomPcToIda(tablePcOffset),
            BankIndex = bankIndex
        };

        for (var index = 0; index < count; index++)
        {
            var pointer = reader.ReadUInt16(tablePcOffset + index * 2);
            var pcOffset = LoRomPointerToPc(bankIndex, pointer);
            table.Handlers.Add(new OriginalVmHandlerPointerReport
            {
                Index = index,
                Pointer = pointer,
                PcOffset = pcOffset,
                IdaAddress = LoRomPcToIda(pcOffset)
            });
        }

        return table;
    }

    private static List<OriginalRomOffsetReport> ToOffsetReports(IEnumerable<int> pcOffsets)
    {
        return pcOffsets
            .Select(pcOffset => new OriginalRomOffsetReport
            {
                PcOffset = pcOffset,
                IdaAddress = LoRomPcToIda(pcOffset)
            })
            .ToList();
    }

    private static OriginalRomTableLocation Location(
        string name,
        int pcOffset,
        int count,
        int stride,
        string note)
    {
        return new OriginalRomTableLocation
        {
            Name = name,
            PcOffset = pcOffset,
            IdaAddress = LoRomPcToIda(pcOffset),
            Count = count,
            Stride = stride,
            Note = note
        };
    }

    private static MechanicSiteDefinition Site(
        int pcOffset,
        string label,
        string kind,
        string[] fields,
        string mechanic,
        string remakeRule,
        params byte[] signature)
    {
        return new MechanicSiteDefinition(pcOffset, label, kind, fields, mechanic, remakeRule, signature);
    }

    private static EffectClassificationDefinition EffectClass(
        int effectId,
        string contentKind,
        string[] tags,
        int pcOffset,
        string label,
        string mechanic,
        params byte[] signature)
    {
        return new EffectClassificationDefinition(effectId, contentKind, tags, pcOffset, label, mechanic, signature);
    }

    private static MechanicPatternDefinition Pattern(string label, params byte[] pattern)
    {
        return new MechanicPatternDefinition(label, pattern);
    }

    private static ItemUseHandlerPatternDefinition ItemPattern(
        string label,
        string[] tags,
        string[] reads,
        string[] writes,
        string[] calls,
        params byte[] pattern)
    {
        return new ItemUseHandlerPatternDefinition(label, tags, reads, writes, calls, pattern);
    }

    private static ItemUseHandlerPatternDefinition MessagePattern(
        string label,
        string[] tags,
        string[] reads,
        string[] writes,
        string[] calls,
        params byte[] pattern)
    {
        return new ItemUseHandlerPatternDefinition(label, tags, reads, writes, calls, pattern);
    }

    private static VmPointerTableDefinition PointerTable(
        string label,
        string stateByte,
        int pcOffset,
        int count,
        int bankIndex)
    {
        return new VmPointerTableDefinition(label, stateByte, pcOffset, count, bankIndex);
    }

    private static CampaignBranchRuleDefinition BranchRule(
        int pcOffset,
        string condition,
        string stateByte,
        int? matchValue,
        int targetPcOffset,
        string mechanic,
        params byte[] signature)
    {
        return new CampaignBranchRuleDefinition(
            pcOffset,
            condition,
            stateByte,
            matchValue,
            targetPcOffset,
            mechanic,
            signature);
    }

    private static CampaignBranchTargetDefinition BranchTarget(
        int pcOffset,
        string sourceCondition,
        string summary,
        string[] reads,
        string[] writes,
        string[] calls,
        params byte[] signature)
    {
        return new CampaignBranchTargetDefinition(
            pcOffset,
            sourceCondition,
            summary,
            reads,
            writes,
            calls,
            signature);
    }

    private static CampaignPhaseHandlerDefinition PhaseHandler(
        string pointerTableLabel,
        string stateByte,
        int[] tableIndexes,
        int pcOffset,
        string summary,
        string[] reads,
        string[] writes,
        string[] calls,
        params byte[] signature)
    {
        return new CampaignPhaseHandlerDefinition(
            pointerTableLabel,
            stateByte,
            tableIndexes,
            pcOffset,
            summary,
            reads,
            writes,
            calls,
            signature);
    }

    private static List<int> FindPattern(ReadOnlySpan<byte> data, ReadOnlySpan<byte> pattern)
    {
        var matches = new List<int>();
        if (pattern.Length == 0 || data.Length < pattern.Length)
        {
            return matches;
        }

        for (var index = 0; index <= data.Length - pattern.Length; index++)
        {
            if (data.Slice(index, pattern.Length).SequenceEqual(pattern))
            {
                matches.Add(index);
            }
        }

        return matches;
    }

    private static string BytesToHex(IReadOnlyList<byte> bytes)
    {
        return string.Join(" ", bytes.Select(value => value.ToString("X2")));
    }

    private static List<int> ToFlagBits(int value)
    {
        var bits = new List<int>();
        for (var bit = 0; bit < 8; bit++)
        {
            if ((value & (1 << bit)) != 0)
            {
                bits.Add(bit);
            }
        }

        return bits;
    }

    private static Dictionary<int, int> BuildDistribution(IEnumerable<int> values)
    {
        return values
            .GroupBy(value => value)
            .OrderBy(group => group.Key)
            .ToDictionary(group => group.Key, group => group.Count());
    }

    private static string GetModePolicy(int modeSeed, bool usesPackedProfileNibbles)
    {
        if (!usesPackedProfileNibbles || modeSeed == 0)
        {
            return "random_style";
        }

        return modeSeed switch
        {
            1 => "mode5_gate_low",
            2 => "mode5_gate_high",
            3 => "reroll_not_default",
            5 => "default_or_mode5",
            _ => "default_or_style"
        };
    }

    private static int? NormalizeEncounterSlot(int value)
    {
        return value == 0xFF ? null : value;
    }

    private static int LoRomPointerToPc(int bankIndex, int pointer)
    {
        return checked(bankIndex * 0x8000 + (pointer & 0x7FFF));
    }

    public static int LoRomPcToIda(int pcOffset)
    {
        if (pcOffset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pcOffset), "PC offset cannot be negative.");
        }

        var bank = 0x80 + pcOffset / 0x8000;
        var address = 0x8000 + pcOffset % 0x8000;
        return (bank << 16) | address;
    }

    private static string BattlerId(int index) => $"original.battler.{index:D3}";

    private static string CardId(int index) => $"original.card.{index:D3}";

    private static string ActionId(int index) => $"original.action.{Hex2(index)}";

    private static string EffectId(int index) => $"original.effect.{Hex2(index)}";

    private static string ItemId(int index) => $"original.item.{index:D2}";

    private static string ItemUseHandlerEffectId(int scriptPointer, int stateIndex) =>
        $"original.item_effect.{Hex4(scriptPointer)}.{stateIndex:D2}";

    private static string EncounterId(int index) => $"original.encounter.group.{index:D3}";

    private static string EncounterTableId(int index) => $"original.encounter_table.map.{index:D2}";

    private static string MapId(int index) => $"original.map.{index:D2}";

    private static string MapNodeId(int x, int y) => $"original.node.{x:D2}.{y:D2}";

    private static string Hex2(int value) => value.ToString("x2");

    private static string Hex4(int value) => value.ToString("x4");

    private static string Hex6(int value) => value.ToString("x6");

    private static string StateTag(string state)
    {
        var chars = state
            .Where(char.IsAsciiHexDigit)
            .Select(char.ToLowerInvariant)
            .ToArray();

        return chars.Length == 0 ? "unknown" : new string(chars);
    }

    private sealed record MechanicSiteDefinition(
        int PcOffset,
        string Label,
        string Kind,
        string[] Fields,
        string Mechanic,
        string RemakeRule,
        byte[] Signature);

    private sealed record EffectClassificationDefinition(
        int EffectId,
        string ContentKind,
        string[] Tags,
        int PcOffset,
        string Label,
        string Mechanic,
        byte[] Signature);

    private sealed record MechanicPatternDefinition(string Label, byte[] Pattern);

    private sealed record ItemUseHandlerPatternDefinition(
        string Label,
        string[] Tags,
        string[] Reads,
        string[] Writes,
        string[] Calls,
        byte[] Pattern);

    private sealed record VmPointerTableDefinition(
        string Label,
        string StateByte,
        int PcOffset,
        int Count,
        int BankIndex);

    private sealed record CampaignBranchRuleDefinition(
        int PcOffset,
        string Condition,
        string StateByte,
        int? MatchValue,
        int TargetPcOffset,
        string Mechanic,
        byte[] Signature);

    private sealed record CampaignBranchTargetDefinition(
        int PcOffset,
        string SourceCondition,
        string Summary,
        string[] Reads,
        string[] Writes,
        string[] Calls,
        byte[] Signature);

    private sealed record CampaignPhaseHandlerDefinition(
        string PointerTableLabel,
        string StateByte,
        int[] TableIndexes,
        int PcOffset,
        string Summary,
        string[] Reads,
        string[] Writes,
        string[] Calls,
        byte[] Signature);

    private sealed class RomReader
    {
        private readonly byte[] romBytes;

        public RomReader(byte[] romBytes)
        {
            this.romBytes = romBytes;
            HeaderSize = romBytes.Length % 0x8000;
        }

        public int HeaderSize { get; }

        public ReadOnlySpan<byte> Payload => romBytes.AsSpan(HeaderSize);

        public int ReadByte(int pcOffset)
        {
            EnsureAvailable(pcOffset, 1);
            return romBytes[HeaderSize + pcOffset];
        }

        public int ReadUInt16(int pcOffset)
        {
            EnsureAvailable(pcOffset, 2);
            var absolute = HeaderSize + pcOffset;
            return romBytes[absolute] | (romBytes[absolute + 1] << 8);
        }

        public int ReadUInt24(int pcOffset)
        {
            EnsureAvailable(pcOffset, 3);
            var absolute = HeaderSize + pcOffset;
            return romBytes[absolute] | (romBytes[absolute + 1] << 8) | (romBytes[absolute + 2] << 16);
        }

        public byte[] ReadBytes(int pcOffset, int length)
        {
            EnsureAvailable(pcOffset, length);
            return romBytes.AsSpan(HeaderSize + pcOffset, length).ToArray();
        }

        private void EnsureAvailable(int pcOffset, int length)
        {
            if (pcOffset < 0 || length < 0 || HeaderSize + pcOffset + length > romBytes.Length)
            {
                throw new InvalidDataException($"ROM is too small to read {length} byte(s) at PC offset 0x{pcOffset:X6}.");
            }
        }
    }
}

public sealed class OriginalRomExtractionReport
{
    public string SourceNote { get; set; } = "";

    public int HeaderSize { get; set; }

    public List<OriginalRomTableLocation> TableLocations { get; set; } = new();

    public List<OriginalItemRecord> Items { get; set; } = new();

    public List<OriginalShopInventoryRecord> ShopInventories { get; set; } = new();

    public List<OriginalBattlerRecord> Battlers { get; set; } = new();

    public OriginalActionMetadataReport ActionMetadata { get; set; } = new();

    public OriginalActionEffectBridgeReport ActionEffects { get; set; } = new();

    public OriginalCardSetupReport CardSetup { get; set; } = new();

    public List<OriginalLevelCurveRecord> LevelCurves { get; set; } = new();

    public List<OriginalEncounterGroupRecord> EncounterGroups { get; set; } = new();

    public List<OriginalMapEncounterTable> MapEncounterTables { get; set; } = new();

    public OriginalSupportScriptReport SupportScripts { get; set; } = new();

    public OriginalMessageFlowReport MessageFlow { get; set; } = new();

    public OriginalEconomyReport Economy { get; set; } = new();

    public OriginalBattleEventTokenReport BattleEventTokens { get; set; } = new();

    public OriginalScriptedActorInjectionReport ScriptedActorInjection { get; set; } = new();

    public OriginalCampaignVmReport CampaignVm { get; set; } = new();
}

public sealed class OriginalRomTableLocation
{
    public string Name { get; set; } = "";

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public int Count { get; set; }

    public int Stride { get; set; }

    public string Note { get; set; } = "";
}

public sealed class OriginalItemRecord
{
    public int Index { get; set; }

    public int Price { get; set; }

    public int PriceRaw { get; set; }

    public bool IsPriceless { get; set; }

    public int FlagsRaw { get; set; }

    public bool UsableInBattle { get; set; }

    public bool UsableOnField { get; set; }

    public bool UsableByEvent { get; set; }

    public bool DisplayCardsWindow { get; set; }

    public bool DisplayAlliesWindow { get; set; }

    public bool UnknownFlag { get; set; }

    public bool CheckHpKiIsNotMax { get; set; }

    public bool NeverUsable { get; set; }

    public int UseScriptPointer { get; set; }

    public int UseScriptPcOffset { get; set; }

    public int UseScriptIdaAddress { get; set; }
}

public sealed class OriginalShopInventoryRecord
{
    public int Index { get; set; }

    public int SelectorKey { get; set; }

    public int Pointer { get; set; }

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public bool Terminated { get; set; }

    public List<OriginalShopInventoryEntry> Entries { get; set; } = new();
}

public sealed class OriginalShopInventoryEntry
{
    public int Slot { get; set; }

    public int ItemIndex { get; set; }

    public int Price { get; set; }

    public int PriceRaw { get; set; }

    public bool IsPriceless { get; set; }

    public int FlagsRaw { get; set; }

    public bool ValidItem { get; set; }
}

public sealed class OriginalBattlerRecord
{
    public int Index { get; set; }

    public int FavoriteCard { get; set; }

    public int Level { get; set; }

    public int Health { get; set; }

    public int BattlePower { get; set; }

    public int Ki { get; set; }

    public int Defense { get; set; }

    public int Rage { get; set; }

    public int Experience { get; set; }

    public int SkillPointer { get; set; }

    public int SkillPcOffset { get; set; }

    public int SkillIdaAddress { get; set; }

    public List<int> SkillIds { get; set; } = new();
}

public sealed class OriginalActionMetadataReport
{
    public string Note { get; set; } = "";

    public List<OriginalActionMetadataRecord> Actions { get; set; } = new();

    public List<OriginalMechanicSiteReport> Sites { get; set; } = new();

    public List<string> ImplementationRules { get; set; } = new();
}

public sealed class OriginalActionMetadataRecord
{
    public int Index { get; set; }

    public int KiCost { get; set; }

    public int VisualIdRaw { get; set; }

    public int? VisualId { get; set; }

    public int PropertyFlagsRaw { get; set; }

    public List<int> PropertyFlagBits { get; set; } = new();

    public List<int> UsedByBattlerIndexes { get; set; } = new();

    public bool UsedByPlayerBattlers { get; set; }

    public bool UsedByEnemyBattlers { get; set; }
}

public sealed class OriginalActionEffectBridgeReport
{
    public string Note { get; set; } = "";

    public List<OriginalActionEffectBridgeRecord> Actions { get; set; } = new();

    public List<OriginalActionEffectClassificationRecord> Classifications { get; set; } = new();

    public List<OriginalMechanicSiteReport> Sites { get; set; } = new();

    public List<string> ImplementationRules { get; set; } = new();
}

public sealed class OriginalActionEffectBridgeRecord
{
    public int ActionIndex { get; set; }

    public int? PrimaryEffectId { get; set; }

    public List<int> AlternateEffectIds { get; set; } = new();

    public string BridgeKind { get; set; } = "";

    public string Condition { get; set; } = "";
}

public sealed class OriginalActionEffectClassificationRecord
{
    public int EffectId { get; set; }

    public string ContentKind { get; set; } = "";

    public List<string> Tags { get; set; } = new();

    public int EvidencePcOffset { get; set; }

    public int EvidenceIdaAddress { get; set; }

    public string Label { get; set; } = "";

    public string Mechanic { get; set; } = "";

    public int SignatureLength { get; set; }

    public bool Verified { get; set; }
}

public sealed class OriginalCardSetupReport
{
    public string Note { get; set; } = "";

    public List<OriginalCardSetupValueProfileRecord> ValueProfiles { get; set; } = new();

    public OriginalCardSetupStyleTableRecord StyleTable { get; set; } = new();

    public List<OriginalCardSetupActorPolicyRecord> ActorPolicies { get; set; } = new();

    public List<OriginalMechanicSiteReport> Sites { get; set; } = new();

    public List<string> ImplementationRules { get; set; } = new();
}

public sealed class OriginalCardSetupValueProfileRecord
{
    public int Index { get; set; }

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public List<int> Entries { get; set; } = new();

    public Dictionary<int, int> Distribution { get; set; } = new();
}

public sealed class OriginalCardSetupStyleTableRecord
{
    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public List<int> Entries { get; set; } = new();

    public Dictionary<int, int> Distribution { get; set; } = new();
}

public sealed class OriginalCardSetupActorPolicyRecord
{
    public int ActorIndex { get; set; }

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public int SetupWord { get; set; }

    public int LowByte { get; set; }

    public int HighByte { get; set; }

    public bool UsesPackedProfileNibbles { get; set; }

    public int AttackProfile { get; set; }

    public int DefenseProfile { get; set; }

    public bool ProfilesValid { get; set; }

    public int ModeSeed { get; set; }

    public string ModePolicy { get; set; } = "";

    public int DefaultMode { get; set; }
}

public sealed class OriginalLevelCurveRecord
{
    public int Index { get; set; }

    public string Id { get; set; } = "";

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public int CountByte { get; set; }

    public List<OriginalLevelCurveEntry> Levels { get; set; } = new();
}

public sealed class OriginalLevelCurveEntry
{
    public int Level { get; set; }

    public int BattlePower { get; set; }

    public int Experience { get; set; }

    public int Health { get; set; }

    public int Ki { get; set; }

    public int Rage { get; set; }
}

public sealed class OriginalEncounterGroupRecord
{
    public int Index { get; set; }

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public List<int> RawSlots { get; set; } = new();

    public List<int?> Slots { get; set; } = new();
}

public sealed class OriginalMapEncounterTable
{
    public int Index { get; set; }

    public int Pointer { get; set; }

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public List<int> GroupIndexes { get; set; } = new();
}

public sealed class OriginalSupportScriptReport
{
    public int SharedDispatcherPcOffset { get; set; }

    public int SharedDispatcherIdaAddress { get; set; }

    public List<int> DispatchSignaturePcOffsets { get; set; } = new();

    public List<int> InlineDispatcherCallPcOffsets { get; set; } = new();

    public List<int> StateIncrementPcOffsets { get; set; } = new();

    public List<int> PuarEventFlagBit3PcOffsets { get; set; } = new();

    public List<int> KaioEventFlagBit5PcOffsets { get; set; } = new();

    public List<OriginalItemUseScriptRecord> ItemScripts { get; set; } = new();

    [JsonIgnore]
    public int DispatchSignatureCount => DispatchSignaturePcOffsets.Count;
}

public sealed class OriginalItemUseScriptRecord
{
    public int Pointer { get; set; }

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public List<int> ItemIndexes { get; set; } = new();

    public bool DispatcherVerified { get; set; }

    public List<OriginalVmHandlerPointerReport> StateHandlers { get; set; } = new();

    public List<OriginalItemUseHandlerSummaryReport> HandlerSummaries { get; set; } = new();
}

public sealed class OriginalItemUseHandlerSummaryReport
{
    public int ScriptPointer { get; set; }

    public int StateIndex { get; set; }

    public int Pointer { get; set; }

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public int ScanLength { get; set; }

    public List<string> Tags { get; set; } = new();

    public List<string> Reads { get; set; } = new();

    public List<string> Writes { get; set; } = new();

    public List<string> Calls { get; set; } = new();

    public List<string> PatternMatches { get; set; } = new();
}

public sealed class OriginalMessageFlowReport
{
    public string QueueBase { get; set; } = "";

    public string SelectorByte { get; set; } = "";

    public string WaitMarkerByte { get; set; } = "";

    public string QueueCursorLowByte { get; set; } = "";

    public string QueueCursorHighByte { get; set; } = "";

    public string ControlStateByte { get; set; } = "";

    public int SelectorToControlStatePcOffset { get; set; }

    public int SelectorToControlStateIdaAddress { get; set; }

    public int MessageControlDispatcherPcOffset { get; set; }

    public int MessageControlDispatcherIdaAddress { get; set; }

    public int MessageSelectorDispatcherPcOffset { get; set; }

    public int MessageSelectorDispatcherIdaAddress { get; set; }

    public int MessageQueueHelperPcOffset { get; set; }

    public int MessageQueueHelperIdaAddress { get; set; }

    public OriginalVmPointerTableReport ControlStateHandlerTable { get; set; } = new();

    public OriginalVmPointerTableReport SelectorHandlerTable { get; set; } = new();

    public List<int> SelectorToControlStates { get; set; } = new();
}

public sealed class OriginalEconomyReport
{
    public List<OriginalMechanicFieldReport> Fields { get; set; } = new();

    public List<OriginalMechanicSiteReport> Sites { get; set; } = new();

    public List<string> ImplementationRules { get; set; } = new();
}

public sealed class OriginalBattleEventTokenReport
{
    public List<OriginalMechanicFieldReport> RuntimeFields { get; set; } = new();

    public List<OriginalTokenRoleReport> TokenRoles { get; set; } = new();

    public List<OriginalMechanicSiteReport> Sites { get; set; } = new();

    public List<OriginalMechanicPatternReport> PatternMatches { get; set; } = new();

    public List<string> ImplementationRules { get; set; } = new();
}

public sealed class OriginalScriptedActorInjectionReport
{
    public List<OriginalMechanicFieldReport> Fields { get; set; } = new();

    public List<OriginalActorRoleReport> ActorRoles { get; set; } = new();

    public List<OriginalMechanicSiteReport> Sites { get; set; } = new();

    public List<OriginalMechanicPatternReport> PatternMatches { get; set; } = new();

    public List<string> ImplementationRules { get; set; } = new();
}

public sealed class OriginalCampaignVmReport
{
    public string Note { get; set; } = "";

    public List<OriginalRomOffsetReport> MessageControlDispatcherSignatures { get; set; } = new();

    public List<OriginalRomOffsetReport> MessageSelectorHandlerDispatcherSignatures { get; set; } = new();

    public List<OriginalRomOffsetReport> PhaseDispatcherSignatures { get; set; } = new();

    public List<OriginalRomOffsetReport> SubphaseDispatcherSignatures { get; set; } = new();

    public List<OriginalRomOffsetReport> MessageProducerSignatures { get; set; } = new();

    public List<OriginalRomOffsetReport> MessageQueueBoundaryResetSignatures { get; set; } = new();

    public List<OriginalMechanicSiteReport> KnownSites { get; set; } = new();

    public List<OriginalVmPointerTableReport> KnownPointerTables { get; set; } = new();

    public List<OriginalMechanicPatternReport> StateAccessPatterns { get; set; } = new();

    public List<OriginalCampaignBranchRuleReport> BranchRules { get; set; } = new();

    public List<OriginalCampaignBranchTargetReport> BranchTargets { get; set; } = new();

    public List<OriginalCampaignPhaseHandlerReport> PhaseHandlers { get; set; } = new();
}

public sealed class OriginalMechanicFieldReport
{
    public string Field { get; set; } = "";

    public string Meaning { get; set; } = "";
}

public sealed class OriginalTokenRoleReport
{
    public string Token { get; set; } = "";

    public string Meaning { get; set; } = "";
}

public sealed class OriginalActorRoleReport
{
    public string ActorId { get; set; } = "";

    public string Role { get; set; } = "";
}

public sealed class OriginalMechanicSiteReport
{
    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public string Label { get; set; } = "";

    public string Kind { get; set; } = "";

    public List<string> Fields { get; set; } = new();

    public string Mechanic { get; set; } = "";

    public string RemakeRule { get; set; } = "";

    public int SignatureLength { get; set; }

    public bool Verified { get; set; }
}

public sealed class OriginalMechanicPatternReport
{
    public string Label { get; set; } = "";

    public string PatternHex { get; set; } = "";

    public List<int> PcOffsets { get; set; } = new();

    [JsonIgnore]
    public int Count => PcOffsets.Count;
}

public sealed class OriginalCampaignBranchRuleReport
{
    public int SourcePcOffset { get; set; }

    public int SourceIdaAddress { get; set; }

    public string Condition { get; set; } = "";

    public string StateByte { get; set; } = "";

    public int? MatchValue { get; set; }

    public int TargetPcOffset { get; set; }

    public int TargetIdaAddress { get; set; }

    public string Mechanic { get; set; } = "";

    public int SignatureLength { get; set; }

    public bool Verified { get; set; }
}

public sealed class OriginalCampaignBranchTargetReport
{
    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public string SourceCondition { get; set; } = "";

    public string Summary { get; set; } = "";

    public List<string> Reads { get; set; } = new();

    public List<string> Writes { get; set; } = new();

    public List<string> Calls { get; set; } = new();

    public int SignatureLength { get; set; }

    public bool Verified { get; set; }
}

public sealed class OriginalCampaignPhaseHandlerReport
{
    public string PointerTableLabel { get; set; } = "";

    public string StateByte { get; set; } = "";

    public List<int> TableIndexes { get; set; } = new();

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public string Summary { get; set; } = "";

    public List<string> Reads { get; set; } = new();

    public List<string> Writes { get; set; } = new();

    public List<string> Calls { get; set; } = new();

    public int SignatureLength { get; set; }

    public bool Verified { get; set; }
}

public sealed class OriginalRomOffsetReport
{
    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }
}

public sealed class OriginalVmPointerTableReport
{
    public string Label { get; set; } = "";

    public string StateByte { get; set; } = "";

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public int BankIndex { get; set; }

    public List<OriginalVmHandlerPointerReport> Handlers { get; set; } = new();
}

public sealed class OriginalVmHandlerPointerReport
{
    public int Index { get; set; }

    public int Pointer { get; set; }

    public int PcOffset { get; set; }

    public int IdaAddress { get; set; }

    public int ScanLength { get; set; }

    public string PreviewHex { get; set; } = "";

    public List<string> PatternMatches { get; set; } = new();

    public List<string> Reads { get; set; } = new();

    public List<string> Writes { get; set; } = new();

    public List<string> Calls { get; set; } = new();
}
