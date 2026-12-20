using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcHealerServiceChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var source=new OriginalEffectData(rom);var checks=0;var futures=0;var venues=0;var ticks=0;var samples=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession g,Action<PcSession> action)
        {
            var save=g.Save();var copy=PcSession.Restore(content,save);Check(save==copy.Save(),"Healer canonical saved boundary");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Healer exact saved continuation");_=PcSession.Restore(content,g.Save());futures++;
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);
            try{_=PcSession.Restore(content,Json(state));}catch(InvalidDataException){checks++;return;}
            throw new InvalidOperationException("Malformed healer continuation accepted");
        }
        foreach(var door in new[]{1,6,21})
        {
            // Declared service fixture: enter the real room and use its actual
            // decoded NPC/dialogue. No campaign route or player resources used.
            var g=PcSession.New(content,skipOpening:true);var room=content.Data.Rooms.Single(r=>r.Door==door);
            g.State.TestAssisted=true;g.State.Map=room.ExteriorMap;if(door==21)g.State.Party.RemoveRange(1,g.State.Party.Count-1);
            g.EnterRoom(door);var npc=room.Npcs.First(n=>content.Data.Npcs.Single(d=>d.Id==n.Id).Rules.Any(rule=>rule.Kind=="message"&&
                content.Data.Messages.Any(m=>m.Id==rule.Value&&m.Operations.Any(op=>op.Kind=="event"&&op.Value==13))));
            g.State.X=npc.X;g.State.Y=npc.Y+8;g.State.Facing=1;
            var ready=g.State.Party[0];ready.Hp=1;ready.Ki=0;ready.Status=0x85;ready.StatusGate=7;
            if(g.State.Party.Count>1){g.State.Party[1].Hp=0;g.State.Party[1].Ki=0;}
            var captured=PcFighter.Create(content.Data,28);captured.BodyFlags=0x40;captured.Hp=1;captured.Ki=0;g.State.Party.Add(captured);
            var memory=new EffectVmMemory(new byte[0x20000]);
            for(var i=0;i<g.State.Party.Count;i++)
            {
                var p=g.State.Party[i];var at=0xB00+i*32;memory.WriteByte(at,p.ToRecord(content.Data).SlotFlags);
                memory.WriteWord(at+3,p.Hp);memory.WriteWord(at+5,p.Ki);memory.WriteWord(at+10,p.MaxHp);memory.WriteWord(at+12,p.MaxKi);
            }
            var stored=Json(g.State.StoredParty);var inventory=Json(g.State.Inventory);var hand=Json(g.State.Hand);var rng=(g.State.AttackRandom,g.State.DefenseRandom);var zeni=g.State.Zeni;
            var flags=Json(g.State.StoryFlags.Order());var position=(g.State.Map,g.State.RoomDoor,g.State.X,g.State.Y,g.State.Facing);
            Step(g,s=>s.Talk());
            for(var i=0;!g.HealerServiceActive&&g.State.Dialogue is not null&&i<32;i++)
            {if(g.State.Dialogue.Choice is not null)Step(g,s=>s.ChooseDialogue(0));else Step(g,s=>s.AdvanceDialogue());}
            Check(g.HealerServiceActive,"Real healer conversation starts native fade service");venues++;
            PcHealerServiceReference.Begin(memory);
            var party=Json(g.State.Party);
            for(var i=0;i<g.State.Party.Count;i++)
            {var p=g.State.Party[i];Check(p.Hp==memory.ReadWord(0xB03+i*32)&&p.Ki==memory.ReadWord(0xB05+i*32),"Healer source C0-only HP/Ki restoration");}
            Check(captured.Hp==1&&captured.Ki==0&&ready.Status==0x85&&ready.StatusGate==7,"Captured40 record and unrelated status stay unchanged");
            Reject(g,s=>s.Dialogue!.Healer!.Timer=33);Reject(g,s=>s.Dialogue!.WaitTicks=0);Reject(g,s=>s.Dialogue!.Operation=0);
            var legacy=JsonSerializer.Deserialize<PcSave>(g.Save())!;legacy.Dialogue!.Healer=null;legacy.Dialogue.WaitTicks=64;
            var legacyJson=Json(legacy);var old=PcSession.Restore(content,legacyJson);Check(old.Save()==legacyJson&&!old.HealerServiceActive,"Old64-tick wait keeps its canonical state without invented fade history");
            for(var i=0;i<64;i++)old.TickDialogue();Check(!old.HealerServiceActive&&old.State.Dialogue is not{WaitTicks:>0},"Old saved wait still resumes normally");
            var duration=0;var brightness=new HashSet<int>();
            while(g.HealerServiceActive)
            {
                Check(duration<140,"Healer finite service completes");Check(g.CurrentDialoguePage is null,"Following healer text stays hidden until service completes");
                var expectedStage=g.State.Dialogue!.Healer!.Phase switch{PcHealerServicePhase.FadeOut=>1,PcHealerServicePhase.Wait=>2,PcHealerServicePhase.FadeIn=>3,_=>4};
                Check(memory.ReadByte(0x72F)==expectedStage&&g.HealerServiceBrightness==(memory.ReadByte(0x29)&15),"Healer phase and brightness match pure source callback ordering");
                Check(g.HealerServiceMosaic==15-(memory.ReadByte(0x718)&15),"Healer BG mosaic follows source brightness register");
                brightness.Add(g.HealerServiceBrightness);
                if(duration==8)
                {
                    var image=PcFieldRenderer.Render(g);var plain=PcSession.Restore(content,g.Save());plain.State.Dialogue!.Healer=null;
                    var normal=PcFieldRenderer.Render(plain);var size=16-(memory.ReadByte(0x718)&15);var light=memory.ReadByte(0x29)&15;
                    // Sample the upper middle wall, away from retained party
                    // portraits at x16/208. OBJ portraits do not receive BG mosaic.
                    for(var y=0;y<16;y++)for(var x=80;x<104;x++)for(var c=0;c<4;c++)
                    {var value=normal[((y-y%size)*256+x-x%size)*4+c];Check(image[(y*256+x)*4+c]==(c==3?value:value*light/15),"Actual healer BG mosaic and brightness follow source ports");}
                    samples++;
                }
                if(g.HealerServiceBrightness==0)
                {
                    var image=PcFieldRenderer.Render(g);Check(image.Where((_,i)=>(i&3)!=3).All(v=>v==0),"Actual healer viewport reaches black during recovery");samples++;
                }
                Step(g,s=>s.TickDialogue());PcHealerServiceReference.Tick(source,memory);duration++;ticks++;
                Check(Json(g.State.Party)==party&&Json(g.State.StoredParty)==stored,"Healing occurs once; active and stored records stay exact during service");
                Check(Json(g.State.Inventory)==inventory&&Json(g.State.Hand)==hand&&rng==(g.State.AttackRandom,g.State.DefenseRandom)&&g.State.Zeni==zeni,"Healer fades spend no cards, money or RNG");
                Check(flags==Json(g.State.StoryFlags.Order())&&position==(g.State.Map,g.State.RoomDoor,g.State.X,g.State.Y,g.State.Facing),"Healer preserves quest flags and room position");
            }
            Check(duration==131&&brightness.Count==16&&memory.ReadByte(0x72E)==0,"Source33/64/33 fades and separate final resume complete");
            Check(g.HealerServiceBrightness==15&&g.HealerServiceMosaic==0,"Healer restores full brightness and removes mosaic");
            for(var i=0;g.State.Dialogue is not null&&i<32;i++)Step(g,s=>s.AdvanceDialogue());
            Check(g.State.Dialogue is null,"Real healer farewell finishes");Step(g,s=>s.ExitRoom());Check(g.State.Map==room.ExteriorMap&&g.State.RoomDoor is null,"Healer returns through the existing room exit");
        }
        return [$"Ordinary healer:{checks} checks,{venues} real venue dialogues,{futures} saved continuations,{ticks} source-compared ticks,{samples} black viewport samples pass. C0-only restoration, captured40/KO exclusion,33/64/33 fades/BG mosaic, final resume, old64-tick saves and room returns are covered.",
            "Assisted headless service fixtures; no earned route, player save, hardware, audio device or training session claim."];
    }
}
