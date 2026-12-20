namespace DbzLotss.RemakeCore.Content;

public static class ContentEquipmentService
{
    public static void Equip(
        ContentPack pack,
        ContentInventoryState inventory,
        string characterRef,
        string itemRef)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentException.ThrowIfNullOrWhiteSpace(characterRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemRef);

        var character = pack.Characters.FirstOrDefault(
            candidate => string.Equals(candidate.Id, characterRef, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"Unknown character '{characterRef}'.");

        var item = pack.Items.FirstOrDefault(
            candidate => string.Equals(candidate.Id, itemRef, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"Unknown item '{itemRef}'.");

        if (!string.Equals(item.Kind, "equipment", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Item '{itemRef}' is not equipment (kind='{item.Kind}').");
        }

        if (string.IsNullOrWhiteSpace(item.EquipSlot))
        {
            throw new InvalidOperationException(
                $"Item '{itemRef}' has no equipSlot defined.");
        }

        _ = character;
        inventory.Equip(characterRef, item.EquipSlot, itemRef);
    }

    public static string? Unequip(
        ContentInventoryState inventory,
        string characterRef,
        string slot)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        return inventory.Unequip(characterRef, slot);
    }

    public static StatBlock GetEquipmentBonus(
        ContentPack pack,
        ContentInventoryState inventory,
        string characterRef)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentException.ThrowIfNullOrWhiteSpace(characterRef);

        var bonus = new StatBlock();
        var slots = inventory.GetEquippedItems(characterRef);
        if (slots.Count == 0)
        {
            return bonus;
        }

        foreach (var (_, itemRef) in slots)
        {
            var item = pack.Items.FirstOrDefault(
                candidate => string.Equals(candidate.Id, itemRef, StringComparison.OrdinalIgnoreCase));
            if (item is null)
            {
                continue;
            }

            bonus.Hp += item.StatModifiers.Hp;
            bonus.Ki += item.StatModifiers.Ki;
            bonus.Attack += item.StatModifiers.Attack;
            bonus.Defense += item.StatModifiers.Defense;
            bonus.Speed += item.StatModifiers.Speed;
        }

        return bonus;
    }
}
