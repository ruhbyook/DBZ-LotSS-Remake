namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSave
{
    internal PcSave CopyFriezaRevealView(PcBattleState battle)
    {
        var view=(PcSave)MemberwiseClone();
        view.Phase=PcPhase.Battle;view.Battle=battle;
        view.Hand=Hand.Take(Story!.CopyFrieza!.RevealHandCount??Hand.Count).ToList();
        return view;
    }
}
public sealed partial class PcSession
{
    internal PcSession CopyFriezaRevealView()
    {
        var n=State.Story!.CopyFrieza!;
        var battle=new PcBattleState{Encounter=88,Round=n.CompletedRounds+1,Enemies=[n.Opponent!]};
        return new PcSession(Content,State.CopyFriezaRevealView(battle));
    }
}
public static class PcCopyFriezaRenderer
{
    public static byte[] Render(PcSession s,int width,int height)
    {
        var n=s.State.Story!.CopyFrieza!;
        var imite=n.Phase is PcCopyFriezaPhase.ImiteIn or PcCopyFriezaPhase.ImiteHold;
        var stage=imite?"imite-in":"frieza-out";
        var frame=n.Phase is PcCopyFriezaPhase.TimedWait or PcCopyFriezaPhase.ImiteHold?14:n.RevealCadence==1?n.Timer/2:n.Timer;
        var original=PcBattleUiRenderer.RenderCopyFriezaReveal(s.CopyFriezaRevealView(),
            PcCopyFriezaArtIds.Battle(stage,Math.Clamp(frame,0,14)));
        if(width==PcBattleUiRenderer.Width&&height==PcBattleUiRenderer.Height)return original;
        var pixels=new byte[checked(width*height*4)];
        for(var y=0;y<height;y++)for(var x=0;x<width;x++)
        {
            var at=(y*width+x)*4;pixels[at+3]=255;
            if(x<PcBattleUiRenderer.Width&&y<PcBattleUiRenderer.Height)
                original.AsSpan((y*PcBattleUiRenderer.Width+x)*4,4).CopyTo(pixels.AsSpan(at,4));
        }
        return pixels;
    }
}
public static partial class PcFieldRenderer
{
    private static string CopyFriezaNpcImage(PcSession s,PcCopyFriezaState n)
    {
        var pose=(s.CopyFriezaFieldClock(n)&16)!=0?1:0;
        if(n.RevealCadence==2)return n.Phase switch
        {
            PcCopyFriezaPhase.FriezaOut=>PcCopyFriezaArtIds.Field("frieza-out",Math.Clamp((n.Timer-3)/3,0,14),pose),
            PcCopyFriezaPhase.AfterFrieza=>PcCopyFriezaArtIds.Field("frieza-out",14,pose),
            PcCopyFriezaPhase.PuffIn=>n.Timer<2?PcCopyFriezaArtIds.Puff(pose):PcCopyFriezaArtIds.Field("puff-in",(n.Timer-2)/2,pose),
            PcCopyFriezaPhase.PuffHold=>PcCopyFriezaArtIds.Puff(pose),
            PcCopyFriezaPhase.PuffOut=>n.Timer<2?PcCopyFriezaArtIds.Puff(pose):PcCopyFriezaArtIds.Field("puff-out",(n.Timer-2)/2,pose),
            >=PcCopyFriezaPhase.AfterRise=>PcCopyFriezaArtIds.Field("puff-out",14,pose),
            _=>$"field/npc/1/12/29/{pose}"
        };
        return n.Phase switch
        {
            PcCopyFriezaPhase.FriezaOut=>PcCopyFriezaArtIds.Field("frieza-out",n.Timer,pose),
            PcCopyFriezaPhase.AfterFrieza=>PcCopyFriezaArtIds.Field("frieza-out",14,pose),
            PcCopyFriezaPhase.PuffIn=>PcCopyFriezaArtIds.Field("puff-in",n.Timer,pose),
            PcCopyFriezaPhase.PuffOut=>PcCopyFriezaArtIds.Field("puff-out",n.Timer,pose),
            PcCopyFriezaPhase.PuffHold=>PcCopyFriezaArtIds.Field("puff-in",14,pose),
            >=PcCopyFriezaPhase.PuffHold=>PcCopyFriezaArtIds.Puff(pose),
            _=>$"field/npc/1/12/29/{pose}"
        };
    }
    private static byte[] ComposeCopyFriezaReturn(PcSession session,byte[] field,int width,int height)
    {
        if(session.CopyFriezaReturnFrame is not{} frame)return field;
        if(frame<34)
        {
            var caption=session.State.Story!.CopyFrieza!.ExitCaption;
            if(caption is null||width!=256)return PcBoboReturnRenderer.Fade(field,0);
            var picture=session.RenderResultCaption(caption,showPortrait:false);
            if(picture.Length>field.Length)picture=picture[..field.Length];
            else if(picture.Length<field.Length){var expanded=(byte[])field.Clone();picture.CopyTo(expanded,0);picture=expanded;}
            return PcBoboReturnRenderer.Fade(picture,Math.Clamp(16-frame,0,15));
        }
        var brightness=frame<182?0:frame<215?session.Data.TrainingJourney.FieldEntryBrightness[frame-182]:15;
        return PcBoboReturnRenderer.Fade(field,brightness);
    }

}
