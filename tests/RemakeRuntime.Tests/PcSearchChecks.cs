using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcSearchChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var reference=new PcSearchReference(rom);var vectors=0;var futures=0;var pickups=0;var guards=0;var root=PcCapturePaths.Root(content,output);
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        uint Flags(PcSession g)=>Enumerable.Range(0,32).Aggregate(0u,(n,i)=>g.QuestFlag(i)?n|(1u<<i):n);
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Search canonical owner");action(g);action(copy);Check(copy.Save()==g.Save(),"Search exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Bad(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Invalid Search owner accepted");}
        PcSession At(int map,PcWorldObject obj,int bag=0)
        {var g=PcSession.New(content,skipOpening:true);g.State.StoryFlags.Clear();g.State.Map=map;g.State.X=obj.X;g.State.Y=obj.Y+8;g.State.Facing=1;g.State.WorldPlayerGroup=data.Map(map).PlayerGroup;for(var i=0;i<bag;i++)g.State.Inventory.Add(new(1,0));return g;}
        void Drain(PcSession g,bool yes=true)
        {for(var i=0;g.State.Dialogue is not null&&i<32;i++){Check(g.State.Dialogue.UnportedEvent is null,"Reward Search must not enter an unsupported service");Step(g,h=>{if(h.State.Dialogue!.PendingGift is not null)h.ReplaceForGift(0);else if(h.State.Dialogue.Choice is not null)h.ChooseDialogue(yes?0:1);else h.AdvanceDialogue();});}Check(g.State.Dialogue is null&&g.State.Story is null,"Reward Search returns field control");}
        foreach(var def in data.Search!.Objects)
        {
            for(var latch=0;latch<256;latch++)
            {var p=reference.Prepare(def.Id,(byte)latch);Check(p.Item==def.Item&&(p.Money==(def.Preparation==PcSearchPreparation.Money))&&(p.Theft==(def.Preparation==PcSearchPreparation.Theft))&&(p.Rank>0)==(def.Preparation==PcSearchPreparation.DamageTrap),"Source Search setup catalog");vectors++;}
        }
        using(var old=new PcContent(Path.Combine(output,"pc-radar-assets49/game.pcdata"),49))
        {Check(old.Data.Images.Count==8688&&data.Images.Count(i=>!i.Id.StartsWith("battle/",StringComparison.Ordinal))==8698&&data.Search!.ExplosionImages!.Length==8,"Search adds two reveal andeight explosion images");foreach(var image in old.Data.Images)Check(PcRetainedImages.Matches(content,old,image),"Every earlier image record/priority remains exact");}
        foreach(var map in data.Maps.Where(m=>!m.Interior))foreach(var obj in map.Objects.Where(o=>o.Id is >=160 and <=210&&o.Id!=175))
        foreach(var repeat in new[]{false,true})
        {
            var def=data.Search.Objects.Single(d=>d.Id==obj.Id);var g=At(map.Id,obj,2);if(repeat&&def.Flag is{} flag)g.State.StoryFlags.Add($"quest:{flag}");
            // Removed pickups are not interaction targets after a reconstructed field.
            if(!g.VisibleObjects.Any(o=>o.Id==obj.Id))continue;
            if(def.Preparation==PcSearchPreparation.Theft&&g.State.Inventory.All(i=>(i.Attributes&4)!=0))g.State.StoryFlags.Add("quest:14");
            var before=Flags(g);var expected=reference.Resolve(obj.Id,before);var prepared=reference.Prepare(obj.Id,(byte)g.State.AttackRandom);var economy=(g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni);
            Step(g,h=>h.Search());
            var empty=data.Messages.Single(m=>m.Id==expected.Message).Operations.All(o=>o.Kind=="text"&&o.Pages!.Length==0);
            Check(Flags(g)==expected.Flags,"Source Search flags survive empty message return");
            if(empty){Check(g.State.Dialogue is null&&g.State.Story is null,"Source empty Search text completes immediately");continue;}
            Check(g.State.Dialogue?.Script==expected.Message&&g.State.Dialogue.LastConditionFlag==expected.Condition,$"Source exact first/repeat Search rules:map{map.Id},object{obj.Id},repeat{repeat}");
            Check(g.State.Story?.Search is{} n&&n.Object==obj.Id&&n.TrapRank==prepared.Rank&&n.TrapDamage==prepared.Damage,"Prepared Search context follows source latch without advancing it");
            Check(economy==(g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni),"Search setup cannot reroll RNG or grant money");
            if(def.Preparation is PcSearchPreparation.DamageTrap or PcSearchPreparation.Theft)continue; // Outcome owners remain separate unfinished work.
            Drain(g);
            Check(g.State.Zeni==(!repeat&&def.Preparation==PcSearchPreparation.Money?40:economy.Zeni),"Source currency pickup/repeat grants once");
            if(!repeat&&def.Preparation==PcSearchPreparation.Item)
            {Check(g.State.Inventory.Count==3&&g.State.Inventory[^1]==new PcInventoryItem(def.Item!.Value,data.Items.Single(i=>i.Id==def.Item).Attributes),"Real treasure grants exactlyone complete original item entry");pickups++;}
        }
        foreach(var map in data.Maps.Where(m=>!m.Interior))foreach(var obj in map.Objects.Where(o=>o.Id is >=160 and <=210))
        {
            var def=data.Search.Objects.Single(d=>d.Id==obj.Id);if(def.Preparation!=PcSearchPreparation.Item)continue;
            var g=At(map.Id,obj,24);Step(g,h=>h.Search());while(g.State.Dialogue?.PendingGift is null){Step(g,h=>{if(h.State.Dialogue!.Choice is not null)h.ChooseDialogue(0);else h.AdvanceDialogue();});}
            var bag=g.State.Inventory.ToArray();var oldSave=g.Save();try{g.ReplaceForGift(24);throw new InvalidOperationException("Invalid replacement accepted");}catch(ArgumentException){}Check(oldSave==g.Save(),"Invalid treasure replacement is atomic");guards++;
            Step(g,h=>h.ReplaceForGift(0));Drain(g);Check(g.State.Inventory.Count==24&&g.State.Inventory[^1].Id==def.Item,"Full bag retains treasure until exactlyone replacement");
        }
        var chestObj=data.Map(10).Objects.Single(o=>o.Id==167);var decline=At(10,chestObj);Step(decline,h=>h.Search());Step(decline,h=>h.AdvanceDialogue());Step(decline,h=>h.ChooseDialogue(1));Check(decline.QuestFlag(18)&&decline.State.Inventory.Count==0,"Source pre-set flag survives declining chest");Step(decline,h=>h.Search());Check(decline.State.Dialogue?.Script==57,"Declined chest repeats empty");Drain(decline);
        var hidden=data.Map(2).Objects.Single(o=>o.Id==184);var rendered=At(2,hidden);File.WriteAllBytes(Path.Combine(root,"search-closed.rgba"),PcFieldRenderer.Render(rendered));Step(rendered,h=>h.Search());Check(rendered.State.SearchObjects?.Opened.Contains(184)==true&&rendered.VisibleObjects.Single(o=>o.Id==184).Type==16,"Hidden treasure visibly opens before receipt");File.WriteAllBytes(Path.Combine(root,"search-open.rgba"),PcFieldRenderer.Render(rendered));File.WriteAllText(Path.Combine(root,"search-receipt.pcsave.json"),rendered.Save());
        Bad(rendered,s=>s.Story!.Search!.Object=160);Bad(rendered,s=>s.Story!.Search!.X++);Bad(rendered,s=>s.Story!.Search!.Item=0);Bad(rendered,s=>s.SearchObjects!.Map=10);Bad(rendered,s=>s.SearchObjects!.Opened.Add(159));Bad(rendered,s=>s.Dialogue!.Script=6);Bad(rendered,s=>s.Story!.Search!.TrapRank=1);
        Drain(rendered);Check(rendered.VisibleObjects.Single(o=>o.Id==184).Type==16,"Opened treasure remains on current field");Step(rendered,h=>h.Search());Check(rendered.State.Dialogue?.Script==6,"Consumed hidden pickup searches empty");Drain(rendered);
        foreach(var map in new[]{0,2,3,10,12,13,15})
        {var g=PcSession.New(content,skipOpening:true);g.State.Map=map;g.State.X=16;g.State.Y=16;g.State.Facing=1;Step(g,h=>h.Search());Check(g.State.Dialogue?.Script==6,"Empty outdoor Search returns original Nothing message");Drain(g);}
        var moneyObj=data.Map(10).Objects.Single(o=>o.Id==194);var money=At(10,moneyObj);money.State.Zeni=995;Step(money,h=>h.Search());Drain(money);Check(money.State.Zeni==999,"Original currency cap999 applies to hidden40 Zeni");
        var protectedBag=At(2,hidden,24);protectedBag.State.Inventory=Enumerable.Range(0,24).Select(_=>new PcInventoryItem(1,4)).ToList();Step(protectedBag,h=>h.Search());
        while(protectedBag.State.Dialogue?.PendingGift is null)Step(protectedBag,h=>h.AdvanceDialogue());
        var protectedSave=protectedBag.Save();try{protectedBag.ReplaceForGift(0);throw new InvalidOperationException("Protected treasure replacement accepted");}catch(ArgumentException){}Check(protectedBag.Save()==protectedSave,"Protected full bag retains pending treasure atomically");guards++;
        Check(!protectedBag.CanOpenFieldItems&&!protectedBag.CanOpenCharacterTools&&!protectedBag.Move(1,0)&&protectedBag.Save()==protectedSave,"Search owner locks movement/items/character edits without spending time");guards++;
        foreach(var mutate in new Action<PcSearchData>[] {s=>s.Objects=[],s=>s.Objects[0]=null!,s=>s.Objects[0]=s.Objects[0] with{Id=159},s=>s.Objects[0]=s.Objects[0] with{Flag=32},s=>s.Objects[0]=s.Objects[0] with{Preparation=(PcSearchPreparation)99},s=>s.Objects[0]=s.Objects[0] with{Item=999},s=>s.Objects[0]=s.Objects[0] with{FirstMessage=99999},s=>s.OpenedImages=[],s=>s.OpenedImages[0]="missing"})
        {var copy=JsonSerializer.Deserialize<PcSearchData>(JsonSerializer.Serialize(data.Search))!;mutate(copy);try{PcSearchData.Validate(new(){Search=copy,Images=data.Images,Messages=data.Messages,Items=data.Items});}catch(InvalidDataException){guards++;continue;}throw new InvalidOperationException("Malformed Search content accepted");}
        var prior=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"radar12327-inputs.json")));
        foreach(var input in prior.GetProperty("VerificationSaves").EnumerateArray().Select(v=>v.GetString()!).Where(p=>Path.GetFileName(p) is "radar-active.pcsave.json" or "radar-zoom.pcsave.json" or "piccolo-card-0.pcsave.json" or "piccolo-card-49.pcsave.json"))
        {
            var before=File.ReadAllBytes(input);var imported=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(before));var a=System.Text.Json.Nodes.JsonNode.Parse(before)!;var b=System.Text.Json.Nodes.JsonNode.Parse(imported.Save())!;a.AsObject().Remove("Content");b.AsObject().Remove("Content");
            Check(System.Text.Json.Nodes.JsonNode.DeepEquals(a,b)&&File.ReadAllBytes(input).AsSpan().SequenceEqual(before),"Retained49 Radar/Piccolo state imports without invented Search history or source write");
            Check(imported.Save()==PcSession.Restore(content,imported.Save()).Save(),"Imported49 owner remains canonical");futures++;
        }
        return [$"Independent Search rewards: {vectors} source preparation cases,{pickups} actual item receipts,{futures} canonical saved futures,{guards} guards; first/repeat/decline,full bag,opened art andempty-ground Search pass. Original trap/theft presentation/audio,other special Search contexts andwhole campaign acceptance remain open."];
    }
}
