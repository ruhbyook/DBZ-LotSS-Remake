using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
internal static class PcGokuCapsuleChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var guards=0;var movies=0;var boundaryCases=0;
        string Record(object o)=>JsonSerializer.Serialize(o);
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Capsule canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Capsule exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Record(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed capsule owner accepted");}
        object Resources(PcSession g)=>new{g.State.Inventory,g.State.Zeni,g.State.StoredGravityWins,g.State.AttackRandom,g.State.DefenseRandom};
        var script=Convert.FromHexString("1AFA150C221B120B0888D9128ED906801B0A0680248F221B2813E3010713590D01240F221B690B12A7D912B9D91B5C1B5D0C21291013E30107056D01162B0013E3010713590D010C1E2D05F0001B291AD40113D201010D0B115104D8D901055E001629111B2A0D0A01");
        Check(source.ReadWord(0x06D109+50*2)==0xD97A,"Source script32 root");for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06D97A+i)==script[i],"Entire original northern Ginyu/Goku arrival script");
        foreach(var (at,word) in new[]{(0x03F4C1,384),(0x03F4C6,1408),(0x03F4CE,1536),(0x03F4D3,2560),(0x03F50F,1856),(0x03F514,2112),(0x03F51C,736),(0x03F521,992)})Check(source.ReadWord(at)==word,"IDA original map16 field region boundary");
        Check(source.ReadWord(0x03C215)==0xE4D1&&source.ReadWord(0x03C219)==0xE419&&source.ReadWord(0x03C225)==0xB8CD,"Native29 stores order/records before source roster split");
        var original=File.ReadAllText(PcCapturePaths.State(content,output,"ginyu-duo-controlled-burter-survivor"));
        // Boundary components suppress unrelated random battles. All positions,
        // level/stat edits below are explicit fixtures,not earned campaign proof.
        foreach(var x in new[]{1855,1856,2111,2112})foreach(var y in new[]{735,736,991,992})foreach(var flying in new[]{false,true})foreach(var consumed in new[]{false,true})
        {
            var g=PcSession.Restore(content,original);g.State.X=x;g.State.Y=y;g.State.Flying=flying;if(consumed)g.State.StoryFlags.Add("quest:34");
            var expected=!consumed&&flying&&x>=1856&&x<2112&&y>=736&&y<992&&data.Map(16).TerrainAt(x,y)==0;
            g.Move(0,0);Check((g.State.Story?.GokuCapsule is not null)==expected,"Native original northern trigger range/flight/terrain/one-time flag");boundaryCases++;
        }
        var readyGoku=PcSession.Restore(content,original).State.StoredParty.Single(p=>p.Curve==0);readyGoku.BodyFlags=192;var gokuBefore=Record(readyGoku);
        foreach(var survivor in new[]{"burter","jeice"})
        {
            var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,$"ginyu-duo-controlled-{survivor}-survivor")));
            g.ToggleFlight();var movement=0;var route=FlightRoute(g);
            while(g.State.Story is null)
            {
                Check(++movement<=route.Count+1,$"Ordinary post-duo flight reaches northern event:{g.State.Map}/{g.State.X}/{g.State.Y}/{g.State.Phase}/{g.State.PendingFieldScript}/{g.State.Flying}/{g.State.Story?.Stage}");g.State.EncounterDelay=59;
                var (dx,dy)=movement<=route.Count?route[movement-1]:(0,0);
                if((movement&63)==0)Step(g,z=>z.Move(dx,dy));else g.Move(dx,dy);
            }
            Check(g.State.Story.GokuCapsule is{Script:50,Phase:PcGokuCapsulePhase.Landing}&&g.QuestFlag(8)&&g.QuestFlag(34),"Actual saved post-duo flight enters Goku arrival while flying north");
            File.WriteAllText(PcCapturePaths.State(content,output,"goku-capsule-"+survivor+"-landing"),g.Save());
            var party=Record(g.State.Party);var resources=Record(Resources(g));var pages=new List<int>();var pauses=0;
            Reject(g,s=>s.Story!.GokuCapsule!.Script=49);Reject(g,s=>s.Story!.GokuCapsule!.OriginX++);Reject(g,s=>s.Story!.GokuCapsule!.Landing!.Offset=25);Reject(g,s=>s.StoryFlags.Remove("quest:34"));Reject(g,s=>s.Story!.GinyuDuo=new());
            for(var tick=0;g.State.Story!.GokuCapsule!.Phase!=PcGokuCapsulePhase.GinyuBattleRequest;tick++)
            {
                Check(tick<1800,"Goku arrival reaches solo challenge request");var n=g.State.Story.GokuCapsule;
                if(g.NamekStoryConfirmation)
                {
                    pauses++;Check(!g.StoryNeedsTicks,"Caption waits for a real confirmation");Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(content.Pixels(data.GokuCapsule.Frames[n.Frame])),"Capsule renderer uses ordinary bundled frame");
                    if(pauses==1){Reject(g,s=>s.Story!.GokuCapsule!.Frame=-1);Reject(g,s=>s.Story!.Scene!.Frames++);}
                    Step(g,z=>z.ContinueNamekStoryPage());
                }
                else if(g.State.Dialogue is{} d)
                {
                    pages.Add(d.Script);Check(!g.CurrentDialoguePage!.Text.Contains("[source]"),"Survivor name fragment is resolved");
                    if(d.Script==365)Check(party==Record(g.State.Party),"Namek roster waits until final arrival page before Goku append");
                    Step(g,z=>z.AdvanceDialogue());
                }
                else{Check(g.StoryNeedsTicks,"Capsule story has a timed owner");Step(g,z=>z.TickStory());}
            }
            Check(pauses==3&&pages.SequenceEqual(new[]{365,365,365,240,240,240}),"Three capsule captions,three arrival pages andthree challenge pages");movies++;
            Check(resources==Record(Resources(g)),"Arrival changes no inventory/Zeni/RNG/training wins");
            Check(g.State.Party.Count==1&&g.State.Party[0].Curve==0&&Record(g.State.Party[0])==gokuBefore,"Solo Goku retains exact trained HP/Ki/XP/BP record without healing/replacement");
            Check(g.State.Story.GokuCapsule.WaitingOrder.SequenceEqual(new[]{1,7})&&Record(g.State.StoredParty.Where(p=>p.Curve is 1 or 7))==party,"Original waiting party order and all current stats are stored");
            Check(g.QuestFlag(30)&&g.QuestFlag(33)&&!g.QuestFlag(11)&&g.State.WorldPlayerGroup==1&&g.StoryNeedsTicks&&g.State.Battle is null,"Actual source native29 ends at explicit unimplemented body-change encounter request");
            Reject(g,s=>s.Story!.GokuCapsule!.WaitingOrder=[1,1]);Reject(g,s=>s.Story!.GokuCapsule!.WaitingOrder=null!);Reject(g,s=>s.Story!.GokuCapsule!.RelocatedNpcIds=[79,80]);Reject(g,s=>s.WorldPlayerGroup=0);
            File.WriteAllText(PcCapturePaths.State(content,output,"goku-ginyu-"+survivor+"-solo-request"),g.Save());File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"goku-ginyu-"+survivor+".rgba"),PcFieldRenderer.Render(g));
        }
        foreach(var (name,encounter,level) in new[]{("ginyu-early-goku-request",77,33),("ginyu-duo-early-goku-request",78,35)})
        {
            var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,name)));var trained=g.State.StoredParty.Single(p=>p.Curve==0);Check(trained.Level==level,"Retained earlier-level capsule predecessor");
            trained.Hp=5;trained.Ki=1;var expectedFighter=JsonSerializer.Deserialize<PcFighter>(Record(trained))!;expectedFighter.BodyFlags=192;expectedFighter.BattlePowerBackup=expectedFighter.Bp;expectedFighter.BattleDefense=null;var expected=Record(expectedFighter);var expectedParty=JsonSerializer.Deserialize<List<PcFighter>>(Record(g.State.Party))!;foreach(var p in expectedParty){p.BattlePowerBackup=p.Bp;p.BattleDefense=null;}var party=Record(expectedParty);var resources=Record(new{g.State.Inventory,g.State.Zeni,g.State.StoredGravityWins});var pauses=0;var pages=0;
            for(var tick=0;g.State.Phase==PcPhase.Field;tick++)
            {
                Check(tick<1500,"Earlier capsule resumes original fight");if(g.NamekStoryConfirmation){pauses++;Step(g,z=>z.ContinueNamekStoryPage());}
                else if(g.State.Dialogue is not null){pages++;Step(g,z=>z.AdvanceDialogue());}else Step(g,z=>z.TickStory());
            }
            Check(g.State.Battle?.Encounter==encounter&&pauses==3&&pages==3&&g.State.WorldPlayerGroup==0&&g.QuestFlag(33),"Both early branches play capsule and resume their original actual encounters");
            Check(Record(g.State.Party.Single(p=>p.Curve==0))==expected&&Record(g.State.Party.Where(p=>p.Curve!=0))==party&&g.State.StoredParty.Single(p=>p.Curve==0).Hp==5,"Source stored copy retains 5HP/1Ki and old Namek fighters");
            Check(resources==Record(new{g.State.Inventory,g.State.Zeni,g.State.StoredGravityWins}),"Early arrival and battle entry retain inventory/Zeni/training wins");movies++;
            File.WriteAllText(PcCapturePaths.State(content,output,"goku-early-resumed-"+encounter),g.Save());
        }
        // Goku who joined an earlier fight must not arrive or be appended twice.
        foreach(var progress in new[]{16,17})
        {
            var approach=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(PcCapturePaths.State(content,output,"goku-capsule-burter-landing")))!;var g=PcSession.Restore(content,original);g.State.X=approach.X;g.State.Y=approach.Y;g.State.Flying=true;g.State.StoryFlags.Remove("quest:18");g.State.StoryFlags.Add("quest:"+progress);g.State.StoryFlags.Add("quest:33");g.State.WorldPlayerGroup=0;
            var goku=JsonSerializer.Deserialize<PcFighter>(Record(g.State.StoredParty.Single(p=>p.Curve==0)))!;goku.Level=progress==16?33:35;goku.Hp=5;goku.Ki=1;g.State.Party.Add(goku);var expected=Record(goku);var pages=0;
            Step(g,z=>z.Move(0,0));
            while(g.State.Story!.GokuCapsule!.Phase!=PcGokuCapsulePhase.GinyuBattleRequest)
            {
                Check(!g.NamekStoryConfirmation&&g.State.Story.Scene is null,"Already arrived Goku skips capsule media entirely");
                if(g.State.Dialogue is{} d){Check(d.Script==240,"Already arrived Goku only plays challenge dialogue");pages++;Step(g,z=>z.AdvanceDialogue());}else Step(g,z=>z.TickStory());
            }
            Check(pages==3&&g.State.Party.Count==1&&Record(g.State.Party[0])==expected&&g.State.Story.GokuCapsule.Frame==0,"Both earlier arrivals preserve actual5HP/1Ki Goku without duplicate join or heal");
        }
        // The fixed-color restore is subtraction by zero,so full map brightness.
        Check(data.GinyuField.RestoredAtlas==data.Map(16).Atlas,"Original native61 subtract0 restores unchanged map atlas");
        var originalAtlas=content.Pixels(data.Map(16).Atlas);var frozen=content.Pixels(data.GinyuField.FrozenAtlas);
        for(var i=0;i<frozen.Length;i++)Check((i&3)==3?frozen[i]==originalAtlas[i]:frozen[i]==Expand(Math.Max(0,(originalAtlas[i]>>3)-12)),"Original CGADSUB82 subtract12/no-halving pixels");
        byte Expand(int value)=>(byte)((value<<3)|(value>>2));
        return [$"Independent Goku capsule:{movies} late/early arrival routes,1102 bundled frames/three interactive captions,{boundaryCases} original northern boundary/flight/terrain/flag cases,{guards} malformed owners and{futures} canonical saved futures pass. Actual stored Goku and waiting party resources persist;early Recoome/Guldo andJeice/Burter fights resume.","Post-duo predecessors and suppressed random encounters/altered-level/5HP components are controlled evidence,not earned uninterrupted campaign acceptance. Original script31 chase/retry,Ginyu body-change battle,full choreography/audio/global cadence and complete campaign/PC acceptance remain unfinished. Runtime executes no ROM/source CPU/SPC/APU/reference assembly;fixed image export used an isolated offline source CPU."];
    }
    private static List<(int X,int Y)> FlightRoute(PcSession g)
    {
        // Plan legal movement around the original impassable terrain instead
        // of inserting coordinates or letting the test press into a wall.
        var map=g.Data.Map(16);var start=(g.State.X,g.State.Y);var target=(1976,956);
        var queue=new PriorityQueue<(int X,int Y),int>();var costs=new Dictionary<(int,int),int>{{start,0}};var previous=new Dictionary<(int,int),((int,int) Parent,(int,int) Direction)>();queue.Enqueue(start,0);
        var directions=new[]{(0,-1),(1,0),(-1,0),(0,1)};
        bool Probe(int x,int y)=>map.TerrainAt(x,y) is not(2 or 0x10);
        bool Pass(int x,int y,int dx,int dy)
        {
            for(var i=1;i<=2;i++){var nx=x+dx*i;var ny=y+dy*i;if(nx<16||ny<16||nx>map.Width-16||ny>map.Height-16)return false;if(dx!=0?!Probe(nx+dx*8,ny):!Probe(nx+4,ny+dy*4)||!Probe(nx-4,ny+dy*4))return false;}return true;
        }
        while(queue.TryDequeue(out var at,out _))
        {
            if(at==target){var route=new List<(int,int)>();for(var p=at;p!=start;p=previous[p].Parent){route.Add(previous[p].Direction);}route.Reverse();return route;}
            foreach(var (dx,dy) in directions)
            {
                var next=(at.X+dx*2,at.Y+dy*2);if(!Pass(at.X,at.Y,dx,dy))continue;var cost=costs[at]+1;if(costs.TryGetValue(next,out var old)&&old<=cost)continue;costs[next]=cost;previous[next]=(at,(dx,dy));queue.Enqueue(next,cost+(Math.Abs(next.Item1-target.Item1)+Math.Abs(next.Item2-target.Item2))/2);
            }
        }
        throw new InvalidOperationException("No legal original terrain route to northern Ginyu field.");
    }
}
