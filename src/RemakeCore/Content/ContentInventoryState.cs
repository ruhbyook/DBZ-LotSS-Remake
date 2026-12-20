namespace DbzLotss.RemakeCore.Content;

public sealed class ContentInventoryState
{
    private readonly Dictionary<string, int> itemQuantities = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, string>> equipment
        = new(StringComparer.OrdinalIgnoreCase);

    public ContentInventoryState(string packId)
    {
        RequireOptionalId(packId, nameof(packId));
        PackId = packId;
    }

    public string PackId { get; }

    public long Currency { get; private set; }

    public IReadOnlyDictionary<string, int> Items => itemQuantities;

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Equipment
        => equipment.ToDictionary(
            entry => entry.Key,
            entry => (IReadOnlyDictionary<string, string>)entry.Value,
            StringComparer.OrdinalIgnoreCase);

    public static ContentInventoryState FromSaveState(ContentInventorySaveState saveState)
    {
        ArgumentNullException.ThrowIfNull(saveState);
        RequireOptionalId(saveState.PackId, nameof(saveState.PackId));
        if (saveState.Currency < 0)
        {
            throw new InvalidDataException("Inventory save currency cannot be negative.");
        }

        var state = new ContentInventoryState(saveState.PackId)
        {
            Currency = saveState.Currency
        };

        foreach (var (itemRef, quantity) in saveState.Items)
        {
            if (quantity < 0)
            {
                throw new InvalidDataException($"Inventory item quantity cannot be negative for '{itemRef}'.");
            }

            if (quantity > 0)
            {
                state.SetItemQuantity(itemRef, quantity);
            }
        }

        if (saveState.Equipment is not null)
        {
            foreach (var (characterRef, slots) in saveState.Equipment)
            {
                RequireOptionalId(characterRef, nameof(characterRef));
                if (slots is null)
                {
                    continue;
                }

                var slotMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var (slot, itemRef) in slots)
                {
                    RequireOptionalId(slot, nameof(slot));
                    RequireOptionalId(itemRef, nameof(itemRef));
                    if (string.IsNullOrWhiteSpace(itemRef))
                    {
                        continue;
                    }

                    slotMap[slot] = itemRef;
                }

                if (slotMap.Count > 0)
                {
                    state.equipment[characterRef] = slotMap;
                }
            }
        }

