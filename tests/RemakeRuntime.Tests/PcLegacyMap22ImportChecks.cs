using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcLegacyMap22ImportChecks
{
    internal static object Run(PcContent content,string legacyPath)
    {
        var checks=0;var futures=0;var refusals=0;var moves=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        var sourceBytes=File.ReadAllBytes(legacyPath);var originalHash=Convert.ToHexString(SHA256.HashData(sourceBytes)).ToLowerInvariant();
        Check(originalHash=="232df975e9650e402782ccb546abb7943da34ba8fda319735e5fd4c4f9c0277e","Use the qualified read-only6473 neutral field checkpoint");
        var text=Encoding.UTF8.GetString(sourceBytes);var root=JsonNode.Parse(text)!;
        var memory=Convert.FromBase64String(root["game"]!["cartridge"]!["hardware"]!["memory"]!.GetValue<string>());
        int B(int at)=>memory[at];int W(int at)=>B(at)|(B(at+1)<<8);int L(int at)=>W(at)|(B(at+2)<<16);
        void Step(PcSession g,Action<PcSession> action)
        {
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical imported map22 save");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved native map22 continuation");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Imported continuation restores through its ordinary native owner");futures++;
        }
        void Refuse(Action<byte[]> alter)
        {
            var copy=JsonNode.Parse(text)!;var bytes=(byte[])memory.Clone();alter(bytes);
            copy["game"]!["cartridge"]!["hardware"]!["memory"]=Convert.ToBase64String(bytes);
            try{PcSession.LoadSave(content,copy.ToJsonString());}catch(InvalidDataException){refusals++;return;}
            throw new InvalidOperationException("Unqualified later or active legacy Namek save accepted");
        }
        var g=PcSession.LoadSave(content,text);var state=g.State;
        Check(state.Map==22&&state.X==890&&state.Y==562&&state.Flying&&state.Facing==B(0xD59)&&state.WorldPlayerGroup==1,"Neutral late-Namek field retains its actual position, facing and Gohan field group");
        Check(state.Phase==PcPhase.Field&&state.RoomDoor is null&&state.Story is null&&state.PendingFieldScript is null&&state.FirstFriezaField is null&&state.NamekField is null&&state.ChaseField is null&&state.LateFriezaField is null,"Import invents no chapter, NPC-removal, battle or chase owner");
        Check(state.Party.Count==3&&state.StoredParty.Count==13&&state.Party.Select(p=>p.Curve).SequenceEqual(new int?[]{1,7,11}),"Actual Gohan,Vegeta,Dende and all thirteen retained roster records survive import");
        void Fighter(PcFighter p,int at)
        {
            Check((p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience)==
                (B(at+1),(int?)B(at+28),B(at+2),W(at+3),W(at+5),(long)L(at+7),W(at+10),W(at+12),L(at+15)),"Source HP/Ki/BP/maxima/level/XP/identity are preserved without healing or growth");
            Check((p.BodyFlags,p.Unavailable,p.BattleRage,p.QueuedAction,p.ActionCursor,p.Attack,p.Defense,p.Style,p.BattleDefense,p.Status,p.BattleFavorite)==
                ((byte?)B(at),(B(at)&64)==0,(byte?)B(at+14),(byte)B(at+18),(byte)B(at+19),(byte)B(at+20),(byte)B(at+21),(byte)B(at+22),(byte?)B(at+23),(byte)B(at+25),(byte?)B(at+27)),"Source availability, physical Rage, action cursor, status and card/defense/favorite bytes are preserved");
        }
        for(var i=0;i<state.Party.Count;i++)Fighter(state.Party[i],0xB00+32*i);
        foreach(var p in state.StoredParty)Fighter(p,0x2800+32*p.Curve!.Value);
        Check(state.Inventory.Count==7&&state.Zeni==W(0x1B4)&&state.Inventory.Select((p,i)=>p.Id==B(0x100+2*i)&&p.Attributes==B(0x101+2*i)).All(x=>x),"Every stock entry, its exact attributes and actual money survive");
        Check(state.Inventory[6].Id==15&&state.Inventory[6].Porunga is null&&B(0x2BAD)==150&&B(0x2BAC)==0,"The actually held fresh Porunga remains150 charge with no wish used");
        Check(state.Hand.Select((p,i)=>(p.Attack,p.Defense,p.Style)==((byte)B(0x143+i*6),(byte)B(0x144+i*6),(byte)B(0x145+i*6))).All(x=>x),"All five actual hand cards retain exact attack, defense and style");
        for(var flag=0;flag<256;flag++)Check(g.QuestFlag(flag)==((B(0x170+flag/8)&(1<<(flag%8)))!=0),"Every actual quest flag is retained");
        Check(state.AttackRandom==W(0x2F)&&state.DefenseRandom==W(0x31)&&state.Ticks==W(0x4F)&&g.FrameCounter==W(0x51),"Both RNG streams and both independently saved clocks are preserved");
        Check(state.EncounterDelay==49&&state.EncounterDelay==B(0xAA)&&state.EncounterRate==B(0xD8A)&&state.Region==B(0xD8B)&&state.EncounterAvoidance==B(0x1BE),"Native encounter delay, rate, region and protection counters retain exact values");
        Check(state.TrainingAllowance is{Map:22,Remaining:12}&&state.TrainingAllowance.Remaining==B(0x1E4),"The finite map22 allowance remains12; importing does not refill it or assign the map9 pool");
        Check(state.FieldTravel is{} t&&(t.X,t.Y,t.BaseX,t.BaseY,t.PreviousMap,t.EntryMap)==(W(0x1C0),W(0x1C2),W(0x1C4),W(0x1C6),B(0x1E5),B(0x1F0)),"All six original travel checkpoints map to their named native fields");
        Check(state.RadarOrigin is{} r&&(r.X,r.Y)==(W(0x1DE),W(0x1E0)),"The retained Radar origin is preserved rather than reset");
        Check(state.LegacyImport is{SourceMap:22,SourceEncounters:{Count:3,Repeats:0}}&&state.LegacyImport.SourceSha256==originalHash,"Initial1B0/1B1 retain exact source provenance");
        Check(state.FieldEncounterCount==3,"Actual1B0 is also retained as semantic field encounter history before map24 transfer");
        var rawObjects=Enumerable.Range(0,32).Select(i=>0x1000+6*i).Where(at=>B(at)!=0).ToArray();
        var rawNpcs=Enumerable.Range(0,16).Select(i=>0x1180+7*i).Where(at=>B(at)!=0).ToArray();
        Check(rawObjects.Length==18&&rawObjects.Select(at=>(B(at+1),B(at)&31,W(at+2),W(at+4))).SequenceEqual(g.VisibleObjects.Select(o=>(o.Id,o.Type,o.X,o.Y))),"All18 ordinary visible map22 objects match exact bundled metadata");
        Check(rawNpcs.Length==2&&rawNpcs.Select(at=>(B(at+1),B(at)&63,W(at+2),W(at+4))).SequenceEqual(g.VisibleNpcs.Select(n=>(n.Id,n.Type,n.X,n.Y))),"Both actual NPC placements/types match the native flag-filtered field");
        var saved=g.Save();Check(!saved.Contains("\"memory\"",StringComparison.Ordinal)&&PcSession.LoadSave(content,saved).Save()==saved,"Result is a canonical ordinary PC save without machine memory");
        var resources=Json(new{state.Party,state.StoredParty,state.Inventory,state.Hand,state.Zeni,state.AttackRandom,state.DefenseRandom,state.StoryFlags,state.TrainingAllowance});
        Step(g,x=>x.Move(0,0));Check(resources==Json(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoryFlags,g.State.TrainingAllowance}),"Idle continuation grants no stats, cards, funds, flags, random draws or training");
        // Native controls continue only the short imported approach. They never
        // reopen an earlier chapter or change the input fixture's player data.
        g=PcSession.Restore(content,saved);
        Step(g,x=>Check(x.Move(1,0),"Imported public flight faces the open side of the cliff"));moves++;
        Check((g.State.X,g.State.Y)==(892,562),"One actual two-pixel flight step retains the nearby contact approach");
        Step(g,x=>Check(x.ToggleFlight(),"Actual native landing accepts its east-facing ground probe"));
        for(var i=0;g.State.Story is null;i++)
        {Check(i<3,"Native walking reaches the adjacent first-Frieza contact");Step(g,x=>{var moved=x.Move(0,-1);Check(moved||x.State.Story?.Frieza is not null,"Actual native walking reaches contact");});moves++;}
        Check(g.State.Battle is{Encounter:83,Round:1}&&g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.Battle&&g.State.FirstFriezaField is{Arrived:false,Fused:false},"Real contact builds the existing first-Frieza chapter from imported progress");
        Check(g.State.FirstFriezaField!.WaitingOrder.SequenceEqual(new[]{1,7,11})&&g.State.FirstFriezaField.ReviveOrder.SequenceEqual(new[]{3,4,5,6})&&g.QuestFlag(29)&&!g.QuestFlag(26)&&!g.QuestFlag(27),"Contact captures actual waiting/revival records and only its normal source quest changes");
        Check(g.State.Inventory.SequenceEqual(state.Inventory)&&g.State.StoredParty.Select(p=>(p.Curve,p.Hp,p.Ki,p.Bp,p.Level,p.Experience)).SequenceEqual(state.StoredParty.Select(p=>(p.Curve,p.Hp,p.Ki,p.Bp,p.Level,p.Experience)))&&g.State.Zeni==state.Zeni&&g.State.TrainingAllowance!.Remaining==12,"The short native approach/contact spends no stock, stored resources, money or training");
        Check(g.State.FieldEncounterCount==3&&g.State.ChaseField is null,"Imported count survives the actual first-Frieza contact in its semantic field owner");
        Check(g.DendeRecoveryCasters.SequenceEqual(new[]{2})&&g.PlanningPlayers.Contains(0)&&g.AvailableSkills(0,0).Contains(0),"Imported actual Dende and Gohan expose their normal native battle commands");
        Step(g,x=>x.CommitRound([new(0,0,0,0)]));
        while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());
        Check(g.State.Story?.Frieza is not null&&(g.State.Phase is PcPhase.Field or PcPhase.Battle or PcPhase.Defeat),"An actual unedited imported Gohan order continues through the native battle/story owner without an imposed outcome");
        // Keep later chapters and active-machine snapshots outside this scope.
        foreach(var at in new[]{0x24,0x716,0x71B,0x1A1,0x1D9,0x1DA,0x1648})Refuse(m=>m[at]=128);
        Refuse(m=>m[0x173]|=32);Refuse(m=>m[0x183]|=1);Refuse(m=>m[0x1A0]=24);Refuse(m=>m[0x1D8]=0x36);
        Refuse(m=>m[0x1002]++);Refuse(m=>m[0x1000]|=64);Refuse(m=>m[0x1180]=0);Refuse(m=>m[0x1180]|=64);Refuse(m=>m[0x1186]=1);Refuse(m=>m[0x1182]++);Refuse(m=>m[0x2840]=0);
        Refuse(m=>m[0x1B1]=1);Refuse(m=>m[0x1E4]=13);Refuse(m=>m[0x1F0]=255);Refuse(m=>m[0x1D3]=0x16);
        Check(SHA256.HashData(File.ReadAllBytes(legacyPath)).SequenceEqual(SHA256.HashData(sourceBytes)),"The actual historical user input remains byte-for-byte unchanged");
        return new{Passed=true,Checks=checks,ExactSavedFutures=futures,NativeApproachMoves=moves,UnqualifiedRefusals=refusals,ReadOnlySourceSha256=originalHash,
            ImportedFieldMap=22,FirstFriezaContact=true,OriginalStatsUnedited=true,SemanticFieldCounterPreserved=true,RomRead=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,EarnedCampaignClaim=false,FullCampaignComplete=false};
    }
}
