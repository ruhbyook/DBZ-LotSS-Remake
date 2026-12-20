using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcNamekChildChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var source=new OriginalEffectData(rom);var futures=0;var cases=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var clone=PcSession.Restore(content,saved);Check(clone.Save()==saved,"Child canonical save");action(g);action(clone);Check(g.Save()==clone.Save(),"Child saved future");Check(PcFieldRenderer.Render(g).AsSpan().SequenceEqual(PcFieldRenderer.Render(clone)),"Child saved raster future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed child owner accepted");}
        var script=Convert.FromHexString("0C1E05BC001610101B14240F1710100B001BD505BD00121ED505BE00161A71160C030C050B042BD5010B0632D51238D50B1C38D50D060C1C01");
        Check(source.ReadWord(0x06D109+19*2)==0xD502&&source.ReadWord(0x03B6A8+20*2)==0xBB08,"Actual hidden-child source selectors");
        for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06D502+i)==script[i],"Complete original rescue script");
        Check(source.ReadByte(0x03A098)==0x70&&source.ReadByte(0x03A09C)==0x80&&source.ReadByte(0x03A0AA)==0x64&&source.ReadByte(0x03A0BA)==0x54,"Original Search bounds");
        PcSession Room(int x=112,int y=96,int facing=1,int count=3)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.X=640;g.State.Y=1732;g.State.Party=[];
            for(var i=0;i<count;i++){var p=PcFighter.Create(content.Data,9,1,9);p.Hp=17+i;p.Ki=2;p.Experience+=7;p.ActionCursor=3;p.Status=2;p.StatusGate=3;p.Attack=7;p.Defense=8;p.Style=2;g.State.Party.Add(p);}
            g.EnterRoom(40);g.State.X=x;g.State.Y=y;g.State.Facing=facing;return g;
        }
        void Finish(PcSession g)
        {var guard=0;while(g.State.Story is not null){Check(++guard<120,"Rescue terminates");if(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());else Step(g,x=>x.TickStory());}}
        Check(content.Data.Messages.Single(m=>m.Id==0xBD).Operations.All(o=>o.Kind=="text"&&o.Pages!.Length==0)&&
            source.ReadWord(0x069E88)==65535&&source.ReadWord(0x069E8C)==65535&&source.ReadWord(0x069E90)==65535,"Patched no-ball branch has three intentionally empty portrait/text entries");
        var walking=Room(128,168,1);var probe=Room(128,168,1);
        var queue=new Queue<(int X,int Y)>();queue.Enqueue((128,168));
        var paths=new Dictionary<(int X,int Y),List<(int Dx,int Dy)>> {[(128,168)]=[]};
        (int X,int Y)? destination=null;
        while(queue.TryDequeue(out var at))
        {
            if(at.X>=112&&at.X<128&&at.Y<100){destination=at;break;}
            foreach(var d in new[]{(Dx:0,Dy:-1),(Dx:-1,Dy:0),(Dx:1,Dy:0),(Dx:0,Dy:1)})
            {
                var next=(X:at.X+d.Dx,Y:at.Y+d.Dy);
                if(next.X<16||next.X>240||next.Y<16||next.Y>168||paths.ContainsKey(next))continue;
                probe.State.X=at.X;probe.State.Y=at.Y;
                if(!probe.Move(d.Dx,d.Dy))continue;
                Check(probe.State.RoomDoor==40&&probe.State.Dialogue is null,"Collision exploration stays inside the room");
                paths[next]=[..paths[at],d];queue.Enqueue(next);
            }
        }
        Check(destination is not null,"Hiding place reachable through normal room collision");
        foreach(var d in paths[destination!.Value])Step(walking,g=>Check(g.Move(d.Dx,d.Dy),"Ordinary collision-checked walking"));
        walking.Move(0,-1);
        Step(walking,g=>g.Search());Check(walking.State.Story?.Stage==PcStoryStage.NamekChild,"Legal walking from room spawn reaches rescue Search");Finish(walking);
        // Boundary probes assert that the command never becomes a nearby Talk
        // trigger and cannot grant the child a second time.
        foreach(var facing in Enumerable.Range(0,4))foreach(var x in new[]{103,104,111,112,127,128})foreach(var y in new[]{83,84,99,100})
        {
            var g=Room(x,y,facing);g.Search();var yes=facing==1&&x>=112&&x<128&&y<100||facing==3&&x>=104&&x<112&&y>=84&&y<100;
            Check((g.State.Story?.Stage==PcStoryStage.NamekChild)==yes,"Exact rescue Search rectangle/facing");
            Check(yes||g.State.Dialogue?.Script==6,"Ordinary no-result Search dialogue");cases++;
        }
        foreach(var ball in new[]{false,true})foreach(var mask in Enumerable.Range(0,8))
        {
            var g=Room(ball?108:112,96,ball?3:1);g.State.StoryFlags.Add("quest:197");if(ball)g.State.StoryFlags.Add("quest:0");
            foreach(var (flag,bit) in new[]{(4,1),(6,2),(28,4)})if((mask&bit)!=0)g.State.StoryFlags.Add($"quest:{flag}");
            var party=JsonSerializer.Serialize(g.State.Party);var resources=(g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,JsonSerializer.Serialize(g.State.Inventory));
            Step(g,x=>x.Search());Check(g.State.Dialogue?.Script==0xBC&&JsonSerializer.Serialize(g.State.Party)==party,"Introduction precedes roster mutation");
            Reject(g,s=>s.Story!.Child!.Ticks=1);Reject(g,s=>s.RoomDoor=41);Reject(g,s=>s.Facing=0);Reject(g,s=>s.Story!.Child!.Slot=0);
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
            for(var i=0;i<15;i++)Step(g,x=>x.TickStory());Check(g.State.Party.Count==3,"Sixteen-tick pre-spawn wait");
            Step(g,x=>x.TickStory());var child=g.State.Party[3];var record=child.ToRecord(content.Data);
            Check(child is{Id:84,Curve:12,Level:0,Hp:51,MaxHp:51,Ki:6,MaxKi:6,Bp:0,Experience:0}&&record.PriorityValue==1&&record.SlotFlags==192,"Native14 fixed child record without level-curve construction");
            Check(JsonSerializer.Serialize(g.State.Party.Take(3))==party,"Existing physical records retain HP/Ki/XP/status/cursor");
            Reject(g,s=>s.Story!.Child!.Ticks=15);Reject(g,s=>s.Party[3].Level=1);Reject(g,s=>s.Story!.Child!.Slot=8);

            for(var i=0;i<15;i++)Step(g,x=>x.TickStory());Check(g.State.Story!.Child!.Phase==PcNamekChildPhase.AfterAppearance,"Fifteen source fade frames"); if(mask==0&&!ball)File.WriteAllBytes(Path.Combine(output,"pc-hidden-child10748.rgba"),PcFieldRenderer.Render(g));
            for(var i=0;i<16;i++)Step(g,x=>x.TickStory());Check(ball ? g.State.Dialogue?.Script==0xBE&&!g.QuestFlag(3) : g.State.Dialogue is null&&g.State.Story is null&&g.QuestFlag(3),"Ball branch waits for dialogue; patched no-ball text is empty and completes immediately");
            Finish(g);Check(g.QuestFlag(3)&&g.QuestFlag(5)&&g.QuestFlag(30)&&g.QuestFlag(197),"Rescue completion flags");
            Check(g.QuestFlag(28)==((mask&5)!=0)&&g.QuestFlag(6)==((mask&2)!=0&&((mask&1)==0||(mask&4)!=0)),"All flag4/6/28 source branches");
            Check(resources==(g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,JsonSerializer.Serialize(g.State.Inventory)),"No invented recovery,card,XP or RNG reward");
            Step(g,x=>x.Search());Check(g.State.Story is null&&g.State.Party.Count==4&&g.State.Dialogue?.Script==6,"One-time child rescue");cases++;
        }
        foreach(var count in new[]{1,8,9})
        {
            var g=Room(count:count);g.State.Party[0].Hp=0;g.State.Party[0].Unavailable=true;var first=JsonSerializer.Serialize(g.State.Party[0]);
            var old=g.State.Party.Last().ToRecord(content.Data);Step(g,x=>x.Search());Finish(g);
            Check(g.State.Party.Count==Math.Min(9,count+1)&&g.State.Party[Math.Min(count,8)].Curve==12,"Native14 eight-record occupied scan and ninth-record replacement");
            Check(JsonSerializer.Serialize(g.State.Party[0])==first,"KO/unavailable record remains occupied");
            if(count==9){var child=g.State.Party[8];Check(child.Status==2&&child.ActionCursor==3&&child.Attack==7&&child.Defense==8&&child.Style==2&&child.BattleDefense==old.Defense&&child.BattleFavorite==old.FavoriteCardStyle,"Ninth-slot constructor retains untouched typed fields");}
            cases++;
        }
        // Real battle planning,damage/results and XP include the physical guest
        // record without offering it an order or constructing nonexistent level0.
        var fight=Room(count:1);fight.Search();Finish(fight);fight.ExitRoom();fight.State.X=128;fight.State.Y=128;fight.BeginBattle(0);
        var childIndex=1;Check(!fight.PlanningPlayers.Contains(childIndex)&&fight.AvailableSkills(childIndex,0).Count==0,"Child cannot receive battle orders");
        fight.State.Party[0].Bp=0xFFFFFF;fight.State.Party[0].Hp=fight.State.Party[0].MaxHp;
        foreach(var e in fight.State.Battle!.Enemies){e.Hp=1;e.Bp=1;}
        var rounds=0;while(fight.State.Phase==PcPhase.Battle)
        {Check(++rounds<40,"Guest victory completes");Step(fight,g=>g.CommitRound([new(0,0,g.AvailableSkills(0,0).First(s=>s!=PcSession.GrabSkill),0)]));while(fight.State.Battle!.EventCursor<fight.State.Battle.Events.Count)Step(fight,g=>g.AdvanceEvent());}
        Check(fight.State.Phase==PcPhase.Victory&&fight.State.Party[childIndex].Hp==51,"Guest is not targeted in a real round");
        Step(fight,g=>PcBattleDropChecks.FinishVictory(g));var guest=fight.State.Party[childIndex];Check(guest.Experience>0&&guest.Level==0&&guest.Bp==0&&guest.Ki==6,"Guest earns source XP but has zero level cap");
        var lost=false;for(ushort seed=1;seed<33&&!lost;seed++)
        {
            var g=PcSession.Restore(content,fight.Save());g.State.Party[0].Hp=1;g.State.Party[0].Bp=1;g.State.AttackRandom=seed;g.BeginBattle(0);
            foreach(var e in g.State.Battle!.Enemies){e.Bp=0xFFFFFF;e.Hp=e.MaxHp;}
            g.CommitRound([new(0,0,0,0)]);while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
            if(g.State.Phase==PcPhase.Defeat){Check(g.State.Party[1].Hp==51,"Living guest does not prevent party defeat");_=PcSession.Restore(content,g.Save());lost=true;}
        }
        Check(lost,"Guest party defeat exercised");
        return [$"Independent hidden-child Search/rescue: {cases} source branch/capacity/boundary cases, {futures} canonical saved/raster futures; actual battle guest selection,XP and defeat; no source CPU/player files."];
    }
}
