using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcNamekGuruChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var grants=0;var fixedRecords=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Guru canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Guru exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed Guru state accepted");}
        void Advance(PcSession g)
        {if(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());else Step(g,x=>x.TickStory());}
        void Until(PcSession g,Func<bool> done,int limit=1000)
        {var i=0;while(!done()){Check(++i<limit,"Guru phase did not terminate");Advance(g);}}
        string Stats(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        var origin=File.ReadAllText(PcCapturePaths.State(content,output,"guru-entry-request"));
        var entered=PcSession.Restore(content,origin);Check(entered.State.Story?.Guru is{}&&entered.State.Map==11&&entered.State.RoomDoor is null,"Actual world house request resumes independent owner");
        var resource=Stats(entered);Until(entered,()=>entered.State.Story is null);Check(entered.State.RoomDoor==63&&entered.State.Map==51&&entered.State.X==128&&entered.State.Y==168&&Stats(entered)==resource,"Source native24 enters lower room without granting stats or items");
        File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"guru-lower.rgba"),PcFieldRenderer.Render(entered));
        for(var i=0;i<70&&entered.State.Story is null;i++)Step(entered,x=>x.Move(0,-1));
        Check(entered.State.Story?.Guru?.Phase==PcGuruPhase.Lift&&entered.State.Y==119&&entered.State.Story.Guru.LiftY==119,"Ordinary lower-floor walking reaches exact native22 bounds");
        Reject(entered,s=>s.Story!.Guru!.LiftY=3);Reject(entered,s=>s.RoomDoor=50);Reject(entered,s=>s.GuruRoom!.GuruTurned=true);
        for(var i=0;i<116;i++)Step(entered,x=>x.TickStory());Check(entered.State.RoomDoor==50&&entered.State.Map==52&&entered.State.X==128&&entered.State.Y==120,"Source lift countdown reaches upper door50/map52 spawn");
        Until(entered,()=>entered.State.Story?.Guru?.Phase==PcGuruPhase.Gift);Check(entered.State.Dialogue?.Script==232,"First upper-floor auto-trigger starts original Guru gift dialogue");
        File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"guru-upper.rgba"),PcFieldRenderer.Render(entered));File.WriteAllText(PcCapturePaths.State(content,output,"guru-gift"),entered.Save());
        Reject(entered,s=>s.StoryFlags.Add("quest:2"));Reject(entered,s=>s.Story!.Guru!.GiftGiven=true);Reject(entered,s=>s.Dialogue!.SourceValue=34);
        foreach(var curve in new[]{8,9,10})foreach(var input in new[]{1,25,36,48})
        {
            var expected=PcGuruReference.Construct(rom,curve,input);var p=new PcFighter{Curve=curve,Id=expected.Id,Level=expected.Level,Hp=expected.Hp,Ki=expected.Ki,MaxHp=expected.MaxHp,MaxKi=expected.MaxKi,Bp=expected.Bp,Experience=expected.Xp};var actual=p.ToRecord(data);
            Check((actual.CardId,actual.Level,actual.CurrentHp,actual.CurrentKi,actual.MaxHp,actual.MaxKi,actual.BaseBattlePower,actual.PriorityValue,actual.DefenseScale,actual.FavoriteCardStyle,actual.SlotFlags)==(expected.Id,expected.Level,expected.Hp,expected.Ki,expected.MaxHp,expected.MaxKi,(long)expected.Bp,expected.Priority,expected.Defense,expected.Favorite,expected.Flags),"Fixed Nail/Namek battle records match original construction without missing curves");fixedRecords++;
        }
        Check(PcFieldRenderer.RenderMap(content,data.Map(52),0,0,256,224,data.Guru.FlashAtlas).SequenceEqual(PcGuruReference.WhiteRoom(rom)),"Guru white background atlas matches unchanged pure source renderer with native65 palette write");
        Until(entered,()=>entered.State.Story is null);
        Check(entered.QuestFlag(2)&&entered.QuestFlag(3)&&entered.State.Party.Any(p=>p.Curve==8)&&entered.State.Inventory.Count(i=>i.Id==33)==1,"Connected saved approach completes actual Guru gift/grant/Nail without replacing its roster");
        File.WriteAllText(PcCapturePaths.State(content,output,"guru-connected-powered"),entered.Save());
        for(var i=0;i<30&&entered.State.Story is null;i++)Step(entered,x=>x.Move(0,1));Check(entered.State.Story?.Guru?.Phase==PcGuruPhase.Descend,"Connected Guru control reaches descent");Until(entered,()=>entered.State.Story is null);
        for(var i=0;i<70&&entered.State.Story is null;i++)Step(entered,x=>x.Move(0,1));Check(entered.State.Story?.Guru?.Phase==PcGuruPhase.WorldReturnFade,"Connected Guru control reaches exterior");Until(entered,()=>entered.State.Story is null);
        Check(entered.QuestFlag(27)&&entered.State.Party.All(p=>p.Curve!=8)&&entered.State.StoredParty.Any(p=>p.Curve==8),"Connected Guru departure stores Nail without skipping a scene");
        File.WriteAllText(PcCapturePaths.State(content,output,"guru-connected-departed"),entered.Save());
        PcSession Upper(int level,bool dende,bool child,bool krillin,bool full=false,bool priorNail=false)
        {
            var g=PcSession.Restore(content,origin);g.State.Story=null;g.State.Dialogue=null;g.State.RoomDoor=50;g.State.Map=52;g.State.X=128;g.State.Y=120;g.State.Facing=1;g.State.GuruRoom=new();
            foreach(var flag in new[]{2,3,24,27,157})g.State.StoryFlags.Remove("quest:"+flag);if(priorNail)g.State.StoryFlags.Add("quest:3");
            var p=PcFighter.Create(data,9,1,level);p.Hp=Math.Min(5,p.MaxHp);p.Ki=0;p.Status=0x85;p.ActionCursor=3;g.State.Party=[p];
            if(krillin){var k=PcFighter.Create(data,65,3,level);k.Hp=Math.Min(5,k.MaxHp);k.Ki=0;g.State.Party.Add(k);}
            if(dende)g.State.Party.Add(PcFighter.Create(data,97,11,1));if(child)g.State.Party.Add(new(){Id=84,Curve=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6});
            if(full)g.State.Inventory=Enumerable.Range(0,24).Select(_=>new PcInventoryItem(0,data.Items.Single(i=>i.Id==0).Attributes)).ToList();
            Step(g,x=>x.Move(0,0));Check(g.State.Story?.Guru?.Phase==PcGuruPhase.Gift,"Actual upper-coordinate event starts source script45");return g;
        }
        foreach(var level in new[]{1,28,45,47,48})foreach(var companions in new[]{0,1,2,3})foreach(var krillin in new[]{false,true})
        {
            var g=Upper(level,(companions&1)!=0,(companions&2)!=0,krillin);var before=Stats(g);var inventory=g.State.Inventory.Count;
            var expected=PcGuruReference.Grant(rom,data,g.State);Until(g,()=>g.State.Story?.Guru?.Phase==PcGuruPhase.BeforePower);
            Check(g.State.Inventory.Count==inventory+1&&g.State.Inventory.Last().Id==33&&Stats(g)==before&&!g.QuestFlag(2),"Actual one-star gift precedes growth and preserves resources");
            Reject(g,s=>s.Story!.Guru!.GiftGiven=false);Until(g,()=>g.State.Story?.Guru?.Phase==PcGuruPhase.Flash);
            for(var tick=1;tick<=113;tick++)
            {
                Step(g,x=>x.TickStory());if(tick<113)Check(g.State.Story!.Guru!.Phase==PcGuruPhase.Flash&&g.State.Story.Guru.Timer==tick,"All113 native flash ticks save exactly");
                if(level==28&&companions==3&&krillin&&tick is 8 or 12)
                    File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"guru-flash-{tick}.rgba"),PcFieldRenderer.Render(g));
            }
            Check(g.State.Story?.Guru?.Phase==PcGuruPhase.AfterFlash,"Source flash restores palette after113 ticks");
            Until(g,()=>g.State.Story?.Guru?.Phase==PcGuruPhase.Farewell);
            Check(g.QuestFlag(2)&&g.QuestFlag(157)&&g.QuestFlag(24)==expected.Krillin&&g.State.Dialogue!.Script==(krillin?234:309),"Original grant/global unlock/Krillin branch commit once");
            Check(g.State.Party.Count==expected.Party.Length,"Source companion removal preserves physical order");
            for(var i=0;i<g.State.Party.Count;i++)
            {var p=g.State.Party[i];var e=expected.Party[i];var b=p.ToRecord(data);Check((p.Curve,p.Id,p.Level,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Experience,p.Status,p.ActionCursor,b.DefenseScale,b.FavoriteCardStyle,b.SlotFlags)==((int?)e.Curve,e.Id,e.Level,e.Hp,e.Ki,e.MaxHp,e.MaxKi,(long)e.Bp,e.Xp,(byte)e.Status,(byte)e.Cursor,e.Defense,(byte)e.Favorite,(byte)e.Flags),"All Guru grant fighter fields match original native routines");grants++;}
            foreach(var e in expected.Stored){var p=g.State.StoredParty.Single(p=>p.Curve==e.Curve);Check((p.Id,p.Level,p.Hp,p.Ki,p.Bp,p.Experience,p.Status)==(e.Id,e.Level,e.Hp,e.Ki,(long)e.Bp,e.Xp,(byte)e.Status),"Guru removal stores exact pre-grant records");}
            Check(g.State.Dialogue!.SourceValue==97&&g.State.Dialogue.TargetValue==84,"Source farewell names remain Dende/child even in absent-companion branches");Reject(g,s=>s.Story!.Guru!.Granted=false);Reject(g,s=>s.StoryFlags.Remove("quest:2"));
            Until(g,()=>g.State.Story is null);Check(g.QuestFlag(3)&&g.State.Party.Last().Curve==8&&g.State.Party.Last().Id==34&&g.State.Party.Last().Level==25,"Original temporary Nail record joins once");
            if(level==28&&companions==3&&krillin){File.WriteAllText(PcCapturePaths.State(content,output,"guru-powered"),g.Save());File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"guru-powered.rgba"),PcFieldRenderer.Render(g));}
        }
        foreach(var level in new[]{1,28,45,47,48})foreach(var availability in new[]{0,1,2})
        {
            var g=Upper(level,false,false,false,priorNail:true);g.State.Party=[];
            for(var curve=0;curve<7;curve++)
            {
                var c=PcGuruReference.Construct(rom,curve,level);var p=PcFighter.Create(data,c.Id,curve,level);
                p.Hp=availability==1?0:Math.Min(5,p.MaxHp);p.Ki=0;p.Unavailable=availability==2;p.Status=0x85;p.ActionCursor=3;g.State.Party.Add(p);
            }
            var expected=PcGuruReference.Grant(rom,data,g.State);Until(g,()=>g.State.Story?.Guru?.Phase==PcGuruPhase.Farewell);
            for(var i=0;i<7;i++)
            {
                var p=g.State.Party[i];var e=expected.Party[i];var b=p.ToRecord(data);
                Check((p.Curve,p.Id,p.Level,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Experience,p.Status,p.ActionCursor,b.DefenseScale,b.FavoriteCardStyle,b.SlotFlags)==((int?)e.Curve,e.Id,e.Level,e.Hp,e.Ki,e.MaxHp,e.MaxKi,(long)e.Bp,e.Xp,(byte)e.Status,(byte)e.Cursor,e.Defense,(byte)e.Favorite,(byte)e.Flags),"All seven source Guru identities retain ready/KO/unavailable flags and cap behavior "+JsonSerializer.Serialize(new{level,availability,p,e,actualFlags=b.SlotFlags,actualDefense=b.DefenseScale,actualFavorite=b.FavoriteCardStyle}));grants++;
            }
            Until(g,()=>g.State.Story is null);Check(g.State.Party.Count==7&&g.State.Party.All(p=>p.Curve!=8),"Existing Nail flag prevents duplicate construction");
        }
        var poses=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"guru-powered")));
        var poseSamples=new List<byte[]>();
        foreach(var turned in new[]{false,true})
        {
            poses.State.GuruRoom!.GuruTurned=turned;if(turned)poses.State.StoryFlags.Add("quest:2");else poses.State.StoryFlags.Remove("quest:2");poses.State.Ticks=0;var first=PcFieldRenderer.Render(poses);poseSamples.Add(first);
            poses.State.Ticks=8;Check(first.SequenceEqual(PcFieldRenderer.Render(poses)),"Guru pose holds through source clock bit3");
            poses.State.Ticks=16;Check(first.SequenceEqual(PcFieldRenderer.Render(poses)),"Guru source pair contains identical images;bit4 preserves the selected facing");
        }
        Check(!poseSamples[0].SequenceEqual(poseSamples[1]),"Guru remains turned instead of reverting through generic idle animation");
        var full=Upper(28,true,true,false,true);Until(full,()=>full.State.Dialogue?.PendingGift is not null);Check(full.State.Dialogue!.PendingGift==33&&full.State.Inventory.Count==24&&!full.QuestFlag(2),"Full bag retains original Guru gift before growth");Reject(full,s=>s.Dialogue!.PendingGift=34);Step(full,x=>x.ReplaceForGift(0));Until(full,()=>full.State.Story is null);Check(full.State.Inventory.Count==24&&full.State.Inventory.Count(i=>i.Id==33)==1,"Replacement delivers one Guru Dragon Ball");
        var exit=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"guru-powered")));var powered=exit.State.Party.Where(p=>p.Curve!=8).Select(p=>(p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.Experience)).ToArray();
        for(var i=0;i<30&&exit.State.Story is null;i++)Step(exit,x=>x.Move(0,1));Check(exit.State.Story?.Guru?.Phase==PcGuruPhase.Descend,"Ordinary upper-floor walking reaches source42 terrain and requests native23");Until(exit,()=>exit.State.Story is null);Check(exit.State.RoomDoor==63&&exit.State.Map==51,"Native23 returns to lower floor without exterior teleport");
        for(var i=0;i<70&&exit.State.Story is null;i++)Step(exit,x=>x.Move(0,1));Check(exit.State.Story?.Guru?.Phase==PcGuruPhase.WorldReturnFade,"Ordinary lower-floor walking reaches actual exterior exit");Until(exit,()=>exit.State.Story?.Guru?.Phase==PcGuruPhase.Departure);Check(exit.State.Map==11&&exit.State.Dialogue?.Script==354&&!exit.QuestFlag(27),"Actual world return starts original Nail departure");Until(exit,()=>exit.State.Story is null);
        Check(exit.QuestFlag(27)&&exit.State.Party.All(p=>p.Curve!=8)&&exit.State.StoredParty.Any(p=>p.Curve==8&&p.Id==34)&&powered.SequenceEqual(exit.State.Party.Select(p=>(p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.Experience))),"Departure stores Nail and preserves powered fighters");
        File.WriteAllText(PcCapturePaths.State(content,output,"guru-departed"),exit.Save());
        Step(exit,x=>x.EnterRoom(63));Check(exit.State.Dialogue?.Script==231,"Repeat house entry preserves Nail's door dialogue");Until(exit,()=>exit.State.Story is null);for(var i=0;i<70&&exit.State.Story is null;i++)Step(exit,x=>x.Move(0,-1));Until(exit,()=>exit.State.Story is null);
        Check(exit.State.RoomDoor==50&&exit.State.Map==52&&powered.SequenceEqual(exit.State.Party.Select(p=>(p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.Experience)))&&exit.State.Inventory.Count(i=>i.Id==33)==1,"Repeat lift/upper visit grants no extra XP,forms or Dragon Ball");
        return [$"Independent Guru:{grants} pure-source granted fighter records,{fixedRecords} fixed-character construction records and{futures} canonical saved futures pass. Native24 entry,actual lower lift/upper auto-trigger,gift/full bag,113-tick palette flash,source levels/forms/caps/stored companions,temporary Nail,native23 descent,departure and repeat visit are connected.","Constructed component fixtures do not establish earned uninterrupted campaign acceptance. Full room transition/audio/input/RNG/clock cadence,nonstandard Guru rosters,remaining venues/combat/items,later Namek/finale/endings and PC parity remain unfinished."];
    }
}
