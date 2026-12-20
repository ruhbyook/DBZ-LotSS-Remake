namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private void RestoreCartridgeFieldContext(PcCartridgeSlot slot)
    {
        int B(int address) => slot.ProgressByte(address);
        switch (State.Map)
        {
            case 1: case 3: case 5: case 7: case 11: case 16:
                RestoreCartridgeChapter(slot);break;
            case 0: case 2: case 9: case 10:
                // Ordinary Earth/early Namek fields reconstruct their objects
                // from map metadata/quest bits; no live script owner survives.
                break;
            case 22:
                // Same source-qualified neutral script35 boundary as the older
                // desktop importer, without fabricating its JSON/machine state.
                if (B(0x1D8) != 0x35 || B(0x1D2) != 1 ||
                    (State.RoomDoor is null ? B(0x1D3) : Data.Map(22).ObjectGroup) != 0x13 ||
                    (B(0x173) & 0x2E) != 0x0E || (B(0x183) & 1) != 0 || B(0x1B1) != 0 || B(0x1E4) > 12 ||
                    !State.StoredParty.Any(p => p.Curve == 2))
                    throw new InvalidDataException("This valid original map22 slot needs a later Frieza Continue owner that is not reconstructed yet.");
                break;
            case 24:
                // 03:E6CF/D428 restore the late chapter and suppress encounters
                // once quest8 is set. The saved payload really retains both the
                // cached104 body at2B00 and the waiting order at2AA0.
                State.FieldEncounterCount = null;
                State.ChaseField = new() { Encounters = QuestFlag(8) ? 0 : B(0x1B0), Repeats = B(0x1B1), Counter = 0 };
                if (QuestFlag(21)) State.NamekField = new() { GuardsComplete = true, RemovedNpcs = [100] };
                if (!QuestFlag(8)) break;
                if (B(0x1D8) != 0x3F || State.Party.Count != 1 || State.Party[0].Curve != 0)
                    throw new InvalidDataException("This valid original late-Namek slot has a different final-approach owner that is not reconstructed yet.");
                var cached = ReadCartridgeFighter(slot, 0x2B00, null); cached.FormationSlot = 0;
                var order = ReadCartridgeOrder(slot, 0x2AA0, 8);
                if (cached.Id != 104 || cached.Hp <= 0 || order.Length == 0 || order.Any(id => !State.StoredParty.Any(p => p.Curve == id)))
                    throw new InvalidDataException("Original late-Namek slot is missing its actual cached opponent or waiting party.");
                State.LateFriezaField = new() { Opponent = cached, Round = 4, ReadyOrder = order };
                break;
            default:
                throw new InvalidDataException($"This valid original map{State.Map} slot requires a Continue owner that is not reconstructed yet. The slot and original file are preserved.");
        }
    }
}
