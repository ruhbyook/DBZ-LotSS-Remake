using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcWorldChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        void Check(bool value,string name){if(!value)throw new InvalidOperationException(name);}
        void Reject(Action action,string name){try{action();}catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or InvalidDataException){return;}throw new InvalidOperationException("Accepted "+name);}
        foreach(var pair in content.Data.Maps.Where(m=>!m.Interior).Select(m=>(Player:m.PlayerGroup,Objects:m.ObjectGroup,Interior:false))
            .Concat(content.Data.Rooms.Select(r=>(Player:content.Data.Map(r.ExteriorMap).PlayerGroup,Objects:r.ObjectGroup,Interior:true))).Distinct())
            Check(PcReferenceFieldGraphics.Compare(rom,pair.Player,pair.Objects,pair.Interior),"Original field sprite resource and palette parity");
        var flagFixture=PcSession.New(content,skipOpening:true);flagFixture.State.StoryFlags.Add("quest:33");
        Check(flagFixture.QuestFlag(33)&&!flagFixture.QuestFlag(1),"Distinct extended world flags");
        var game=PcSession.New(content);var pages=new List<string>();
        var openingTicks=0;
        while(game.OpeningActive||game.State.Dialogue is not null)
        {
            var saved=game.Save();var reloaded=PcSession.Restore(content,saved);Check(saved==reloaded.Save(),"Opening canonical save");Check(!game.Move(1,0),"Opening must own field input");
            if(game.CanAdvanceOpening||!game.OpeningActive&&game.State.Dialogue is not null)
            {var page=game.CurrentDialoguePage??throw new InvalidOperationException("Opening has a missing page.");pages.Add(page.Text);game.AdvanceDialogue();reloaded.AdvanceDialogue();}
            if(game.OpeningActive){game.TickStory();reloaded.TickStory();Check(++openingTicks<16384,"Opening scene terminates");}
            Check(game.Save()==reloaded.Save(),"Opening saved future");Check(pages.Count<20,"Opening text terminates");
        }
        Check(pages.Count==7&&pages[0]=="The Saiyan Raditz\nsuddenly arrived on\nEarth.","Actual original opening sequence");
        Check(game.State.X==2160&&game.State.Y==2688&&!game.State.Flying&&game.State.Map==0,"Original new-game entry");

        // Walk from the actual initial position into Kame House using the same
        // movement/collision path as the PC host, without teleporting or editing flags.
        for(var i=0;i<4;i++)Check(game.Move(0,1),"Step below house collision");
        for(var i=0;i<24;i++)Check(game.Move(1,0),$"Approach Kame House {i}, {game.State.X},{game.State.Y}");
        for(var i=0;i<24&&game.State.RoomDoor is null;i++)game.Move(0,-1);
        Check(game.State.RoomDoor==0&&game.State.Map==0x3A,"Natural Kame House entry");
        var inside=PcSession.Restore(content,game.Save());Check(inside.State.RoomDoor==0,"Saved room ownership");
        for(var i=0;i<9;i++)game.Move(-1,0);
        for(var i=0;i<30;i++)if(!game.Move(0,-1))break;
        game.Talk();Check(game.State.Dialogue?.Npc==0,"Natural first Krillin talk");
        Drain(game,Check);
        Check(game.State.Inventory.Count==1&&game.State.Inventory[0].Id==0x19&&game.QuestFlag(0),"Krillin first gift once");
        game.Talk();Drain(game,Check);Check(game.State.Inventory.Count==1,"Repeat Krillin talk does not duplicate gift");
        game.ExitRoom();Check(game.State.Map==0&&game.State.X==2184&&game.State.Y==2688,"Original room return projection");

        // Compare NPC branch effects to the pre-existing pure C# implementation.
        // These are isolated condition fixtures, not claimed earned game routes.
        for(var id=0;id<3;id++)for(var flags=0;flags<8;flags++)
        {
            var fixture=PcSession.New(content,skipOpening:true);fixture.EnterRoom(0);
            for(var bit=0;bit<3;bit++)if((flags&(1<<bit))!=0)fixture.State.StoryFlags.Add($"quest:{bit}");
            StandAtNpc(fixture,id);fixture.Talk();
            var reference=PcReferenceConversation.Resolve(rom,id,Enumerable.Range(0,3).Where(i=>(flags&(1<<i))!=0).ToArray());
            Check(fixture.State.Dialogue?.Script==reference.Message,$"Original dialogue choice {id}/{flags}");
            Check(Enumerable.Range(0,32).Where(fixture.QuestFlag).SequenceEqual(reference.Flags),"Original NPC condition effects");
            if(fixture.State.Dialogue!.SourceValue.HasValue)Check(fixture.State.Dialogue.SourceValue==reference.Source,"Original gift source");
            Check(fixture.State.Dialogue.Money==reference.Money,"Original money setup");
        }

        var money=PcSession.New(content,skipOpening:true);money.EnterRoom(0);StandAtNpc(money,1);money.Talk();Drain(money,Check);
        Check(money.State.Zeni==40,"Bulma initial40 Zeni");money.Talk();Drain(money,Check);Check(money.State.Zeni==40,"Repeat money not duplicated");
        var roshi=PcSession.New(content,skipOpening:true);roshi.EnterRoom(0);StandAtNpc(roshi,2);roshi.Talk();Drain(roshi,Check);
        Check(roshi.State.Inventory.Count==1&&roshi.State.Inventory[0].Id==0x17,"Roshi initial gift");

        var full=PcSession.New(content,skipOpening:true);full.EnterRoom(0);
        var ordinary=content.Data.Items.First(i=>PcSession.CanDiscard(new(i.Id,i.Attributes)));
        full.State.Inventory.Add(new(0x17,content.Data.Items.Single(i=>i.Id==0x17).Attributes));
        while(full.State.Inventory.Count<24)full.State.Inventory.Add(new(ordinary.Id,ordinary.Attributes));
        StandAtNpc(full,0);full.Talk();Drain(full,Check,stopAtGift:true);
        Check(full.State.Dialogue?.PendingGift==0x19,"Full inventory retains pending gift");
        var before=full.Save();Reject(()=>full.ReplaceForGift(0),"protected discard");Check(full.Save()==before,"Protected discard is atomic");
        var restored=PcSession.Restore(content,before);full.ReplaceForGift(1);restored.ReplaceForGift(1);
        Check(full.Save()==restored.Save()&&full.State.Inventory.Count==24&&full.State.Inventory[^1].Id==0x19,"Saved replacement gift future");
        Reject(()=>full.ReplaceForGift(1),"duplicate gift application");

        var healer=PcSession.New(content,skipOpening:true);healer.EnterRoom(1);
        healer.State.Party[0].Hp=1;healer.State.Party[0].Ki=0;healer.State.Party[0].Status=0x85;healer.State.Party[1].Hp=0;
        var healingMemory=new EffectVmMemory(new byte[0x20000]);
        for(var slot=0;slot<healer.State.Party.Count;slot++)
        {var p=healer.State.Party[slot];var a=0xB00+slot*32;healingMemory.WriteByte(a,p.ToRecord(content.Data).SlotFlags);healingMemory.WriteWord(a+3,p.Hp);healingMemory.WriteWord(a+5,p.Ki);healingMemory.WriteWord(a+10,p.MaxHp);healingMemory.WriteWord(a+12,p.MaxKi);}
        PcNamekFairyReference.Heal(healingMemory);
        StandAtNpc(healer,3);healer.Talk();
        var waited=false;
        for(var i=0;i<40&&healer.State.Dialogue is not null;i++)
        {
            if(healer.State.Dialogue.WaitTicks>0)
            {
                waited=true;var reload=PcSession.Restore(content,healer.Save());
                for(var tick=0;tick<64;tick++){healer.TickDialogue();reload.TickDialogue();}
                Check(healer.Save()==reload.Save(),"Saved healing wait future");
            }
            else if(healer.State.Dialogue.Choice.HasValue)healer.ChooseDialogue(0);
            else healer.AdvanceDialogue();
        }
        Check(healer.State.Dialogue is null&&waited&&healer.State.Party.Select((p,i)=>p.Hp==healingMemory.ReadWord(0xB03+i*32)&&p.Ki==healingMemory.ReadWord(0xB05+i*32)).All(value=>value),"Original healer restoration and wait");
        Check(healer.State.Party[0].Status==0x85,"Healer preserves unrelated status");

        var invalid=JsonSerializer.Deserialize<PcSave>(before)!;invalid.Dialogue!.Page=999;
        Reject(()=>PcSession.Restore(content,JsonSerializer.Serialize(invalid)),"corrupt dialogue cursor");
        var field=PcSession.New(content,skipOpening:true);File.WriteAllBytes(Path.Combine(output,"pc-world-start.rgba"),PcFieldRenderer.Render(field));
        field.EnterRoom(0);File.WriteAllBytes(Path.Combine(output,"pc-kame-house.rgba"),PcFieldRenderer.Render(field));
        return ["Original seven-page opening and entry coordinates own PC state; every page saves canonically.",
            "Actual PC movement enters Kame House; first/repeat NPC talk and original room return work.",
            "NPC first/repeat condition fixtures match existing pure C# original routines; gifts and40 Zeni are awarded once.",
            "Full inventory retains the gift; protected discard is atomic and replacement/reload futures match.",
            "Healer matches pure source C0-record HP/Ki eligibility,skips defeated actors,preserves status and resumes its saved64-tick wait.",
            "All used field graphics/palette group combinations match original pure decoders; sprites render from PC images with asset occlusion masks."];
    }

    private static void StandAtNpc(PcSession game,int id)
    {
        var npc=game.VisibleNpcs.Single(n=>n.Id==id);
        game.State.X=npc.X;game.State.Y=npc.Y+npc.HalfHeight+7;game.State.Facing=1;
    }
    private static void Drain(PcSession game,Action<bool,string> check,bool stopAtGift=false)
    {
        for(var i=0;i<80&&game.State.Dialogue is not null;i++)
        {
            var state=game.State.Dialogue;
            if(stopAtGift&&state.PendingGift.HasValue)return;
            check(state.UnportedEvent is null,"Connected NPC has no unported event");
            if(state.WaitTicks>0)game.TickDialogue();
            else if(state.Choice.HasValue)game.ChooseDialogue(0);
            else
            {
                var reloaded=PcSession.Restore(game.Content,game.Save());
                game.AdvanceDialogue();reloaded.AdvanceDialogue();check(game.Save()==reloaded.Save(),"Saved NPC dialogue/reward future");
            }
        }
        check(game.State.Dialogue is null,"NPC dialogue terminates");
    }
}
