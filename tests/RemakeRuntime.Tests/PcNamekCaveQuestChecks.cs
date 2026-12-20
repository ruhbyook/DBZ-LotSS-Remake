using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Content.Effects;
internal static class PcNamekCaveQuestChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var futures=0;var vectors=0;var boundaries=0;var source=new OriginalEffectData(rom);
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Cave canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Cave exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed cave objective accepted");}
        var origin=File.ReadAllText(PcCapturePaths.State(content,output,"returned-field"));
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        PcSession Fixture(int map,int x,int y)
        {var g=PcSession.Restore(content,origin);g.State.Map=map;g.State.X=x;g.State.Y=y;g.State.Facing=1;g.State.NamekField=null;g.State.CaveProgress=new();return PcSession.Restore(content,g.Save());}
        bool NativeHit(PcWarp w,int x,int y)
        {
            // 06:EC76 branches on byte flags;these compare the source carry
            // and zero outcomes independently of the PC rectangle formula.
            if(w.Direction==0)return (ushort)(w.X-x+8)<16&&(ushort)(w.Y-y+8)<16;
            if(w.Direction>=128)
            {var carry=w.X>=x;if((w.Direction&64)!=0?carry:!carry)return false;return (ushort)(w.Y-y+8)<16;}
            if((w.Direction&16)!=0&&w.Y>=y)return false;
            if((w.Direction&16)==0&&w.Y<y)return false;
            return (ushort)(w.X-x+16)<32;
        }
        var maps=new[]{8,11,12,13,15,19,26,27,35,36,37,38,39,40,41};var routes=0;
        foreach(var map in maps)
        {
            var at=0x060000|source.ReadWord(0x06FA2D+map*2);var actual=content.Data.Map(map).Warps;
            foreach(var w in actual)
            {
                Check((w.X,w.Y,w.DestinationX,w.DestinationY,w.DestinationMap,w.Direction)==(source.ReadWord(at),source.ReadWord(at+2),source.ReadWord(at+4),source.ReadWord(at+6),(int)source.ReadByte(at+8),(int)source.ReadByte(at+9)),"Every decoded cave route matches source record");at+=10;routes++;
                for(var dx=-18;dx<=18;dx++)for(var dy=-9;dy<=9;dy++){Check(PcNamekCaveTravel.Hits(w,w.X+dx,w.Y+dy)==NativeHit(w,w.X+dx,w.Y+dy),"Original directional warp boundary/carry");boundaries++;}
            }
            Check(source.ReadWord(at)==65535,"Source cave route terminator");
        }
        // Actual collision approaches in each crank room begin from a
        // constructed position. The owner,Look pages and effects are real PC
        // operations;these are not earned whole-campaign traversal evidence.
        var histories=new[]{0,35,36,38,41,255};
        foreach(var recent in histories)foreach(var previous in histories)foreach(var oldest in histories)foreach(var room in Enumerable.Range(35,7))
        {
            var g=Fixture(room,128,68);g.State.StoryFlags.Remove("quest:0");g.State.CaveProgress=new(){Recent=recent,Previous=previous,Oldest=oldest};g.State.StoryFlags.Remove($"quest:{room}");
            var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x1A0,room);memory.WriteByte(0x1E8,recent);memory.WriteByte(0x1E9,previous);memory.WriteByte(0x1EA,oldest);
            for(var flag=0;flag<256;flag++)if(g.QuestFlag(flag))memory.WriteByte(0x170+(flag>>3),memory.ReadByte(0x170+(flag>>3))|(1<<(flag&7)));
            PcNamekCrankReference.Execute(memory);memory.WriteByte(0x170+(room>>3),memory.ReadByte(0x170+(room>>3))|(1<<(room&7)));
            var resources=Resources(g);Step(g,x=>x.Search());Check(g.State.Story?.Search is{CrankPrompt:true},"Look asks before crank activation");Step(g,x=>x.AdvanceDialogue());Step(g,x=>x.ChooseDialogue(0));Check(g.State.Story?.CaveQuest?.Script==room-2,"Actual Look selects matching crank script");
            if(vectors==0){Reject(g,s=>s.Story!.CaveQuest!.Script=29);Reject(g,s=>s.Map=11);Reject(g,s=>s.CaveProgress!.Recent=34);Reject(g,s=>s.Dialogue!.Choice=37);Reject(g,s=>s.Dialogue!.SourceValue=36);}
            var guard=0;while(g.State.Dialogue is not null){Check(++guard<8,"Crank text terminates");Step(g,x=>x.AdvanceDialogue());}
            Check(g.State.Story is null&&Resources(g)==resources,"Crank does not debit or heal resources");
            var h=g.State.CaveProgress!;Check((h.Recent,h.Previous,h.Oldest)==(memory.ReadByte(0x1E8),memory.ReadByte(0x1E9),memory.ReadByte(0x1EA)),"All native crank history writes match source");
            for(var flag=0;flag<256;flag++)Check(g.QuestFlag(flag)==((memory.ReadByte(0x170+(flag>>3))&(1<<(flag&7)))!=0),"All crank quest flags match source");vectors++;
            var saved=g.Save();g.Search();Check(g.State.Story?.Search is{CrankPrompt:true},"Repeat crank asks again");g.AdvanceDialogue();g.ChooseDialogue(1);while(g.State.Dialogue is not null)g.AdvanceDialogue();Check(g.Save()==saved,"Repeat crank leaves history/resources/flags untouched");
        }
        foreach(var full in new[]{false,true})
        {
            var g=Fixture(11,1164,1932);g.State.StoryFlags.Remove("quest:6");if(full)g.State.Inventory=Enumerable.Range(0,24).Select(_=>new PcInventoryItem(0,content.Data.Items.Single(i=>i.Id==0).Attributes)).ToList();
            var resources=JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});var count=g.State.Inventory.Count;
            for(var i=0;i<24&&g.State.Story is null;i++)Step(g,x=>{x.State.EncounterDelay=59;x.Move(0,-1);});
            Check(g.State.Story?.CaveQuest?.Script==29&&g.State.Dialogue?.Script==217&&g.QuestFlag(6),$"Actual walking contact starts one-time four-star pickup: x{g.State.X} y{g.State.Y} terrain{content.Data.Map(11).TerrainAt(g.State.X,g.State.Y)} pending{g.State.PendingFieldScript} story{g.State.Story?.Stage} flag6{g.QuestFlag(6)} npc{g.VisibleNpcs.Any(n=>n.Id==75)}");
            var pages=0;while(g.State.Dialogue is {PendingGift:null}){Step(g,x=>x.AdvanceDialogue());if(++pages>5)throw new InvalidOperationException("Four-star text loop");if(g.State.Dialogue is null)break;}
            if(full){Check(g.State.Dialogue?.PendingGift==36&&g.State.Inventory.Count==24,"Full bag retains actual quest gift");Reject(g,s=>s.Dialogue!.PendingGift=37);Reject(g,s=>s.Dialogue!.GiftAttributes=0);var before=g.Save();try{g.ReplaceForGift(-1);throw new Exception("Bad gift slot accepted");}catch(ArgumentException){}Check(g.Save()==before,"Bad replacement is atomic");Step(g,x=>x.ReplaceForGift(0));}
            Check(g.State.Story is null&&g.State.Dialogue is null&&g.State.Inventory.Count==(full?24:count+1)&&g.State.Inventory.Count(i=>i.Id==36)==1&&g.State.Inventory.Single(i=>i.Id==36).Attributes==content.Data.Items.Single(i=>i.Id==36).Attributes,"Original four-star item/attributes delivered exactly once");
            Check(!g.VisibleNpcs.Any(n=>n.Id==75)&&resources==JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom}),"Native1D removes ball actor without player stat/RNG changes");
        }
        // All six correct orders solve the same persistent puzzle. Actual
        // south-room exits select alternate1B after the final native20.
        foreach(var order in new[]{new[]{36,38,41},new[]{36,41,38},new[]{38,36,41},new[]{38,41,36},new[]{41,36,38},new[]{41,38,36}})
        {
            var g=Fixture(13,128,76);var stable=Resources(g);
            foreach(var room in order)
            {
                g.State.Map=room;g.State.X=128;g.State.Y=76;g.State.Facing=1;
                for(var pixel=0;pixel<12;pixel++)Step(g,x=>{x.State.EncounterDelay=59;x.Move(0,-1);});
                Step(g,x=>x.Search());
                Check(g.State.Story?.Search is{CrankPrompt:true},
                    $"Walking crank approach opens confirmation inroom{room} at{g.State.X}/{g.State.Y}");
                Step(g,x=>x.AdvanceDialogue());
                Step(g,x=>x.ChooseDialogue(0));
                Check(g.State.Story?.CaveQuest?.Script==room-2,
                    $"Accepted walking crank selects matching script inroom{room}");
                while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
            }
            Check(g.QuestFlag(158)&&g.QuestFlag(0)&&Resources(g)==stable,"Every distinct valid permutation solves without stat/resource changes");
            var from=g.State.Map;var exit=content.Data.Map(from).Warps.Single();g.State.X=exit.X;g.State.Y=exit.Y;g.State.Facing=0;Step(g,x=>{x.State.EncounterDelay=59;x.Move(0,1);});
            Check(g.State.Map==27&&g.State.X==(exit.DestinationX&~7)&&g.State.Y==(exit.DestinationY&~7),"Actual walking south exit applies original unlocked-cave alias");
            if(order.SequenceEqual(new[]{36,38,41})){File.WriteAllText(PcCapturePaths.State(content,output,"solved-cave"),g.Save());File.WriteAllBytes(Path.Combine(output,"caves11023-solved.rgba"),PcFieldRenderer.Render(g));}
        }
        foreach(var pair in new[]{(Map:12,X:1664,Y:1512,Destination:11),(Map:27,X:1408,Y:1512,Destination:11),(Map:19,X:128,Y:488,Destination:11)})
        {
            var travel=Fixture(pair.Map,pair.X,pair.Y);travel.State.CaveProgress=new(){Recent=41,Previous=38,Oldest=36};var stable=Resources(travel);
            Step(travel,x=>{x.State.EncounterDelay=59;x.Move(0,1);});Check(travel.State.Map==pair.Destination&&travel.State.CaveProgress is{Recent:255,Previous:255,Oldest:255}&&Resources(travel)==stable,"Actual cave south return restores world and clears only recent-room scratch");
        }
        for(var flags=0;flags<8;flags++)foreach(var warp in content.Data.Map(11).Warps)
        {
            var travel=Fixture(11,warp.X,warp.Y+9);foreach(var bit in Enumerable.Range(0,3))if((flags&(1<<bit))!=0)travel.State.StoryFlags.Add($"quest:{157+bit}");else travel.State.StoryFlags.Remove($"quest:{157+bit}");
            var expected=warp.DestinationMap==12&&(flags&4)!=0?26:warp.DestinationMap==13&&(flags&2)!=0?27:warp.DestinationMap;var resources=Resources(travel);
            Step(travel,x=>{x.State.EncounterDelay=59;x.Move(0,-1);});Check(travel.State.Map==expected&&travel.State.X==(warp.DestinationX&~7)&&travel.State.Y==(warp.DestinationY&~7)&&Resources(travel)==resources,"Actual world entrance chooses earned physical cave alias and source spawn");
        }
        Check(content.Data.Map(13).Warps.First().DestinationX==304&&content.Data.Map(27).Warps.First().DestinationX==312,"Locked and unlocked cave south exits retain distinct source destinations");
        foreach(var first in new[]{false,true})
        {
            var map=content.Data.Map(12);var target=Enumerable.Range(0,map.Height/8).SelectMany(y=>Enumerable.Range(0,map.Width/8).Select(x=>(X:x*8,Y:y*8))).First(p=>map.TerrainAt(p.X,p.Y)==0x40&&((p.X>>8)==7)==first);
            var fairy=Fixture(12,target.X+4,target.Y+8);fairy.State.StoryFlags.Remove("quest:16");var resources=Resources(fairy);Step(fairy,x=>x.Search());
            Check(fairy.State.PendingFieldScript is null&&fairy.State.Story?.Fairy is{Phase:PcNamekFairyPhase.Appearance}&&fairy.State.Story.Fairy.Healing==first&&Resources(fairy)==resources&&!fairy.QuestFlag(159),"Actual spring Look starts the matching fairy owner before healing or opening");
        }
        // Source AE Look sets quest4 independently of the three-crank unlock.
        var lookGame=Fixture(27,1664,320);lookGame.State.StoryFlags.Remove("quest:4");Step(lookGame,x=>x.Search());Check(lookGame.QuestFlag(4),"Actual physical AE Look earns fairy condition flag4");
        while(lookGame.State.Dialogue is not null)Step(lookGame,x=>x.AdvanceDialogue());
        return [$"Independent returned Namek caves:{routes} decoded routes/{boundaries} source directional edges,{vectors} pure-source crank histories and{futures} canonical saved futures pass. All six valid switch permutations,four-star walking pickup/full bag/replacement,one-time/repeat effects,alternate1B exit and AE Look flag4 pass.","Constructed positions/histories and controlled encounter delays are component evidence,not an unassisted campaign. Nail/Guru continuation,other treasure/traps/venues,full transition/audio/input cadence and later game remain unfinished."];
    }
}
