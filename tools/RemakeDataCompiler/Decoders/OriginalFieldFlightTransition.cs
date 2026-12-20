using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>Flight transition motion from 01:89C7 and 01:8F81, without the original menu.</summary>
public sealed class OriginalFieldFlightTransition(OriginalEffectData data, EffectVmMemory memory)
{
    public bool Active { get; private set; }
    public bool Landing { get; private set; }
    internal void Restore(bool active, bool landing)
    {
        if (active && (memory.ReadByte(0xD68) > 6 || (memory.ReadByte(0x1BC) & 15) != 2))
            throw new InvalidDataException("Invalid saved flight transition.");
        Active = active; Landing = landing;
    }
    private int B(int address) => memory.ReadByte(address);
    private int W(int address) => memory.ReadWord(address);
    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);

    // Terrain/object clearance and scene eligibility are the caller's responsibility.
    public void Begin(bool landing)
    {
        if (Active || (B(0x1BC) & 15) != (landing ? 1 : 0)) throw new InvalidOperationException("Flight transition cannot start in this state.");
        Landing = landing; Active = true; B(0xD68, 0); B(0x59, 0);
    }

    public void Tick()
    {
        if (!Active) return;
        var stage = B(0xD68);
        switch (stage)
        {
            case 0:
                B(0x1BC, 0x82); W(0xD5A, W(0x1A2));
                W(0x5B, W(0x1A4) - (Landing ? 0 : 24));
                W(0xD5C, W(0x1A4) - (Landing ? 24 : 0));
                if (Landing) SetStoppedPose(2);
                else B(0xD8A, Math.Min((B(0xD8A) + 1) & 255, 15));
                B(0xD68, 1); break;
            case 1:
                if (Landing) { B(0xD8A, B(0xD8A) - 1); if (B(0xD8A) == 0) B(0xD8A, 1); }
                Wait(16); break;
            case 2:
                if (Landing)
                {
                    if ((B(0x4F) & 1) == 0) break;
                    W(0xD5C, W(0xD5C) + 1);
                    if (W(0xD5C) >= ((W(0x5B) - 8) & 65535)) { B(0xD68, 4); SetWalkingPose(); }
                }
                else
                {
                    W(0xD5C, W(0xD5C) - 1);
                    if (W(0xD5C) < ((W(0x5B) + 16) & 65535)) { SetStoppedPose(0); B(0xD68, 4); }
                }
                break;
            case 3: Wait(Landing ? 2 : 16); break;
            case 4:
                if ((B(0x4F) & 1) == 0) break;
                W(0xD5C, W(0xD5C) + (Landing ? 1 : -2));
                if (Landing ? B(0xD5C) == B(0x5B) : W(0xD5C) < W(0x5B)) { B(0xD68, 5); W(0x5B, 0); }
                break;
            case 5: Wait(Landing ? 2 : 16); break;
            case 6:
                B(0x1BC, Landing ? 0x80 : 0xA1);
                // These are byte stores in the original, retaining each speed's high byte.
                B(0xD55, Landing ? 1 : 2); B(0xD57, Landing ? 1 : 2); B(0xD5E, 0);
                if (Landing) { B(0x1E7, B(0x1E7) & 0xFB); SetWalkingPose(); }
                else OriginalSoundQueue.Enqueue(memory, 0x0D);
                B(0xD68, 0); Active = false; break;
            default: throw new InvalidDataException("Undefined flight transition stage.");
        }
    }

    private void Wait(int frames)
    {
        B(0x59, B(0x59) + 1);
        if (B(0x59) >= frames) { B(0xD68, B(0xD68) + 1); B(0x59, 0); }
    }
    private void SetStoppedPose(int offset) => B(0x1E3, data.ReadByte(0x0183BD + B(0xD59) * 3) + offset);
    private void SetWalkingPose() => B(0x1E3, data.ReadByte(0x0183A8 + B(0xD59) * 2));
}
