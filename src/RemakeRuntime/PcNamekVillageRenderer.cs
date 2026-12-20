namespace DbzLotss.RemakeRuntime;

public static class PcNamekVillageRenderer
{
    public static byte[] Render(PcSession game)
    {
        var owner=game.State.Story!.Village!;
        if(owner.Phase==PcVillagePhase.Pursuit)return PcNamekPursuitRenderer.Render(game);
        if(owner.Phase==PcVillagePhase.FirstBattle)return game.Content.Pixels(game.Data.NamekVillage.FirstBattleFrames[owner.Timer]).ToArray();
        if(owner.Phase==PcVillagePhase.SecondBattle)return game.Content.Pixels(game.Data.NamekVillage.SecondBattleFrames[owner.Timer]).ToArray();
        if(owner.Phase is PcVillagePhase.CatchDialogue or PcVillagePhase.RescueBoundary or PcVillagePhase.RescueUpload or PcVillagePhase.RescueNarration or PcVillagePhase.ReturnFade or PcVillagePhase.OutcomeDialogue)
        {
            var field=PcFieldRenderer.Render(game);
            if(owner.Phase==PcVillagePhase.ReturnFade){var returnBrightness=game.Data.TrainingJourney.FieldEntryBrightness[owner.Timer];for(var i=0;i<field.Length;i++)if((i&3)!=3)field[i]=(byte)(field[i]*returnBrightness/15);}
            return field;
        }
        var map=game.Data.Map(9);
        var x=Math.Clamp(owner.OriginX-128,0,map.Width-256);var y=Math.Clamp(owner.OriginY-120,0,map.Height-224);
        var result=PcFieldRenderer.RenderMap(game.Content,map,x,y+1,256,224,game.State.Ticks);
        if(owner.Phase==PcVillagePhase.Prelude)return PcFieldRenderer.Render(game);
        if(owner.Phase is PcVillagePhase.FriezaDialogue or PcVillagePhase.BattleFade or PcVillagePhase.PostAttackDialogue or PcVillagePhase.RescueFade)
        {
            void Sprite(string id,int xx,int yy)
            {var image=game.Content.Image(id);var pixels=game.Content.Pixels(id);for(var v=0;v<image.Height;v++)for(var u=0;u<image.Width;u++)
                {var dx=xx-image.OriginX+u;var dy=yy-image.OriginY+v;if((uint)dx>=256||(uint)dy>=224)continue;var at=(v*image.Width+u)*4;if(pixels[at+3]!=0)pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}}
            Sprite(game.Data.NamekVillage.SecondImage,128,owner.FloatY+56);Sprite(game.Data.NamekVillage.FirstImage,128,owner.FloatY);
        }
        var fade=game.Data.TrainingJourney.FieldEntryBrightness;
        var brightness=owner.Phase switch{PcVillagePhase.EntryFade or PcVillagePhase.BattleFade or PcVillagePhase.RescueFade=>15-fade[Math.Min(owner.Timer,32)],PcVillagePhase.FriezaDialogue or PcVillagePhase.PostAttackDialogue=>fade[owner.Timer==33?32:owner.Timer],_=>0};
        if(brightness<15)for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);
        return result;
    }
}
