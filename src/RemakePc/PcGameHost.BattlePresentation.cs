using System.Numerics;
using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private readonly byte[] battlePixels=new byte[PcBattleRenderer.Width*PcBattleRenderer.Height*4];
    private Texture2D battleSurface;
    private bool battleSurfaceReady;
    private Texture2D nativeCaptionSurface;
    private bool nativeCaptionSurfaceReady;
    private void DrawNativeBattle()
    {
        if (OriginalBattleUiAvailable && (!session.ScouterScanning || content.Data.BattleUi?.Scouter is not null)) { DrawOriginalBattleUi(); return; }
        var pixels=PcBattleRenderer.Render(session,activePlayer,selectedTarget,battlePixels);
        if(!battleSurfaceReady){battleSurface=Texture(pixels,PcBattleRenderer.Width,PcBattleRenderer.Height);battleSurfaceReady=true;}
        else unsafe{fixed(byte* p=pixels)Raylib.UpdateTexture(battleSurface,p);}
        Raylib.DrawTexturePro(battleSurface,new(0,0,256,128),new(256,112,768,384),Vector2.Zero,0,Color.White);
        var hud=session.BattleHud;var party=hud.Party;var enemies=hud.Enemies;
        var gap=Math.Min(90,360/Math.Max(1,party.Length));
        for(var i=0;i<party.Length;i++)Fighter(party[i],45,122+i*gap,party.Length>4?12:16,party.Length>4?15:22);
        for(var i=0;i<enemies.Length;i++)if(!enemies[i].Unavailable)DrawEnemy(enemies[i],1050,125+i*70);
        if(session.ActiveSuperSaiyan is not null)
        {
            if(PcSuperSaiyanRenderer.Caption(session) is{} caption)
            {
                var im=content.Image(caption);if(!textures.TryGetValue(caption,out var texture))textures[caption]=texture=Texture(content.Pixels(caption),im.Width,im.Height);
                Raylib.DrawTexturePro(texture,new(0,0,144,48),new(424,541,432,144),Vector2.Zero,0,Color.White);
            }
            return;
        }
        var a=content.Data.BattleArtwork!;
        for(var i=0;i<session.State.Hand.Count;i++)
        {
            var x=165+i*195;var card=session.State.Hand[i];var used=(session.InKingKaiTraining||session.InGravityTraining||session.InPiccoloTraining)&&session.State.Battle.UsedCards.Contains(i);
            var w=a.CardWidth*3/2;var h=a.CardHeight*3/2;
            Raylib.DrawRectangle(x-5,525,w+10,h+10,i==selectedCard?Accent:Panel);
            if(used){Text("Used",x,560,17);continue;}
            var id=a.Cards[PcBattleArtwork.CardIndex(card.Attack,card.Defense,card.Style)];var im=content.Image(id);
            if(!textures.TryGetValue(id,out var texture))textures[id]=texture=Texture(content.Pixels(id),im.Width,im.Height);
            Raylib.DrawTexturePro(texture,new(0,0,im.Width,im.Height),new(x,530,w,h),Vector2.Zero,0,Color.White);
        }
        if (session.NativeBattleCaption() is { } captionPixels)
        {
            if (!nativeCaptionSurfaceReady)
            {
                nativeCaptionSurface = Texture(captionPixels, 144, 48);
                nativeCaptionSurfaceReady = true;
            }
            else Upload(nativeCaptionSurface, captionPixels);
            Raylib.DrawRectangle(424, 541, 432, 144, Panel);
            Raylib.DrawTexturePro(nativeCaptionSurface, new(0, 0, 144, 48),
                new(424, 541, 432, 144), Vector2.Zero, 0, Color.White);
        }
    }
}
