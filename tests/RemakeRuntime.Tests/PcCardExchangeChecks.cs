using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
internal static class PcCardExchangeChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var root=PcCapturePaths.Root(content,output);var futures=0;var routes=0;var guards=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Pin(int a,byte[] expected){for(var i=0;i<expected.Length;i++)Check(source.ReadByte(a+i)==expected[i],"Card exchange source pin");}
        Pin(0x03D11F,[0xA9,16,0x22,0xAE,0xC6,1,0xB0,28,0xA9,17,0x22,0xAE,0xC6,1]);
        Pin(0x06DD5D,[11,21,0x8E,0xDD,11,19,0x6B,0xDD,5,28,1,12,19,1,27,100]);
        Check(source.ReadWord(0x06D109+65*2)==0xDD5D&&source.ReadByte(0x02EF23+41)==21,"Source named script and reload-only resident flag");
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical exchange save");action(g);action(copy);Check(copy.Save()==g.Save(),"Exact exchange saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Drain(PcSession g)
        {for(var i=0;i<64&&g.State.Dialogue is not null;i++)Step(g,h=>{if(h.State.Dialogue!.PendingGift is not null)h.ReplaceForGift(0);else h.AdvanceDialogue();});Check(g.State.Dialogue is null,"Exchange message finishes");}
        void Bad(PcSession g,Action<PcSave> mutate)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;mutate(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed exchange accepted");}
        PcSession At(IEnumerable<PcInventoryItem> bag,bool introduced=true,bool eligible=false)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.StoryFlags.Clear();g.State.Map=11;g.State.X=1664;g.State.Y=1904;g.State.WorldPlayerGroup=1;g.State.TestAssisted=true;g.State.Inventory=bag.ToList();g.EnterRoom(62);
            for(var i=0;i<16;i++)g.Move(0,-1);for(var i=0;i<40;i++)g.Move(1,0);for(var i=0;i<48;i++)g.Move(0,-1);for(var i=0;i<64;i++)g.Move(-1,0);
            Check(g.State.X==140&&g.State.Y==104&&g.State.Facing==2&&g.VisibleNpcs.Any(n=>n.Id==41),$"Actual walking around solid table reaches resident:{g.State.X}/{g.State.Y}");
            if(introduced)g.State.StoryFlags.Add("quest:19");if(eligible)g.State.StoryFlags.Add("quest:20");return g;
        }
        var intro=At(new[]{new PcInventoryItem(16,71),new PcInventoryItem(17,72)},false);var before=intro.State.Inventory.ToArray();Step(intro,h=>h.Talk());Check(intro.State.Dialogue?.Script==284&&!intro.QuestFlag(19),"First introduction does not exchange cards early");Drain(intro);Check(intro.QuestFlag(19)&&before.SequenceEqual(intro.State.Inventory),"Introduction sets19 only at its end, preserving Scouters");
        foreach(var bag in new PcInventoryItem[][]{[],[new(16,64)],[new(17,64)],[new(16,64),new(16,70)]})
        {var g=At(bag);Step(g,h=>h.Talk());Check(g.State.Dialogue?.Script==283&&!g.QuestFlag(20)&&g.State.Inventory.SequenceEqual(bag),"Missing either Scouter retains complete bag");Drain(g);Check(g.State.Story is null,"Unavailable exchange returns field");routes++;}
        foreach(var count in new[]{2,3,23,24})foreach(var reversed in new[]{false,true})
        {
            var bag=Enumerable.Range(0,count-2).Select(i=>new PcInventoryItem(i==0?16:1,(byte)(i+80))).ToList();bag.Add(new(reversed?17:16,66));bag.Add(new(reversed?16:17,67));
            var expected=bag.ToList();foreach(var id in new[]{16,17})expected.RemoveAt(expected.FindIndex(i=>i.Id==id));
            var g=At(bag);var party=JsonSerializer.Serialize(g.State.Party);var resources=(g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks);Step(g,h=>h.Talk());Check(g.QuestFlag(20)&&g.State.Inventory.SequenceEqual(expected)&&g.State.Dialogue is{Script:358,GiftAttributes:null,SourceValue:24},"Source first-of-each pair consumed and exact Turtle prepared");
            if(routes==4)
            {
                File.WriteAllText(Path.Combine(root,"exchange-first.pcsave.json"),g.Save());File.WriteAllBytes(Path.Combine(root,"exchange-first.rgba"),PcFieldRenderer.Render(g));
                Bad(g,s=>s.Dialogue!.GiftAttributes=64);Bad(g,s=>s.Dialogue!.SourceValue=29);Bad(g,s=>s.StoryFlags.Remove("quest:20"));Bad(g,s=>s.Story!.CardExchange!.Phase=PcCardExchangePhase.Introduction);Bad(g,s=>s.Story!.CardExchange!.X++);Bad(g,s=>s.Story!.CardExchange!.Timer=1);
            }
            Check(PcAudioCues.ForSession(g)==PcFieldMusicRules.Select(PcFieldMusicRules.Flags(11),true).Id,"Exchange retains room music");
            var owned=g.Save();Check(!g.Move(1,0)&&!g.CanOpenFieldItems&&!g.CanOpenCharacterTools&&g.Save()==owned,"Exchange excludes unrelated input atomically");
            Drain(g);expected.Add(new(24,(byte)source.ReadByte(0x01C584+24)));Check(g.State.Inventory.SequenceEqual(expected)&&g.CardExchangeTestWait(),"First gift retained before second wait");
            if(routes==4){File.WriteAllText(Path.Combine(root,"exchange-wait.pcsave.json"),g.Save());Bad(g,x=>x.Story!.CardExchange!.Timer=32);Bad(g,x=>x.Dialogue=new(){Script=359,SourceValue=29,SourceKind="item"});}
            for(var i=0;i<32;i++)Step(g,h=>h.TickStory());Check(g.State.Dialogue is{Script:359,SourceValue:29,GiftAttributes:null}&&!g.QuestFlag(21),"Source32-tick wait precedes Piccolo receipt and completed flag");
            if(routes==4)File.WriteAllText(Path.Combine(root,"exchange-second.pcsave.json"),g.Save());
            Drain(g);expected.Add(new(29,(byte)source.ReadByte(0x01C584+29)));Check(g.State.Inventory.SequenceEqual(expected)&&g.QuestFlag(21)&&g.State.Story is null,"Both original base-attribute gifts arrive once");
            Check(party==JsonSerializer.Serialize(g.State.Party)&&resources.Item1==g.State.Zeni&&resources.Item2==g.State.AttackRandom&&resources.Item3==g.State.DefenseRandom&&g.State.Ticks==resources.Item4+32,"Exchange cannot heal, grant XP/Zeni or reroll cards");
            Step(g,h=>h.Talk());Check(g.State.Dialogue?.Script==360,"Already-loaded resident keeps original completed dialogue");Drain(g);Check(g.State.Inventory.SequenceEqual(expected),"Repeated conversation duplicates no gift");
            Step(g,h=>h.ExitRoom());Step(g,h=>h.EnterRoom(62));Check(!g.State.CardExchangeRoomOpen&&!g.VisibleNpcs.Any(n=>n.Id==41),"Field reconstruction removes source flag21 resident");routes++;
        }
        var full=At(Enumerable.Range(0,24).Select(_=>new PcInventoryItem(1,0)),eligible:true);Step(full,h=>h.Talk());
        while(full.State.Dialogue?.PendingGift is null)Step(full,h=>h.AdvanceDialogue());Check(full.State.Dialogue.PendingGift==24,"Prior20/full bag retains pending first gift");
        var saved=full.Save();full.State.Inventory[0]=new(1,4);saved=full.Save();try{full.ReplaceForGift(0);throw new InvalidOperationException("Protected card discarded");}catch(ArgumentException){Check(full.Save()==saved,"Protected discard is atomic");guards++;}
        Step(full,h=>h.ReplaceForGift(1));for(var i=0;i<32;i++)Step(full,h=>h.TickStory());while(full.State.Dialogue?.PendingGift is null)Step(full,h=>h.AdvanceDialogue());Check(full.State.Dialogue.PendingGift==29,"Full bag retains second gift too");Step(full,h=>h.ReplaceForGift(1));Check(full.QuestFlag(21)&&full.State.Inventory.Count==24,"Full bag exchange completes without lost or duplicate gifts");routes++;
        intro.State.Inventory.Add(new(22,data.Items.Single(i=>i.Id==22).Attributes));var escapeSlot=intro.State.Inventory.Count-1;
        Check(intro.State.CardExchangeRoomOpen&&intro.CanUseEscape(escapeSlot),"Resident room supports actual Escape item");Step(intro,h=>h.UseFieldUtility(escapeSlot));
        for(var i=0;i<512&&intro.State.Story is not null;i++)Step(intro,h=>h.TickStory());
        Check(intro.State.Story is null&&intro.State.RoomDoor is null&&!intro.State.CardExchangeRoomOpen,"Escape reconstruction retires resident snapshot");
        foreach(var name in new[]{"first","wait","second"})DbzLotss.RemakePc.PcInstallVerification.Saved(content,Path.Combine(root,$"exchange-{name}.pcsave.json"),Path.Combine(root,$"exchange-{name}-host.json"));
        return [$"Native Namek card exchange: {routes} introduced/missing/duplicate/capacity/repeat/reentry routes,{futures} exact saved futures,{guards} guards and three read-only saved-host continuations. Existing inventory compaction is reused; optional training courses and full campaign acceptance remain unfinished."];
    }
    private static bool CardExchangeTestWait(this PcSession g)=>g.State.Story?.CardExchange?.Phase==PcCardExchangePhase.BeforeSecondGift&&g.State.Story.CardExchange.Timer==0;
}
