using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcFieldEscapeChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var goals=0;var returns=0;var futures=0;var guards=0;var warps=0;var frames=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var other=PcSession.Restore(content,save);Check(other.Save()==save,"Escape canonical save");action(g);action(other);Check(g.Save()==other.Save(),"Escape exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action action)
        {var save=g.Save();try{action();}catch(Exception e)when(e is ArgumentException or InvalidOperationException){Check(g.Save()==save,"Escape refusal atomic");guards++;return;}throw new InvalidOperationException("Invalid Escape command accepted");}
        void Bad(PcSession g,Action<PcSave> change)
        {var save=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(save);try{PcSession.Restore(content,JsonSerializer.Serialize(save));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Escape save accepted");}
        PcSession Fixture(int map=0,bool flying=false)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=map;g.State.X=128;g.State.Y=64;g.State.Facing=2;g.State.Flying=flying;
            var d=data.Map(map);g.State.FieldTravel=new(){X=d.SpawnX,Y=d.SpawnY,BaseX=d.SpawnX,BaseY=d.SpawnY,EntryMap=map};
            g.State.Party=[PcFighter.Create(data,1,2,20)];g.State.Inventory=[new(0,200),new(22,64),new(22,64),new(3,200)];return g;
        }
        void Complete(PcSession g,bool capture=false)
        {
            var seen=new HashSet<PcFieldEscapePhase>();var budget=0;
            while(g.State.Story?.Escape is{} n)
            {
                Check(++budget<1000,"Escape sequence terminates");
                if(seen.Add(n.Phase))
                {var pixels=PcFieldRenderer.Render(g);Check(pixels.Length==256*224*4,"Escape renders every phase");frames++;if(capture)File.WriteAllText(PcCapturePaths.State(content,output,"escape-"+n.Phase),g.Save());}
                if(n.Phase==PcFieldEscapePhase.Depart)Check(n.DeparturePixels==(n.SourceRouteFrames?Math.Clamp(n.Timer-2,0,47):n.Timer)*6&&g.State.Y==n.OriginY,"Departure preserves a valid fixed camera at north edge");
                Step(g,x=>x.TickStory());
            }
            Check(seen.Contains(PcFieldEscapePhase.Depart)&&seen.Contains(PcFieldEscapePhase.Landing)&&!g.State.Flying&&g.State.RoomDoor is null&&!g.QuestFlag(32),"Native departure/relocation/landing and source flag cleanup");returns++;
        }
        PcFieldEscapeReference.Check(rom);
        for(var map=0;map<48;map++)
        {
            Check(PcFieldTravelRules.Alternate(map)==PcFieldEscapeReference.Alternate(rom,map),"All source map classifications");
            foreach(var entry in new[]{12,19})foreach(var previous in new[]{0,13,16})
            {var t=new PcFieldTravel{X=319,Y=815,BaseX=2160,BaseY=2688,EntryMap=entry,PreviousMap=previous};Check(PcFieldTravelRules.Escape(map,t)==PcFieldEscapeReference.Goal(rom,map,t),"Original Escape special/cave/ordinary destination");goals++;}
        }
        foreach(var map in new[]{0,5,9,11,16})foreach(var flying in new[]{false,true})
        {
            var g=Fixture(map,flying);var before=JsonSerializer.Serialize(new{g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,g.State.Party});var target=PcFieldEscapeReference.Goal(rom,map,g.State.FieldTravel!);
            Check(g.CanUseEscape(2)&&g.CanUseFieldUtility(2),"Escape is reachable through the field item menu");Step(g,x=>Check(x.UseFieldUtility(2)==22,"Escape utility dispatch"));
            Check(g.State.Inventory.Select(x=>x.Id).SequenceEqual(new[]{0,22,3}),"Only selected duplicate Escape is consumed once");
            Refuse(g,()=>g.UseFieldUtility(1));Check(!g.Move(0,1),"Escape owns field input");Complete(g,map==0&&!flying);
            Check((g.State.Map,g.State.X,g.State.Y)==(target.Map,target.X,target.Y),"Original ordinary return point");
            Check(before==JsonSerializer.Serialize(new{g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,g.State.Party}),"Escape gives no HP/Ki/BP/XP,hand,RNG or money changes");
        }
        var healer=Fixture();healer.State.X=1688;healer.State.Y=2175;healer.EnterRoom(1);
        Check(healer.State.FieldTravel!.X==1688&&healer.State.FieldTravel.Y==2175&&healer.State.FieldTravel.BaseY==2175,"Actual healer entry updates current and base checkpoints before room spawn");
        Step(healer,x=>x.UseFieldUtility(1));Complete(healer);Check((healer.State.Map,healer.State.X,healer.State.Y)==(0,1688,2168),"Interior Escape uses retained aligned checkpoint rather than ordinary door return");
        var outside=Fixture();outside.State.X=1688;outside.State.Y=2175;Step(outside,x=>x.EnterRoom(1));Step(outside,x=>x.ExitRoom());outside.State.X=2000;outside.State.Y=2400;Step(outside,x=>x.UseFieldUtility(1));Complete(outside);Check((outside.State.X,outside.State.Y)==(1688,2168),"Healer checkpoint survives room exit and later field travel");
        var house=Fixture();Step(house,x=>x.EnterRoom(0));Check((house.State.FieldTravel!.X,house.State.FieldTravel.Y)==(data.Map(0).SpawnX,data.Map(0).SpawnY),"Ordinary house leaves the healing checkpoint intact");Step(house,x=>x.UseFieldUtility(1));Complete(house);
        var stale=Fixture();stale.State.StoryFlags.Add("quest:32");Step(stale,x=>x.UseFieldUtility(1));while(stale.State.Story!.Escape!.Phase==PcFieldEscapePhase.Wait)Step(stale,x=>x.TickStory());Check(stale.State.Story.Escape!.Phase==PcFieldEscapePhase.Depart,"Original existing flag32 also skips takeoff");Complete(stale);
        foreach(var map in new[]{12,19,35})
        {
            var g=Fixture(map);g.State.FieldTravel=new(){X=320,Y=1496,BaseX=2696,BaseY=2688,EntryMap=map==19?19:12,PreviousMap=13};var goal=PcFieldEscapeReference.Goal(rom,map,g.State.FieldTravel);
            Step(g,x=>x.UseFieldUtility(1));Complete(g);Check((g.State.Map,g.State.X,g.State.Y)==(goal.Map,goal.X,goal.Y),"Cave Escape follows retained entry map/outer room");
        }
        // Use the same movement/warp path as the PC host,not a direct transition call.
        foreach(var warp in data.Map(11).Warps)
        {
            var g=Fixture(11);g.State.X=warp.X;g.State.Y=warp.Y+9;g.State.EncounterDelay=59;
            Step(g,x=>x.Move(0,-1));
            Check(g.State.Map!=11,"Ordinary movement reaches the actual cave entry");warps++;
            Check(g.State.FieldTravel!.EntryMap==g.State.Map,"06:ECF5 tests old world flags and saves destination cave identity");
            Check((g.State.FieldTravel.X,g.State.FieldTravel.Y)==(g.State.X,g.State.Y),"Scene-five alternate entry retains actual aligned cave checkpoint");
            Step(g,x=>x.UseFieldUtility(1));Complete(g);
        }
        var cave=Fixture(11);var caveEntry=data.Map(11).Warps.Single(w=>w.DestinationMap==13);cave.State.X=caveEntry.X;cave.State.Y=caveEntry.Y+9;Step(cave,x=>x.Move(0,-1));var outer=(cave.State.FieldTravel!.X,cave.State.FieldTravel.Y);
        foreach(var crank in data.Map(13).Warps.Where(w=>w.DestinationMap is >=35 and <=41))
        {
            var g=PcSession.Restore(content,cave.Save());g.State.X=crank.X;g.State.Y=crank.Y+9;Step(g,x=>x.Move(0,-1));Check(g.State.Map==crank.DestinationMap&&g.State.FieldTravel!.PreviousMap==13&&(g.State.FieldTravel.X,g.State.FieldTravel.Y)==outer,"Actual crank-room entry retains outer cave checkpoint and previous map");warps++;
            Step(g,x=>x.UseFieldUtility(1));Complete(g);Check((g.State.Map,g.State.X,g.State.Y)==(13,outer.X,outer.Y),"Crank-room Escape returns to the retained outer cave entry");
        }
        var caveExit=data.Map(13).Warps.Single(w=>w.DestinationMap==11);cave.State.X=caveExit.X;cave.State.Y=caveExit.Y;Step(cave,x=>x.Move(0,1));Check(cave.State.Map==11&&(cave.State.FieldTravel!.X,cave.State.FieldTravel.Y)==(cave.State.FieldTravel.BaseX,cave.State.FieldTravel.BaseY),"Leaving cave restores the world healing/base checkpoint");
        // Reuse a retained late-Namek field. The assisted approach chooses a real
        // healer door; entering it establishes history even for the older save.
        var prior=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"wish11987-full.json"))).GetProperty("CaptureDirectory").GetString()!;
        var late=PcSession.Restore(content,File.ReadAllText(Path.Combine(prior,"first-frieza-0-piccolo-field.pcsave.json")));late.State.TestAssisted=true;
        late.State.FieldTravel=null;var healerDoor=data.Rooms.First(r=>r.ExteriorMap==22&&PcFieldTravelRules.HealerRoom(r.Map));var healerObject=data.Map(22).Objects.Single(o=>o.Id==healerDoor.Door);late.State.X=healerObject.X;late.State.Y=healerObject.Y+16;late.State.Facing=1;late.State.Flying=false;late.State.Inventory.Add(new(22,64));var slot=late.State.Inventory.Count-1;
        var ancestry=JsonSerializer.Serialize(new{late.State.FirstFriezaField,late.State.ChaseField,late.State.StoredParty});Step(late,x=>x.EnterRoom(healerDoor.Door));File.WriteAllText(PcCapturePaths.State(content,output,"escape-namek-healer"),late.Save());Step(late,x=>x.UseFieldUtility(slot));Complete(late);
        Check(late.State.Map==22&&ancestry==JsonSerializer.Serialize(new{late.State.FirstFriezaField,late.State.ChaseField,late.State.StoredParty}),"Retained late-Namek healer/Escape saves preserve chapter and stored roster");File.WriteAllText(PcCapturePaths.State(content,output,"escape-namek-outcome"),late.Save());
        var cleanup=Fixture();var living=cleanup.State.Party[0];living.Status=4;living.QueuedAction=3;living.ActionCursor=2;living.StatusGate=5;living.BodyFlags=0xD0;var hp=living.Hp;var ki=living.Ki;var bp=living.Bp;var xp=living.Experience;
        var ko=PcFighter.Create(data,0,0,20);ko.Hp=0;ko.BodyFlags=0xA0;cleanup.State.Party.Add(ko);Step(cleanup,x=>x.UseFieldUtility(1));Complete(cleanup);
        Check(cleanup.State.Party.Count==1&&cleanup.State.StoredParty.Any(p=>p.Curve==0&&p.Hp==0&&p.Unavailable)&&cleanup.State.Party[0].BodyFlags==0xC0&&cleanup.State.Party[0].Status==0&&cleanup.State.Party[0].QueuedAction==0&&cleanup.State.Party[0].ActionCursor==0&&cleanup.State.Party[0].StatusGate==0,"Original C7 status/action cleanup and occupied KO storage");
        Check((cleanup.State.Party[0].Hp,cleanup.State.Party[0].Ki,cleanup.State.Party[0].Bp,cleanup.State.Party[0].Experience)==(hp,ki,bp,xp),"Field reconstruction does not heal or reward");
        var old=Fixture();old.State.FieldTravel=null;var canonical=old.Save();Check(!canonical.Contains("FieldTravel")&&PcSession.Restore(content,canonical).Save()==canonical&&!old.CanUseEscape(1),"Older PC saves remain canonical and do not fabricate lost checkpoint history");Refuse(old,()=>old.UseFieldUtility(1));old.EnterRoom(1);Check(old.CanUseEscape(1),"A real healer entry establishes a missing legacy checkpoint");
        var corrupt=Fixture();corrupt.UseFieldUtility(1);Bad(corrupt,s=>s.FieldTravel!.EntryMap=48);Bad(corrupt,s=>s.FieldTravel=null);Bad(corrupt,s=>s.Story!.Escape!.Destination=new(0,0,0,1));Bad(corrupt,s=>s.Story!.Escape!.Timer=32);Bad(corrupt,s=>s.Story!.Escape!.DeparturePixels=6);Bad(corrupt,s=>s.Story!.Escape!.Transition=new());Bad(corrupt,s=>s.Story!.Stage=PcStoryStage.FieldRecovery);Bad(corrupt,s=>s.Story!.Escape!.SkipTakeoff=true);
        File.WriteAllText(PcCapturePaths.State(content,output,"escape-field-outcome"),cleanup.Save());
        return [$"Independent field Escape: {goals} source destination cases,48 map classifications,{returns} native returns,{warps} actual cave entries,{frames} rendered phase samples,{guards} refusal/save guards and{futures} exact saved futures. Source-derived checkpoint retention,selected stock use,healer/interior/cave returns and physical cleanup connected; ship/otherworld menu paths,full global timing/audio and earned campaign acceptance remain open."];
    }
}
