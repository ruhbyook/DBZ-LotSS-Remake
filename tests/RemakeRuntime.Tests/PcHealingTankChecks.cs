using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcHealingTankChecks
{
    internal static object Baseline(PcContent content,byte[] rom,string fixture)
    {
        var g=PcSession.Restore(content,File.ReadAllText(fixture));g.State.TestAssisted=true;g.State.Map=9;g.EnterRoom(24);
        for(var i=0;i<21;i++)g.Move(0,-1);
        var x=g.State.X;var y=g.State.Y;
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A1,128);m.WriteByte(0xD59,1);
        var original=new OriginalFieldTerrain(new OriginalEffectData(rom),null!,m).Evaluate(content.Data.Map(55).TerrainAt(x+4,y-4),(ushort)(x+4),(ushort)(y-4));
        g.Move(0,-1);
        return new{Passed=g.State.Dialogue?.Script==212,Baseline=true,Room=g.State.RoomDoor,BeforeX=x,BeforeY=y,OriginalBlocked=original.Blocked,OriginalScript=original.Script,NativeY=g.State.Y,NativeStory=g.State.Story?.Stage,NativeMessage=g.State.Dialogue?.Script,AssistedApproach=true};
    }
    internal static object Run(PcContent content,byte[] rom,string fixture)
    {
        var checks=0;var futures=0;var declined=0;var treated=0;var guards=0;var rendered=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        var original=File.ReadAllText(fixture);var hash=System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(fixture));
        PcSession Room(int door)
        {
            var g=PcSession.Restore(content,original);g.State.TestAssisted=true;g.State.Map=content.Data.Rooms.Single(r=>r.Door==door).ExteriorMap;
            g.State.NamekField=null;g.State.CaveProgress=null;g.State.CaveBoulder=null;g.EnterRoom(door);
            g.State.Party[0].Hp=5;g.State.Party[0].Ki=0;g.State.Party[0].Status=7;
            g.State.Party[1].Hp=0;g.State.Party[1].Unavailable=true;
            g.State.Party[2].BodyFlags=128;g.State.Party[2].Hp=3;g.State.Party[2].Ki=0;
            g.State.Party[3].Hp=11;g.State.Party[3].Ki=0;
            return PcSession.Restore(content,g.Save());
        }
        void Step(PcSession g,Action<PcSession> action,bool raster=false)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Tank canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Tank exact saved action");var after=g.Save();Check(PcSession.Restore(content,after).Save()==after,"Tank restored state is canonical");if(raster){Check(PcFieldRenderer.Render(g).AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)),"Tank saved field raster");rendered++;}futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed tank save accepted");}
        string Other(PcSession g)=>JsonSerializer.Serialize(new{Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Bp,p.MaxHp,p.MaxKi,p.Experience,p.Status,p.ActionCursor,p.StatusGate,p.BodyFlags,p.Unavailable}),g.State.StoredParty,g.State.Inventory,g.State.Zeni,g.State.Hand,g.State.StoryFlags,g.State.AttackRandom,g.State.DefenseRandom,g.State.TrainingAllowance});
        void Approach(PcSession g)
        {
            for(var i=0;i<21;i++)g.Move(0,-1);
            Check(g.State.Y==147&&g.State.Story is null,"Ordinary room approach reaches original147 position");
            Step(g,x=>x.Move(0,-1));
            Check(g.State.Y==147&&g.State.Story?.Stage==PcStoryStage.NamekHealingTank&&g.State.Dialogue?.Script==212,"Original terrain blocks movement and offers regeneration");
            Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue?.Choice==27,"Original event1B exposes Yes/No choice");
        }
        foreach(var room in content.Data.Rooms.Where(r=>r.Map==55))
        {
            var g=Room(room.Door);var before=Other(g);var hp=g.State.Party.Select(p=>(p.Hp,p.Ki)).ToArray();Approach(g);
            Reject(g,s=>s.Story!.HealingTank!.Timer=1);Reject(g,s=>s.Dialogue!.Choice=4);
            Step(g,x=>x.ChooseDialogue(1));Check(g.State.Story is null&&g.State.Dialogue is null&&g.State.X==128&&g.State.Y==147&&g.State.Facing==0,"Decline releases field control at the original pose");
            Check(before==Other(g)&&g.State.Party.Select(p=>(p.Hp,p.Ki)).SequenceEqual(hp),"Decline does not heal,charge,consume or alter party state");declined++;
            if(room.Door is not(24 or 46 or 103 or 65 or 84 or 121 or 139))continue;
            Step(g,x=>x.Move(0,-1));Step(g,x=>x.AdvanceDialogue());var expected=DbzLotss.RemakeDataCompiler.PcHealingTankReference.Restore(content.Data,g.State.Party);
            Step(g,x=>x.ChooseDialogue(0));Check(g.State.Party[0].Hp==5,"Accepting treatment does not heal before its restore callback");
            var frames=0;var restored=false;var phases=new HashSet<PcHealingTankPhase>();
            while(g.HealingTankActive)
            {
                Check(++frames<=400,"Bounded native tank sequence finishes");var phase=g.State.Story!.HealingTank!.Phase;
                var first=phases.Add(phase);
                if(!restored)Check(g.State.Party[0].Hp==5,"HP remains unchanged until the actual restore boundary");
                Check(!g.Move(1,0)&&!g.ToggleFlight()&&!g.CanOpenCharacterTools,"Tank owns movement,flight and stat tools during treatment");
                if(first)Reject(g,s=>s.Story!.HealingTank!.Timer=999);
                Step(g,x=>x.TickStory(),first);
                if(g.State.Story?.HealingTank?.Phase==PcHealingTankPhase.RestoredWait&&!restored)
                {Check(g.State.Party.Select(p=>(p.Hp,p.Ki)).SequenceEqual(expected),"Native tank matches unchanged source C0 HP/Ki restore,including guests and absent slots");restored=true;}
                Check(before==Other(g),"Tank preserves BP,XP,status,stored roster,inventory,money,hand,flags,RNG and allowance");
            }
            Check(restored&&phases.Count==7&&g.State.RoomDoor==room.Door&&g.State.X==128&&g.State.Y==168&&g.State.Facing==0,"Completed treatment returns to original room control and exit pose");
            Check(g.State.Party[0].Hp==g.State.Party[0].MaxHp&&g.State.Party[0].Ki==g.State.Party[0].MaxKi&&g.State.Party[1].Hp==0&&g.State.Party[2].Hp==3,"Ready fighter healed;KO and absent-positive-HP actors stay unchanged");
            Step(g,x=>x.ExitRoom());Check(g.State.Map==room.ExteriorMap&&g.State.RoomDoor is null,"Tank room exits back to its actual Namek map");treated++;
        }
        // Search keeps the original separate spring service,not tank admission.
        var search=Room(24);search.State.Y=147;search.State.Facing=1;Step(search,x=>x.Search());Check(search.State.Dialogue?.Script==95&&search.State.Story is null,"Search retains original spring message at terrain40");
        var free=Room(24);free.State.X=32;free.State.Y=168;Step(free,x=>x.Move(0,-1));Check(!free.HealingTankActive,"Ordinary room floor does not start treatment");
        var src=new OriginalEffectData(rom);var script=Convert.FromHexString("05D4002705102006111B1B1B59");Check(src.ReadWord(0x06D109+27*2)==0xD6AA,"Original tank script root");for(var i=0;i<script.Length;i++)Check(src.ReadByte(0x06D6AA+i)==script[i],"Entire original tank script");
        Check(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(fixture)).AsSpan().SequenceEqual(hash),"Read-only late checkpoint remains unchanged");
        return new{Passed=true,Checks=checks,TankRoomsDeclined=declined,CompleteTreatments=treated,ExactSavedFutures=futures,MalformedStatesRejected=guards,RenderedSamples=rendered,AssistedFixtures=true,RuntimeRomAccessed=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,HumanKiSessionsUsed=0,FullCampaignComplete=false,FullTankChoreographyComplete=false};
    }

}
