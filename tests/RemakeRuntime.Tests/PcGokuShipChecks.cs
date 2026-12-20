using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcGokuShipChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var routes=0;var motion=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action,bool raster=false)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Ship canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Ship saved future");_=PcSession.Restore(content,g.Save());if(raster)Check(PcEarlyStoryRenderer.Render(g).AsSpan().SequenceEqual(PcEarlyStoryRenderer.Render(copy)),"Ship saved raster");futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed Goku ship state accepted");}
        Check(source.ReadWord(0x03EA55+20*2)==0xEE2A&&source.ReadWord(0x06D109+80*2)==0xDF85,"Source Goku restore and script50");
        var script=Convert.FromHexString("0B018EDF055F0116010560011601");for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06DF85+i)==script[i],"Original ship dialogue branches");
        Check(source.ReadByte(0x03EE2A+35)==0xAD&&source.ReadByte(0x03EE2A+36)==0x80&&source.ReadByte(0x03EE2A+37)==1,"Source retained180 flag byte gate");
        var bulmaRoute=PcShipReference.AftermathRoute(source,false);var playerRoute=PcShipReference.AftermathRoute(source,true);Check(bulmaRoute.Length==116&&playerRoute.Length==83,"Actual source route durations");
        foreach(var level in new[]{5,13,16,47})foreach(var epoch in new[]{false,true})foreach(var caption in new[]{0,1,2})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.X=336;g.State.Y=896;g.State.WorldPlayerGroup=1;
            g.State.Party=[PcFighter.Create(data,9,1,20),new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6,Bp=0}];
            g.State.Party[0].Hp=5;g.State.Party[0].Ki=1;g.State.Party[0].Experience+=77;
            var stored=PcFighter.Create(data,57,0,level);stored.Hp=5;stored.Ki=1;g.State.StoredParty=[stored];
            g.State.StoryFlags.UnionWith(["quest:0","quest:3","quest:7","quest:24","quest:27","quest:29","quest:197"]);if(epoch)g.State.StoryFlags.Add("quest:135");
            g.State.Story=new(){Stage=PcStoryStage.NamekDodoria,Dodoria=new(){Phase=PcNamekDodoriaPhase.AftermathBoundary,OriginX=336,OriginY=896},Scene=new(){Kind=PcEarlySceneKind.NamekDodoria,Frames=405}};
            // Retained older boundary,not a fresh earned campaign or a changed player save.
            g=PcSession.Restore(content,g.Save());Check(g.State.Story?.GokuShip?.Phase==PcGokuShipPhase.BulmaApproach,"Old retained aftermath resumes connected ship owner");
            var party=JsonSerializer.Serialize(g.State.Party);var resources=JsonSerializer.Serialize(new{g.State.Hand,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
            var expected=epoch?null:PcReferenceCombat.LevelUp(rom,stored.ToRecord(data),0,stored.Experience,(13-level)&255);
            Reject(g,s=>s.Story!.GokuShip!.Timer=116);Reject(g,s=>s.Story!.GokuShip!.OriginX++);Reject(g,s=>s.Story!.GokuShip!.BulmaPixels=1);
            for(var i=0;i<bulmaRoute.Length;i++){Step(g,x=>x.TickStory());Check(bulmaRoute[i]==(360,736+g.State.Story!.GokuShip!.BulmaPixels),"Exact original actor route frame");}Check(g.State.Dialogue?.Script==0x15E&&g.State.Story!.GokuShip!.BulmaPixels==112,"Actual route3 actor advances112 pixels then Bulma dialogue");
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());for(var i=0;i<32;i++)Step(g,x=>x.TickStory());for(var i=0;i<playerRoute.Length;i++){Step(g,x=>x.TickStory());Check(playerRoute[i]==(g.State.X,g.State.Y),"Exact original player route frame");}
            Check(g.State.Y==580&&g.State.Story!.GokuShip!.Phase==PcGokuShipPhase.CinematicOpening,"Actual route4 player moves79 times at speed4");
            var guard=0;var reference=new EffectVmMemory(new byte[0x20000]);var started=false;
            while(g.State.Story?.GokuShip?.Phase!=PcGokuShipPhase.ShipFade)
            {
                Check(++guard<1800,"Departure cinematic terminates");var n=g.State.Story!.GokuShip!;
                if(g.State.Dialogue is not null&&(caption==0&&n.Phase==PcGokuShipPhase.CinematicWait||caption==1&&n.Phase==PcGokuShipPhase.CinematicLaunch&&n.Motion!.Stage>=5||caption==2&&n.Phase==PcGokuShipPhase.CinematicDialogue))
                {Step(g,x=>x.AdvanceDialogue());continue;}
                var compare=n.Phase==PcGokuShipPhase.CinematicLaunch;
                if(compare)
                {
                    if(!started){var d=n.Motion!;reference.WriteByte(0x1221,d.Stage);reference.WriteWord(0x1210,d.NearX);reference.WriteWord(0x1214,d.NearY);reference.WriteWord(0x124A,d.FarX);reference.WriteWord(0x124C,d.FarY);reference.WriteByte(0x122C,d.Window);started=true;}
                    PcShipReference.Advance(source,reference,false,(int)g.State.Ticks);
                }
                Step(g,x=>x.TickStory(),guard==400);
                if(compare&&g.State.Story?.GokuShip?.Motion is{} m)
                {Check((m.Stage,m.NearX,m.NearY,m.FarX,m.FarY,m.Window)==(reference.ReadByte(0x1221),reference.ReadWord(0x1210),reference.ReadWord(0x1214),reference.ReadWord(0x124A),reference.ReadWord(0x124C),reference.ReadByte(0x122C)),"Goku departure matches pure source motion cases");motion++;}
                if(level==16&&!epoch&&caption==0&&g.State.Story?.GokuShip?.Phase==PcGokuShipPhase.CinematicLaunch&&g.State.Story.GokuShip.Motion!.Stage==8)File.WriteAllBytes(Path.Combine(output,"pc-goku-ship10861-departure.rgba"),PcEarlyStoryRenderer.Render(g));
            }
            var p=g.State.Party.Single();Check(p.Curve==0&&g.State.Map==62&&g.State.RoomDoor==159&&g.State.X==76&&g.State.Y==112,"Actual ship room/spawn and restored Goku");
            Check(JsonSerializer.Serialize(g.State.StoredParty.Where(p=>g.State.GokuShipField!.NamekOrder.Contains(p.Curve??-1)).ToList())==party,"Departing Namek fighters preserve full typed records and order");
            Check(resources==JsonSerializer.Serialize(new{g.State.Hand,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom})&&g.QuestFlag(197)&&g.QuestFlag(135)==epoch&&!g.QuestFlag(27),"Chapter resets low quest bank only;resources/high flags retained");
            if(epoch)Check(JsonSerializer.Serialize(p)==JsonSerializer.Serialize(stored)&&g.QuestFlag(1),"Nonzero180 byte skips grant and preserves HP/Ki/XP");
            else Check((p.Level,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Experience)==(expected!.Level,expected.Hp,expected.Ki,expected.MaxHp,expected.MaxKi,expected.Bp,expected.Experience)&&!g.QuestFlag(1),"Original byte-wrapped scripted grant,including higher level and cap");
            Reject(g,s=>s.GokuShipField!.NamekOrder=[0]);Reject(g,s=>s.RoomDoor=158);Reject(g,s=>s.Story!.GokuShip!.Timer=33);
            for(var i=0;i<33;i++)Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Script==(epoch?0x160:0x15F),"Ship script50 selects correct original text");while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
            Check(g.State.Story is null&&g.State.GokuShipField is not null&&!g.ToggleFlight(),"Ship releases walking control and blocks flight");
            if(level==16&&!epoch&&caption==0)
            {
                File.WriteAllBytes(Path.Combine(output,"pc-goku-ship10861-room.rgba"),PcFieldRenderer.Render(g));
                for(var i=0;i<11;i++)Step(g,x=>x.Move(1,0));for(var i=0;i<20;i++)Step(g,x=>x.Move(0,-1));for(var i=0;i<41;i++)Step(g,x=>x.Move(1,0));Step(g,x=>x.Move(0,-1));
                Step(g,x=>x.Talk());Check(g.State.Dialogue?.Script==291,$"Ship console:{g.State.Map}/{g.State.RoomDoor}/{g.State.X}/{g.State.Y}/{g.State.Facing}/message{g.State.Dialogue?.Script}");Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue?.Choice==37,"Original Eat/Nothing choice");
                Reject(g,s=>s.RoomDoor=158);var unchanged=JsonSerializer.Serialize(g.State.Party);Step(g,x=>x.ChooseDialogue(1));while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());Check(JsonSerializer.Serialize(g.State.Party)==unchanged,"Nothing preserves HP/Ki");
                g.State.Party[0].Hp=0;g.State.Party[0].Ki=1;var earned=(g.State.Party[0].Bp,g.State.Party[0].Experience,g.State.Party[0].Level,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom);
                Step(g,x=>x.Talk());Step(g,x=>x.AdvanceDialogue());Step(g,x=>x.ChooseDialogue(0));Check(g.State.Dialogue is{Script:292,WaitTicks:64}&&g.State.Party[0].Hp==g.State.Party[0].MaxHp&&g.State.Party[0].Ki==g.State.Party[0].MaxKi,"Eat restores source HP/Ki and message124");
                for(var i=0;i<64;i++)Step(g,x=>x.TickDialogue());while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());Check(earned==(g.State.Party[0].Bp,g.State.Party[0].Experience,g.State.Party[0].Level,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom),"Food grants no stats/XP or spends currency/RNG");
                for(var i=0;i<41;i++)Step(g,x=>x.Move(-1,0));for(var i=0;i<20;i++)Step(g,x=>x.Move(0,1));for(var i=0;i<11;i++)Step(g,x=>x.Move(-1,0));
                var before=JsonSerializer.Serialize(g.State.Party);var steps=0;while(g.State.Story is null&&steps++<20)Step(g,x=>x.Move(0,-1));Check(g.State.Map==61&&g.State.RoomDoor==158&&g.State.X==80&&g.State.Y==128,$"Ordinary Up movement enters training:{g.State.Map}/{g.State.RoomDoor}/{g.State.X}/{g.State.Y}/{g.State.Story?.GokuShip?.Phase}");
                for(var i=0;i<33;i++)Step(g,x=>x.TickStory());Check(g.State.Story is null,"Training fade releases control");
                Step(g,x=>x.Move(0,-1));Check(g.State.RoomDoor==159,"Actual reverse ship doorway");for(var i=0;i<33;i++)Step(g,x=>x.TickStory());
                for(var i=0;i<10&&g.State.Story is null;i++)Step(g,x=>x.Move(0,-1));Check(g.State.RoomDoor==158,"Ordinary reentry does not reset Goku");for(var i=0;i<33;i++)Step(g,x=>x.TickStory());
                for(var i=0;i<16;i++)Step(g,x=>x.Move(0,1));for(var i=0;i<48;i++)Step(g,x=>x.Move(1,0));for(var i=0;i<6;i++)Step(g,x=>x.Move(0,-1));
                Check(g.State.PendingFieldScript==0x45&&g.State.X==128&&g.State.Y==139,"Actual Down/Right/Up movement reaches gravity script45");Check(JsonSerializer.Serialize(g.State.Party)==before,"Ship walking/machine request preserves Goku");
                File.WriteAllBytes(Path.Combine(output,"pc-goku-ship10861-machine.rgba"),PcFieldRenderer.Render(g));
            }
            routes++;
        }
        return [$"Independent Goku ship:{routes} retained-boundary routes,{motion} source motion comparisons,{futures} canonical saved futures pass. Bulma/player routes,caption timing,stored Namek roster,wrapped/capped Goku grants,180-byte branch,ship script50,console Eat/Nothing,walking room/reverse entry and terrain43 gravity request pass;199 source actor/player route frames match.",
            "Full cinematic/field pixels,global input/RNG/timing/audio,gravity training and subsequent Namek/finale/endings remain unfinished. These altered-stat/boundary fixtures are component evidence,not a new earned full campaign."];
    }
}
