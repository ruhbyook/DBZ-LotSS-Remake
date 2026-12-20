using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcRadarChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data.Radar!;var reference=new PcRadarReference(rom);var source=new OriginalEffectData(rom);var vectors=0;var projections=0;var futures=0;var guards=0;var rendered=0;var contexts=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Radar canonical save");command(g);command(copy);Check(g.Save()==copy.Save(),"Radar identical saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action<PcSession> command){var saved=g.Save();try{command(g);}catch(Exception e)when(e is ArgumentException or InvalidOperationException or InvalidDataException){Check(g.Save()==saved,"Radar refusal atomic");guards++;return;}throw new InvalidOperationException("Invalid Radar command accepted");}
        void Bad(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Invalid Radar save accepted");}
        Check(source.ReadWord(0x01DC1E+23*2)==0xEBE4&&source.ReadByte(0x01C584+23)==68,"Original Radar item/attribute");
        Check(Enumerable.Range(0,48).All(i=>data.MapGroups[i]==source.ReadByte(0x1AF60A+i))&&Enumerable.Range(0,24).All(i=>data.Radius[i]==source.ReadByte(0x1AF35F+i)),"All source map routes and circular clip widths");
        foreach(var map in Enumerable.Range(0,48))foreach(var owned in new[]{0,1,2,8,32,64,85,127})foreach(var flags in Enumerable.Range(0,8))
        {
            var origin=new PcRadarOrigin{X=1376,Y=784};var expected=reference.Resolve(map,null,848,1008,origin,owned,(flags&1)!=0,(flags&2)!=0,(flags&4)!=0);var actual=PcRadarRules.Resolve(data,map,null,848,1008,origin,owned,(flags&1)!=0,(flags&2)!=0,(flags&4)!=0)!;
            Check(actual.CenterX==expected.CenterX&&actual.CenterY==expected.CenterY&&actual.Points.SequenceEqual(expected.Points)&&actual.Origin!.X==expected.Origin!.X&&actual.Origin.Y==expected.Origin.Y,"Raw original world routing,carried-ball replacement,story gates and retained origin");vectors++;
        }
        foreach(var room in content.Data.Rooms.Where(r=>r.Door<158).GroupBy(r=>(r.Map,r.ExteriorMap)).Select(g=>g.First()))foreach(var owned in new[]{0,1,85,127})foreach(var flags in Enumerable.Range(0,8))
        {var origin=new PcRadarOrigin{X=1376,Y=784};var expected=reference.Resolve(room.Map,room.ExteriorMap,room.SpawnX,room.SpawnY,origin,owned,(flags&1)!=0,(flags&2)!=0,(flags&4)!=0);var actual=PcRadarRules.Resolve(data,room.Map,room.ExteriorMap,room.SpawnX,room.SpawnY,origin,owned,(flags&1)!=0,(flags&2)!=0,(flags&4)!=0)!;Check(actual.CenterX==expected.CenterX&&actual.CenterY==expected.CenterY&&actual.Points.SequenceEqual(expected.Points),"All mapped room variants use source local/world point selection");vectors++;}
        foreach(var zoom in Enumerable.Range(0,4))foreach(var cx in new[]{0,1000,65535})foreach(var dx in new[]{-4096,-2048,-513,-512,-385,-384,-17,-16,-1,0,1,15,16,17,383,384,511,512,4096})foreach(var dy in new[]{-3072,-769,-768,-385,-384,-17,-1,0,1,16,383,384,767,768,3072})
        {PcRadarPoint[] p=[new((cx+dx)&65535,(1000+dy)&65535)];Check(PcRadarRules.Project(data,p,cx,1000,zoom).SequenceEqual(reference.Project(p,cx,1000,zoom)),"Every source word-wrap,negative-complement,zoom and strict circular boundary");projections++;}
        foreach(var destination in Enumerable.Range(0,64))foreach(var interior in new[]{false,true})foreach(var x in new[]{0,255,256,4095,8192,12287,12288,65535})
        {Check(PcRadarRules.RemembersTransition(destination,interior,x)==reference.RemembersTransition(destination,interior,x),"Original destination-map,interior and X-page retained-coordinate conditions");vectors++;}
        using(var parent=new PcContent(Path.Combine(output,"pc-opening-caption-assets48/game.pcdata"),48))
        {Check(parent.Data.Images.Count==8672&&content.Data.Images.Count(i=>!i.Id.StartsWith("battle/",StringComparison.Ordinal))==8698&&content.Data.Search?.OpenedImages.Length==2&&content.Data.Search.ExplosionImages?.Length==8,"Radar16,SearchReveal2 andExplosion8 are the only additions to the retained48 images");foreach(var image in parent.Data.Images)Check(PcRetainedImages.Matches(content,parent,image),"Every previous image record remains exact");}
        foreach(var edit in new Action<PcRadarData>[] {r=>r.MapGroups=[],r=>r.MapGroups[0]=7,r=>r.Groups=[],r=>r.Groups[0]=[new(0,0,0)],r=>r.Radius=[],r=>r.Radius[0]=3,r=>r.Faces=[],r=>r.Faces[0]="missing",r=>r.Signals=[],r=>r.Centers=[]})
        {var copy=JsonSerializer.Deserialize<PcRadarData>(JsonSerializer.Serialize(data))!;edit(copy);try{PcRadarData.Validate(new(){Radar=copy,Images=content.Data.Images});}catch(InvalidDataException){guards++;continue;}throw new InvalidOperationException("Invalid Radar assets accepted");}
        PcSession Fixture(int map,int slot)
        {var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=map;g.State.X=848;g.State.Y=1008;g.State.Flying=true;g.State.RadarOrigin=new(){X=1376,Y=784};g.State.Inventory=Enumerable.Range(0,24).Select(i=>new PcInventoryItem(0,(byte)(128+i))).ToList();g.State.Inventory[slot]=new(23,68);return g;}
        string Stable(PcSession g){var n=JsonNode.Parse(g.Save())!.AsObject();foreach(var key in new[]{"Radar","RadarOrigin","Ticks","Inventory"})n.Remove(key);return n.ToJsonString();}
        foreach(var map in new[]{0,9,10,16,17})foreach(var slot in new[]{0,23})
        {
            var g=Fixture(map,slot);var before=Stable(g);var stock=g.State.Inventory.ToArray();Step(g,x=>x.UseFieldUtility(slot));Check(g.RadarActive&&!g.CanOpenFieldItems&&!g.CanOpenCharacterTools,"Radar owns field/item/character input");
            Refuse(g,x=>x.UseFieldUtility(slot));Refuse(g,x=>x.Talk());Refuse(g,x=>x.Search());Refuse(g,x=>x.EnterRoom(0));Refuse(g,x=>x.BeginBattle(18));var saved=g.Save();Check(!g.Move(0,1)&&!g.ToggleFlight()&&g.Save()==saved,"Radar blocks movement/flight without changing resources");
            if(map==9&&slot==23)File.WriteAllText(PcCapturePaths.State(content,output,"radar-load"),g.Save());
            foreach(var phase in new[]{PcRadarPhase.Load,PcRadarPhase.Upload,PcRadarPhase.Prepare}){Check(g.State.Radar!.Phase==phase,"Original setup phases");Step(g,x=>x.TickRadar(true,true,true));Check(g.RadarActive&&g.State.Radar!.Zoom==0,"Setup input is ignored,not delayed into an accidental action");if(map==9&&slot==23&&g.State.Radar.Phase is PcRadarPhase.Upload or PcRadarPhase.Prepare)File.WriteAllText(PcCapturePaths.State(content,output,"radar-"+g.State.Radar.Phase),g.Save());}
            Step(g,x=>x.TickRadar());Check(g.RadarNeedsInput&&g.State.Radar!.Drawn&&g.State.Radar.DrawMarkers,"First active frame draws source face and markers");
            if(map==9&&slot==23)File.WriteAllText(PcCapturePaths.State(content,output,"radar-active"),g.Save());
            for(var zoom=0;zoom<4;zoom++)
            {
                Check(g.State.Radar!.Zoom==zoom,"Four source zoom levels in order");
                var frame=PcFieldRenderer.Render(g,256,239);Check(frame.Length==256*239*4,"Radar keeps ordinary field dimensions");File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"radar-{map}-{slot}-{zoom}.rgba"),frame);rendered++;
                if(map==9&&slot==23){var copy=PcSession.Restore(content,g.Save());copy.State.Radar=null;var plain=PcFieldRenderer.Render(copy,256,239);Check(!frame.SequenceEqual(plain),"Decoded Radar face is actually in the native field raster");}
                Step(g,x=>x.TickRadar(true,false,true));Check(g.State.Radar is{Phase:PcRadarPhase.Zoom,DrawMarkers:true},"Zoom input retains the old rendered frame first");
                if(map==9&&slot==23&&zoom==0)File.WriteAllText(PcCapturePaths.State(content,output,"radar-zoom"),g.Save());
                Step(g,x=>x.TickRadar(true,true,true));Check(g.State.Radar is{Phase:PcRadarPhase.Reproject,DrawMarkers:false}&&g.State.Radar.Zoom==((zoom+1)&3),"Zoom palette frame ignores new inputs and hides markers");
                if(map==9&&slot==23&&zoom==0)File.WriteAllText(PcCapturePaths.State(content,output,"radar-reproject"),g.Save());
                Step(g,x=>x.TickRadar(true,true,true));Step(g,x=>x.TickRadar());
            }
            Check(g.State.Inventory.SequenceEqual(stock)&&Stable(g)==before,"Zooming changes no stock,HP,Ki,XP,hand,RNG,flags,encounters or party");Step(g,x=>x.TickRadar(true,true,true));Check(!g.RadarActive&&g.State.Inventory.SequenceEqual(stock)&&g.CanOpenFieldItems&&Stable(g)==before,"B wins over A and retains the reusable Radar and exact inventory on close");Refuse(g,x=>x.TickRadar());Step(g,x=>x.UseFieldUtility(slot));for(var retry=0;retry<3;retry++)Step(g,x=>x.TickRadar());Step(g,x=>x.TickRadar(closePressed:true));Check(g.State.Inventory.SequenceEqual(stock),"The same retained Radar opens and closes a second time without changing inventory");contexts++;
        }
        foreach(var pair in new[]{(Map:0,Ball:36),(Map:11,Ball:33),(Map:9,Ball:38)})
        {var g=Fixture(pair.Map,0);g.State.Inventory[1]=new(pair.Ball,content.Data.Items.Single(i=>i.Id==pair.Ball).Attributes);Step(g,x=>x.UseFieldUtility(0));Check(g.State.Radar!.Points.Contains(new(g.State.X,g.State.Y)),"Actual carried-ball item IDs replace their source point with the player position");for(var i=0;i<3;i++)g.TickRadar();Step(g,x=>x.TickRadar(closePressed:true));Check(g.State.Inventory.Any(i=>i.Id==pair.Ball),"Closing preserves Radar and the carried Dragon Ball");}
        var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"piccolo12299-full.json"))).GetProperty("CaptureDirectory").GetString()!;
        foreach(var name in new[]{"piccolo-card-0","piccolo-card-49","piccolo-card-96"})
        {var saved=File.ReadAllText(Path.Combine(previous,name+".pcsave.json"));var node=JsonNode.Parse(saved)!;node["Content"]=content.Identity;var restored=PcSession.Restore(content,saved);Check(restored.Save()==node.ToJsonString()&&restored.State.RadarOrigin is null,"Actual format48 owners import canonically without false history or story migration");}
        var bad=Fixture(9,0);bad.UseFieldUtility(0);for(var i=0;i<4;i++)bad.TickRadar();
        foreach(var change in new Action<PcSave>[] {s=>s.Radar!.Phase=(PcRadarPhase)99,s=>s.Radar!.Slot=24,s=>s.Radar!.InventoryCount--,s=>s.Radar!.Zoom=4,s=>s.Radar!.CenterX++,s=>s.Radar!.Map++,s=>s.Radar!.X++,s=>s.Radar!.Points=[],s=>s.Radar!.LastDrawTick=s.Ticks+1,s=>s.RadarOrigin!.X=-1,s=>s.RadarOrigin!.Y=65536,s=>s.Radar!.Room=0,s=>s.Inventory[0]=new(23,0),s=>s.Dialogue=new(){Script=27}})Bad(bad,change);
        var wrong=Fixture(9,0);wrong.BeginBattle(18);Refuse(wrong,x=>x.UseBattleItem(0,-1));Refuse(wrong,x=>x.UseFieldUtility(0));
        var legacy=Fixture(10,0);legacy.State.RadarOrigin=null;var legacyJson=legacy.Save();Check(PcSession.Restore(content,legacyJson).Save()==legacyJson,"Old saves do not invent coordinate history");Step(legacy,x=>x.UseFieldUtility(0));Check(legacy.State.RadarOrigin is{X:848,Y:1008},"Source map0A establishes exact history at actual Radar use");
        var history=Fixture(0,0);history.State.Flying=false;history.State.X=2160;history.State.Y=2688;var oldX=history.State.X;var oldY=history.State.Y;Step(history,x=>x.EnterRoom(0));Check(history.State.RadarOrigin is{} h&&h.X==oldX&&h.Y==oldY,"Actual building entry retains source exterior coordinates");
        foreach(var sourceMap in new[]{12,15})
        {
            var g=Fixture(sourceMap,0);var destination=sourceMap==12?15:12;var warp=content.Data.Map(sourceMap).Warps.First(w=>w.DestinationMap==destination);g.State.Flying=false;g.State.X=warp.X;g.State.Y=warp.Y+1;g.State.RadarOrigin=new(){X=321,Y=654};Step(g,x=>x.Move(0,-1));Check(g.State.Map==destination,"Actual cave transition reaches the source destination");
            Check(sourceMap==12?g.State.RadarOrigin is{X:321,Y:654}:g.State.RadarOrigin!.X==warp.X&&g.State.RadarOrigin.Y==warp.Y,"Real cave entry retains old coordinates and exit captures current coordinates using DESTINATION rules");
        }
        var hostChecks=0;foreach(var name in new[]{"radar-load","radar-Upload","radar-Prepare","radar-active","radar-zoom","radar-reproject"})
        {var input=PcCapturePaths.State(content,output,name);var bytes=File.ReadAllBytes(input);var report=Path.Combine(PcCapturePaths.Root(content,output),name+"-host.json");DbzLotss.RemakePc.PcInstallVerification.Saved(content,input,report);var result=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(report));Check(result.GetProperty("Passed").GetBoolean()&&result.GetProperty("RadarAwaitingInput").GetBoolean()&&bytes.SequenceEqual(File.ReadAllBytes(input)),"Read-only host helper resumes Radar through palette/reprojection and waits for real input");hostChecks++;}
        return [$"Independent Radar: {vectors} raw-source area/ownership/story cases,{projections} source word/zoom/clip projections,{contexts} native full-bag contexts,{futures} exact saved futures,{guards} malformed/atomic guards,{rendered} native field frames and{hostChecks} read-only saved-host continuations. Setup/input/zoom/close retention,carried balls,history and decoded face pass. Audio,exact global/display cadence,remaining scene-history variants and full earned campaign acceptance remain open."];
    }
}
