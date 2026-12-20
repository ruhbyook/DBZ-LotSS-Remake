using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcCaveGameplayChecks
{
    // One exact earned failing round plus declared source/component controls.
    // No campaign continuation/retry. Public contact/round/movement owners
    // exercise both regressions against the same old/new Runtime binary API.
    internal static object Run(PcContent content,byte[] rom,string exact7941Checkpoint,string report)
    {
        var source=new OriginalEffectData(rom);var checks=0;var futures=0;var sourceCases=0;
        var victims=new List<object>();var warps=new List<object>();var nativePassed=true;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        void Pin(int address,string hex,string label)
        {var bytes=Convert.FromHexString(hex);Check(bytes.Select((b,i)=>source.ReadByte(address+i)==b).All(x=>x),label);}
        Check(Convert.ToHexString(SHA256.HashData(rom))=="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C","Pinned read-only source cartridge");
        Pin(0x05A15F,"01000100000500000303030303030003","14307 map0 and map2 select the same required-survivor handler");
        Check(source.ReadWord(0x05A181)==0xA1C7,"Selector1 dispatches A1C7");
        Pin(0x05A1C7,"ADA30EC905D007AD000E2940F007A9002046A2D005A9012046A26B","Literal Goku/Piccolo check and held-Raditz exception unchanged");
        Pin(0x06FA31,"A3FA","14308 map2 warp list pointer");
        Pin(0x06FAA3,"8004E80458037003003080021000200310030020FFFF","14308 exact south30/north20 records");
        Pin(0x06ED24,"2910F01CC220B94E07CDA401B0E4B94C0738EDA20118691000C92000B0D49093C220B94E07CDA401B0E490C6","14308 strict-south/closed-north branches and unsigned32-pixel X window");
        var south=content.Data.Map(2).Warps.Single(w=>w.Direction==0x30);
        var north=content.Data.Map(2).Warps.Single(w=>w.Direction==0x20);
        Check(south is{X:1152,Y:1256,DestinationMap:0,DestinationX:856,DestinationY:880}&&north is{X:640,Y:16,DestinationMap:0,DestinationX:800,DestinationY:784},"Converted cave records retain the qualified source words");

        PcSession Cave()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            g.State.Map=2;g.State.RoomDoor=null;g.State.X=1152;g.State.Y=1240;g.State.Flying=false;
            foreach(var p in g.State.Party){p.MaxHp=60000;p.Hp=60000;}
            return g;
        }
        void Step(PcSession g,Action<PcSession> action)
        {
            var before=g.Save();var copy=PcSession.Restore(content,before);
            Check(copy.Save()==before,"Cave component predecessor is canonical");action(g);action(copy);
            Check(copy.Save()==g.Save(),"Cave public action has an exact saved future");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Cave result is canonical");futures++;
        }
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.Hand,g.State.Inventory,g.State.StoredParty,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,Flags=g.State.StoryFlags.Order().ToArray()});

        // Reapply exactly action7942 to its unedited earned predecessor. This
        // is a regression of a preserved failed branch, not permission to
        // resume/retry the campaign or change the party/resources/strategy.
        var earnedBytes=File.ReadAllBytes(exact7941Checkpoint);
        var earnedHash=Convert.ToHexString(SHA256.HashData(earnedBytes));
        Check(earnedHash=="BD4CCA5F5608CB2A93F427C2C05BA37A4EC73AE73A9EB80947A8B60EAF19D20A","Exact14309 action7941 predecessor is required");
        var earned=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(earnedBytes));
        Check(!earned.State.TestAssisted&&earned.State.LegacyImport is null&&earned.State.CartridgeImport is null&&
            earned.State is{Map:2,RoomDoor:null,Phase:PcPhase.Battle,Story.Stage:PcStoryStage.CaveGuard,Battle:{Encounter:14,Round:7,EventCursor:2,Events.Count:2}},"Exact drained earned cave guard round7");
        Check(earned.State.Party is[{Id:0,Curve:0,Hp:2,Ki:4},{Id:1,Curve:2,Hp:16,Ki:12}],"Exact earned Goku/Piccolo resources before action7942");
        string EarnedEconomy()=>JsonSerializer.Serialize(new{earned.State.Inventory,earned.State.StoredParty,earned.State.Zeni,Flags=earned.State.StoryFlags.Order().ToArray(),Progress=earned.State.Party.Select(p=>new{p.Curve,p.Level,p.Experience,p.Ki}).ToArray()});
        var earnedEconomy=EarnedEconomy();
        var captures=report+".checkpoints";Directory.CreateDirectory(captures);
        void CaptureEarned(string label)
        {var path=Path.Combine(captures,label+".pcsave.json");if(File.Exists(path))throw new IOException("Choose fresh cave regression output.");File.WriteAllText(path,earned.Save());}
        CaptureEarned("earned7941-before");
        Step(earned,g=>{g.TickBattleClock();g.CommitRound([new(1,4,0,0)]);});
        CaptureEarned("earned7942-outcome");
        Check(earned.State.Party[1].Hp==0&&earned.State.Party[0].Hp>0,"Actual recorded action KOs Piccolo while Goku survives");
        var earnedPassed=earned.State.Phase==PcPhase.Defeat;
        nativePassed&=earnedPassed;
        var earnedWitness=new{Passed=earnedPassed,BeforeSha256=earnedHash,Action=7942,Orders=new[]{new PcOrder(1,4,0,0)},TickBattleClock=true,
            earned.State.Phase,PartyHp=earned.State.Party.Select(p=>p.Hp).ToArray(),Round=earned.State.Battle!.Round,Events=earned.State.Battle.Events.ToArray()};
        Check(EarnedEconomy()==earnedEconomy&&!earned.QuestFlag(10)&&earned.State.Battle!.RewardReceipt is null&&!earned.State.Battle.RewardsGranted,"Recorded KO grants no XP, Ki, inventory, stored record, quest or money reward");
        var presentationFrames=0;
        if(earnedPassed)
        {
            while(earned.BattlePresentationActive||earned.State.Battle!.EventCursor<earned.State.Battle.Events.Count)
            {
                Check(presentationFrames<20000,"Bounded actual cave defeat playback");
                if(earned.BattlePresentationActive)
                {
                    var count=Math.Min(16,earned.State.Battle.Presentation!.Frames-earned.State.Battle.Presentation.Frame);
                    Step(earned,g=>{for(var i=0;i<count;i++){if(g.State.Phase==PcPhase.Battle)g.TickBattleClock();g.TickBattlePresentation();}});presentationFrames+=count;
                }
                else Step(earned,g=>g.BeginBattlePresentation());
            }
            var lost=earned.Save();var refused=false;try{earned.CompleteVictory();}catch(InvalidOperationException){refused=true;}
            Check(refused&&earned.Save()==lost&&EarnedEconomy()==earnedEconomy,"Presented earned cave defeat stays lost and refuses rewards atomically");
            CaptureEarned("earned-defeat-presented");
        }
        Check(File.ReadAllBytes(exact7941Checkpoint).AsSpan().SequenceEqual(earnedBytes),"Exact earned predecessor remains byte-for-byte unchanged");

        // The existing pure roster owner consumes physical flags, not a test
        // expectation invented from the typed runtime. Coherent KO records
        // have HP0/flags80; living records have positive HP/flagsC0.
        foreach(var encounter in new[]{0,14,5})foreach(var mask in Enumerable.Range(0,4))
        {
            var g=Cave();g.BeginBattle(encounter);
            for(var i=0;i<2;i++)if((mask&(1<<i))!=0)g.State.Party[i].Hp=0;
            var rows=g.State.Party.Select(p=>p.ToRecord(content.Data)).ToArray();
            var foe=g.State.Battle!.Enemies[0].ToRecord(content.Data);
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,2);m.WriteByte(0xEA3,encounter);m.WriteByte(0xE00,foe.SlotFlags);
            for(var i=0;i<rows.Length;i++){m.WriteByte(0xB00+i*32,rows[i].SlotFlags);m.WriteByte(0xB01+i*32,rows[i].CardId);}
            var expected=new OriginalBattleRoster(source,m).CheckPlayerDefeat();
            Check(expected.Handler==0x05A1C7,"Pure source map2 selects literal A1C7");
            Check(PcFirstMapDefeatRules.Defeated(rows,[foe],encounter)==!expected.Zero,"Reused source survivor rule matches cave context");sourceCases++;
        }
        // Positive/negative runtime witness: actual public guard contact and
        // an ordinary cave battle. Only the declared fixture HP is then set
        // to0; the living partner, cards, Ki, money and all other state remain.
        foreach(var guard in new[]{true,false})foreach(var down in new[]{0,1})
        {
            var g=Cave();
            if(guard)
            {
                var npc=g.VisibleNpcs.Single(n=>n.Id==49);g.State.X=npc.X;g.State.Y=npc.Y+npc.HalfHeight+7;g.State.Facing=1;
                Step(g,s=>s.Move(0,-1));Check(g.State.Story?.Stage==PcStoryStage.CaveGuard,"Actual NPC49 contact enters the cave guard owner");
                var pages=0;while(g.State.Dialogue is not null){Check(++pages<20,"Bounded cave intro pages");Step(g,s=>s.AdvanceDialogue());}
                Check(g.State.Battle?.Encounter==14&&g.CaveGuardBattleActive,"Public cave intro starts actual encounter14");
            }
            else g.BeginBattle(0);
            g.State.Party[down].Hp=0;
            var before=Resources(g);var beforeEnemy=JsonSerializer.Serialize(g.State.Battle!.Enemies);
            Step(g,s=>s.CommitRound([new(1-down,0,0,0)]));
            var passed=g.State.Phase==PcPhase.Defeat&&g.State.Party[down].Hp==0&&g.State.Party[1-down].Hp>0&&g.State.Battle!.Events.Count==0;
            nativePassed&=passed;
            victims.Add(new{Guard=guard,Encounter=g.State.Battle!.Encounter,Victim=down,Passed=passed,g.State.Phase,PartyHp=g.State.Party.Select(p=>p.Hp).ToArray(),EventCount=g.State.Battle.Events.Count,ResourcesUnchanged=Resources(g)==before});
            if(!passed)continue; // Explicit old-Runtime negative, not an unrelated exception.
            Check(Resources(g)==before&&JsonSerializer.Serialize(g.State.Battle.Enemies)==beforeEnemy,"Already-lost cave entry spends no cards/Ki/RNG, alters no enemy and grants no resources");
            var lost=g.Save();var refused=false;try{g.CompleteVictory();}catch(InvalidOperationException){refused=true;}
            Check(refused&&g.Save()==lost,"Cave defeat rejects victory/reward atomically");
            Check(!guard||g.CaveGuardBattleActive&&!g.QuestFlag(10),"Required-fighter loss does not grant guard reveal/progression");
        }
        // Exact directional source geometry controls, including boundaries
        // whose endpoint need not be reachable through ground terrain.
        foreach(var x in new[]{1136,1137,1152,1168,1169})foreach(var y in new[]{1255,1256,1257})
        {Check(PcNamekCaveTravel.Hits(south,x,y)==(x>=1137&&x<=1168&&y>1256),"Source30 has strict south and asymmetric unsigned X bounds");sourceCases++;}
        foreach(var y in new[]{15,16,17})
        {Check(PcNamekCaveTravel.Hits(north,640,y)==(y<=16),"Source20 retains closed north bound");sourceCases++;}
        // Public one-pixel moves test the physically traversable central lane.
        // Edge-width cases above are source-only, not fabricated traversal.
        foreach(var y in new[]{1255,1256,1257})
        {
            var g=Cave();g.State.Y=y-1;var before=Resources(g);Step(g,s=>Check(s.Move(0,1),"Central south lane permits a real walking step"));
            var expected=y>1256;var passed=expected?g.State is{Map:0,X:856,Y:880,RoomDoor:null,Flying:false}:g.State is{Map:2,X:1152}&&g.State.Y==y;
            nativePassed&=passed;warps.Add(new{Direction=0x30,ArrivalY=y,ExpectedTransition=expected,Passed=passed,g.State.Map,g.State.X,g.State.Y});
            Check(Resources(g)==before,"South warp boundary preserves all actual party/card/stock/quest/random resources");
        }
        var northGame=Cave();northGame.State.X=640;northGame.State.Y=17;var northResources=Resources(northGame);
        Step(northGame,g=>Check(g.Move(0,-1),"Central north lane permits a real walking step"));
        Check(northGame.State is{Map:0,X:800,Y:784,Flying:false}&&Resources(northGame)==northResources,"Existing north exit stays exact and resource-preserving");
        var air=Cave();air.State.Y=1255;air.State.Flying=true;var airResources=Resources(air);
        Step(air,g=>Check(g.Move(0,1),"Central air lane permits its real two-pixel displacement"));
        Check(air.State is{Map:2,X:1152,Y:1257,Flying:true}&&Resources(air)==airResources,"Flying across the south trigger does not warp");
        var runtime=typeof(PcSession).Assembly.Location;
        var result=new{Passed=nativePassed,InputFixture=Path.GetFullPath(exact7941Checkpoint),InputSha256=earnedHash,Checks=checks,SavedFutures=futures,SourceCases=sourceCases,PresentationFrames=presentationFrames,EarnedRegression=earnedWitness,RequiredSurvivorWitnesses=victims,SouthWarpWitnesses=warps,
            RuntimeSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(runtime))),ExactEarnedInputUnedited=true,AssistedComponentFixtures=true,EarnedCampaignClaim=false,OriginalCpuExecuted=false,RuntimeRomRequired=false,PlayerFilesTouched=false};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
