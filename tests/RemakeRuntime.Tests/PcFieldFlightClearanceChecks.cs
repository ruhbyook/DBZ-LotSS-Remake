using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFieldFlightClearanceChecks
{
    internal static object Run(PcContent content,string namekFieldFixture,string report)
    {
        var input=File.ReadAllBytes(namekFieldFixture);
        var sourceHash=Convert.ToHexString(SHA256.HashData(input));
        var runtimePath=typeof(PcSession).Assembly.Location;
        var runtimeHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(runtimePath)));
        var seed=PcSession.Restore(content,File.ReadAllText(namekFieldFixture));
        var checks=0;var futures=0;var rasters=0;var moves=0;var refusals=0;var edges=0;var wraps=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        Check(sourceHash=="D4F9A809F0761B49DB525C8F02EA5163E4459594851F5BAA65BB808BEFF462AB","Exact retained imported Namek field input");
        Check(PcSession.Restore(content,seed.Save()).Save()==seed.Save(),"Imported field is already canonical native state");
        Check(seed.State is{Map:9,Phase:PcPhase.Field,RoomDoor:null,Story:null,Dialogue:null,Battle:null,PendingFieldScript:null,Flying:true},"Fixture is released flight control on native Namek map9");
        Check(seed.State.EncounterDelay>=52&&seed.State.EncounterDelay<128,"Retained field delay permits the bounded flight without inventing encounter suppression");
        var npc=seed.VisibleNpcs.Single(n=>n.Id==69);var obj=seed.VisibleObjects.Single(o=>o.Id==23);
        Check(npc is{Type:40,X:904,Y:344,HalfWidth:12,HalfHeight:8,TriggerCondition:254},"Actual converted map9 actor69 and its source type bounds");
        Check(obj is{X:944,Y:1912,HalfWidth:12,HalfHeight:12,Enterable:true},"Actual converted map9 object23 remains the real enterable field object");
        var root=report+".checkpoints";Directory.CreateDirectory(root);var saves=new List<string>();
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.StoryFlags,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.TrainingAllowance});
        void Save(PcSession g,string name)
        {
            var path=Path.Combine(root,name+".pcsave.json");if(File.Exists(path))throw new IOException("Choose fresh flight-clearance output.");
            File.WriteAllText(path,g.Save());saves.Add(path);
        }
        void Step(PcSession g,Action<PcSession> action)
        {
            var before=g.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Flight boundary saves canonically");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Flight action has the same saved continuation");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Flight result saves canonically");
            Check(PcFieldRenderer.Render(g).AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)),"Saved flight renders the same live native field");futures++;rasters++;
        }
        PcSession Position(int x,int y)
        {
            // Only player position/facing and the assisted-evidence label change.
            // Party, objects, NPCs, flags, resources and all clocks/RNG remain read-only.
            var g=PcSession.Restore(content,seed.Save());g.State.TestAssisted=true;g.State.X=976;g.State.Y=1912;g.State.Facing=2;
            Step(g,s=>Check(s.ToggleFlight(),"Imported flight lands through the public command at clear ground"));
            Check(!g.State.Flying,"No direct flight-bit edit is needed");g.State.X=x;g.State.Y=y;
            return PcSession.Restore(content,g.Save());
        }
        void Move(PcSession g,int dx,int dy,int count)
        {
            for(var i=0;i<count;i++)
            {
                var x=g.State.X;var y=g.State.Y;Step(g,s=>Check(s.Move(dx,dy),"Public flight step succeeds"));moves++;
                Check(g.State.X==x+dx*2&&g.State.Y==y+dy*2&&g.State.Phase==PcPhase.Field&&g.State.Story is null&&g.State.Dialogue is null,"Normal flight retains field control and moves exactly two pixels");
            }
        }
        object Result(bool passed,string stage,string? failure=null)=>new{Passed=passed,Stage=stage,Failure=failure,Checks=checks,SavedFutures=futures,NativeRasterComparisons=rasters,MovementTicks=moves,Refusals=refusals,BoundaryCases=edges,WrappedCases=wraps,Map=9,Npc=69,WorldObject=23,SourceFixture=Path.GetFullPath(namekFieldFixture),SourceSha256=sourceHash,RuntimePath=runtimePath,RuntimeSha256=runtimeHash,Checkpoints=saves,ImportedAncestry=true,Assistance="Player position/facing only; imported old-host ancestry is not native-earned campaign progress",OriginalCpuExecuted=false,RomRead=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,WholeCampaignAccepted=false};
        foreach(var actor in new[]{true,false})
        {
            var name=actor?"npc69":"object23";var g=Position(actor?936:976,actor?416:1912);var resources=Resources(g);
            Save(g,name+"-clear-ground");Step(g,s=>Check(s.ToggleFlight(),"Clear legal ground permits public takeoff"));
            if(actor)Move(g,0,-1,36);Move(g,-1,0,16);
            Check((g.State.X,g.State.Y)==(actor?904:944,actor?344:1912),"Public flight reaches actual loaded occupancy center");
            Check(g.VisibleNpcs.Any(n=>n.Id==69)&&g.VisibleObjects.Any(o=>o.Id==23),"Both original map entries remain present without injection");
            Save(g,name+"-occupied-air");var before=g.Save();var accepted=g.ToggleFlight();
            if(accepted)
            {
                Save(g,name+"-incorrect-landing");Check(File.ReadAllBytes(namekFieldFixture).AsSpan().SequenceEqual(input),"Negative witness preserves input");
                var negative=Result(false,"FlightOccupancyClearance","Public landing accepted inside the actual loaded "+name+" bounds");
                File.WriteAllText(report,JsonSerializer.Serialize(negative,new JsonSerializerOptions{WriteIndented=true}));return negative;
            }
            Check(g.Save()==before&&Resources(g)==resources,"Refused landing preserves complete canonical state, RNG and resources");
            Step(g,s=>Check(!s.ToggleFlight(),"Saved occupied landing remains refused"));Check(g.Save()==before,"Repeated refusal is an exact no-op");refusals+=2;
            Move(g,1,0,16);Step(g,s=>Check(s.ToggleFlight(),"Stepping clear permits public landing"));
            Check(!g.State.Flying&&g.State.Story is null&&g.State.Dialogue is null&&Resources(g)==resources,"Field flight changes no party, stock, cards, quests, money, allowance or RNG");
            Save(g,name+"-clear-landed");
            var occupied=Position(actor?904:944,actor?344:1912);var occupiedBefore=occupied.Save();
            Step(occupied,s=>Check(!s.ToggleFlight(),"Same source guard refuses takeoff at occupied ground position"));
            Check(occupied.Save()==occupiedBefore,"Occupied takeoff refusal preserves complete state");refusals++;
        }
        // Literal 03:95FC unsigned comparisons: the negative edge is excluded,
        // positive edge included. These are real actor/object coordinates.
        foreach(var actor in new[]{true,false})foreach(var vertical in new[]{false,true})
        {
            var ox=actor?904:944;var oy=actor?344:1912;var half=actor&&vertical?8:12;
            foreach(var (offset,blocked) in new[]{(-half-1,false),(-half,false),(-half+1,true),(0,true),(half-1,true),(half,true),(half+1,false)})
            {
                var g=Position(ox+(vertical?0:offset),oy+(vertical?offset:0));var before=g.Save();
                Step(g,s=>Check(s.ToggleFlight()==!blocked,"Source-sized occupancy boundary controls public takeoff"));edges++;
                if(blocked){Check(g.Save()==before,"Boundary refusal changes no state");refusals++;}
                else
                {
                    // Choose an actually open ground probe, without changing
                    // the position or omitting the existing landing terrain check.
                    var map=g.Data.Map(9);var x=g.State.X;var y=g.State.Y;
                    var facing=Enumerable.Range(0,4).First(d=>d is 2 or 3?map.TerrainAt(x+(d==2?-8:8),y)==0:map.TerrainAt(x-4,y+(d==0?4:-4))==0&&map.TerrainAt(x+4,y+(d==0?4:-4))==0);
                    g.State.Facing=facing;Step(g,s=>Check(s.ToggleFlight(),"Exact unoccupied edge permits terrain-valid public landing"));
                }
            }
        }
        // Exercise the existing private source comparison directly for 16-bit
        // wrap, without manufacturing impossible world-map save coordinates.
        var overlaps=typeof(PcSession).GetMethod("Overlaps",BindingFlags.Static|BindingFlags.NonPublic)!.CreateDelegate<Func<int,int,int,int,int,int,bool>>();
        foreach(var (x,y,ox,oy,w,h,expected) in new[]{(65535,0,0,0,12,12,true),(65524,0,0,0,12,12,false),(12,0,0,0,12,12,true),(13,0,0,0,12,12,false),(0,65535,0,0,12,8,true),(0,65528,0,0,12,8,false),(0,8,0,0,12,8,true),(0,9,0,0,12,8,false),(0,0,65535,65535,12,8,true),(0,0,65523,65527,12,8,false)})
        {Check(overlaps(x,y,ox,oy,w,h)==expected,"Literal source unsigned/wrapped overlap vector");wraps++;}
        Check(File.ReadAllBytes(namekFieldFixture).AsSpan().SequenceEqual(input),"Flight check preserves its input fixture byte for byte");
        var result=Result(true,"FlightOccupancyClearance");File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
