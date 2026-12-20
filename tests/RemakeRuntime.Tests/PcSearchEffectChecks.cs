using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
internal static class PcSearchEffectChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var source=new PcSearchEffectReference(rom);source.Pin();var data=content.Data;var root=PcCapturePaths.Root(content,output);var vectors=0;var futures=0;var guards=0;var thefts=0;var routes=0;var views=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action,bool render=false)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Search effect canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Search effect exact saved future");_=PcSession.Restore(content,g.Save());if(render)Check(PcFieldRenderer.Render(g,256,239).AsSpan().SequenceEqual(PcFieldRenderer.Render(copy,256,239)),"Saved explosion raster future");futures++;}
        void Bad(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Search effect accepted");}
        void Refuse(PcSession g,Action action)
        {var before=g.Save();try{action();}catch(Exception e)when(e is InvalidOperationException or ArgumentException){Check(g.Save()==before,"Refused Search action atomic");guards++;return;}throw new InvalidOperationException("Search owned command accepted");}
        PcFighter Fighter(int id,int curve,int hp)
        {var p=PcFighter.Create(data,id,curve,9);p.MaxHp=65535;p.Hp=hp;p.Status=2;p.ActionCursor=3;p.Ki=Math.Min(5,p.MaxKi);return p;}
        PcSession At(int map,int obj,bool lose=false)
        {
            var g=PcSession.New(content,skipOpening:true);var o=data.Map(map).Objects.Single(o=>o.Id==obj);g.State.StoryFlags.Clear();g.State.Map=map;g.State.X=o.X;g.State.Y=o.Y+8;g.State.Facing=1;g.State.WorldPlayerGroup=data.Map(map).PlayerGroup;g.State.TestAssisted=true;g.State.AttackRandom=0x1235;
            if(map==2)g.State.Party=[Fighter(0,0,lose?5:100),Fighter(1,2,100)];
            else{var dende=PcFighter.Create(data,97,11,1);dende.Hp=0;g.State.Party=[Fighter(9,1,lose?5:100),Fighter(10,3,lose?100:5),dende,new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=1,MaxHp=51,Ki=3,MaxKi=6}];}
            g.State.Zeni=321;g.State.Inventory=[new(33,37),new(26,84),new(22,64),new(1,0)];return g;
        }
        string Capture(PcSession g,string name){var p=Path.Combine(root,name+".pcsave.json");File.WriteAllText(p,g.Save());return p;}
        void Text(PcSession g,int? yes=0)
        {Step(g,h=>{if(h.State.Dialogue!.Choice is not null)h.ChooseDialogue(yes??0);else h.AdvanceDialogue();});}
        foreach(var hp in new[]{0,1,5,6,9,10,11,50,32767,32768,65535})foreach(var flags in new byte[]{0,64,128,144,192,224,255})foreach(var roster in new[]{0,1,7,8,10,11,12})foreach(var damage in new[]{10,20,30,40,50})
        {Check(PcSearchTrapRules.Damage(hp,flags,roster,damage)==source.Damage(hp,flags,roster,damage),"Direct source word/occupied/child/guest-floor damage");vectors++;}
        foreach(var map in new[]{2,10,12,13,15,26,27})foreach(var flags in new byte[]{0,64,128,192,224})foreach(var other in new byte[]{0,64,128,192})
        {var rows=new[]{new BattleRecord{CardId=0,SlotFlags=flags},new BattleRecord{CardId=1,SlotFlags=other},new BattleRecord{CardId=9,SlotFlags=flags},new BattleRecord{CardId=10,SlotFlags=other}};Check(PcSearchTrapRules.Defeated(map,rows)==source.Defeated(map,rows),"Original required-fighter defeat policies");vectors++;}
        using(var old=new PcContent(Path.Combine(output,"pc-search-assets50/game.pcdata"),50))
        {Check(old.Data.Images.Count==8690&&data.Images.Count(i=>!i.Id.StartsWith("battle/",StringComparison.Ordinal))==8698,"Eight explosion images are the only content additions");foreach(var image in old.Data.Images)Check(PcRetainedImages.Matches(content,old,image),"Every earlier image record/priority retained");}
        var hostInputs=new List<string>();
        foreach(var map in new[]{12,26})foreach(var bag in new[]{4,24})
        {
            var g=At(map,171);while(g.State.Inventory.Count<bag)g.State.Inventory.Add(new(1,0));var items=g.State.Inventory.ToList();var party=JsonSerializer.Serialize(g.State.Party);var economy=(g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks);
            Step(g,h=>h.Search());Check(g.State.Story!.Search is{StolenSlot:2,Item:22}&& !PcSession.CanDiscard(g.State.Inventory[2]),"Source first attribute04-clear entry can be stolen even when forced discard protects Escape");
            while(g.State.Dialogue is not null)Text(g);items.RemoveAt(2);Check(g.State.Inventory.SequenceEqual(items)&&g.QuestFlag(14)&&g.State.Story is null,"Theft removes exactlyone prepared entry and compacts bag");Check(party==JsonSerializer.Serialize(g.State.Party)&&economy==(g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks),"Theft changes no HP/Ki/XP/BP/time/money/RNG");
            Step(g,h=>h.Search());while(g.State.Dialogue is not null)Text(g);Check(g.State.Inventory.SequenceEqual(items),"Repeated thief steals nothing twice");thefts++;
        }
        var protectedOnly=At(12,171);protectedOnly.State.Inventory=[new(33,37),new(26,84)];var protect=protectedOnly.State.Inventory.ToArray();Step(protectedOnly,h=>h.Search());Check(protectedOnly.State.Dialogue?.Script==6&&protectedOnly.QuestFlag(14),"No eligible theft sets source flag and searches empty");while(protectedOnly.State.Dialogue is not null)Text(protectedOnly);Check(protectedOnly.State.Inventory.SequenceEqual(protect),"Protected entries remain intact");
        foreach(var context in new[]{(2,161),(10,168),(10,195),(13,172),(15,208),(26,204)})foreach(var lose in new[]{false,true})
        {
            var g=At(context.Item1,context.Item2,lose);var party=g.State.Party.Select(p=>p.ToRecord(data)).ToArray();var damage=30;var inventory=JsonSerializer.Serialize(g.State.Inventory);var economy=(g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom);var child=g.State.Party.SingleOrDefault(p=>p.Curve==12)?.Hp;
            Step(g,h=>h.Search());var budget=0;while(g.State.Story?.Search?.Effect is null){Check(++budget<12,"Search trap enters native effect");Text(g);}
            var effect=g.State.Story!.Search!.Effect!;Check(effect.Phase==PcSearchEffectPhase.Explosion&&g.State.Story.Search.TrapDamage==damage,"Trap uses prepared source damage");Check(PcAudioCues.ForSession(g)==PcFieldMusicRules.Select(PcFieldMusicRules.Flags(g.State.Map),false).Id,"Search effect retains field music transport");
            if(routes==0){hostInputs.Add(Capture(g,"trap-start"));Bad(g,s=>s.Story!.Search!.Effect!.Event=39);Bad(g,s=>s.Story!.Search!.Effect!.Event=effect.Event==40?41:40);Bad(g,s=>s.Story!.Search!.Effect!.Targets[0]=s.Story.Search.Effect.Targets[0] with{Hp=99});Bad(g,s=>s.Story!.Search!.Effect!.Cursor=1);Bad(g,s=>s.Story!.Search!.EmptyTheft=true);Bad(g,s=>s.Story!.Search!.Message=999);Bad(g,s=>s.Story!.Search!.Effect!.Timer=128);Bad(g,s=>s.Story!.Search!.Effect!.Targets=[]);Bad(g,s=>s.Story!.Search!.TrapDamage=31);Bad(g,s=>s.Party[0].Hp--);Bad(g,s=>s.SearchObjects!.Removed=[s.Story!.Search!.Object]);Refuse(g,()=>g.Search());Refuse(g,()=>g.AdvanceDialogue());Refuse(g,()=>g.EditCharactersForTesting([new(0,1,1,1)]));Check(!g.Move(0,1)&&!g.CanOpenFieldItems,"Explosion owns field control");}
            for(var tick=0;tick<128;tick++)
            {
                if(tick is 0 or 63 or 127&&routes is 0 or 2){File.WriteAllBytes(Path.Combine(root,$"trap-{routes}-{tick}.rgba"),PcFieldRenderer.Render(g,256,239));views++;}
                Step(g,h=>h.TickStory(),tick%16==0);if(tick<127)Check(g.State.Story?.Search?.Effect?.Phase==PcSearchEffectPhase.Explosion,"Source explosion retains128 native ticks");
            }
            Check(g.State.Dialogue?.Script==(effect.Event==40?295:300)&&g.State.Dialogue.Money==damage&&g.VisibleObjects.Any(o=>o.Id==context.Item2),"Source retains the trap object and shows prepared damage before applying it");
            Check(g.State.Party.Select(p=>p.Hp).SequenceEqual(party.Select(p=>p.CurrentHp)),"Explosion and its message do not apply damage early");if(routes==0){hostInputs.Add(Capture(g,"trap-message"));Refuse(g,()=>g.TickStory());}
            while(g.State.Dialogue is not null)Text(g);Check(g.State.Story?.Search?.Effect?.Phase==PcSearchEffectPhase.Damage,"Damage owns the next tick after message confirmation");if(routes==0)hostInputs.Add(Capture(g,"trap-before-damage"));
            Step(g,h=>h.TickStory());
            for(var i=0;i<g.State.Party.Count;i++){var expected=source.Damage(party[i].CurrentHp,party[i].SlotFlags,party[i].OriginalRosterIndex,damage);Check(g.State.Party[i].Hp==expected.Hp&&g.State.Party[i].ToRecord(data).SlotFlags==expected.Flags,"Native effect applies exact source HP/physical flags once");}
            while(g.State.Story?.Search?.Effect?.Phase==PcSearchEffectPhase.Knockouts)Text(g);
            if(lose){Check(g.SearchDefeated&&g.State.Story?.Search?.Effect?.Phase==PcSearchEffectPhase.Defeated,"Required fighter KO owns game over even with another survivor");if(context.Item1==10){hostInputs.Add(Capture(g,"trap-defeated"));Bad(g,s=>s.Story!.Search!.Effect!.Cursor=1);}Check(g.State.Party.Any(p=>p.Hp>0&&p.BattlePresent&&p.CanReceiveOrders),"Source required-character loss wins over another ready fighter");Check(!g.Move(1,0)&&!g.CanOpenCharacterTools,"Defeated Search cannot continue gameplay");}
            else
            {Check(g.State.Story is null&&g.State.Party.All(p=>(p.ToRecord(data).SlotFlags&0xC0)!=0x80),"Surviving field return compacts occupied KO rows");if(context.Item1!=2)Check(g.State.StoredParty.Any(p=>p.Curve==3&&p.Hp==0)&&g.State.StoredParty.Any(p=>p.Curve==11&&p.Hp==6&&!p.BattlePresent)&&g.State.Party.Single(p=>p.Curve==12).Hp==child,"Stored KO and guest-floor bodies survive; child is untouched");}
            Check(inventory==JsonSerializer.Serialize(g.State.Inventory)&&economy==(g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom),"Trap awards no XP/money/items and does not reroll RNG");routes++;
        }
        var empty=At(12,171);empty.State.Inventory.Clear();Step(empty,h=>h.Search());Check(empty.State.Story?.Search is{EmptyTheft:true,StolenSlot:0,Item:0}&&empty.State.Dialogue?.Script==62,"Original first-slot probe precedes the inventory-count check, including empty bags");
        while(empty.State.Dialogue is not null)Text(empty);Check(empty.State.Inventory.Count==0&&empty.QuestFlag(14),"Empty theft retains source narration without granting/removing a nonexistent card");thefts++;
        using(var parent50=new PcContent(Path.Combine(output,"pc-search-assets50/game.pcdata"),50))
        foreach(var id in new[]{39,40,41})
        {
            var pending=At(id==39?12:10,id==39?171:id==40?195:168);pending.Search();var saved=JsonNode.Parse(pending.Save())!;var message=id==39?62:id==40?61:54;
            // A format50 fixture cannot contain the later native reveal field.
            saved["Dialogue"]!.AsObject().Remove("Reveal");
            saved["Content"]=parent50.Identity;saved["Dialogue"]!["Operation"]=data.Messages.Single(m=>m.Id==message).Operations.Length-1;saved["Dialogue"]!["Choice"]=null;saved["Dialogue"]!["UnportedEvent"]=$"message event {id}";
            if(id==39)saved["StoryFlags"]!.AsArray().Add("quest:14");
            var path=Path.Combine(root,$"legacy50-search-{id}.pcsave.json");File.WriteAllText(path,saved.ToJsonString());var bytes=File.ReadAllBytes(path);var migrated=PcSession.Restore(content,File.ReadAllText(path));
            Check(bytes.AsSpan().SequenceEqual(File.ReadAllBytes(path)),"Legacy Search migration reads source file without writing it");
            if(id==39)Check(migrated.State.Inventory.Count==3&&migrated.State.Inventory.All(i=>i.Id!=22)&&migrated.State.Story is null,"Legacy pending theft resumes exactlyonce");
            else Check(migrated.State.Story?.Search?.Effect is{Phase:PcSearchEffectPhase.Explosion}&&migrated.State.Dialogue is null,"Legacy pending trap resumes its actual native effect");
            Check(migrated.Save()==PcSession.Restore(content,migrated.Save()).Save(),"Migrated Search state is canonical and cannot repeat the theft/effect");futures++;
        }
        Check(PcSearchTrapRules.Positions(100,100).SequenceEqual(new[]{(100,100),(101,109),(89,96),(111,97)})&&PcSearchTrapRules.Positions(0,0).SequenceEqual(new[]{(0,0),(1,9),(65525,65531),(10,65533)}),"Original chained ADC/SBC carry and word wrapping control explosion positions");vectors+=2;
        var boosted=At(10,195);var powered=boosted.State.Party[1];powered.PowerCard=5;powered.BattlePowerBackup=powered.Bp;powered.Bp+=powered.Bp>>2;var bp=powered.Bp;var xp=powered.Experience;var ki=powered.Ki;
        Step(boosted,h=>h.Search());while(boosted.State.Story?.Search?.Effect is null)Text(boosted);
        for(var i=0;i<128;i++)Step(boosted,h=>h.TickStory());while(boosted.State.Dialogue is not null)Text(boosted);Step(boosted,h=>h.TickStory());while(boosted.State.Story is not null)Text(boosted);
        var stored=boosted.State.StoredParty.Single(p=>p.Curve==3);Check(stored.BodyFlags==128&&stored.PowerCard is null&&stored.Bp==bp&&stored.Experience==xp&&stored.Ki==ki,"Source KO clears slot power bits while leaving BP/XP/Ki words untouched before storage");
        var hostChecks=0;foreach(var input in hostInputs.Distinct())
        {var bytes=File.ReadAllBytes(input);var report=Path.ChangeExtension(input,"host.json");DbzLotss.RemakePc.PcInstallVerification.Saved(content,input,report);Check(JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(report)).GetProperty("Passed").GetBoolean()&&bytes.AsSpan().SequenceEqual(File.ReadAllBytes(input)),"Read-only saved-host helper preserves paused Search effects and defeat");hostChecks++;}
        return [$"Independent Search effects:{vectors} direct source damage/required-fighter cases,{thefts} actual theft contexts,{routes} explosion/KO/field-return/defeat routes,{futures} saved futures,{guards} guards,{views} native views and{hostChecks} read-only saved-host continuations. Special interior Search,exact source UI/audio/global cadence andwhole campaign acceptance remain open."];
    }
}
