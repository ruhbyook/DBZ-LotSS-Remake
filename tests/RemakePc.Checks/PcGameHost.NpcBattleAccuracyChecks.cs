using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyCaveSaveRepair(PcContent content,string fixtures,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh cave-save recovery evidence.");Directory.CreateDirectory(output);
        var cases=new List<object>();var checks=0;var frames=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        string Domain(PcSave s)=>JsonSerializer.Serialize(new{s.Party,Enemies=s.Battle!.Enemies,s.Inventory,s.Hand,s.AttackRandom,s.DefenseRandom,s.Zeni});
        var labels=new[]{"guard","nail","raditz","warriors","final-frieza"}.Where(label=>File.Exists(Path.Combine(fixtures,label+"-active.json"))).ToArray();
        Check(labels.Length>0,"At least one authentic older scripted battle is supplied.");
        foreach(var label in labels)
        {
            var raw=File.ReadAllText(Path.Combine(fixtures,label+"-active.json"));var old=JsonSerializer.Deserialize<PcSave>(raw)!;
            var previous=label is "guard" or "nail"?3:label is "raditz" or "final-frieza"?0:4;
            Check(old.Battle!.Presentation is not null&&old.Battle.NativeSkills!.Values.All(r=>r.Environment.ArenaIndex==previous),"Actual predecessor saved the planning argument in an active combat request.");
            var g=PcSession.Restore(content,raw);var battle=g.State.Battle!;var expected=g.CombatBackgroundIndex(content.Data.Map(g.State.Map).TerrainAt(g.State.X,g.State.Y));var retain=label=="nail"||expected==previous;
            Check(battle.NativeSkills!.Values.All(r=>r.Environment.ArenaIndex==(retain?previous:expected)),"Scripted combat repairs and equivalent Nail capture retention.");
            Check(Domain(g.State)==Domain(old),"Repair preserves already-resolved damage, stocks and both random seeds.");
            Check(retain?battle.Presentation is not null&&battle.EventCursor==old.Battle.EventCursor:battle.Presentation is null&&battle.EventCursor<=old.Battle.EventCursor,"Only wrong combat graphics restart their visual header; equivalent Nail playback stays active.");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Repaired save is stable on subsequent loads.");
            using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,label+" profile"));host.title=false;host.session=g;
            host.Save();Check(host.playerSaves.Read(content,out var fallback).Save()==g.Save()&&!fallback,"Managed save retains repaired visual state.");
            var count=0;
            while(battle.EventCursor<battle.Events.Count)
            {
                Check(++count<18000,"Recovered old cave movie completes.");
                if(!g.BattlePresentationActive)g.BeginBattlePresentation();
                if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();
                else if(g.BattlePresentationActive){g.TickBattlePresentation();frames++;}else g.AdvanceEvent();
            }
            Check(g.State.Phase==PcPhase.Battle&&Domain(g.State)==Domain(old),"Recovered old round returns to planning without resolving combat twice.");
            File.WriteAllText(Path.Combine(output,label+"-recovered.json"),g.Save());cases.Add(new{label,CombatArena=expected,Frames=count});
        }
        return new{Passed=true,Checks=checks,AnimationFrames=frames,Cases=cases,AssistedPredecessors=true,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false};
    }

    internal static object VerifyNpcBattleAccuracy(PcContent content,string reference,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh NPC/battle evidence.");Directory.CreateDirectory(output);
        var checks=0;var futures=0;var saves=0;var branches=0;var frames=0;var pages=0;var pictures=0;
        var rom=File.ReadAllBytes(reference);var offset=rom.Length%0x8000;
        byte R(int address)=>rom[offset+((address>>16)&127)*0x8000+(address&32767)];
        int W(int a)=>R(a)|(R(a+1)<<8);
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        void Pin(int a,string hex)=>Check(Convert.FromHexString(hex).Select((v,i)=>v==R(a+i)).All(v=>v),"IDA source pin "+a.ToString("X6"));
        Pin(0x039D32,"A9052221F0039011AD72012902F00AAD720109208D72018008AD720129DF8D7201");
        Pin(0x03F021,"8500A00000B9000BC9C09007B91C0BC500F00A22F18A00C0200190E96B186B");
        Pin(0x0598C8,"9CFF14A900EBADE701A20A008902D037E8ADD6013031ADE7011012A20D00ADA001C923B022AABF32951DAA");
        Pin(0x06EAFC,"AD4B168008ADA001AABF4BE402");
        using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,"isolated profile"));host.title=false;
        void Step(Action<PcSession> action)
        {
            var g=host.session;var copy=PcSession.Restore(content,g.Save());action(g);action(copy);
            Check(copy.Save()==g.Save(),"Exact saved NPC/battle continuation.");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Canonical NPC/battle state.");futures++;
        }
        void Managed(){var state=host.session.Save();host.Save();Check(host.playerSaves.Read(content,out var fallback).Save()==state&&!fallback,"Actual managed save retains owner.");saves++;}
        PcSession Room(int door,int npc)
        {
            var g=host.session=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            var room=content.Data.Rooms.Single(r=>r.Door==door);g.State.Map=room.Map;g.State.RoomDoor=door;g.State.WorldPlayerGroup=1;
            g.State.OolongRoomOpen=door==15;g.State.StoryFlags.Clear();g.State.Party=[PcFighter.Create(content.Data,9,1,12)];g.State.Inventory=[];
            var actor=g.VisibleNpcs.Single(n=>n.Id==npc);g.State.X=actor.X;g.State.Y=actor.Y+actor.HalfHeight+7;g.State.Facing=1;
            return g;
        }
        int OriginalMessage(int npc,HashSet<int> flags)
        {
            var at=0x030000|W(0x039DF1+npc*2);
            for(var guard=0;guard<128;guard++)
            {
                var code=R(at);
                if(code>=128)at=flags.Contains(code&31)?0x030000|W(at+1):at+3;
                else if((code&64)!=0){flags.Add(code&31);at++;}
                else return W(at+1);
            }
            throw new InvalidDataException("Source NPC branch cycle.");
        }
        void Drain()
        {
            for(var guard=0;host.session.State.Dialogue is not null;guard++)
            {
                Check(guard<40&&host.session.State.Dialogue.UnportedEvent is null,"Ordinary NPC dialogue terminates through owned events.");
                if(host.session.State.Dialogue.Choice is not null)throw new InvalidDataException("Unexpected choice in direct NPC fixture.");
                Step(g=>g.AdvanceDialogue());pages++;
            }
        }
        var npcCases=new List<object>();
        foreach(var kind in new[]{"missing","active","dead","unavailable","body-absent","roster-five","curve-five-other-roster"})
        foreach(var flag17 in new[]{false,true})foreach(var flag11 in new[]{false,true})foreach(var stale21 in new[]{false,true})
        {
            var g=Room(14,20);
            if(kind!="missing")
            {
                var fighter=PcFighter.Create(content.Data,12,5,12);
                switch(kind){case "dead":fighter.Hp=0;break;case "unavailable":fighter.Unavailable=true;break;case "body-absent":fighter.BodyFlags=0x80;break;
                    case "roster-five":fighter=PcFighter.Create(content.Data,10,3,12);fighter.RosterIdentity=5;break;
                    case "curve-five-other-roster":fighter.RosterIdentity=3;break;}
                g.State.Party.Add(fighter);
            }
            if(flag17)g.State.StoryFlags.Add("quest:17");if(flag11)g.State.StoryFlags.Add("quest:11");if(stale21)g.State.StoryFlags.Add("quest:21");
            // Execute the literal03:F021 predicate over physical records.
            var found=g.State.Party.Select(p=>p.ToRecord(content.Data)).Any(r=>r.SlotFlags>=192&&r.OriginalRosterIndex==5);
            var flags=new HashSet<int>();if(flag17)flags.Add(17);if(flag11)flags.Add(11);if(!found&&flag17)flags.Add(21);
            var expected=OriginalMessage(20,flags);Step(x=>x.Talk());
            Check(g.State.Dialogue?.Script==expected&&g.QuestFlag(21)==flags.Contains(21)&&g.QuestFlag(11)==flags.Contains(11),"Puar public contact matches original active-roster branch: "+kind);
            var before=g.State.Inventory.Count;Drain();Check(g.State.Inventory.Count-before==(expected==36?1:0),"Puar grants one gift only on source first greeting.");
            if(expected==36){Step(x=>x.Talk());Check(g.State.Dialogue?.Script==177,"Puar repeat omits the gift.");Drain();Check(g.State.Inventory.Count==before+1,"Puar repeat cannot duplicate reward.");}
            if(flag17&&!flag11&&!stale21)Managed();
            npcCases.Add(new{Kind=kind,Flag17=flag17,Flag11=flag11,Stale21=stale21,Message=expected});branches++;
        }
        foreach(var mask in Enumerable.Range(0,16))foreach(var food in new[]{0,1,2})
        {
            var g=Room(15,21);foreach(var f in Enumerable.Range(0,4))if((mask&(1<<f))!=0)g.State.StoryFlags.Add("quest:"+(12+f));
            g.State.Inventory=Enumerable.Range(0,food).Select(_=>new PcInventoryItem(9,content.Data.Items.Single(i=>i.Id==9).Attributes)).ToList();
            var flags=Enumerable.Range(12,4).Where(g.QuestFlag).ToHashSet();if(food>0)flags.Add(13);
            var expected=OriginalMessage(21,flags);Step(x=>x.Talk());Check(g.State.Dialogue?.Script==expected,"Oolong branch mask="+mask+" food="+food+" expected="+expected+" actual="+g.State.Dialogue?.Script+" story="+g.State.Story?.Stage);
            Check(Enumerable.Range(12,4).All(f=>g.QuestFlag(f)==flags.Contains(f)),"Oolong sets the exact source flags.");Drain();
            Check(g.State.Inventory.Count(i=>i.Id==9)==food-(expected==39&&food>0?1:0)&&g.State.Inventory.Count(i=>i.Id==32)==(expected==39?1:0),"Oolong consumes only the first food and grants one N.Frog.");
            if(expected==37&&food>0&&(mask&8)!=0){Step(x=>x.Talk());Check(g.State.Dialogue?.Script==39,"Original first request and gift remain two separate interactions.");Drain();}
            branches++;
        }
        foreach(var hp in new[]{0,1,13,14,15})foreach(var stale in new[]{false,true})
        {
            var g=host.session=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=3;g.State.WorldPlayerGroup=1;
            g.State.Party=[PcFighter.Create(content.Data,9,1,2)];g.State.StoredParty=[PcFighter.Create(content.Data,1,2,2)];g.State.Party[0].Hp=hp;
            if(stale)g.State.StoryFlags.Add("quest:2");else g.State.StoryFlags.Remove("quest:2");
            var npc=g.VisibleNpcs.Single(n=>n.Id==56);g.State.X=npc.X;g.State.Y=npc.Y+npc.HalfHeight+7;g.State.Facing=1;
            Step(x=>x.Talk());Check(g.State.Dialogue?.Script==(hp<14?299:169)&&g.QuestFlag(2)==(hp<14),"Training NPC reads physical slot0HP at original14 boundary.");Drain();branches++;
        }
        File.WriteAllText(Path.Combine(output,"npc-branches.json"),JsonSerializer.Serialize(npcCases));
        PcSession Cave(bool nail)
        {
            var g=host.session=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Flying=false;
            if(nail)
            {g.State.Map=34;g.State.X=128;g.State.Y=199;g.State.WorldPlayerGroup=1;g.State.Party=[PcFighter.Create(content.Data,9,1,25)];host.TickFieldMovementFromInput(0,0,false,false);}
            else
            {g.State.Map=2;g.State.X=640;g.State.Y=324;g.State.Facing=1;g.State.StoryFlags.Remove("quest:10");g.Talk();}
            Drain();return g;
        }
        var battleCases=new List<object>();
        foreach(var nail in new[]{false,true})
        {
            var g=Cave(nail);var battle=g.State.Battle!;var map=g.State.Map;var flags=R(0x02E41B+map);
            Check(battle.Encounter==(nail?109:14)&&flags>=128,"Public source cave encounter retains map graphics flags.");
            // Literal05:98C8 high-map branch, distinct from06:EAD4 argument3.
            var expected=R(0x1D9532+map);Check(g.CombatBackgroundIndex(0)==expected&&expected==(nail?18:13),"Original map-derived cave combat backdrop.");
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=300;}
            foreach(var e in battle.Enemies){e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=1000;e.Bp=300;}
            g.State.Hand[0]=new(4,8,0);g.CommitRound([new(0,0,0,0)]);battle=g.State.Battle!;
            File.WriteAllText(Path.Combine(output,nail?"nail-resolved.json":"guard-resolved.json"),g.Save());
            Check(battle.NativeSkills is {Count:>0}&&battle.NativeSkills.Values.All(r=>r.Environment.ArenaIndex==expected),"Actual round captures source combat arena for every native attack. Requests="+battle.NativeSkills?.Count+" Events="+JsonSerializer.Serialize(battle.Events));Managed();
            var domain=JsonSerializer.Serialize(new{g.State.Party,battle.Enemies,g.State.Inventory,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni});
            // Model an older admitted visual request, then exercise its real restore repair.
            var old=JsonSerializer.Deserialize<PcSave>(g.Save())!;
            foreach(var key in old.Battle!.NativeSkills!.Keys.ToArray())
            {var r=old.Battle.NativeSkills[key];old.Battle.NativeSkills[key]=r with{Environment=r.Environment with{ArenaIndex=3}};}
            var repaired=PcSession.Restore(content,JsonSerializer.Serialize(old));
            Check(repaired.State.Battle!.NativeSkills!.Values.All(r=>r.Environment.ArenaIndex==(nail?3:expected)),"Wrong Earth capture repairs; equivalent Nail capture remains valid.");
            Check(JsonSerializer.Serialize(new{repaired.State.Party,Enemies=repaired.State.Battle.Enemies,repaired.State.Inventory,repaired.State.Hand,repaired.State.AttackRandom,repaired.State.DefenseRandom,repaired.State.Zeni})==domain,"Visual repair leaves every resolved combat/resource/random result intact.");
            var selection=new PcBattleUiSelection(PcBattleUiMode.Commands,0,0,0,0,0,[]);
            var count=0;var sampled=false;var touched=new HashSet<int>();
            while(battle.EventCursor<battle.Events.Count)
            {
                Check(++count<18000,"Changed cave round has finite full playback.");
                if(!g.BattlePresentationActive)g.BeginBattlePresentation();
                if(battle.Presentation is{} p&&!touched.Contains(battle.EventCursor)&&p.Frame>=3)
                {
                    var save=g.Save();var copy=PcSession.Restore(content,save);
                    Check(copy.Save()==save,"Active corrected cave animation saves canonically.");
                    var image=PcBattleUiRenderer.Render(g,selection);Check(image.SequenceEqual(PcBattleUiRenderer.Render(copy,selection)),"Active cave frame resumes pixel-identically.");
                    File.WriteAllBytes(Path.Combine(output,(nail?"nail":"guard")+"-event"+battle.EventCursor+".rgba"),image);pictures++;touched.Add(battle.EventCursor);sampled=true;
                    copy.TickBattlePresentation();g.TickBattlePresentation();Check(copy.Save()==g.Save(),"Active cave animation resumes exact next frame.");futures++;
                }
                else if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();
                else if(g.BattlePresentationActive){g.TickBattlePresentation();frames++;}
                else g.AdvanceEvent();
            }
            Check(sampled&&g.State.Phase==PcPhase.Battle,"Complete corrected native round returns to planning.");Managed();
            battleCases.Add(new{Map=map,Encounter=battle.Encounter,Planning=3,Combat=expected,Frames=count});
        }
        File.WriteAllText(Path.Combine(output,"battle-cases.json"),JsonSerializer.Serialize(battleCases));
        return new{Passed=true,Checks=checks,NpcBranchRows=branches,ExactSavedFutures=futures,ManagedSaves=saves,DialoguePages=pages,AnimationFrames=frames,Pictures=pictures,AssistedFixtures=true,SourceCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,FullFilmParity=false,ReferenceSha256=Convert.ToHexString(SHA256.HashData(rom))};
    }
}
