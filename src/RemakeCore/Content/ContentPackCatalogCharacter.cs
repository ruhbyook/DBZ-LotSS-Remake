namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackCatalogCharacter
{
    public ContentPackCatalogCharacter(
        string id,
        string role,
        int hp,
        int ki,
        int attack,
        int defense,
        int speed,
        IReadOnlyList<string> cardRefs,
        IReadOnlyList<string> actionRefs,
        int attackCount,
        IReadOnlyList<string> tags)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        Id = id;
        Role = role;
        Hp = hp;
        Ki = ki;
        Attack = attack;
        Defense = defense;
        Speed = speed;
        CardRefs = cardRefs.ToArray();
        ActionRefs = actionRefs.ToArray();
        AttackCount = attackCount;
        Tags = tags.ToArray();
    }

    public string Id { get; }

    public string Role { get; }

    public int Hp { get; }

    public int Ki { get; }

    public int Attack { get; }

    public int Defense { get; }

    public int Speed { get; }

    public IReadOnlyList<string> CardRefs { get; }

    public IReadOnlyList<string> ActionRefs { get; }

    public int AttackCount { get; }

    public IReadOnlyList<string> Tags { get; }
}
