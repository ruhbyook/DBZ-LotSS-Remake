namespace DbzLotss.RemakeRuntime;

public sealed partial class PcAudioMixer
{
    internal bool PlayOwnedEffect(string id, int position, object owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (position < 0) throw new ArgumentOutOfRangeException(nameof(position));
        var clip = bank.Clip(id);
        if (position >= clip.Frames || effects.Count == 8) return false;
        effects.Add(new(clip) { Position = position, Owner = owner });
        return true;
    }

    internal bool TransferEffectOwner(object previous, object next)
    {
        var voice = effects.LastOrDefault(voice => ReferenceEquals(voice.Owner, previous));
        if (voice is null) return false;
        voice.Owner = next;
        return true;
    }

    internal void StopOwnedEffect(object owner)
        => effects.RemoveAll(voice => ReferenceEquals(voice.Owner, owner));
}
