namespace DbzLotss.RemakeRuntime;
public static class PcFirstFriezaRenderer
{
    public static byte[] Render(PcSession s)
    {
        var n=s.State.Story!.Frieza!;
        if(n.Phase==PcFirstFriezaPhase.TimedIntro)return s.Data.TimedFriezaCinematic is null?PcFieldRenderer.Render(s):PcTimedFriezaCinematic.Render(s.Content,n.Timer);
        if(n.Phase==PcFirstFriezaPhase.Fusion)return n.FusionCadence==1?s.Data.FirstFrieza.FusionFilm!.Pictures[s.Data.FirstFrieza.FusionFilm.Frames[n.Frame]].ToArray():s.Content.Pixels(s.Data.FirstFrieza.FusionFrames[n.Frame]).ToArray();
        if(n.FusionCadence==1)
        {
            var field=PcFieldRenderer.Render(s,height:239,displayClock:s.NailFusionDrawClock);
            if(n.Phase==PcFirstFriezaPhase.BeforeFusion&&n.Timer<11)
            {
                var page=s.Data.Messages.Single(m=>m.Id==254).Operations.Last(o=>o.Pages is{Length:>0}).Pages!.Last();
                if(n.Timer>0)page=page with{Text=""};
                if(n.Timer==10)page=page with{Portrait=null,Family=2};
                return PcDialogueRenderer.ComposePage(s,field,page,displayFrame:s.NailFusionDrawClock,continuation:n.Timer==0);
            }
            return n.Phase==PcFirstFriezaPhase.FusionReturn?PcBoboReturnRenderer.Fade(field,s.Data.FirstFrieza.FusionFilm!.ReturnBrightness[n.Timer]):field;
        }
        var caption=n.Phase is PcFirstFriezaPhase.CaptionFadeIn or PcFirstFriezaPhase.Caption or PcFirstFriezaPhase.CaptionExit or PcFirstFriezaPhase.ResumeCaptionFadeIn or PcFirstFriezaPhase.ResumeCaption or PcFirstFriezaPhase.ResumeCaptionExit;
        var result=caption?new byte[256*239*4]:PcFieldRenderer.Render(s,height:239);
        if(caption)for(var i=3;i<result.Length;i+=4)result[i]=255;
        var brightness=n.Phase switch{PcFirstFriezaPhase.CaptionFadeOut or PcFirstFriezaPhase.CaptionExit or PcFirstFriezaPhase.FusionFadeOut or PcFirstFriezaPhase.ResumeFadeOut or PcFirstFriezaPhase.ResumeCaptionExit=>15-s.Data.TrainingJourney.FieldEntryBrightness[n.Timer],PcFirstFriezaPhase.CaptionFadeIn or PcFirstFriezaPhase.ArrivalFade or PcFirstFriezaPhase.FusionReturn or PcFirstFriezaPhase.ResumeCaptionFadeIn or PcFirstFriezaPhase.ResumeFieldFade=>s.Data.TrainingJourney.FieldEntryBrightness[n.Timer],_=>15};
        if(brightness!=15)for(var i=0;i<result.Length;i+=4)for(var c=0;c<3;c++)result[i+c]=(byte)(result[i+c]*brightness/15);return result;
    }
}
