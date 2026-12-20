using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcSummoningPreludeChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var futures=0;var guards=0;var pages=0;var routes=0;var images=0;
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var clone=PcSession.Restore(content,save);Check(clone.Save()==save,"Canonical summoning save");action(g);action(clone);Check(g.Save()==clone.Save(),"Exact summoning saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed summoning state accepted");}
        foreach(var type in new[]{19,20,21,22,23,54})foreach(var pose in type==54?new[]{0,1}:new[]{0,1,4,5,6,7})
        {
            var id=content.Data.Summoning.Art(type,pose);var image=content.Image(id);var actual=new byte[256*224*4];var pixels=content.Pixels(id);
            for(var y=0;y<image.Height;y++)for(var x=0;x<image.Width;x++)pixels.AsSpan((y*image.Width+x)*4,4).CopyTo(actual.AsSpan(((112-image.OriginY+y)*256+128-image.OriginX+x)*4,4));
            var expected=PcSummoningReference.Actor(rom,type,pose);
            if(!actual.SequenceEqual(expected)){File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"summon-actual.rgba"),actual);File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"summon-reference.rgba"),expected);var first=Enumerable.Range(0,actual.Length).First(i=>actual[i]!=expected[i]);throw new InvalidOperationException($"Summoning pixels type{type}/pose{pose},first byte{first},actual{actual[first]}/reference{expected[first]};image{image.Width}/{image.Height},origin{image.OriginX}/{image.OriginY};path{PcCapturePaths.Root(content,output)}");}images++;
        }
        var formationSource=new DbzLotss.RemakeGame.OriginalEffectData(rom);
        var fixedCluster=Convert.FromHexString("A21400223FF903");
        for(var i=0;i<fixedCluster.Length;i++)Check(formationSource.ReadByte(0x03F8FF+i)==fixedCluster[i],"Original03:F894 sets the cluster table byte offset to20 before03:F93F");
        Check(content.Data.Summoning.Coordinates[^1]==new PcSummoningPoint(formationSource.ReadWord(0x03F96C),formationSource.ReadWord(0x03F96E)),"The ball position uses the independent fixed original table pair");
        var pending=File.ReadAllText(PcCapturePaths.State(content,output,"porunga-outside-request"));
        PcSession Fixture()
        {
            var g=PcSession.Restore(content,pending);
            // This retained component ancestor omitted the earlier guest. Repair
            // only the fixture with a source-checked record;the game has no fallback.
            Check(g.State.StoredParty.All(p=>p.Curve!=11),"Retained assisted fixture has the documented missing Dende record");
            var d=PcFighter.Create(content.Data,97,11,3);var reference=PcGuruReference.Construct(rom,11,3);
            Check((d.Id,d.Level,d.Hp,d.Ki,d.MaxHp,d.MaxKi,d.Bp,d.Experience)==(reference.Id,reference.Level,reference.Hp,reference.Ki,reference.MaxHp,reference.MaxKi,reference.Bp,reference.Xp),"Explicit fixture Dende matches original construction");
            d.Hp=5;d.Ki=0;d.BodyFlags=128;d.Unavailable=true;g.State.StoredParty.Add(d);return g;
        }
        var missing=PcSession.Restore(content,pending);var untouched=missing.Save();try{missing.TickStory();throw new Exception("Missing Dende invented");}catch(NotSupportedException){Check(missing.Save()==untouched,"Missing stored Dende rejection is atomic");guards++;}
        for(var variant=0;variant<12;variant++)
        {
            var g=Fixture();for(var f=3;f<=7;f++)g.State.StoryFlags.Remove("quest:"+f);
            var k=variant<8&&(variant&1)!=0;var y=variant<8&&(variant&2)!=0;var v=variant<8&&(variant&4)!=0;
            g.State.Party=g.State.Party.Where(p=>p.Curve==1).ToList();
            if(k)g.State.Party.Add(PcFighter.Create(content.Data,2,3,20));if(y)g.State.Party.Add(PcFighter.Create(content.Data,4,4,20));if(v)g.State.Party.Add(PcFighter.Create(content.Data,80,7,35));
            if(variant==8){var dead=PcFighter.Create(content.Data,2,3,20);dead.Hp=0;g.State.Party.Add(dead);k=true;}
            if(variant==9){g.State.StoryFlags.Add("quest:3");g.State.StoryFlags.Add("quest:4");g.State.StoryFlags.Add("quest:7");k=y=v=true;}
            if(variant==10)
            {
                g.State.Party.Add(PcFighter.Create(content.Data,97,11,3));g.State.Party.Add(PcFighter.Create(content.Data,0,0,20));g.State.Party.Add(PcFighter.Create(content.Data,1,2,20));
                g.State.Party.Add(PcFighter.Create(content.Data,6,5,20));g.State.Party.Add(PcFighter.Create(content.Data,8,6,20));
                g.State.Party.Add(PcFighter.Create(content.Data,2,3,20));g.State.Party.Add(PcFighter.Create(content.Data,4,4,20));g.State.Party.Add(PcFighter.Create(content.Data,80,7,35));
            }
            if(variant==11){var active=PcFighter.Create(content.Data,97,11,3);active.Hp=3;active.Ki=0;g.State.Party.Add(active);}
            var party=Json(g.State.Party);var otherStored=Json(g.State.StoredParty.Where(p=>p.Curve!=11));var resources=Json(new{g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoredGravityWins});
            var source=PcSummoningReference.Conversation(rom,k,y,v);Check(PcSession.SummoningConversation(k,y,v)==source.Message&&source.KrillinFlag==k,"All original conditional summoning message/flag branches");
            var originalDende=g.State.Party.FirstOrDefault(p=>p.Curve==11);var beforeDende=originalDende is null?null:Json(originalDende);
            Check(g.StoryNeedsTicks,"Saved cave exit requests native summoning on its next story tick");
            foreach(var p in g.State.Party.Concat(g.State.StoredParty))if(p.MaxHp<=0||p.Hp<0||p.Hp>p.MaxHp||p.Ki<0||p.Ki>p.MaxKi||p.Bp<0||p.Bp>0xFFFFFF)throw new InvalidOperationException($"Invalid fixture fighter variant{variant}:"+Json(p));
            Step(g,x=>x.TickStory());
            Check(g.State.Dialogue?.Script==243&&g.State.PendingFieldScript is null&&g.QuestFlag(2)&&g.QuestFlag(12),"Original intro sets quest2,keeps quest12 anduses message243");
            var dende=g.State.Party.Single(p=>p.Curve==11);Check(beforeDende is null?dende.Hp==5&&dende.Ki==0:Json(dende)==beforeDende,"Dende returns from the existing record without healing or duplicate construction");
            Check(Json(g.State.Party.Where(p=>beforeDende is not null||p.Curve!=11))==party,"Existing active records unchanged by guest restoration");
            Reject(g,s=>s.Story!.Summoning!.Timer=1);Reject(g,s=>s.Story!.Summoning!.OriginX++);
            while(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}
            Check(g.State.Story!.Summoning!.Phase==PcSummoningPhase.FormationFade&&g.State.X==1920&&g.State.Y==888,"Original formation location andfade owner");
            Check(g.State.Story.Summoning.Actors[^1] is{Type:54,Pose:0,X:1916,Y:860},"Original opcode31 keeps the Dragon Balls fixed for every roster size");
            if(g.State.Story.Summoning.Actors.Length<=5)
            {
                var corrected=g.Save();var older=JsonSerializer.Deserialize<PcSave>(corrected)!;
                var old=content.Data.Summoning.Coordinates[older.Story!.Summoning!.Actors.Length-1];
                older.Story.Summoning.Actors[^1]=older.Story.Summoning.Actors[^1] with{X=old.X,Y=old.Y};
                Check(PcSession.Restore(content,Json(older)).Save()==corrected,"An older ally-slot ball position normalizes without changing any other saved field");
            }
            if(variant==8)Check(!g.State.Story.Summoning.ReadyOrder.Contains(3)&&g.State.Story.Summoning.Actors.Any(a=>a.Type==20),"Occupied dead actor appears while ready-order excludes him");
            if(variant==10)Check(g.State.Story.Summoning.Actors.Select(a=>a.Type).SequenceEqual(new[]{21,23,54}),"Formation reads only first six physical records;late physical slots do not set presence flags");
            Reject(g,s=>s.Story!.Summoning!.Actors[0]=s.Story.Summoning.Actors[0] with{X=1});Reject(g,s=>s.Story!.Summoning!.ReadyOrder=[]);
            var ticks=0;while(g.StoryNeedsTicks){Step(g,x=>x.TickStory());ticks++;}Check(ticks==33&&g.State.Dialogue?.Script==source.Message&&g.QuestFlag(33)==k,"Fade waits33 native ticks then starts exact source conversation");
            Reject(g,s=>s.Dialogue!.Script=243);Reject(g,s=>s.Story!.Summoning!.NextCinematic=25);Reject(g,s=>s.StoryFlags.Remove("quest:12"));
            if(variant is 0 or 7 or 8 or 10)
            {
                Check(PcFieldRenderer.Render(g).SequenceEqual(PcFieldRenderer.Render(g,showNpcs:false)),"Formation replaces old field NPC buffer without a duplicate Ginyu Dragon Ball cluster");
                File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"summoning-{variant}-formation.rgba"),PcFieldRenderer.Render(g));
                var old=g.State.Ticks;g.State.Ticks=16;var a=PcFieldRenderer.Render(g);g.State.Ticks=0;var b=PcFieldRenderer.Render(g);g.State.Ticks=old;var changed=g.State.Story.Summoning.Actors.Any(actor=>!content.Pixels(content.Data.Summoning.Art(actor.Type,actor.Pose)).SequenceEqual(content.Pixels(content.Data.Summoning.Art(actor.Type,actor.Pose+1))));Check(a.SequenceEqual(b)==!changed,"Original16-clock pair selection preserves identical standing/ball poses andanimates changing poses");
            }
            while(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}
            Check(g.State.Story!.Summoning!.Phase==PcSummoningPhase.GuruCutawayRequest&&g.StoryNeedsTicks&&g.State.Story.Summoning.NextCinematic==25&&g.State.Story.Summoning.GuruDoor==50&&!g.QuestFlag(3)&&g.QuestFlag(33)==k,"Saved next Guru cutaway request retains source selectors andKrillin memory without entering an interior");
            Check(g.State.RoomDoor is null&&g.State.Map==16,"No false Guru-room entry");Reject(g,s=>s.Story!.Summoning!.GuruDoor=49);
            Check(Json(g.State.StoredParty.Where(p=>p.Curve!=11))==otherStored,"Ready-order capture never overwrites stored earned party,Goku orNail");
            Check(Json(new{g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoredGravityWins})==resources,"All seven balls,hand,Zeni,RNG andten gravity counters retained");
            File.WriteAllText(PcCapturePaths.State(content,output,$"summoning-{variant}-guru-request"),g.Save());routes++;
        }
        return [$"Independent outdoor summoning prelude:{routes} conditional/physical-roster routes,{images} original OAM/palette rasters,{pages} dialogue confirmations,{guards} rejected malformed/missing-record states and{futures} canonical saved futures pass. Dende restoration,ready order,party formation andall eight source conversations connect tocinematic25's explicit Guru request.","The retained assisted ancestor is explicitly supplied a source-checked Dende record in the test fixture;runtime never invents orheals him. This is component evidence,not earned uninterrupted campaign acceptance. Guru/Nail cutaways,Nail combat,return andactual Porunga summoning remain unfinished;no new package orplayer files/window/audio changes."];
    }
}
