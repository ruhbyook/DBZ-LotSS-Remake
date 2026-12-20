using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcNamekCaveChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var vectors=0;var sourceFrames=0;var hits=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action,bool render=false)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Cave canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Cave saved future");_=PcSession.Restore(content,g.Save());if(render)Check(PcFieldRenderer.Render(g).AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)),"Cave saved raster future");futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed cave owner accepted");}
        PcFighter Fighter(int hp=100)
        {var p=PcFighter.Create(data,9,1,9);p.MaxHp=65535;p.Hp=hp;p.Ki=2;p.Experience+=17;p.ActionCursor=3;p.Status=2;return p;}
        PcFighter Child()=>new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6,Bp=0};
        PcSession Cave(int x=1408,int y=1280)
        {var g=PcSession.New(content,skipOpening:true);g.State.Map=10;g.State.X=x;g.State.Y=y;g.State.WorldPlayerGroup=1;g.State.Facing=1;g.State.Party=[Fighter(),Fighter(0),Child()];g.State.StoryFlags.Add("quest:197");return g;}
        EffectVmMemory Original(PcNamekCaveBoulderState b,int x,int y,long clock,IReadOnlyList<PcFighter> party)
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x25,b.Active?6:0);m.WriteByte(0x172,b.Passed?16:0);m.WriteByte(0x1DA,b.Phase);m.WriteByte(0x1BC,b.Frozen?0x90:0x80);
            m.WriteByte(0x1671,b.RockVisible?0xB8:0);m.WriteWord(0x1673,b.RockX);m.WriteWord(0x1675,b.RockY);m.WriteByte(0x1677,b.RockPose);
            m.WriteByte(0x1678,b.ImpactVisible?0xB9:0);m.WriteWord(0x167A,b.ImpactX);m.WriteWord(0x167C,b.ImpactY);m.WriteByte(0x167E,64);
            m.WriteWord(0x164B,384);m.WriteWord(0x164D,b.Fraction);m.WriteByte(0x1649,b.Wait);m.WriteWord(0x1A2,x);m.WriteWord(0x1A4,y);m.WriteWord(0x4F,(int)clock&65535);
            for(var i=0;i<party.Count;i++){var p=party[i];var at=0xB00+i*32;m.WriteByte(at,p.Hp>0&&!p.Unavailable?192:128);m.WriteWord(at+3,p.Hp);m.WriteByte(at+28,p.RosterIdentity??p.Curve??0);}
            return m;
        }
        void Compare(PcNamekCaveBoulderState b,EffectVmMemory m,IReadOnlyList<PcFighter> party)
        {
            Check(b.Active==(m.ReadByte(0x25)==6)&&b.Passed==((m.ReadByte(0x172)&16)!=0)&&b.Phase==m.ReadByte(0x1DA),"Pure source cave phase/ownership/quest");
            Check(b.RockVisible==(m.ReadByte(0x1671)!=0)&&b.RockX==m.ReadWord(0x1673)&&b.RockY==m.ReadWord(0x1675)&&b.RockPose==m.ReadByte(0x1677)&&b.Fraction==m.ReadByte(0x164D),"Pure source rock/fraction/pose");
            Check(b.Wait==m.ReadByte(0x1649)&&b.Frozen==((m.ReadByte(0x1BC)&16)!=0)&&b.ImpactVisible==(m.ReadByte(0x1678)!=0)&&b.ImpactX==m.ReadWord(0x167A)&&b.ImpactY==m.ReadWord(0x167C),"Pure source recovery/impact state");
            for(var i=0;i<party.Count;i++){Check(party[i].Hp==m.ReadWord(0xB03+i*32),"Pure source every physical HP record");Check(party[i].ToRecord(data).SlotFlags==m.ReadByte(0xB00+i*32),"Source damage retains occupied/present flags");}
        }
        Check(data.Items.Single(i=>i.Id==38).Attributes==source.ReadByte(0x01C584+38),"Cave ball attributes come from the original inventory definition");
        var script=Convert.FromHexString("0C000C1E134016261341165005CB00134F16041B1801");
        Check(source.ReadWord(0x06D109+24*2)==0xD606,"Cave Dragon Ball actual script selector");
        for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06D606+i)==script[i],"Complete cave ball source script");
        foreach(var phase in Enumerable.Range(0,4))foreach(var fraction in new byte[]{0,1,127,128,255})foreach(var x in new[]{1380,1381,1408,1435,1436})foreach(var y in new[]{1151,1159,1160,1279,1280})
        {
            var b=new PcNamekCaveBoulderState{Phase=phase,Fraction=fraction,RockY=phase==1?1160:phase==2?y+160:1024,Wait=(byte)(phase==3?1:0),Frozen=phase==2,ImpactVisible=phase==2};
            var party=new[]{0,1,5,6,7,100,43690,65535}.Select(h=>Fighter(h)).Append(Child()).ToArray();var m=Original(b,x,y,53,party);
            PcNamekCaveReference.Tick(m);PcNamekCaveBoulder.Step(b,x,y,53,party);Compare(b,m,party);vectors++;
        }
        foreach(var y in new[]{1159,1160,1280})foreach(var offset in new[]{159,160,161})foreach(var passed in new[]{false,true})
        {
            var b=new PcNamekCaveBoulderState{Phase=1,RockY=y+offset,Passed=passed};var party=new[]{Fighter()};var m=Original(b,1360,y,7,party);
            PcNamekCaveReference.Tick(m);PcNamekCaveBoulder.Step(b,1360,y,7,party);Compare(b,m,party);vectors++;
        }
        foreach(var y in new[]{1151,1159,1160,1279,1280})
        {
            var b=new PcNamekCaveBoulderState{Phase=3,Wait=0,RockY=y+160};var party=new[]{Fighter()};var m=Original(b,1408,y,7,party);
            PcNamekCaveReference.Tick(m);PcNamekCaveBoulder.Step(b,1408,y,7,party);Compare(b,m,party);vectors++;
        }
        var invalid=Cave(1408,1279);var invalidSave=invalid.Save();try{invalid.Move(2,0);throw new InvalidOperationException("Invalid direction accepted");}catch(ArgumentOutOfRangeException){}
        Check(invalid.Save()==invalidSave,"Invalid movement cannot partly start a cave owner");
        // Source request gates are checked before any synthetic boulder owner.
        foreach(var map in new[]{9,10})foreach(var flying in new[]{false,true})foreach(var x in new[]{1279,1280})foreach(var y in new[]{1279,1280})foreach(var done in new[]{false,true})
        {
            var g=Cave(x,y);g.State.Map=map;g.State.Flying=flying;if(done)g.State.StoryFlags.Add("quest:20");
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,map);m.WriteByte(0x1BC,flying?1:0);m.WriteWord(0x1A2,x);m.WriteWord(0x1A4,y);m.WriteByte(0x172,done?16:0);
            var expected=PcNamekCaveReference.TryRequest(m);g.Move(0,0);Check(g.NamekCaveBoulderActive==expected,"Actual map/flight/X/Y/quest cave trigger gates");vectors++;
        }
        var route=Cave();var economy=(route.State.AttackRandom,route.State.DefenseRandom,route.State.Zeni,JsonSerializer.Serialize(route.State.Inventory));var before=route.State.Party.Select(p=>(p.Ki,p.Experience,p.Bp)).ToArray();
        Step(route,g=>Check(g.Move(0,-1),"Ordinary approach to cave threshold"));Check(route.State.Y==1279&&!route.NamekCaveBoulderActive,"Source threshold precedes controller request");
        Step(route,g=>g.Move(0,-1),true);Check(route.NamekCaveBoulderActive&&route.State.CaveBoulder!.Phase==1,"Real walking enters boulder owner");
        Reject(route,s=>s.CaveBoulder!.RockX=1407);Reject(route,s=>s.CaveBoulder!.Active=false);Reject(route,s=>s.Map=9);Reject(route,s=>s.Dialogue=new(){Script=6});
        var guard=0;var captured=false;while(route.NamekCaveBoulderActive)
        {
            Check(++guard<2000,"Cave passage releases control");var b=route.State.CaveBoulder!;
            // The reference uses the actual post-movement PC location. Movement
            // remains collision-checked by the ordinary PC field system.
            var expectedB=JsonSerializer.Deserialize<PcNamekCaveBoulderState>(JsonSerializer.Serialize(b))!;
            var oldHp=route.State.Party[0].Hp;var clock=route.State.Ticks;var preParty=route.State.Party.Select(p=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!).ToArray();
            Step(route,g=>g.TickNamekCaveBoulder(0,-1),guard%31==0);
            var m=Original(expectedB,route.State.X,route.State.Y,clock,preParty);PcNamekCaveReference.Tick(m);Compare(route.State.CaveBoulder!,m,route.State.Party);sourceFrames++;
            if(route.State.Party[0].Hp!=oldHp){hits++;Check(route.State.Party[2].Hp==51,"Rescued child is exempt from cave impact");}
            if(!captured&&route.State.CaveBoulder!.Frozen)
            {File.WriteAllBytes(Path.Combine(output,"pc-cave10765-impact.rgba"),PcFieldRenderer.Render(route));captured=true;}
        }
        Check(route.QuestFlag(20)&&route.State.CaveBoulder is{Passed:true,RockVisible:false,Frozen:false}&&route.State.Y<1160&&hits>0,"Actual repeated-hit passage and success cleanup");
        Check(route.State.Party[1].Hp==6&&route.State.Party[1].Unavailable,"KO occupied record gains floor HP without regaining source present flag");
        Check(route.State.Party.Select(p=>(p.Ki,p.Experience,p.Bp)).SequenceEqual(before)&&economy==(route.State.AttackRandom,route.State.DefenseRandom,route.State.Zeni,JsonSerializer.Serialize(route.State.Inventory)),"Boulder changes no Ki/XP/BP/cards/Zeni/RNG");
        Step(route,g=>g.Move(0,-1));Check(route.State.Story is null,"Completed cave event cannot retrigger");
        // Full-inventory Dragon Ball handling uses the existing forced gift
        // owner. No replay/second item is granted after completion.
        var ball=Cave(1408,400);ball.State.StoryFlags.Add("quest:20");ball.State.Facing=1;ball.State.Inventory=Enumerable.Range(0,24).Select(i=>new PcInventoryItem(i==0?33:1,80)).ToList();
        Step(ball,g=>g.Move(0,-1));Check(ball.State.Story?.Stage==PcStoryStage.NamekCaveBall&&ball.QuestFlag(0)&&ball.QuestFlag(30)&&ball.VisibleNpcs.Any(n=>n.Type==4),"Real NPC contact enters cave ball with original flags;object remains during narration");
        Reject(ball,s=>s.Dialogue!.SourceValue=37);Reject(ball,s=>s.StoryFlags.Remove("quest:0"));
        while(ball.State.Dialogue?.PendingGift is null)Step(ball,g=>g.AdvanceDialogue());
        Check(ball.State.Dialogue!.PendingGift==38&&ball.State.Story is not null,"Six-star ball waits for legal full-bag discard");var full=ball.Save();try{ball.ReplaceForGift(0);throw new InvalidOperationException("Protected Dragon Ball discard accepted");}catch(ArgumentException){}
        Check(ball.Save()==full,"Rejected discard is atomic");Step(ball,g=>g.ReplaceForGift(23));
        Check(ball.State.Story is null&&ball.State.Inventory.Count==24&&ball.State.Inventory.Last() is{Id:38,Attributes:37}&&!ball.VisibleNpcs.Any(n=>n.Type==4),"Original ball inventory attributes and native18 removal");
        Step(ball,g=>g.Move(0,-1));Check(ball.State.Inventory.Count(i=>i.Id==38)==1&&ball.State.PendingFieldScript is null,"Cave ball is granted once");
        ball.State.X=1408;ball.State.Y=17;Step(ball,g=>Check(g.Move(0,-1),"Legal north cave exit"));
        Check(ball.State.Map==9&&ball.State.X==560&&ball.State.Y==2216&&ball.State.CaveBoulder is null,"Original eastern cave exit and event-state reset");
        Step(ball,g=>g.Move(0,0));Check(ball.State.Story?.Stage==PcStoryStage.NamekCui,"Real cave ball/quest30 enter the connected Cui owner");
        // Landing north of the obstacle can request a contact event during
        // the cave controller. Keep it pending until that owner releases.
        var deferred=Cave(1408,400);Step(deferred,g=>g.Move(0,-1));
        Check(deferred.NamekCaveBoulderActive&&deferred.State.PendingFieldScript==24,"Contact stays pending under the cave controller");
        Step(deferred,g=>g.TickNamekCaveBoulder(0,0));
        Check(deferred.State.Story?.Stage==PcStoryStage.NamekCaveBall&&deferred.State.PendingFieldScript is null&&deferred.QuestFlag(20),"Controller releases pending contact without deadlock");
        while(deferred.State.Dialogue is not null)Step(deferred,g=>g.AdvanceDialogue());
        Check(deferred.State.Inventory.Single() is{Id:38,Attributes:37},"Deferred contact grants exactly one source ball entry");
        var decline=Cave(896,832);decline.State.Facing=1;Step(decline,g=>g.Search());Step(decline,g=>g.AdvanceDialogue());Step(decline,g=>g.ChooseDialogue(1));
        Check(decline.State.Dialogue is null&&decline.State.Inventory.Count==0&&decline.QuestFlag(18),"Source No ends chest text;the pre-set one-time flag is not undone");
        Step(decline,g=>g.Search());Check(decline.State.Dialogue?.Script==0x39,"Source declined chest repeats as empty");
        var chest=Cave(896,832);chest.State.Facing=1;var chestEconomy=(chest.State.AttackRandom,chest.State.DefenseRandom,chest.State.Zeni);
        Step(chest,g=>g.Search());Check(chest.State.Dialogue?.Script==0x35&&chest.QuestFlag(18),"Real A7 Search selects source item/message/one-time flag");
        while(chest.State.Dialogue is not null)Step(chest,g=>{if(g.State.Dialogue!.Choice is not null)g.ChooseDialogue(0);else g.AdvanceDialogue();});
        Check(chest.State.Inventory.Single() is{Id:14,Attributes:202},"Original Shenron chest entry/attributes");
        Step(chest,g=>g.Search());Check(chest.State.Dialogue?.Script==0x39,"Repeated chest uses empty message");while(chest.State.Dialogue is not null)Step(chest,g=>{if(g.State.Dialogue!.Choice is not null)g.ChooseDialogue(0);else g.AdvanceDialogue();});
        Check(chest.State.Inventory.Count==1&&chestEconomy==(chest.State.AttackRandom,chest.State.DefenseRandom,chest.State.Zeni),"No duplicated chest gift or economy RNG mutation");
        return [$"Independent Namek cave: {vectors} pure source controller/request vectors,{sourceFrames} live cave frame comparisons,{hits} actual impacts,{futures} canonical saved futures; full-bag six-star ball,north exit/Cui gate and one-time Shenron Search pass. No original CPU/player writes."];
    }
}
