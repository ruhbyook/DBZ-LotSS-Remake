namespace DbzLotss.RemakeRuntime;

// Script0A and Saiyan script11 share06:D461's combat-stage landing.
// It owns no combat orders, enemy or rewards; the earned roster stays intact.
public static class PcGokuArrivalRenderer
{
    public static bool Active(PcSession game)=>game.State.Phase==PcPhase.Field&&
        game.State.Story?.Scene is{Kind:PcEarlySceneKind.GokuArrival,Step:>=2 and <=6};
    public static byte[] Render(PcSession game)
    {
        if(!Active(game))throw new InvalidOperationException("No Goku landing dialogue.");
        var art=game.Data.BattleUi!;var result=new byte[256*239*4];
        if(art.PlanningBackgrounds?.TryDraw(game,result)!=true)
            throw new InvalidDataException("Missing original Goku landing background.");
        if(game.State.Story!.Scene!.Step>=3)
        {
        if(art.PlanningGround.TryGetValue(0,out var ground)&&PcPlanningFormation.GroundPosition(art,0,0) is{} groundAt)
        {
            var palette=art.PlanningPalettes[5];var rgba=new byte[ground.Indices.Length*4];
            for(var i=0;i<ground.Indices.Length;i++)
            {
                if(ground.Indices[i]==0)continue;var colour=palette[ground.Indices[i]];
                for(var channel=0;channel<3;channel++){var v=colour>>(channel*5)&31;rgba[i*4+channel]=(byte)(v<<3|v>>2);}
                rgba[i*4+3]=255;
            }
            Blit(rgba,ground.Width,8,groundAt.X,groundAt.Y);
        }
        var body=art.PlanningActors[0];var at=PcPlanningFormation.BodyPosition(art,0,0)!.Value;
        Blit(body.Pixels,body.Width,body.Height,at.X,at.Y);
        }
        Blit(CaptionWindow(game).Pixels,256,239,0,0);
        // The four-frame pause retains Gohan's already drawn portrait.
        if(game.State.Story!.Scene!.Step==4)
        {var portrait=game.Data.DialogueArtwork!.Portraits.Single(p=>p.Id==9);Blit(portrait.Pixels,portrait.Width,portrait.Height,16,183);}
        return result;
        void Blit(byte[] pixels,int width,int height,int left,int top)
        {
            for(var y=0;y<height;y++)for(var x=0;x<width;x++)
            {var dx=left+x;var dy=top+y;var a=(y*width+x)*4;if((uint)dx<256&&(uint)dy<239&&pixels[a+3]!=0)pixels.AsSpan(a,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}
        }
    }
    internal static PcDialogueWindow CaptionWindow(PcSession game)
        =>PcFinalFriezaDialogueRenderer.CaptionWindow(game);
}