        return state;
    }

    public ContentInventorySaveState CreateSaveState()
    {
        return new ContentInventorySaveState
        {
            PackId = PackId,
            Currency = Currency,
            Items = itemQuantities
                .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(item => item.Key, item => item.Value, StringComparer.OrdinalIgnoreCase),
            Equipment = equipment
                .OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    entry => entry.Key,
                    entry => entry.Value
                        .OrderBy(slot => slot.Key, StringComparer.OrdinalIgnoreCase)
                        .ToDictionary(slot => slot.Key, slot => slot.Value, StringComparer.OrdinalIgnoreCase),
                    StringComparer.OrdinalIgnoreCase)
        };
    }

    public int GetItemQuantity(string itemRef)
    {
        RequireId(itemRef, nameof(itemRef));
        return itemQuantities.TryGetValue(itemRef, out var quantity) ? quantity : 0;
    }

    public void AddCurrency(long amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Currency amount cannot be negative.");
        }

        Currency += amount;
    }

    public bool TrySpendCurrency(long amount)
    {
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Currency amount cannot be negative.");
        }

        if (Currency < amount)
        {
            return false;
        }

        Currency -= amount;
        return true;
    }

    public void AddItem(string itemRef, int quantity, int maxStack = int.MaxValue)
    {
        RequireId(itemRef, nameof(itemRef));
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Item quantity must be positive.");
        }

        if (maxStack <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxStack), "Max stack must be positive.");
        }

        var current = GetItemQuantity(itemRef);
        if (current + quantity > maxStack)
        {
            throw new InvalidOperationException(
                $"Adding {quantity} item(s) would exceed max stack {maxStack} for '{itemRef}'.");
        }

        itemQuantities[itemRef] = current + quantity;
    }

    public bool TryRemoveItem(string itemRef, int quantity)
    {
        RequireId(itemRef, nameof(itemRef));
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Item quantity must be positive.");
        }

        var current = GetItemQuantity(itemRef);
        if (current < quantity)
        {
            return false;
        }

        var next = current - quantity;
        if (next == 0)
        {
            itemQuantities.Remove(itemRef);
        }
        else
        {
            itemQuantities[itemRef] = next;
        }

        return true;
    }

    private void SetItemQuantity(string itemRef, int quantity)
    {
        RequireId(itemRef, nameof(itemRef));
        if (quantity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Item quantity cannot be negative.");
        }

        if (quantity == 0)
        {
            itemQuantities.Remove(itemRef);
        }
        else
        {
            itemQuantities[itemRef] = quantity;
        }
    }

    public bool IsEquipped(string characterRef, string slot)
    {
        RequireId(characterRef, nameof(characterRef));
        RequireId(slot, nameof(slot));
        return equipment.TryGetValue(characterRef, out var slots)
            && slots.ContainsKey(slot);
    }

    public string? GetEquippedItem(string characterRef, string slot)
    {
        RequireId(characterRef, nameof(characterRef));
        RequireId(slot, nameof(slot));
        return equipment.TryGetValue(characterRef, out var slots) && slots.TryGetValue(slot, out var itemRef)
            ? itemRef
            : null;
    }

    public IReadOnlyDictionary<string, string> GetEquippedItems(string characterRef)
    {
        RequireId(characterRef, nameof(characterRef));
        return equipment.TryGetValue(characterRef, out var slots)
            ? slots.ToDictionary(slot => slot.Key, slot => slot.Value, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public void Equip(string characterRef, string slot, string itemRef)
    {
        RequireId(characterRef, nameof(characterRef));
        RequireId(slot, nameof(slot));
        RequireId(itemRef, nameof(itemRef));

        if (GetItemQuantity(itemRef) <= 0)
        {
            throw new InvalidOperationException(
                $"Cannot equip '{itemRef}' on '{characterRef}': item is not in inventory.");
        }

        if (!TryRemoveItem(itemRef, 1))
        {
            throw new InvalidOperationException(
                $"Cannot equip '{itemRef}' on '{characterRef}': inventory removal failed.");
        }

        if (!equipment.TryGetValue(characterRef, out var slots))
        {
            slots = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            equipment[characterRef] = slots;
        }

        if (slots.TryGetValue(slot, out var displaced))
        {
            AddItem(displaced, 1);
        }

        slots[slot] = itemRef;
    }

    public string? Unequip(string characterRef, string slot)
    {
        RequireId(characterRef, nameof(characterRef));
        RequireId(slot, nameof(slot));

        if (!equipment.TryGetValue(characterRef, out var slots) || !slots.TryGetValue(slot, out var itemRef))
        {
            return null;
        }

        slots.Remove(slot);
        if (slots.Count == 0)
        {
            equipment.Remove(characterRef);
        }

        AddItem(itemRef, 1);
        return itemRef;
    }

    private static void RequireOptionalId(string id, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        RequireId(id, parameterName);
    }

    private static void RequireId(string id, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id, parameterName);
        if (!IsValidId(id))
        {
            throw new ArgumentException(
                "Ids must be 3-96 lowercase letters, digits, '.', '_' or '-', and start with a letter or digit.",
                parameterName);
        }
    }

    private static bool IsValidId(string id)
    {
        if (id.Length is < 3 or > 96 || !IsLowercaseIdStart(id[0]))
        {
            return false;
        }

        return id.Skip(1).All(IsLowercaseIdPart);
    }

    private static bool IsLowercaseIdStart(char value)
    {
        return value is >= 'a' and <= 'z' or >= '0' and <= '9';
    }

    private static bool IsLowercaseIdPart(char value)
    {
        return IsLowercaseIdStart(value) || value is '.' or '_' or '-';
    }
}
