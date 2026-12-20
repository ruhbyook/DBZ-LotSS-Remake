using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcMovementContactChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var source=new OriginalEffectData(rom);var checks=0;var futures=0;var vectors=0;var springs=0;var root=PcCapturePaths.Root(content,output);
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        PcSession Fixture(int map,int x,int y,int facing,bool flying=false)
        {
            var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.FieldTravel=null;game.State.Map=map;game.State.X=x;game.State.Y=y;game.State.Facing=facing;game.State.Flying=flying;
            game.State.EncounterDelay=255;game.State.StoryFlags.UnionWith(Enumerable.Range(0,256).Select(f=>$"quest:{f}"));
            return PcSession.Restore(content,game.Save());
        }
        void Step(PcSession g,Action<PcSession> input)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);input(g);input(copy);Check(copy.Save()==g.Save(),"Movement/contact has exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        // These two starts are beside the real springs, not inside the blocked
        // search cells used by the older isolated scene fixtures.
        foreach(var x in new[]{368,1904})
        {
            var game=Fixture(12,x-16,900,3);game.State.StoryFlags.Remove("quest:16");game.State.StoryFlags.Remove("quest:159");
            var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0xD59,3);memory.WriteByte(0x1BC,0);memory.WriteByte(0x1A1,0);memory.WriteWord(0x1A2,x-16);memory.WriteWord(0x1A4,900);
            var terrain=new OriginalFieldTerrain(source,new OriginalFieldMap(source,12),memory);
            for(var i=0;i<32;i++)
            {
                var expected=!terrain.CheckMovement().Blocked;
                if(expected)memory.WriteWord(0x1A2,memory.ReadWord(0x1A2)+1);
                var actual=false;Step(game,g=>actual=g.Move(1,0));
                if(actual!=expected||game.State.X!=memory.ReadWord(0x1A2))
                {File.WriteAllText(Path.Combine(root,"spring-walk-mismatch.pcsave.json"),game.Save());throw new InvalidOperationException($"Walking to spring{x}: source X{memory.ReadWord(0x1A2)},native X{game.State.X},sourceMoved{expected},nativeMoved{actual}");}
                if(!expected)break;
            }
            Check(game.State.X==x-8,"Source movement reaches the searchable spring boundary");
            Step(game,g=>g.Search());Check(game.State.Story?.Fairy is{} f&&f.Healing==(x==1904),"Actual walking and Search start the correct fairy owner");
            for(var i=0;game.State.Story is not null&&i<600;i++)
            {if(game.State.Dialogue?.WaitTicks>0)Step(game,g=>g.TickDialogue());else if(game.State.Dialogue is not null)Step(game,g=>g.AdvanceDialogue());else Step(game,g=>g.TickStory());}
            Check(game.State.Story is null&&(x==1904?game.QuestFlag(16):game.State.Map==26&&game.QuestFlag(159)),"Actually approached fairy completes healing/open-path flow");
            File.WriteAllText(Path.Combine(root,$"spring-walk-{x}.pcsave.json"),game.Save());springs++;
        }
        foreach(var mapId in new[]{0,2,9,11,12,13,26,27})
        {
            var map=content.Data.Map(mapId);var originalMap=new OriginalFieldMap(source,(byte)mapId);var picked=new Dictionary<byte,List<(int X,int Y)>>();
            for(var y=40;y<map.Height-40;y+=8)for(var x=40;x<map.Width-40;x+=8)
            {
                var kind=map.TerrainAt(x,y);if(kind==16||kind is>=64 and<128)continue;
                if(!picked.TryGetValue(kind,out var poses))picked[kind]=poses=[];if(poses.Count>=2)continue;
                if(map.Objects.Any(o=>Math.Abs(o.X-x)<40&&Math.Abs(o.Y-y)<40)||map.Npcs.Any(n=>Math.Abs(n.X-x)<40&&Math.Abs(n.Y-y)<40)||map.Warps.Any(w=>Math.Abs(w.X-x)<40&&Math.Abs(w.Y-y)<40))continue;
                poses.Add((x+2,y+2));
            }
            foreach(var point in picked.Values.SelectMany(p=>p))foreach(var direction in Enumerable.Range(0,4))foreach(var speed in new[]{1,2,4})
            {
                var game=Fixture(mapId,point.X,point.Y,direction,speed!=1);var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteWord(0x1A2,point.X);memory.WriteWord(0x1A4,point.Y);memory.WriteByte(0xD59,(byte)direction);memory.WriteByte(0x1BC,(byte)(speed==1?0:1));memory.WriteByte(0x1A1,0);
                var tile=new OriginalFieldTerrain(source,originalMap,memory).CheckMovement();if(tile.SceneRequested||tile.Script is not null)continue;
                var dx=direction==3?1:direction==2?-1:0;var dy=direction==0?1:direction==1?-1:0;var expected=!tile.Blocked;
                var moved=game.Move(dx,dy,fastFlight:speed==4);var ex=point.X+(expected?dx*speed:0);var ey=point.Y+(expected?dy*speed:0);
                Check(moved==expected&&game.State.Map==mapId&&game.State.Story is null&&game.State.X==ex&&game.State.Y==ey,$"Source precheck before displacement:map{mapId},point{point},dir{direction},speed{speed},source{ex}/{ey},native{game.State.X}/{game.State.Y}");
                if(vectors%37==0)Check(PcSession.Restore(content,game.Save()).Save()==game.Save(),"Terrain vector result remains a canonical save");vectors++;
            }
        }
        // Source bounds test the starting position. West/north admit the last
        // step from16; east/south stop at width/height minus16 before stepping.
        var boundsMap=content.Data.Map(0);
        foreach(var (x,y,direction) in new[]{(16,40,2),(15,40,2),(15,40,3),(40,16,1),(40,15,1),(40,15,0),(boundsMap.Width-16,40,3),(boundsMap.Width-17,40,3),(40,boundsMap.Height-16,0),(40,boundsMap.Height-17,0)})
        {
            var game=Fixture(0,x,y,direction,true);var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteWord(0x1A2,x);memory.WriteWord(0x1A4,y);memory.WriteByte(0xD59,(byte)direction);memory.WriteByte(0x1BC,1);
            var allowed=!new OriginalFieldTerrain(source,new OriginalFieldMap(source,0),memory).CheckMovement().Blocked&&(direction==2?x>=16:direction==1?y>=16:direction==3?x<boundsMap.Width-16:y<boundsMap.Height-16);
            var dx=direction==3?1:direction==2?-1:0;var dy=direction==0?1:direction==1?-1:0;var moved=false;Step(game,g=>moved=g.Move(dx,dy,fastFlight:true));
            Check(moved==allowed&&game.State.X==x+(allowed?dx*4:0)&&game.State.Y==y+(allowed?dy*4:0),"Source directional edge bounds and four-pixel flight displacement");
        }
        // Actual post-Ginyu original-controller capture lands at1839,677 and
        // enters map17 without another direction. Cover both the live landing
        // and older saves already released on that footprint.
        Check(source.ReadByte(0x009256)==0x9C&&source.ReadWord(0x009257)==0x0D59,"Original ordinary reconstruction clears arrival facing");
        foreach(var liveLanding in new[]{false,true})foreach(var facing in new[]{0,1,2,3})
        {
            var game=Fixture(16,1839,677,facing,liveLanding);
            var resources=JsonSerializer.Serialize(new{game.State.Party,game.State.StoredParty,game.State.Hand,game.State.Inventory,game.State.Zeni,game.State.AttackRandom,game.State.DefenseRandom});
            if(liveLanding)
            {
                Check(game.BeginFieldFlight(),"Cave approach permits normal public landing");
                for(var tick=0;game.FieldFlightActive;tick++)
                {Check(tick<129,"Landing completes finitely");Step(game,g=>g.TickFieldFlight());}
                Check(!game.State.Flying,"Landing releases ordinary ground control");
            }
            Step(game,g=>Check(g.Move(0,0),"Idle field service enters the cave"));
            Check(game.State.Map==17&&game.State.X==384&&game.State.Y==32&&game.State.Facing==0,"Landing and old grounded save reach the original cave spawn without a direction");
            Check(resources==JsonSerializer.Serialize(new{game.State.Party,game.State.StoredParty,game.State.Hand,game.State.Inventory,game.State.Zeni,game.State.AttackRandom,game.State.DefenseRandom}),"Automatic entry grants or spends no fighter, card, money or random state");
        }
        foreach(var flying in new[]{false,true})
        {
            var game=Fixture(16,1839,flying?677:681,1,flying);var before=game.State.Ticks;
            Step(game,g=>Check(!g.Move(0,0),"Airborne or outside-footprint idle does not enter"));
            Check(game.State.Map==16&&game.State.X==1839&&game.State.Y==(flying?677:681)&&game.State.Ticks==before+1,"Idle entry respects the original landing and strict eight-pixel footprint");
        }
        return [$"Movement contact:{checks} checks/{vectors} original-source terrain/mode/direction vectors/{springs} actually walked spring interactions/{futures} saved futures pass. Both healing and open-path fairy flow,source before-displacement collision,three movement speeds anddirectional bounds use pure C# reference rules;no original CPU or audio device executes. Captures:{root}","Constructed starts are explicitly assisted components,not earned campaign credit. Broader collision/door/warp and actual-route continuation remain separate checks."];
    }
}
