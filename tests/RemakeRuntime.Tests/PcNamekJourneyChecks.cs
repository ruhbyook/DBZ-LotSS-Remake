using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcNamekJourneyChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var vectors=0;var futures=0;var routes=0;string? entryBoundary=null;var dialogueCases=0;
        void Check(bool b,string name){if(!b)throw new InvalidOperationException(name);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Namek canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Namek saved future");futures++;}
        void Reject(PcSession g,Action<PcSave> mutation,string name)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;mutation(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(Exception e)when(e is InvalidDataException or InvalidOperationException or ArgumentException){return;}throw new InvalidOperationException("Accepted "+name);}
        foreach(var arrival in new[]{false,true})foreach(var stage in Enumerable.Range(0,arrival?14:15))foreach(var clock in new[]{0,1,2,31})
        foreach(var far in new[]{0,16,108,768,65512,65535})foreach(var near in new[]{0,384,65535})foreach(var window in new[]{0,48,64})
        {
            var d=new PcShipMotionState{Stage=stage,NearX=65534,FarX=2,NearY=near,FarY=far,Window=window};
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteWord(0x1210,d.NearX);m.WriteWord(0x1214,near);m.WriteWord(0x124A,d.FarX);m.WriteWord(0x124C,far);m.WriteByte(0x122C,window);m.WriteByte(0x1221,stage);
            var expected=PcShipReference.Advance(source,m,arrival,clock);var done=d.Advance(arrival,clock);
            Check(done==expected&&d.Stage==m.ReadByte(0x1221)&&d.NearX==m.ReadWord(0x1210)&&d.NearY==m.ReadWord(0x1214)&&d.FarX==m.ReadWord(0x124A)&&d.FarY==m.ReadWord(0x124C)&&d.Window==m.ReadByte(0x122C),$"Source ship motion{arrival}/{stage}/{clock}/{far}/{near}/{window}");vectors++;
        }
        Check(source.ReadWord(0x03B6A8+0x13*2)==0xBA7C&&source.ReadWord(0x03B6A8+0x6A*2)==0xD28E,"Actual capsule/Scouter native selectors");
        Check(source.ReadWord(0x06D109+18*2)==0xD494&&data.NamekJourney.FollowingCaption==source.ReadWord(0x04D937+26)&&source.ReadByte(0x04D997+13)==5,"Actual Namek script/caption transition");
        PcSession Fixture(int[] curves,bool scouter,bool full)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=5;g.State.X=1896;g.State.Y=1866;g.State.WorldPlayerGroup=0;
            g.State.Party=[];int[] actors=[57,9,1,10,11,12,13];
            foreach(var c in curves){var p=PcFighter.Create(data,actors[c],c,9);p.Hp=3+c;p.Ki=1;p.Experience+=73;g.State.Party.Add(p);}
            g.State.StoredParty=g.State.Party.Select(Clone).ToList();g.State.StoredParty.Single(p=>p.Curve==0).Hp=1;
            g.State.Story=new(){Stage=PcStoryStage.SaiyanCampaign,Saiyan=new(){Phase=PcSaiyanPhase.NamekDepartureBoundary,SourceStage=11,OriginalOrder=curves.ToArray(),Vegeta=new(){Rejoined=true,OriginX=1312,OriginY=1178,RouteClock=488,Survivors=g.State.Party.Where(p=>p.Curve!=0).Select(Clone).ToList()}}};
            g.State.Inventory=full?Enumerable.Range(0,24).Select(i=>new PcInventoryItem(1,64)).ToList():[];
            if(scouter)g.State.Inventory.Add(new(23,80));g.State.StoryFlags.Add("quest:197");g.State.StoryFlags.Add("quest:2");return g;
        }
        foreach(var test in new[]{(new[]{0,1},false,false),(new[]{0,1,3,4,5,6},true,false),(new[]{0,1,2,3,4,5,6},false,true),(new[]{3,1,0,5,6,4},false,false)})
        {
            var g=Fixture(test.Item1,test.Item2,test.Item3);var party=JsonSerializer.Serialize(g.State.Party);var goku=JsonSerializer.Serialize(g.State.Party.Single(p=>p.Curve==0));
            var expectedParty=g.State.Party.Where(p=>p.Curve!=0).Select(Clone).ToArray();var expectedOrder=test.Item1.Where(c=>c!=0).ToArray();
            var economy=JsonSerializer.Serialize(new{g.State.Hand,g.State.EnemyCardIdentities,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni});
            Step(g,x=>x.TickStory());Check(g.State.Story?.Stage==PcStoryStage.NamekJourney&&g.State.Story.Scene?.Kind==PcEarlySceneKind.NamekShipDeparture,"Vegeta caption boundary enters independent ship sequence");
            Reject(g,s=>s.Story!.Namek=null,"missing Namek owner");Reject(g,s=>s.Story!.Namek!.PartyOrder=[0,0],"duplicate journey roster");
            Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Script==89,"Actual ship narration starts");
            var ship=content.Image(data.NamekJourney.ShipImage);var shipPixels=content.Pixels(ship.Id);var shipView=PcEarlyStoryRenderer.Render(g);var checkedPixels=0;
            for(var i=0;i<ship.Width*ship.Height&&checkedPixels<20;i++)if(shipPixels[i*4+3]!=0)
            {var x=132-ship.OriginX+i%ship.Width;var y=100-ship.OriginY+i/ship.Width;Check(shipPixels.AsSpan(i*4,4).SequenceEqual(shipView.AsSpan((y*256+x)*4,4)),"Decoded ship is visible above the actual travel backdrop");checkedPixels++;}
            Check(checkedPixels==20,"Ship has visible decoded pixels");
            for(var i=0;i<5;i++)Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Operation==0,"Ship scroll can animate without consuming narration input");
            Step(g,x=>x.AdvanceDialogue());Check(g.State.Story!.Scene!.Step==2&&g.State.Dialogue is null&&g.State.Story.Namek!.HiddenDialogue is{Script:89,Operation:1},"Confirm suspends the remaining ship narration");
            Reject(g,s=>s.Story!.Namek!.HiddenDialogue=null,"lost suspended narration");Reject(g,s=>s.Story!.Namek!.HiddenDialogue!.Operation=0,"replayed ship line");Reject(g,s=>s.Story!.Namek!.Motion!.FarY=-1,"negative word scroll");
            Reject(g,s=>s.Story!.Namek!.HiddenDialogue!.StopBeforeOperation=2,"foreign partial narration owner");
            Reject(g,s=>s.Story!.Namek!.Motion!.Landed=true,"premature landing");
            var captions=0;var arrivalPages=0;var flyFrames=0;var giftSeen=false;var rendered=new HashSet<string>();
            for(var count=0;g.State.Story is not null&&count<4000;count++)
            {
                var scene=g.State.Story.Scene!;
                if(entryBoundary is null&&scene.Kind==PcEarlySceneKind.NamekShipArrival&&scene.Step==4&&scene.ExitFadeTicks==47)entryBoundary=g.Save();
                if(scene.Kind==PcEarlySceneKind.NamekFieldEntry)
                {
                    Check(g.State.Map==9&&g.State.WorldPlayerGroup==1&&g.State.Party.Select(p=>p.Curve!.Value).SequenceEqual(expectedOrder),"Source Namek roster removes only Goku and retains order");
                    Check(JsonSerializer.Serialize(g.State.Party)==JsonSerializer.Serialize(expectedParty)&&JsonSerializer.Serialize(g.State.StoredParty.Single(p=>p.Curve==0))==goku,"Namek arrival retains current stats and stores injured Goku without healing");
                    if(scene.Step is 1 or 2)flyFrames++;
                    if(scene.Step==5)giftSeen=true;
                }
                else Check(JsonSerializer.Serialize(g.State.Party)==party,"Travel narration grants no invented levels or healing");
                if(g.State.Dialogue is {} d)
                {
                    if(d.PendingGift is not null){Step(g,x=>x.ReplaceForGift(0));continue;}
                    if(g.AnimatesDialogueStory)
                    {
                        var pause=scene.Kind==PcEarlySceneKind.NamekShipArrival&&scene.Step==3?90:3;
                        for(var i=0;i<pause;i++)Step(g,x=>x.TickStory());
                    }
                    if(d.Script==125)captions++;if(d.Script==140)arrivalPages++;
                    Step(g,x=>x.AdvanceDialogue());
                }
                else if(g.StoryNeedsTicks)Step(g,x=>x.TickStory());
                else throw new InvalidOperationException("Namek journey lost its continuation.");
                if(routes==0&&g.State.Story?.Scene is {} active&&active.Kind!=PcEarlySceneKind.Caption&&active.Frames%73==0)
                {
                    var rgba=PcEarlyStoryRenderer.Render(g);var tag=$"{active.Kind}-{active.Step}";
                    if(rendered.Add(tag)){File.WriteAllText(Path.Combine(output,"journey-"+tag+".pcsave.json"),g.Save());File.WriteAllBytes(Path.Combine(output,"pc-namek-"+tag+".rgba"),rgba);File.WriteAllText(Path.Combine(output,"pc-namek-"+tag+".json"),JsonSerializer.Serialize(new{Scene=active,Namek=g.State.Story.Namek}));}
                }
            }
            Check(g.State.Story is null&&g.State.Phase==PcPhase.Field&&g.State.Map==9&&g.State.X==384&&g.State.Y==880,"Travel and original arrival script release playable Namek field");
            Check(g.QuestFlag(31)&&g.VisibleNpcs.All(n=>n.Id!=59),"Completed Namek arrival retires Bulma before field control returns");
            Check(captions==1&&arrivalPages==2&&flyFrames==134,"Following caption,arrival pages and both67-tick capsule passes retained");
            Check(g.State.Inventory.Any(i=>i.Id==23&&i.Attributes==80)&&giftSeen!=test.Item2&&g.State.Inventory.Count==(test.Item3?24:1),"Scouter presence/full inventory uses the original one-time gift attributes");
            Check(g.QuestFlag(197)&&(g.QuestFlag(6)&&Enumerable.Range(0,6).All(i=>!g.QuestFlag(i))&&!g.QuestFlag(7)),"Chapter flags preserve high quest bits and distinct held/gift Scouter branches");
            Check(economy==JsonSerializer.Serialize(new{g.State.Hand,g.State.EnemyCardIdentities,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni}),"Story creates no extra card/RNG/money transactions");
            Step(g,x=>Check(x.ToggleFlight(),"Namek field flight is available"));var xBefore=g.State.X;
            for(var i=0;i<4;i++)Step(g,x=>x.Move(1,0,true));Check(g.State.X==xBefore+16,"Actual fast-flight steps work on Namek");
            if(routes==0)
            {
                File.WriteAllBytes(Path.Combine(output,"pc-namek-field.rgba"),PcFieldRenderer.Render(g));
                var encounter=data.Map(9).Regions.First(r=>r.Groups.Length>0).Groups[0];g.BeginBattle(encounter);
                foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=100;}foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=100;e.Style=0;e.Attack=1;e.Defense=8;}
                g.State.Hand[0]=new(1,8,0);Step(g,x=>x.CommitRound([new(0,0,0,0)]));Check(g.State.Battle!.Events.Count>0,"Actual first-region Namek encounter creates a combat round");while(g.State.Battle.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());
            }
            routes++;
        }
        Check(entryBoundary is not null,"Retained exact pre-entry state for arrival branches");
        var messages=new HashSet<int>();int[] humanCurves=[3,5,4,6];int[] actorIds=[57,9,1,10,11,12,13];
        for(var mask=0;mask<16;mask++)
        {
            var g=PcSession.Restore(content,entryBoundary!);var selected=humanCurves.Where((_,i)=>(mask&(1<<i))!=0).ToArray();
            foreach(var c in selected)if(!g.State.StoredParty.Any(p=>p.Curve==c))g.State.StoredParty.Add(PcFighter.Create(data,actorIds[c],c,9));
            g.State.Story!.Namek!.PartyOrder=new[]{0,1}.Concat(selected).ToArray();g.State.Inventory=[new(23,80)];
            Step(g,x=>x.TickStory());var expected=(mask&1)!=0?(mask&2)!=0?184:183:(mask&2)!=0?185:182;
            Check(g.State.Dialogue?.Script==expected,"Actual Krillin/Yamcha arrival branch");messages.Add(expected);
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
            for(var i=0;i<134;i++)Step(g,x=>x.TickStory());expected=(mask&4)!=0?(mask&8)!=0?303:186:(mask&8)!=0?187:302;
            Check(g.State.Dialogue?.Script==expected,"Actual Tien/Chiaotzu capsule-warning branch");messages.Add(expected);
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());for(var i=0;i<48;i++)Step(g,x=>x.TickStory());
            Check(g.State.Story is null&&g.State.Inventory.SequenceEqual(new[]{new PcInventoryItem(23,80)}),"All presence branches release field without a duplicate Scouter");Check(g.QuestFlag(31)&&g.VisibleNpcs.All(n=>n.Id!=59),"All arrival party branches retire Bulma");dialogueCases++;
        }
        Check(messages.SetEquals(new[]{182,183,184,185,186,187,302,303}),"All eight source arrival/warning messages reached");
        return [$"Independent Namek journey passes {vectors} source motion vectors and {futures} canonical saved futures across {routes} roster/Scouter/full-inventory routes and {dialogueCases} source presence-dialogue cases.",
            "Ship departure/arrival narration and saved movement,caption13,injured Goku storage,ordered surviving Namek party,both capsule passes,one-time Scouter and ordinary field/fast flight/first-region combat are connected without ROM/core execution.",
            "Synthetic roster/combat fixtures are component evidence. Full palette/layer/shader/dialogue frame fidelity,audio,later Namek story/battles,remaining combat/PC features and complete campaign acceptance remain unfinished."];
    }
    private static PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!;
}
