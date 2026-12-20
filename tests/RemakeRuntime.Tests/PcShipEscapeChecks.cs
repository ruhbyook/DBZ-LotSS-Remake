using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;

internal static class PcShipEscapeChecks
{
    internal static object Run(PcContent content,byte[] rom,string report)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var checks=0;var futures=0;var returns=0;var guards=0;var frames=0;var following=0;var consoles=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical ship Escape save");command(g);command(copy);Check(g.Save()==copy.Save(),"Exact ship Escape saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Bad(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed ship Escape save accepted");}
        void Pin(int at,byte[] bytes){for(var i=0;i<bytes.Length;i++)Check(source.ReadByte(at+i)==bytes[i],$"Original ship return source {at+i:X6}");}
        PcFieldEscapeReference.Check(rom);
        Pin(0x06FA2B,[20,21]);
        Pin(0x008BEC,[0xAD,0xA0,1,0xC9,0x15,0xD0,4,0xA9,0x9E,0x80,6,0xC9,0x14,0xD0,0x12,0xA9,0x9F]);
        Pin(0x02D97D,[0xA0,0,0,0x84,0x33,0x84,0x35,0xA0,0x80,0,0x8C,0xA2,1,0xAD,0xBD,1,0xC9,0x9E,0xD0,0x20,0xAD,0x48,0x16,0x10,0x0A,0xA9,0x8E,0x8D,0xA4,1,0x9C,0x59,0x0D]);
        (int Door,int Map,int X,int Y) Goal(int origin)
        {
            // Direct source table/control projection; no CPU or old field owner.
            var virtualMap=source.ReadByte(0x06F98D+origin);
            var door=virtualMap==source.ReadByte(0x008BF0)?source.ReadByte(0x008BF4):source.ReadByte(0x008BFC);
            var room=48+source.ReadByte(0x02E3FB+(source.ReadByte(0x02E629+door*5)&31));
            var x=door==158?source.ReadWord(0x02D985):source.ReadWord(0x02D9B6);
            var y=door==158?source.ReadByte(0x02D997):source.ReadWord(0x02D9BC);
            return(door,room,x,y);
        }
        PcSession Fixture(int door,int day,int history)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            g.State.Map=door==159?62:61;g.State.RoomDoor=door;g.State.X=door==159?76:128;g.State.Y=door==159?112:142;g.State.Facing=1;g.State.WorldPlayerGroup=0;
            var p=PcFighter.Create(data,57,0,20);p.Hp=5;p.Ki=1;p.Experience+=17;g.State.Party=[p];
            g.State.StoredParty=[PcFighter.Create(data,57,0,20),PcFighter.Create(data,9,1,20),PcFighter.Create(data,1,2,12)];
            g.State.StoredParty[1].Hp=19;g.State.StoredParty[2].Hp=0;g.State.StoredParty[2].Unavailable=true;
            g.State.GokuShipField=new(){NamekOrder=[1]};g.State.GokuShipField.GravityWins[2]=2;
            for(var b=0;b<8;b++)if((day&(1<<b))!=0)g.State.StoryFlags.Add($"quest:{128+b}");g.State.StoryFlags.Add("quest:197");
            g.State.FieldTravel=history==0?null:history==1?new(){EntryMap=9,X=2160,Y=2688,BaseX=2160,BaseY=2688}:new(){EntryMap=20,X=128,Y=128,BaseX=128,BaseY=128};
            g.State.Inventory=[new(0,200),new(22,64),new(22,64),new(3,200)];
            return PcSession.Restore(content,g.Save());
        }
        void Complete(PcSession g,string? capture=null)
        {
            var seen=new HashSet<PcFieldEscapePhase>();var ticks=0;
            while(g.State.Story?.Escape is{} n)
            {
                Check(++ticks<1000,"Ship Escape terminates");
                if(seen.Add(n.Phase)){Check(PcFieldRenderer.Render(g).Length==256*224*4,"Every saved Escape phase renders");frames++;}
                if(capture is not null&&n.Phase==PcFieldEscapePhase.FadeIn&&n.Timer==0)File.WriteAllText(Path.ChangeExtension(report,capture+".pcsave.json"),g.Save());
                Check(!g.CanUseEscape(1),"Escape owns item input");Step(g,x=>x.TickStory());
            }
        }
        foreach(var door in new[]{158,159})foreach(var day in new[]{0,4})foreach(var history in new[]{0,1,2})
        {
            var g=Fixture(door,day,history);var goal=Goal(door);
            Check(goal==(door==159?(158,61,128,142):(159,62,76,112)),"Source exit table, opposite virtual field and scripted room spawn");
            var retained=JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.GokuShipField,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,g.State.FieldTravel});
            Check(g.CanUseEscape(2)&&g.CanUseFieldUtility(2),"Ship Escape available without outdoor checkpoint history");
            Step(g,x=>Check(x.UseFieldUtility(2)==22,"Native field item menu dispatch"));
            Check(g.State.Inventory.Select(i=>i.Id).SequenceEqual(new[]{0,22,3}),"Selected duplicate consumed once");
            Bad(g,s=>s.Story!.Escape!.Destination=new(goal.Map,goal.X+8,goal.Y,1));Bad(g,s=>s.Story!.Escape!.OriginDoor=door==159?158:159);Bad(g,s=>s.GokuShipField=null);
            var capture=day==0&&history==0?$"from-{door}":null;Complete(g,capture);
            Check((g.State.RoomDoor,g.State.Map,g.State.X,g.State.Y)==(goal.Door,goal.Map,goal.X,goal.Y)&&!g.State.Flying&&!g.QuestFlag(32),"Lands inside opposite ship room at original scripted position");
            Check(retained==JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.GokuShipField,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,g.State.FieldTravel}),"HP/Ki/BP/XP,stored party,gravity/day history,hand,RNG,money and outdoor checkpoint unchanged");
            Check(g.CanOpenFieldItems&&!g.ToggleFlight(),"Returns walking room control, not free flight");
            if(capture is not null)File.WriteAllBytes(Path.ChangeExtension(report,capture+".rgba"),PcFieldRenderer.Render(g));
            Bad(g,s=>s.Flying=true);
            if(goal.Door==158)
            {
                var console=PcSession.Restore(content,g.Save());var days=console.GokuTravelDays;
                for(var step=0;step<4;step++)Step(console,x=>x.Move(0,-1));Check(console.State.PendingFieldScript==69,"Scripted landing position reaches gravity controls with ordinary movement");
                Step(console,x=>Check(x.ContinuePendingStory(),"Gravity contact acquires its normal owner"));Check(console.State.Story?.Stage==PcStoryStage.NamekGravitySetup&&console.State.Dialogue?.Script==293&&console.GokuTravelDays==days,"Gravity instructions open without consuming a day or training session");consoles++;
            }
            // The existing ordinary room exit still works after the saved Escape.
            Step(g,x=>x.ExitRoom());for(var i=0;i<33;i++)Step(g,x=>x.TickStory());Check(g.State.Story is null&&g.State.RoomDoor==door,"Following ordinary room exit preserves chapter control");following++;
            returns++;
        }
        foreach(var interior in new[]{false,true})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Inventory=[new(22,64)];if(interior)Step(g,x=>x.EnterRoom(1));
            Step(g,x=>x.UseFieldUtility(0));Complete(g);Check(g.State.Map==0&&g.State.RoomDoor is null&&!g.State.Flying,"Ordinary field/house still returns outdoors");
        }
        var otherworld=PcOtherworldEscapeChecks.Run(content,rom,Path.ChangeExtension(report,"otherworld.json"));
        return new{Passed=true,Checks=checks,SavedFutures=futures,ShipReturns=returns,FollowingRoomExits=following,FollowingGravityPrompts=consoles,RenderedPhases=frames,MalformedRefusals=guards,Otherworld=otherworld,CpuExecuted=false,PlayerFilesTouched=false,CampaignComplete=false,Scope="Assisted native ship Escape, both directions/two day states/three checkpoint histories, source tables/scripted spawn, saved phases, resource/roster/day retention, ordinary room exit and field/otherworld regressions. Full global timing/audio and earned campaign acceptance remain open."};
    }
}
