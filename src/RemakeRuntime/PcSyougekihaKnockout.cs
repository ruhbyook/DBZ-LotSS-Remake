using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // A legacy finite film has no resident exit. Reconstruct its graphics only,
    // then admit the shared A435/A9AA knockout tail at an identical picture.
    // This never calculates damage, debits resources or changes the event.
    private bool TryBeginFiniteSyougekihaNativeResult(PcBattleState battle,PcBattlePresentation previous)
    {
        if(FiniteSyougekihaMovieOwner(Content,battle,previous) && previous.NativeGraphics is{Exit:not null} shadow &&
            shadow.NativeFrames==previous.Frames)
            return TryBeginNativeResult(battle,previous,certifiedFiniteResult:true);
        if(!FiniteSyougekihaMovieOwner(Content,battle,previous) || !battle.Events[previous.Event].Ko ||
            battle.NativeSkills?.GetValueOrDefault(previous.Event) is not {Action:1,Effect:0x20,Header:{},Group:null} request ||
            !HasOrdinaryNativeResult(request,battle.Events[previous.Event]))return false;
        var module=Content.NativeBattleGraphics!;
        var build=PcNativeSelectedSkillMovie.Prepare(module,request,checked((ushort)(previous.PalettePhase??0)),
            checked((ushort)(previous.EffectPalettePhase??0)),NativeSelectedPreparationFrames);
        if(build.Movie is not{} movie || movie.Frames!=previous.Frames ||
            (movie.FinalGraphicsResidency.CreateMemory().ReadByte(0xB8)&0xC0)!=0xC0)return false;
        var completedFrame=previous.Frame;previous.Frame=previous.Frames-1;
        bool Same(ReadOnlySpan<byte> a,ReadOnlySpan<byte> b)
        {
            if(a.Length!=b.Length)return false;
            for(var i=0;i<a.Length;i++)if((i&3)!=3&&(a[i]>>3)!=(b[i]>>3))return false;
            return true;
        }
        bool matches;
        try
        {
            var lower=PcBattleRenderer.Render(this);var upper=PcBattleRenderer.RenderContinuationUpper(this);
            matches=Same(lower,movie.Render(movie.Frames-1)) && upper is not null &&
                Same(upper,movie.RenderFull(movie.Frames-1).Pixels.AsSpan(0,256*40*4));
        }
        finally { previous.Frame=completedFrame; }
        if(!matches)return false;
        var resident=battle.NativeGraphicsResidency;var unavailable=battle.NativeGraphicsResidencyUnavailable;
        // Finite viewport conversion did not load the full HUD portraits.
        // Drain actor uploads before those loaders reuse their scratch slots,
        // then retain each portrait's normal12/13 UI layout and VRAM tiles.
        var final=movie.FinalGraphicsResidency;var memory=final.CreateMemory();var video=final.CreateVideo();
        var uploads=new EffectVideoTransfers(module.Data,memory,video);
        uploads.ExecuteBlankingUpload();
        var portraits=new EffectBattlePortrait(module.Data,memory);
        portraits.RefreshLeft();uploads.ExecuteBlankingUpload();
        portraits.RefreshRight();uploads.ExecuteBlankingUpload();
        final=new(memory.Bytes.Span,video,final.CopyScreens(),final.CopyTiles());
        battle.NativeGraphicsResidency=PcBattleGraphicsResidency.Capture(Data.NativeBattleGraphics!.Sha256,final);
        battle.NativeGraphicsResidencyUnavailable=null;
        if(TryBeginNativeResult(battle,previous,certifiedFiniteResult:true))return true;
        battle.NativeGraphicsResidency=resident;battle.NativeGraphicsResidencyUnavailable=unavailable;
        return false;
    }
}
