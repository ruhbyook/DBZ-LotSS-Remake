using System.IO.Compression;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;

internal static class PcGinyuArrivalChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var source=new OriginalEffectData(rom);var data=content.Data;var futures=0;var guards=0;var rasters=0;var confirmations=0;var rosters=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Ginyu canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Ginyu saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Ginyu introduction accepted");}
        string Record(object p)=>JsonSerializer.Serialize(p);
        Check(source.ReadWord(0x03EA55+16*2)==0xED9C&&source.ReadByte(0x03ED9D)==15&&source.ReadByte(0x03F04F+16)==12,"Actual map16 selects Namek/Ginyu initializer and chapter allowance");
        var order=new List<int>();for(var at=0x03EE20;source.ReadByte(at)!=255;at++)order.Add(source.ReadByte(at));Check(order.SequenceEqual(new[]{1,3,4,5,6,7}),"Actual occupied roster order");
        Check(source.ReadByte(0x03EE13)==0x21&&source.ReadByte(0x03EE1C)==0x29,"Actual Dragon Ball removal identity range");
        var start=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"goku-final-training-travel-request")));
        var goku=Record(start.State.Party.Single());var savedNamek=start.State.StoredParty.Where(p=>order.Contains(p.Curve!.Value)).OrderBy(p=>p.Curve).ToArray();var namek=Record(savedNamek);var counters=start.State.GokuShipField!.GravityWins.ToArray();
        var high=start.State.StoryFlags.Where(f=>!f.StartsWith("quest:")||int.Parse(f.AsSpan(6))>=128).Order().ToArray();var hand=Record(new{start.State.Hand,start.State.AttackRandom,start.State.DefenseRandom,start.State.Zeni});
        var items=start.State.Inventory.ToList();for(var id=33;id<=40;id++){var slot=items.FindIndex(i=>i.Id==id);if(slot>=0)items.RemoveAt(slot);}
        Step(start,x=>x.TickStory());
        Check(start.State.Story?.GinyuArrival?.Frame==48&&start.State.Map==16&&start.State.WorldPlayerGroup==1&&start.State.GokuShipField is null,"Completed outgoing fade enters actual frame49 native destination once");
        Check(Record(start.State.Party.OrderBy(p=>p.Curve).ToArray())==namek&&Record(start.State.StoredParty.Single(p=>p.Curve==0))==goku&&start.State.StoredGravityWins!.SequenceEqual(counters),"Occupied Namek records restored intact;actual trained Goku/counters retained");
        Check(Record(start.State.Inventory)==Record(items)&&high.SequenceEqual(start.State.StoryFlags.Where(f=>!f.StartsWith("quest:")||int.Parse(f.AsSpan(6))>=128).Order()),"Original Dragon Ball removal and retained high story history");
        Reject(start,s=>s.GokuShipField=new(){NamekOrder=[1]});Reject(start,s=>s.Story!.GinyuArrival!.Frame=47);Reject(start,s=>s.Story!.GinyuArrival!.NextScript=53);Reject(start,s=>s.StoryFlags.Remove("quest:31"));Reject(start,s=>s.StoredGravityWins=new byte[9]);
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-native-party"),start.Save());
        // The source-derived media is a plain image archive;runtime receives no source machine state.
        using var media=ZipFile.OpenRead(Path.Combine(output,"ginyu-intro11199.pcmedia"));
        using var waitMedia=data.GinyuArrival.WaitingFrames.Count==0?null:ZipFile.OpenRead(Path.Combine(output,"ginyu-waits.pcmedia"));
        var pauses=data.GinyuArrival.Pauses.Select(p=>p.Frame).ToArray();
        for(var guard=0;;guard++)
        {
            Check(guard<1500,"Bounded Ginyu introduction");var frame=start.State.Story!.GinyuArrival!.Frame;var actual=PcEarlyStoryRenderer.Render(start);var waiting=data.GinyuArrival.WaitingFrames.TryGetValue(frame,out var waitingFrames);var image=waiting?waitingFrames![0]:data.GinyuArrival.Frames[frame];using var input=(waiting?waitMedia!:media).GetEntry("images/"+image+".rgba")!.Open();using var buffer=new MemoryStream();input.CopyTo(buffer);Check(actual.AsSpan().SequenceEqual(buffer.ToArray()),"Actual PC presentation matches the independently reconstructed source image");rasters++;
            Check(Record(start.State.Party.OrderBy(p=>p.Curve).ToArray())==namek&&Record(start.State.StoredParty.Single(p=>p.Curve==0))==goku&&Record(start.State.Inventory)==Record(items)&&Record(new{start.State.Hand,start.State.AttackRandom,start.State.DefenseRandom,start.State.Zeni})==hand,"Cinematic playback/acknowledgment grants no stats,rewards,items or random draws");
            if(start.State.Story.GinyuArrival.Phase==PcGinyuArrivalPhase.FieldRequest)break;
            if(start.NamekStoryConfirmation)
            {
                Check(!start.StoryNeedsTicks&&pauses[confirmations]==frame,"Every actual source A edge waits independently for PC confirmation");
                Check(!start.Move(0,1)&&PcEarlyStoryRenderer.Render(start).AsSpan().SequenceEqual(actual),"Waiting holds its image and blocks field movement");
                File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"ginyu-page{confirmations}.rgba"),actual);Step(start,x=>x.ContinueNamekStoryPage());confirmations++;
            }
            else{Check(start.StoryNeedsTicks,"Timed native intro owns its own clock");Step(start,x=>x.TickStory());}
        }
        Check(confirmations==pauses.Length&&rasters==1166&&start.State.X==904&&start.State.Y==2008&&start.State.Story!.GinyuArrival!.NextScript==47&&start.StoryNeedsTicks,"Actual intro ends at scene00/script2F request with original904/2008 field anchor");
        Reject(start,s=>s.X++);Reject(start,s=>s.Story!.GinyuArrival!.Phase=PcGinyuArrivalPhase.Playback);Reject(start,s=>s.Story!.Scene!.Frames--);
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-script2f-request"),start.Save());
        foreach(var level in new[]{17,33,34,35,36,48})foreach(var mask in new[]{1,3,15,63})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=61;g.State.RoomDoor=158;g.State.X=128;g.State.Y=142;g.State.WorldPlayerGroup=0;
            var p=PcFighter.Create(data,57,0,level);var xp=p.Experience;p.Experience=(xp+700)&0xFFFFFF;g.State.Party=[p];g.State.StoredParty=[PcFighter.Create(data,57,0,level)];
            var ids=new[]{9,3,4,5,7,19};for(var i=0;i<6;i++)if((mask&(1<<i))!=0){var ally=PcFighter.Create(data,ids[i],order[i],20);if(i==1){ally.Hp=0;ally.Unavailable=true;}else ally.Hp=5;ally.Ki=1;g.State.StoredParty.Add(ally);}
            g.State.GokuShipField=new(){NamekOrder=order.Where((_,i)=>(mask&(1<<i))!=0).ToArray(),GravityWins=new byte[]{10,0,0,0,0,0,0,0,0,0}};
            g.State.Inventory=[new(33,37),new(8,200),new(33,37),new(40,37),new(8,200)];g.State.StoryFlags.UnionWith(["quest:0","quest:1","quest:129","quest:131","quest:197"]);
            g.State.Story=new(){Stage=PcStoryStage.NamekTrainingReturn,TrainingReturn=new(){Phase=PcTrainingReturnPhase.TravelRequest,Bonus=700,BaseExperience=xp}};g=PcSession.Restore(content,g.Save());var expected=Record(g.State.StoredParty.Where(a=>a.Curve!=0).OrderBy(a=>a.Curve).ToArray());
            Step(g,x=>x.TickStory());Check(Record(g.State.Party.OrderBy(a=>a.Curve).ToArray())==expected,"Source restores occupied dead as well as living records without healing");
            var flag=level<34?16:level<36?17:18;Check(g.QuestFlag(flag)&&g.State.Inventory.Select(i=>i.Id).SequenceEqual(new[]{8,33,8}),"Actual stored Goku level gate and one-removal-per-identity preserve duplicates");rosters++;
        }
        return [$"Independent Ginyu arrival:{rosters} source roster/level/dead-record/duplicate-item cases,{rasters} exact retained-media PC rasters,{confirmations} interactive confirmations,{guards} malformed-owner guards and{futures} canonical saved futures pass. Trained Goku/counters remain stored,Namek party/flags/Dragon Ball removal are connected and the full introduction reaches actual scene00/script2F request.","Offline image preparation used source execution only for this fixed verified introduction;the PC player uses bundled images and typed C# state,no ROM/raw source scripts/CPU/SPC/APU/reference assembly. Actual script2F field reconstruction/following gameplay,global cadence/audio and complete campaign acceptance remain unfinished."];
    }
}
