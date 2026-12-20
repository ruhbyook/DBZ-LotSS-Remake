using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyFieldEntrances(PcContent content,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh entrance evidence.");
        Directory.CreateDirectory(output);var data=content.Data.FieldMarkers??throw new InvalidDataException("Missing entrance artwork.");
        var checks=0;var pictures=0;var futures=0;var travels=0;var contexts=new List<object>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        foreach(var map in content.Data.Maps)
        foreach(var marker in data.Maps[map.Id])
        {
            var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
            game.State.Map=map.Id;game.State.X=marker.X;game.State.Y=marker.Y+72;
            var before=game.Save();var picture=PcFieldRenderer.Render(game);
            Check(game.Save()==before,"Entrance rendering preserves gameplay.");
            var copy=PcSession.Restore(content,before);
            Check(copy.Save()==before&&PcFieldRenderer.Render(copy).SequenceEqual(picture),"Entrance saved picture resumes identically.");
            File.WriteAllBytes(Path.Combine(output,$"map-{map.Id}-marker-{marker.Id}.rgba224"),picture);pictures++;futures++;
            foreach(var axis in new[]{0,1})foreach(var edge in new[]{-1,0,254,255})
            {
                game.State.X=Math.Clamp(marker.X+(axis==0?128-edge:0),0,map.Width-1);
                game.State.Y=Math.Clamp(marker.Y+(axis==1?120-edge:72),0,map.Height-1);
                var viewX=Math.Clamp(game.State.X-128,0,map.Width-256);var viewY=Math.Clamp(game.State.Y-120,0,map.Height-224);
                var visible=marker.X-viewX>=0&&marker.X-viewX<255&&marker.Y-viewY>=0&&marker.Y-viewY<255;
                var entry=data.Images[marker.Image];var image=entry.Image;var inPicture=false;
                var atlas=content.Image(map.Atlas);
                for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
                {
                    var dx=marker.X-viewX-image.OriginX+xx;var dy=marker.Y-viewY-image.OriginY+yy;
                    if((uint)dx>=256||(uint)dy>=224||entry.Pixels[(yy*image.Width+xx)*4+3]==0)continue;
                    var wx=viewX+dx;var wy=viewY+dy+1;var tile=map.Tiles[wy/8*(map.Width/8)+wx/8];
                    var at=(tile/(atlas.Width/8)*8+wy%8)*atlas.Width+tile%(atlas.Width/8)*8+wx%8;
                    inPicture|=image.Priority![yy*image.Width+xx]>atlas.Priority![at];
                }
                visible&=inPicture;
                var marked=PcFieldRenderer.Render(game);byte[] unmarked;var rows=data.Maps[map.Id];
                try
                {
                    data.Maps[map.Id]=rows.Where(row=>row!=marker).ToArray();
                    unmarked=PcFieldRenderer.Render(game);
                }
                finally{data.Maps[map.Id]=rows;}
                Check(marked.SequenceEqual(unmarked)!=visible,$"Map{map.Id} marker{marker.Id} axis{axis} edge{edge}: original anchor culling and visible priority.");
            }
        }
        // Exercise actual walking at every source warp, including every small
        // cave room and the previously missing alternate-map links. Fixtures
        // set only the starting position; movement/collision/transition stay live.
        foreach(var map in content.Data.Maps.Where(map=>map.Id<48))
        foreach(var warp in map.Warps)
        {
            PcSession? moved=null;
            foreach(var offset in new[]{0,-1,1,-4,4,-7,7,-8,8,-15,15})
            {
                if(moved is not null)break;
                foreach(var direction in new[]{(0,-1),(0,1),(-1,0),(1,0)})
                {
                    var x=warp.X+((warp.Direction&128)!=0?offset:0);var y=warp.Y+((warp.Direction&128)==0?offset:0);
                    if(x<16||y<16||x>=map.Width-16||y>=map.Height-16)continue;
                    var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
                    game.State.Map=map.Id;game.State.X=x;game.State.Y=y;
                    // These are isolated assisted travel fixtures after each
                    // chapter's blocking event, not earned campaign progress.
                    if(map.Id==10)game.State.StoryFlags.Add("quest:20");
                    if(map.Id==16)game.State.StoryFlags.Add("quest:31");
                    game.Move(direction.Item1,direction.Item2);
                    if(game.State.Map!=map.Id){moved=game;break;}
                }
            }
            Check(moved is not null,$"Map{map.Id} warp{warp.X}/{warp.Y} is reachable by walking.");
            Check(moved!.State.Map==warp.DestinationMap&&moved.State.X==(warp.DestinationX&~7)&&moved.State.Y==(warp.DestinationY&~7),"Walking keeps exact original destination.");
            var saved=moved.Save();var copy=PcSession.Restore(content,saved);
            Check(copy.Save()==saved,"Arrival preserves a canonical saved future.");
            travels++;futures++;contexts.Add(new{Map=map.Id,warp.X,warp.Y,Destination=warp.DestinationMap});
        }
        using var host=new PcGameHost(content,"");
        Check(!host.opened&&!host.soundDevice&&!host.soundLoaded,"No game window or sound device.");
        return new{Passed=true,Checks=checks,Maps=data.Maps.Count,Entrances=data.Maps.Sum(pair=>pair.Value.Length),Pictures=pictures,SavedFutures=futures,WalkingTransitions=travels,Contexts=contexts,AssistedFixtures=true,NoGameWindow=true,NoAudioDevice=true};
    }
}
