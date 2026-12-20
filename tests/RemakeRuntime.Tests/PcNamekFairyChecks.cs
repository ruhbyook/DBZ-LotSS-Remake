using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Content.Effects;
internal static class PcNamekFairyChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var futures=0;var heals=0;var reloads=0;var images=0;
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Fairy canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Fairy exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed fairy state accepted");}
        var origin=File.ReadAllText(PcCapturePaths.State(content,output,"returned-field"));
        PcSession Fixture(bool healing,bool solved=false)
        {
            var g=PcSession.Restore(content,origin);g.State.Map=12;g.State.NamekField=null;g.State.CaveProgress=new();g.State.Facing=1;
            var map=content.Data.Map(12);var target=Enumerable.Range(0,map.Height/8).SelectMany(y=>Enumerable.Range(0,map.Width/8).Select(x=>(X:x*8,Y:y*8))).First(p=>map.TerrainAt(p.X,p.Y)==0x40&&((p.X>>8)==7)==healing);
            g.State.X=target.X+4;g.State.Y=target.Y+8;g.State.StoryFlags.Remove("quest:16");g.State.StoryFlags.Remove("quest:159");g.State.StoryFlags.Remove("quest:4");if(solved)g.State.StoryFlags.Add("quest:4");return PcSession.Restore(content,g.Save());
        }
        EffectVmMemory Memory(PcSession g)
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,12);m.WriteByte(0x1BB,g.State.Party.Count);
            void Write(int address,PcFighter p)
            {
                var flags=p.Curve is null?0x40:0xC0;if(p.Hp==0||p.Unavailable)flags&=0xBF;
                m.WriteByte(address,flags);m.WriteByte(address+1,p.Id);m.WriteByte(address+2,p.Level);m.WriteWord(address+3,p.Hp);m.WriteWord(address+5,p.Ki);
                m.WriteWord(address+7,(int)p.Bp);m.WriteByte(address+9,(int)(p.Bp>>16));m.WriteWord(address+10,p.MaxHp);m.WriteWord(address+12,p.MaxKi);
                m.WriteWord(address+15,p.Experience);m.WriteByte(address+17,p.Experience>>16);m.WriteByte(address+19,p.ActionCursor);
                m.WriteByte(address+20,p.Attack);m.WriteByte(address+21,p.Defense);m.WriteByte(address+22,p.Style);m.WriteByte(address+25,p.Status);m.WriteByte(address+28,p.RosterIdentity??p.Curve??0);
            }
            foreach(var p in g.State.StoredParty)Write(0x2800+p.Curve!.Value*32,p);
            for(var i=0;i<g.State.Party.Count;i++)Write(0xB00+i*32,g.State.Party[i]);
            m.WriteByte(0x1B2,g.State.Inventory.Count);for(var i=0;i<g.State.Inventory.Count;i++){m.WriteByte(0x100+i*2,g.State.Inventory[i].Id);m.WriteByte(0x101+i*2,g.State.Inventory[i].Attributes);}
            return m;
        }
        string Untouched(PcSession g)=>JsonSerializer.Serialize(new{g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        void Begin(PcSession g)
        {
            Step(g,x=>x.Search());Check(g.State.Story?.Fairy is{Phase:PcNamekFairyPhase.Appearance},"Spring Look starts actual fairy scene");
            Reject(g,s=>s.Story!.Fairy!.AnchorX++);Reject(g,s=>s.Map=26);Reject(g,s=>s.Story!.Fairy!.Timer=15);Reject(g,s=>s.Story!.Fairy!.Healed=true);Reject(g,s=>s.PendingFieldScript=31);
            for(var tick=0;tick<79;tick++)Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Script==(g.State.Story!.Fairy!.Healing?219:220),"15 source appearance ticks and64 wait reach greeting");
            var ticks=g.State.Ticks;for(var tick=0;tick<17;tick++)Step(g,x=>x.TickStory());Check(g.State.Ticks==ticks+17&&g.State.Dialogue is not null,"Fairy idle pose clock continues while text awaits input");
        }
        void Finish(PcSession g)
        {
            var guard=0;while(g.State.Story is not null)
            {Check(++guard<400,"Fairy scene terminates");if(g.State.Dialogue?.WaitTicks>0)Step(g,x=>x.TickDialogue());else if(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());else Step(g,x=>x.TickStory());}
        }
        foreach(var healing in new[]{false,true})foreach(var solved in new[]{false,true})
        {
            var g=Fixture(healing,solved);var anchor=(g.State.X,g.State.Y,g.State.Facing);var stable=Untouched(g);var party=JsonSerializer.Serialize(g.State.Party);
            Begin(g);Finish(g);
            Check(g.State.Map==(!healing&&solved?26:12)&&(g.State.X,g.State.Y,g.State.Facing)==anchor,"Fairy source branch preserves exact unaligned player anchor");
            Check(g.QuestFlag(159)==(!healing&&solved)&&g.QuestFlag(16)==healing,"Fairy only commits its own quest branch");
            if(!healing&&!solved)Check(party==JsonSerializer.Serialize(g.State.Party)&&stable==Untouched(g),"Unsolved gate instructions preserve party/resources");
            if(!healing&&solved){File.WriteAllText(PcCapturePaths.State(content,output,"opened-fairy"),g.Save());File.WriteAllBytes(Path.Combine(output,"fairy11048-opened.rgba"),PcFieldRenderer.Render(g));}
        }
        // Compare healing against the actual pure01:D718 routine across
        // active/dead/unavailable fighters,including the level0 rescued child.
        for(var variant=0;variant<8;variant++)
        {
            var g=Fixture(true);var baseParty=JsonSerializer.Deserialize<List<PcFighter>>(JsonSerializer.Serialize(g.State.Party))!;
            for(var i=0;i<baseParty.Count;i++)
            {var p=baseParty[i];if(p.Curve==12){p.Level=0;p.Experience=0;p.MaxHp=51;p.MaxKi=6;p.Bp=0;}p.Hp=(variant+i)%3==0?0:Math.Min(5,p.MaxHp);p.Ki=0;p.Unavailable=((variant+i)&3)==2;p.Status=3;p.ActionCursor=2;p.StatusGate=1;}
            g.State.Party=baseParty;var before=JsonSerializer.Serialize(g.State.Party);var stable=Untouched(g);var memory=Memory(g);PcNamekFairyReference.Heal(memory);
            Begin(g);while(g.State.Dialogue?.WaitTicks==0)Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue?.WaitTicks==96&&g.State.Story!.Fairy!.Healed,"Event14 heals once then waits96ticks");
            for(var i=0;i<g.State.Party.Count;i++){var p=g.State.Party[i];var expected=JsonSerializer.Deserialize<List<PcFighter>>(before)![i];expected.Hp=memory.ReadWord(0xB03+i*32);expected.Ki=memory.ReadWord(0xB05+i*32);Check(JsonSerializer.Serialize(p)==JsonSerializer.Serialize(expected),"Full healing record matches source HP/Ki-only writes");heals++;}
            Reject(g,s=>s.Story!.Fairy!.Healed=false);Reject(g,s=>s.Dialogue!.WaitTicks=97);Reject(g,s=>s.Dialogue!.Operation=0);
            var healed=JsonSerializer.Serialize(g.State.Party);for(var tick=0;tick<96;tick++)Step(g,x=>x.TickDialogue());Check(g.State.Story!.Fairy!.Phase==PcNamekFairyPhase.Pause&&healed==JsonSerializer.Serialize(g.State.Party),"Saved recovery wait cannot apply healing twice");Finish(g);
            Check(stable==Untouched(g),"Healing leaves stored fighters,items,cards,Zeni and random streams untouched");
            g.State.Party[0].Hp=1;g.State.Party[0].Unavailable=false;Step(g,x=>x.Search());Check(g.State.Dialogue?.Script==95&&g.State.Story is null,"Repeat spring uses ordinary recovery message95");FinishRepeat();
            void FinishRepeat(){var guard=0;while(g.State.Dialogue is not null){Check(++guard<110,"Repeat recovery terminates");if(g.State.Dialogue.WaitTicks>0)Step(g,x=>x.TickDialogue());else Step(g,x=>x.AdvanceDialogue());}}
        }
        // Opening the passage performs the source field reload,including
        // status cleanup,defeated roster storage and field item usability.
        for(var variant=0;variant<4;variant++)
        {
            var g=Fixture(false,true);for(var i=0;i<g.State.Party.Count;i++){var p=g.State.Party[i];p.Status=3;p.StatusGate=1;p.ActionCursor=2;if(i>0&&(variant&(1<<(i%2)))!=0)p.Hp=0;}
            g.State.Inventory=g.State.Inventory.Select(i=>i with{Attributes=0}).ToList();var memory=Memory(g);PcNamekFairyReference.Reload(rom,memory);
            var hand=JsonSerializer.Serialize(g.State.Hand);var random=(g.State.AttackRandom,g.State.DefenseRandom);var zeni=g.State.Zeni;
            Begin(g);while(g.State.Story!.Fairy!.Phase!=PcNamekFairyPhase.Reload){if(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());else Step(g,x=>x.TickStory());}
            Check(g.State.Map==12&&g.QuestFlag(159),"Opening flag is saved before field reload");Reject(g,s=>s.Story!.Fairy!.Opened=false);Reject(g,s=>s.StoryFlags.Remove("quest:159"));Step(g,x=>x.TickStory());
            for(var i=0;i<g.State.Party.Count;i++){var p=g.State.Party[i];var a=0xB00+i*32;Check(p.Id==memory.ReadByte(a+1)&&p.Level==memory.ReadByte(a+2)&&p.Hp==memory.ReadWord(a+3)&&p.Ki==memory.ReadWord(a+5)&&p.Bp==memory.ReadLong(a+7)&&p.Experience==memory.ReadLong(a+15)&&p.Status==memory.ReadByte(a+25)&&p.ActionCursor==memory.ReadByte(a+19),"Passage active roster matches source cleanup/compaction");reloads++;}
            foreach(var p in g.State.StoredParty){var a=0x2800+p.Curve!.Value*32;Check(p.Id==memory.ReadByte(a+1)&&p.Hp==memory.ReadWord(a+3)&&p.Ki==memory.ReadWord(a+5)&&p.Experience==memory.ReadLong(a+15)&&p.Status==memory.ReadByte(a+25),"Passage preserves/stores exact source roster records");}
            for(var i=0;i<g.State.Inventory.Count;i++)Check(g.State.Inventory[i].Attributes==memory.ReadByte(0x101+i*2),"Passage field attributes match source refresh");
            Check(g.State.Zeni==zeni&&hand==JsonSerializer.Serialize(g.State.Hand)&&random==(g.State.AttackRandom,g.State.DefenseRandom),"Passage does not consume resources or draw new cards/random values");Finish(g);
        }
        // Parent27 could retain either unimplemented scene request. Migration
        // starts its owner once without consuming a heal or opening early.
        using(var parent=new PcContent(Path.Combine(output,"pc-namek-cave-routes-assets27-r3","game.pcdata"),intermediateFormat:27))foreach(var healing in new[]{false,true})
        {
            var g=Fixture(healing);g.State.Content=parent.Identity;g.State.PendingFieldScript=healing?31:32;
            var resources=JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Zeni});var migrated=PcSession.Restore(content,g.Save());
            Check(migrated.State.Story?.Fairy is{Phase:PcNamekFairyPhase.Appearance,Healed:false,Opened:false}&&migrated.State.PendingFieldScript is null,"Previous pending fairy request migrates to named PC owner");
            Check(resources==JsonSerializer.Serialize(new{migrated.State.Party,migrated.State.StoredParty,migrated.State.Inventory,migrated.State.Zeni}),"Migration does not heal or debit resources");Step(migrated,x=>x.TickStory());Finish(migrated);
        }
        var passage=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"opened-fairy")));
        Step(passage,x=>{x.State.EncounterDelay=59;x.Move(1,0);});Check(passage.State.Map==26,"Ordinary movement at the opened spring does not prematurely warp");
        passage.State.X=32;passage.State.Y=896;
        for(var i=0;i<20&&passage.State.Map==26;i++)Step(passage,x=>{x.State.EncounterDelay=59;x.Move(-1,0);});
        Check(passage.State.Map==15&&passage.State.X==640&&passage.State.Y==32,"Actual walking crosses the left passage at its source edge");
        for(var i=0;i<16&&passage.State.Map==15;i++)Step(passage,x=>{x.State.EncounterDelay=59;x.Move(0,-1);});
        Check(passage.State.Map==26&&passage.State.X==32&&passage.State.Y==896,"Walking back through the north return retains the opened alias");
        passage.State.Map=15;passage.State.X=512;passage.State.Y=788;passage.State.Facing=1;passage.State.StoryFlags.Remove("quest:30");
        for(var i=0;i<12&&passage.State.Story?.Bobo is null;i++)Step(passage,x=>{x.State.EncounterDelay=59;x.Move(0,-1);});
        Check(passage.State.PendingFieldScript is null&&passage.State.Story?.Bobo?.Phase==PcNamekBoboPhase.Battle&&passage.State.Battle?.Encounter==108,"Ordinary approached western guard starts actual encounter108");
        File.WriteAllText(PcCapturePaths.State(content,output,"western-guard-battle"),passage.Save());
        foreach(var direction in new[]{"in","out"})for(var frame=0;frame<15;frame++)for(var pose=0;pose<2;pose++)
        {Check(content.Pixels($"story/namek/fairy/{direction}/{frame}/{pose}").SequenceEqual(PcNamekFairyReference.Fade(rom,direction=="out",frame,pose)),"Bundled fairy pixels match actual pure source actor fade");images++;}
        var render=Fixture(false,true);Begin(render);var withFairy=PcFieldRenderer.Render(render);var bare=PcSession.Restore(content,render.Save());bare.State.Story=null;bare.State.Dialogue=null;Check(!withFairy.SequenceEqual(PcFieldRenderer.Render(bare)),"Source fairy pixels actually appear above field layers");File.WriteAllBytes(Path.Combine(output,"fairy11048-greeting.rgba"),PcFieldRenderer.Render(render));File.WriteAllText(PcCapturePaths.State(content,output,"fairy-greeting"),render.Save());
        return [$"Independent Namek fairies:{heals} full source healing records,{reloads} source field-reload records,{images} pure-source fade/pose images and{futures} canonical saved futures pass. First/repeat healing,unsolved/solved gate,exact anchor/status/defeated storage/item usability and one-time save effects are connected.","Constructed component fixtures are not earned campaign acceptance. Recovery color math,full field transition/audio/input cadence,Nail/Guru and subsequent game remain unfinished."];
    }
}
