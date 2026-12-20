using System.Reflection;
using System.Security.Cryptography;
using DbzLotss.RemakeDataCompiler;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
internal static class PcEscapeVisualChecks
{
    internal static object Run(PcContent c,byte[] rom,string output,bool baseline,int? familyFilter=null,bool medicalOnly=false)
    {
        if(File.Exists(output))throw new IOException("Preserve prior Escape visual evidence.");
        var folder=output+".files";Directory.CreateDirectory(folder);var checks=0;var frames=0;var futures=0;var compared=0;var wrong=0;var cases=new List<object>();var phaseErrors=new Dictionary<string,int>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        var source=new OriginalEffectData(rom);var sourceCache=new Dictionary<string,(byte[] Pixels,byte[] Priority)>();var transitionChecks=0;var routeChecks=0;var decorationCache=new Dictionary<string,bool[]>();
        foreach(var (family,map,identity,curve,door) in new[]{(0,0,0,0,-1),(1,9,9,1,-1),(2,1,1,2,-1),(0,58,0,0,0),(1,48,9,1,23),(2,51,1,2,63),(0,0,0,0,-2),(1,9,9,1,-2),(2,1,1,2,-2),(0,55,0,0,65),(1,55,9,1,65),(2,55,1,2,65)})foreach(var facing in new[]{0,1,2,3})foreach(var flying in new[]{false,true})
        {
            if(medicalOnly&&door!=65)continue;
            if(door==-2&&(flying||facing<2)||door>=0&&flying||familyFilter is{} filter&&family!=filter)continue;
            var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.State.Map=map;g.State.WorldPlayerGroup=family;g.State.X=map==1?128:384;g.State.Y=door==-2?40:map==1?128:384;g.State.Facing=facing;g.State.Flying=flying;g.State.Ticks=new[]{0,9,8,1}[facing];g.State.LastMovedTick=-1;g.State.FlightMotion=flying?new(){Direction=facing,Stopped=true,Turbo=false}:null;
            g.State.Party=[PcFighter.Create(c.Data,identity,curve,20)];g.State.Inventory=[new(22,64)];g.State.FieldTravel=new(){EntryMap=door>=0?c.Data.Rooms.Single(r=>r.Door==door).ExteriorMap:map,X=map==1?112:448,Y=map==1?128:448,BaseX=map==1?112:448,BaseY=map==1?128:448};
            if(door>=0){var room=c.Data.Rooms.Single(r=>r.Door==door);g.State.RoomDoor=door;g.State.X=room.SpawnX;g.State.Y=room.SpawnY;}
            Check(g.CanUseEscape(0),$"Actual Escape item is available family{family}/map{map}");g.UseFieldUtility(0);var retained=JsonSerializer.Serialize(new{g.State.Party,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni});
            OriginalFieldMap sourceMap=null!;OriginalFieldGraphics graphics=null!;var m=new EffectVmMemory(new byte[0x20000]);var sourceContext=(-1,-1);var spriteWriter=new OriginalSpriteLayoutWriter(source,m);var samples=0;var seen=new HashSet<string>();var localWrong=0;var ticks=0;PcZarbonReturnReference.FlightFrame[]? transitionFrames=null;var transitionIndex=0;PcZarbonReturnReference.RouteFrame[]? routeFrames=null;var routeIndex=0;
            while(g.State.Story?.Escape is{} e)
            {
                if(e.Phase==PcFieldEscapePhase.Depart&&e.Timer==0){routeFrames=PcZarbonReturnReference.Route(rom,13,g.State.X,g.State.Y,g.State.Facing,(int)g.FieldDrawClock);routeIndex=0;}
                var group=g.State.RoomDoor is{} roomDoor?c.Data.Rooms.Single(r=>r.Door==roomDoor).ObjectGroup:PcNormalNamekFieldArtwork.Active(g)?16:c.Data.Map(g.State.Map).ObjectGroup;
                if(sourceContext!=(g.State.Map,group)){sourceContext=(g.State.Map,group);sourceMap=new(source,(byte)g.State.Map);graphics=new(source,c.Data.Map(g.State.Map).Interior);m.WriteByte(0x1D2,family);m.WriteByte(0x1D3,group);m.WriteByte(0x1E2,family);graphics.LoadGroup((byte)family);graphics.LoadGroup((byte)group);graphics.LoadPalettes(m);}
                Check(++ticks<600,"Escape finishes within the source bounds");var clock=g.FieldDrawClock;var position=PcFieldRenderer.Camera(g);var drawMode="Walking";var flags=0x80;var t=e.Transition;var returning=e.Phase>=PcFieldEscapePhase.FadeIn;
                if(t is{Stage:>0}){drawMode="Scripted";flags=0x82;}
                else if(g.State.Flying||e.Phase is >=PcFieldEscapePhase.Depart and <PcFieldEscapePhase.FadeIn){drawMode="Flying";flags=flying&&e.Phase==PcFieldEscapePhase.Wait?0xA1:0xC1;}
                m.WriteWord(0x55,0);for(var n=0;n<512;n+=4)m.WriteByte(0x401+n,240);m.WriteByte(0x1BC,flags);m.WriteByte(0xD59,g.State.Facing);m.WriteByte(0x1E3,t is{Stage:>0}?t.Pose:c.Data.StandingPoses[g.State.Facing]);m.WriteWord(0x4F,(int)clock);m.WriteWord(0x33,position.X);m.WriteWord(0x35,position.Y);m.WriteWord(0x1A2,g.State.X);m.WriteWord(0x1A4,g.State.Y-e.DeparturePixels);m.WriteWord(0xD5A,g.State.X);m.WriteWord(0xD5C,g.State.Y-(t?.Offset??0));
                void Draw(int pose,int yy,int flip)
                {
                    var table=0x020000|source.ReadWord(0x028000+family*2);m.WriteWord(0,source.ReadWord(table+pose*2));m.WriteByte(2,2);m.WriteByte(3,flip);m.WriteByte(9,0);m.WriteByte(0x0E,240);m.WriteWord(0x0C,g.State.X);m.WriteWord(0x0A,yy);spriteWriter.Append(cameraRelative:true);
                }
                var mirror=g.State.Facing==3?64:0;var yy=g.State.Y-e.DeparturePixels;
                if(drawMode=="Scripted"){Draw(t!.Pose,g.State.Y-t.Offset-12,mirror);Draw(0,yy,mirror);}
                else if(drawMode=="Walking")Draw(source.ReadByte(0x008DF6+g.State.Facing),yy-(family==1?8:12),mirror);
                else
                {
                    var stopped=(flags&32)!=0;var phase=(clock&8)!=0?1:0;var pose=source.ReadByte(stopped?0x0183BD+g.State.Facing*3:0x0183B0+g.State.Facing*2)+phase;Draw(pose,yy-36+phase,mirror);
                    if((flags&64)!=0&&(clock&1)!=0)Draw(stopped?2:source.ReadByte(0x0183B8+g.State.Facing),yy-36+phase,source.ReadByte(0x0183A4+g.State.Facing));
                    if(stopped||(clock&1)!=0){var tile=sourceMap.Sample(g.State.X&0xFFE0,yy&0xFFE0);var meta=tile?.Metatile??m.ReadWord(0x736);var height=source.ReadByte(0x0186D8+((meta>>1)&15)+((meta>>2)&0xFF0));m.WriteByte(0x736,height);var disp=height==1?0:(height*4)&255;Draw(0,yy-disp+8+(height==0?2:0),mirror);}
                }
                if(t is{Stage:0}){transitionFrames=PcZarbonReturnReference.Transition(rom,c.Data,g.State.Facing,t.Landing,(int)clock);transitionIndex=0;}
                var cacheKey=$"{family}/{group}/"+Convert.ToHexString(SHA256.HashData(m.Bytes.Span.Slice(0x400,544)));
                if(!sourceCache.TryGetValue(cacheKey,out var sourceLayer))
                {
                var video=new OriginalVideoMemory(graphics.Vram.Span,m.Bytes.Span.Slice(0x200,512),m.Bytes.Span.Slice(0x400,544));sourceLayer=((byte[] Pixels,byte[] Priority))typeof(OriginalSpriteLayerRenderer).GetMethod("RenderWithPriority",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,new object?[]{video,(byte)0,224,null})!;sourceCache.Add(cacheKey,sourceLayer);
                }
                var reference=sourceLayer.Pixels;
                var layers=new PcFieldLayers();var saved=g.Save();typeof(PcFieldRenderer).GetMethod("RenderCore",BindingFlags.NonPublic|BindingFlags.Static)!.Invoke(null,new object?[]{g,256,224,false,false,null,layers});Check(g.Save()==saved,"Escape drawing is read-only");var atlas=c.Image(c.Data.Map(g.State.Map).Atlas);
                var decorationKey=$"{family}/{group}/{g.State.Map}/{position.X}/{position.Y}";
                if(!decorationCache.TryGetValue(decorationKey,out var decorations))
                {
                    decorations=new bool[256*224];
                    var objects=g.VisibleObjects.Where(o=>!string.IsNullOrEmpty(o.Image)).Select(o=>(o.Image!,o.X,o.Y));
                    if(c.Data.FieldMarkers?.Maps.TryGetValue(g.State.Map,out var markers)==true)objects=objects.Concat(markers.Select(o=>(o.Image,o.X,o.Y)));
                    if(g.State.Map==55&&g.State.RoomDoor is not null&&c.Data.HealingTankArt is{} tank)objects=objects.Concat(new[]{(tank.Images[family][0],128,g.HealingTankLidY),(tank.Images[family][1],128,84)});
                    foreach(var (id,ox,oy) in objects)
                    {
                        if(unchecked((ushort)(ox-position.X))>=255||unchecked((ushort)(oy-position.Y))>=255)continue;
                        var extra=c.Data.FieldMarkers?.Images.GetValueOrDefault(id);var image=extra?.Image??c.Image(id);var left=ox-position.X-image.OriginX;var top=oy-position.Y-image.OriginY;
                        for(var dy=Math.Max(0,top);dy<Math.Min(224,top+image.Height);dy++)for(var dx=Math.Max(0,left);dx<Math.Min(256,left+image.Width);dx++)decorations[dy*256+dx]=true;
                    }
                    decorationCache.Add(decorationKey,decorations);
                }
                var errors=0;var visible=0;var gameMap=c.Data.Map(g.State.Map);
                for(var y=0;y<224;y++)for(var x=0;x<256;x++)
                {
                    var at=(y*256+x)*4;if(reference[at+3]==0){if(layers.Sprites[at+3]!=0&&!decorations[at/4])errors++;continue;}var wx=position.X+x;var wy=position.Y+y+1;if((uint)wx>=gameMap.Width||(uint)wy>=gameMap.Height)continue;
                    var tile=gameMap.Tiles[wy/8*(gameMap.Width/8)+wx/8];var index=(tile/(atlas.Width/8)*8+wy%8)*atlas.Width+tile%(atlas.Width/8)*8+wx%8;
                    var priority=sourceLayer.Priority[at/4];if(priority<=(atlas.Priority?[index]??0)){if(layers.Sprites[at+3]!=0&&!decorations[at/4])errors++;continue;}
                    compared++;visible++;if(!reference.AsSpan(at,4).SequenceEqual(layers.Sprites.AsSpan(at,4)))errors++;
                }
                wrong+=errors;localWrong+=errors;phaseErrors[e.Phase.ToString()]=phaseErrors.GetValueOrDefault(e.Phase.ToString())+errors;
                if(errors!=0&&!baseline){File.WriteAllBytes(output+".failure-native.rgba",layers.Sprites);File.WriteAllBytes(output+".failure-source.rgba",reference);File.WriteAllText(output+".failure-save.json",saved);}
                if(!baseline)Check(errors==0,$"Escape source character mismatch family{family}/face{facing}/fly{flying}/{e.Phase}/timer{e.Timer}/pixels{e.DeparturePixels}/stage{t?.Stage}/offset{t?.Offset}: {errors} pixels");
                var key=e.Phase+"-"+(t?.Stage??0);if(facing==1&&!flying&&seen.Add(key)){File.WriteAllBytes(Path.Combine(folder,$"family{family}-door{door}-{key}.rgba"),PcFieldRenderer.Render(g));File.WriteAllBytes(Path.Combine(folder,$"family{family}-door{door}-{key}-source.rgba"),reference);File.WriteAllText(Path.Combine(folder,$"family{family}-door{door}-{key}.pcsave.json"),saved);}
                if(ticks%31==0){var copy=PcSession.Restore(c,saved);Check(copy.Save()==saved,"Escape canonical frame restore");Check(PcFieldRenderer.Render(copy).SequenceEqual(PcFieldRenderer.Render(g)),"Escape saved picture");g.TickStory();copy.TickStory();Check(g.Save()==copy.Save(),"Escape saved future");futures++;}else g.TickStory();
                if(routeFrames is not null){var expected=routeFrames[routeIndex++];Check((g.State.X,(g.State.Y-e.DeparturePixels)&65535,g.State.Facing)==(expected.X,expected.Y,expected.Facing)&&expected.Done==(e.Phase!=PcFieldEscapePhase.Depart),"Each source route setup, movement and end frame");routeChecks++;if(expected.Done)routeFrames=null;}
                if(t is not null&&transitionFrames is not null){var expected=transitionFrames[transitionIndex++];var actual=g.State.Story?.Escape?.Transition;Check(expected.Done?actual is null:actual is not null&&(actual.Stage,actual.Wait,actual.Offset,actual.Pose)==(expected.Stage,expected.Wait,expected.Offset,expected.Pose),"Every takeoff/landing pose, offset and wait matches source");transitionChecks++;if(expected.Done)transitionFrames=null;}
                if(e.Phase==PcFieldEscapePhase.FadeIn&&e.Timer==0)Check((g.FieldDrawClock&255)==0,"Reconstruction resets the source drawing clock low byte");
                frames++;samples++;
            }
            Check(PcSession.Restore(c,g.Save()).Save()==g.Save(),"Finished Escape save is canonical");
            Check(retained==JsonSerializer.Serialize(new{g.State.Party,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni}),"Escape preserves player resources");Check(!g.State.Flying&&g.State.Inventory.Count==0,"Escape consumes one item and returns walking control");cases.Add(new{Family=family,Map=map,Door=door,Facing=facing,Flying=flying,Frames=samples,IncorrectPixels=localWrong});
        }
        var result=new{Passed=baseline||wrong==0,Baseline=baseline,Checks=checks,Frames=frames,SourceOpaquePixels=compared,IncorrectPixels=wrong,PhaseErrors=phaseErrors,ExactSavedFutures=futures,SourceTransitionFrames=transitionChecks,SourceRouteFrames=routeChecks,UniqueSourcePictures=sourceCache.Count,IncludesUnoccupiedTransparentPixels=true,Cases=cases,NoPlayerWrites=true,NoGameWindow=true,NoAudioDevice=true,WholeHardwareFilmParityClaimed=false};File.WriteAllText(output,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
