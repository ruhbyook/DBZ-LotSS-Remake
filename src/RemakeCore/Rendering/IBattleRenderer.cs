namespace DbzLotss.RemakeCore.Rendering;

public interface IBattleRenderer
{
    void PlayAnimation(string animationId, string actorId);

    void PlaySound(string soundId);

    void ShowDamage(int amount, string targetActorId);

    void ApplyVisualTone(string toneId);
}
