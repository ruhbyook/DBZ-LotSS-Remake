using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private PcBattlePresentation? finiteBodyAppearanceOwner;
    private PcNativeSelectedSkillMovie? finiteBodyAppearanceMovie;

    // Earlier unsupported attacks can leave only an isolated finite owner.
    // Replace its actor drawing privately, at that exact saved frame. Its HUD,
    // caption, audio, duration, exit handling and live gameplay stay owned by
    // the existing finite presentation. Never invent retained graphics history.
    internal byte[]? RenderFiniteBodyAppearance()
    {
        if(State.Battle is not{Presentation:{NativeHeader:null,NativeSkill:null,NativeGraphics:null,SkillClip:not null} p} battle ||
            battle.NativeSkills?.GetValueOrDefault(p.Event) is not{BodySwitch:{} body} request ||
            (request.EnemyAttacks?body.WorkingEnemy:body.WorkingPlayer).CardId!=98 ||
            Content.NativeBattleGraphics is not{} module)return null;
        if(!ReferenceEquals(finiteBodyAppearanceOwner,p))
        {
            var visual=request with{BodySwitch=body with{TimingVersion=0}};
            var built=PcNativeSelectedSkillMovie.Prepare(module,visual,0,0,NativeSelectedPreparationFrames);
            finiteBodyAppearanceOwner=p;
            finiteBodyAppearanceMovie=built.Movie is{} movie&&movie.Frames==p.Frames?movie:null;
        }
        return finiteBodyAppearanceMovie?.Render(p.Frame);
    }
}
