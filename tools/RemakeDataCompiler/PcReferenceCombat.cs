using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

namespace DbzLotss.RemakeDataCompiler;

// Development-only pure translated calculation oracle. No original CPU run.
public static class PcReferenceCombat
{
    public static (int ActorHp,int TargetHp,long Power,int Damage,int Flags) GuardResult(byte[] rom,int action,int identity,int actorHp,int targetHp,long power,int hit,int rank,int boostFlags=0)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x14C2,1);m.WriteByte(0xB7,action+0x1F);m.WriteByte(0x14CC,hit);m.WriteByte(0x14CD,rank);m.WriteByte(0x1529,boostFlags);
        foreach(var at in new[]{0x1400,0x1440}){m.WriteByte(at,64);m.WriteByte(at+1,at==0x1440?identity:66);m.WriteByte(at+0x20,at==0x1440?identity:66);m.WriteWord(at+3,at==0x1440?actorHp:targetHp);m.WriteWord(at+10,5000);}
        m.WriteWord(0x1447,(int)power);m.WriteByte(0x1449,(int)(power>>16));
        new OriginalBattleResultApplication(new OriginalEffectData(rom),m).Apply();
        return(m.ReadWord(0x1443),m.ReadWord(0x1403),m.ReadLong(0x1447),m.ReadLong(0x14CF),m.ReadByte(0x1529));
    }
    public static (int Ki,int Rank,int Hp,int Message) OrdinaryKiDrain(byte[] rom,BattleRecord target,int hit,int rank,int repeat,byte latch)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var source=new OriginalEffectData(rom);var division=new OriginalDivisionRegisters(1234);
        m.WriteByte(0x14C2,1);m.WriteByte(0xB7,0x4C);m.WriteByte(0x2F,latch);m.WriteByte(0x14DF,repeat);
        foreach(var at in new[]{0x1400,0x1440})
        {
            m.WriteByte(at,at==0x1400?192:64);m.WriteByte(at+1,at==0x1400?66:48);m.WriteByte(at+32,at==0x1400?66:48);
            m.WriteWord(at+3,1000);m.WriteWord(at+10,1000);m.WriteWord(at+7,10000);m.WriteByte(at+20,8);m.WriteByte(at+21,at==0x1400?target.CardDefense:8);m.WriteByte(at+23,at==0x1400?target.DefenseScale:30);m.WriteByte(at+30,10);
        }
        m.WriteWord(0x1405,target.CurrentKi);m.WriteWord(0x140C,target.MaxKi);m.WriteByte(0x1452,45);
        new OriginalBattleDamageCalculation(source,m,(_,b)=>division.CompleteMultiplication(b),division.Write).Calculate();
        m.WriteByte(0x14CC,hit);m.WriteByte(0x14CD,rank);m.WriteWord(0x14CF,123);
        var message=new OriginalBattleResultApplication(source,m,division).Apply();
        return(m.ReadWord(0x1405),m.ReadByte(0x14CD),m.ReadWord(0x1403),message);
    }
    public static (int[] Defense,int Rng) GuardDefense(byte[] rom,int[] defense,int[] formation,int seed)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x14C2,1);m.WriteByte(0xB7,0x44);m.WriteWord(0x2F,seed);m.WriteByte(0x14DF,1);
        foreach(var at in new[]{0x1400,0x1440}){m.WriteByte(at,64);m.WriteByte(at+1,at==0x1440?39:66);m.WriteByte(at+0x20,at==0x1440?39:66);m.WriteByte(at+2,20);m.WriteWord(at+3,5000);m.WriteWord(at+10,5000);m.WriteWord(at+7,1200);m.WriteByte(at+20,8);m.WriteByte(at+21,5);m.WriteByte(at+23,30);m.WriteByte(at+29,255);m.WriteByte(at+30,255);}
        m.WriteByte(0x1452,37);
        for(var i=0;i<defense.Length;i++){var at=0xE00+formation[i]*32;m.WriteByte(at,64);m.WriteByte(at+1,38+i);m.WriteByte(at+23,defense[i]);}
        new OriginalBattleSkillSetup(new OriginalEffectData(rom),m).CalculateImmediateResult();
        return(formation.Select(slot=>m.ReadByte(0xE17+slot*32)).ToArray(),m.ReadWord(0x2F));
    }
    public static (int Counter,int Gate,int Rank,int Hp) PsychoBeam(byte[] rom,int hit,int rank,byte latch,int counter,int gate)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x14C2,1);m.WriteByte(0xB7,0x50);m.WriteByte(0x14CC,hit);m.WriteByte(0x14CD,rank);m.WriteByte(0x2F,latch);
        m.WriteByte(0x1400,192);m.WriteByte(0x1401,66);m.WriteByte(0x1420,66);m.WriteWord(0x1403,500);m.WriteByte(0x1419,counter);m.WriteByte(0x152D,gate);
        m.WriteByte(0x1440,64);m.WriteByte(0x1441,104);m.WriteByte(0x1460,104);m.WriteWord(0x1443,2000);
        new OriginalBattleResultApplication(new OriginalEffectData(rom),m).Apply();return(m.ReadByte(0x1419),m.ReadByte(0x152D),m.ReadByte(0x14CD),m.ReadWord(0x1403));
    }
    public static void GrantLevels(byte[] rom,EffectVmMemory memory,int actor,int parameter)
    {
        memory.WriteByte(0x10,parameter);new OriginalPlayerLevelProgression(new OriginalEffectData(rom),memory,(_,_)=>{}).GrantLevels(actor);
    }
    public sealed record FormResult(int Identity,int Flags,int Hp,int Ki,int Power,int TargetHp,int Message);
    public static FormResult GiantResult(byte[] rom,int identity,int queued,long power,int hits,bool transform,bool enemy)
    {
        var data=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
        var at=transform?(enemy?0x1440:0x1400):(enemy?0x1400:0x1440);
        m.WriteByte(0x14C2,enemy?1:0);m.WriteByte(0xB7,transform?0x3D:0x32);
        m.WriteByte(at,transform?0x42:0x40);m.WriteByte(at+1,identity);m.WriteByte(at+0x20,queued);
        m.WriteWord(at+3,123);m.WriteWord(at+5,31);m.WriteWord(at+7,(int)power);m.WriteByte(at+9,(int)(power>>16));
        m.WriteWord((at^0x40)+3,456);m.WriteByte(0x14CC,hits);m.WriteByte(0x14CD,3);m.WriteWord(0x14CF,99);
        var message=new OriginalBattleResultApplication(data,m).Apply();
        return new(m.ReadByte(at+1),m.ReadByte(at),m.ReadWord(at+3),m.ReadWord(at+5),m.ReadLong(at+7),m.ReadWord((at^0x40)+3),message);
    }
    public static bool KienzanCutsTail(byte[] rom,int identity,int hits,int rank,byte effect=0x32)
    {
        var data=new OriginalEffectData(rom);var state=new EffectVmControlState{Command66OpposingSlotCardId01=identity,CardAttributeLookup=DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute};
        var pointer=data.ReadWord(0x1E80FA+effect*2);var bytes=Enumerable.Range(0,40).Select(i=>data.ReadByte(0x1E0000+pointer+i)).ToArray();
        var giant=EffectVmControlCommandExecutor.Execute(bytes,0,state);
        if(giant.NextCursor!=5)return false;
        var path=EffectVmControlCommandExecutor.Execute(bytes,5,state,new(hits,rank,99));
        // The hit branch reaches9175 and then the shared B930 stream's67.
        // Misses reach918C and select the separate giant-miss stream92BB.
        if(path.NextCursor!=11)return false;
        return data.ReadByte(0x1EB976)==0x67;
    }
    public static int KienzanFollowUp(byte[] rom,BattleRecord actor,BattleRecord target,int hits,int rank,byte latch,bool restored,byte effect=0x32)
    {
        var m=new EffectVmMemory(new byte[0x20000]);
        void Record(int at,BattleRecord r){m.WriteByte(at+1,r.CardId);m.WriteByte(at+2,r.Level);m.WriteByte(at+14,r.PriorityValue);m.WriteByte(at+20,r.CardAttack);m.WriteByte(at+29,r.ActionMetadata);}
        Record(0x1400,actor);Record(0x1440,target);m.WriteByte(0xB7,effect);m.WriteByte(0x2F,latch);m.WriteByte(0x14CC,hits);m.WriteByte(0x14CD,rank);m.WriteByte(0x1528,restored?0:128);
        return new OriginalBattleHitCalculation(new OriginalEffectData(rom),m).CalculateFollowUp();
    }
    public sealed record KaiokenResult(int Identity,int Hp,int Ki,int Power,int BasePower,int Factor,bool Active,bool PreviousActive,int? Cost=null);
    public static KaiokenResult KaiokenBoost(byte[] rom,int level,int card,int power,int previousFactor=0,int backup=0)
    {
        var data=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1401,0x39);m.WriteByte(0x1402,level);m.WriteByte(0x1414,card);m.WriteWord(0x1403,123);m.WriteWord(0x1405,50);
        void Long(int a,int v){m.WriteWord(a,v);m.WriteByte(a+2,v>>16);}
        Long(0x1407,power);Long(0x1EB,backup);m.WriteByte(0x1EF,previousFactor);
        new OriginalBattleSelectionMessage(data,m,(_,_)=>{}).StartPowerBoost();m.WriteByte(0xB7,0x52);new OriginalBattleResultApplication(data,m).Apply();
        return new(m.ReadByte(0x1401),m.ReadWord(0x1403),m.ReadWord(0x1405),m.ReadLong(0x1407),m.ReadLong(0x1EB),m.ReadByte(0x1EF),m.ReadByte(0xC36)>=128,m.ReadByte(0x1EE)>=128);
    }
    public static KaiokenResult KaiokenResources(byte[] rom,int identity,int ki,int power,int backup,int factor,bool active,bool previous,int action,bool player=true)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var at=player?0x1400:0x1440;m.WriteByte(0x14C2,player?0:1);m.WriteByte(at+1,identity);m.WriteWord(at+3,123);m.WriteWord(at+5,ki);m.WriteWord(at+7,power);m.WriteByte(at+9,power>>16);
        m.WriteWord(0x1EB,backup);m.WriteByte(0x1ED,backup>>16);m.WriteByte(0x1EF,factor);m.WriteByte(0xC36,active?128:0);m.WriteByte(0x1EE,previous?128:0);m.WriteByte(player?0xB12:0xE12,action);
        var result=new PcReferenceResourceCompletion(new OriginalEffectData(rom),m).ApplyResourcesAndCopyBack();
        return new(m.ReadByte(at+1),m.ReadWord(at+3),m.ReadWord(at+5),m.ReadLong(at+7),m.ReadLong(0x1EB),m.ReadByte(0x1EF),m.ReadByte(0xC36)>=128,m.ReadByte(0x1EE)>=128,result.KiCost);
    }
    public sealed record Result(int Hits, int Rank, int Damage);
    public sealed record LevelResult(int Level, int Hp, int Ki, int MaxHp, int MaxKi, long Bp, int Experience = 0);
    public static LevelResult GravityReward(byte[] rom,BattleRecord actor)=>LevelUp(rom,actor,0,0,gravity:true);
    public static LevelResult LevelUp(byte[] rom, BattleRecord actor, int curve, int experience, int? grant = null,bool gravity=false)
    {
        var m = new EffectVmMemory(new byte[0x20000]);
        m.WriteByte(0xB00, actor.SlotFlags); m.WriteByte(0xB01, actor.CardId); m.WriteByte(0xB02, actor.Level);
        m.WriteWord(0xB03, actor.CurrentHp); m.WriteWord(0xB05, actor.CurrentKi);
        m.WriteWord(0xB07, (int)actor.BaseBattlePower); m.WriteByte(0xB09, (int)(actor.BaseBattlePower >> 16));
        m.WriteWord(0xB0A, actor.MaxHp); m.WriteWord(0xB0C, actor.MaxKi);
        m.WriteWord(0xB0F, experience); m.WriteByte(0xB11, experience >> 16); m.WriteByte(0xB1C, curve);
        var progression = new OriginalPlayerLevelProgression(new OriginalEffectData(rom), m, (_, _) => { });
        if(gravity){progression.SeedNextThreshold(0xB00);progression.SeedNextThreshold(0xB00);m.WriteByte(0xB02,m.ReadByte(0xB02)-2);progression.ApplyExperience(0xB00);}
        else if (grant is {} parameter) { m.WriteByte(0x10, parameter); progression.GrantLevels(0xB00); }
        else progression.ApplyExperience(0xB00);
        return new(m.ReadByte(0xB02), m.ReadWord(0xB03), m.ReadWord(0xB05), m.ReadWord(0xB0A), m.ReadWord(0xB0C), m.ReadLong(0xB07), m.ReadLong(0xB0F));
    }
    public static (int Message,int Phase) VegetaReturnMessage(byte[] rom)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,5);m.WriteByte(0x1D7,0xC0);m.WriteByte(0x1665,1);
        new OriginalFieldStoryRestore(new OriginalEffectData(rom),m).AfterAudioSetup();return(m.ReadWord(0x72C),m.ReadByte(0x1665));
    }
    public static PcReferenceRouteFrame[] VegetaRoute(byte[] rom)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var source=new OriginalPlayerRoute(new OriginalEffectData(rom),m,2);var frames=new List<PcReferenceRouteFrame>();var facing=-1;
        m.WriteWord(0x1A2,1000);m.WriteWord(0x1A4,1000);
        for(var i=0;i<2048;i++)
        {
            var x=m.ReadWord(0x1A2);var y=m.ReadWord(0x1A4);m.WriteWord(0x4F,i);var done=source.Advance();
            if(x!=m.ReadWord(0x1A2)||y!=m.ReadWord(0x1A4))facing=m.ReadByte(0xD59);
            frames.Add(new(m.ReadWord(0x1A2)-1000,m.ReadWord(0x1A4)-1000,facing));if(done)return frames.ToArray();
        }
        throw new InvalidDataException("Unterminated field route.");
    }
    public sealed record PcReferenceRouteFrame(int X,int Y,int Facing);
    public static PcReferenceFlightFrame[] Flight(byte[] rom)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var data=new OriginalEffectData(rom);var frames=new List<PcReferenceFlightFrame>();
        m.WriteByte(0x121C,4);m.WriteByte(0x121E,2);m.WriteWord(0x1202,256);m.WriteWord(0x1204,256);var previous=256;var mask=17;
        for(var clock=0;clock<2048;clock++)
        {
            m.WriteWord(0x4F,clock);var view=previous;previous=m.ReadWord(0x1202);
            var more=OriginalStoryZoom.Advance(data,m,(port,value)=>{if(port==0x212C)mask=value;});frames.Add(new(view,mask));
            if(!more)return frames.ToArray();
        }
        throw new InvalidDataException("Unterminated source flight.");
    }
    public sealed record PcReferenceFlightFrame(int Scale,int ScreenMask);
    public sealed record EndingSetupResult(int Mask,byte[] Flags);
    public static EndingSetupResult EndingSetup(byte[] rom,BattleRecord[] players)
    {
        var data=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
        for(var i=0;i<players.Length;i++){m.WriteByte(0xB00+i*32,players[i].SlotFlags);m.WriteByte(0xB01+i*32,players[i].CardId);m.WriteByte(0xB1C+i*32,players[i].OriginalRosterIndex);}
        int Find(int id){m.WriteByte(0,id);for(var at=0xB00;at<0xC20;at+=32)if(m.ReadByte(at)>=192&&m.ReadByte(at+28)==id)return at;return 0xC20;}
        var goku=Find(0);if(goku==0xC20||m.ReadByte(goku+1)!=0x3B){var vegeta=Find(7);if(vegeta!=0xC20)m.WriteByte(vegeta,128);}
        m.WriteByte(0x82,0);for(var id=0;id<8;id++)if(Find(id)!=0xC20)m.WriteByte(0x82,m.ReadByte(0x82)|data.ReadByte(0x009728+id));
        return new(m.ReadByte(0x82),Enumerable.Range(0,players.Length).Select(i=>(byte)m.ReadByte(0xB00+i*32)).ToArray());
    }
    public sealed record FinalGokuResult(int Slot,int Identity,int Level,int Hp,int Ki,int MaxHp,int MaxKi,long Power,int Rage,int Defense,int Favorite,int Flags);
    public static FinalGokuResult FinalGokuReturn(byte[] rom,BattleRecord[] players,int initialCount,int encounter=86,int? physicalCount=null)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xEA3,encounter);m.WriteByte(0x1BB,physicalCount??players.Length);m.WriteByte(0xD9A,initialCount);
        for(var i=0;i<players.Length;i++)
        {
            var p=players[i];var a=0xB00+i*32;m.WriteByte(a,p.SlotFlags);m.WriteByte(a+1,p.CardId);m.WriteByte(a+2,p.Level);m.WriteWord(a+3,p.CurrentHp);m.WriteWord(a+5,p.CurrentKi);m.WriteWord(a+7,(int)p.BaseBattlePower);m.WriteByte(a+9,(int)(p.BaseBattlePower>>16));m.WriteWord(a+10,p.MaxHp);m.WriteWord(a+12,p.MaxKi);m.WriteByte(a+14,p.PriorityValue);m.WriteByte(a+23,p.DefenseScale);m.WriteByte(a+27,p.FavoriteCardStyle);m.WriteByte(a+28,p.OriginalRosterIndex);
        }
        var writes=new OriginalBattleStoryReturn(new OriginalEffectData(rom),m).Execute();if(writes.Count==0)return new(-1,0,0,0,0,0,0,0,0,0,0,0);
        var slot=m.ReadWord(0x22)/32;var at=0xB00+slot*32;return new(slot,m.ReadByte(at+1),m.ReadByte(at+2),m.ReadWord(at+3),m.ReadWord(at+5),m.ReadWord(at+10),m.ReadWord(at+12),m.ReadLong(at+7),m.ReadByte(at+14),m.ReadByte(at+23),m.ReadByte(at+27),m.ReadByte(at));
    }
    public sealed record EnemyResult(int Action,int Metadata,int Scale,int Cursor,int Control,int ResolverFlags=0,int OnceFlags=0,int RandomState=0,int RescanKey=0);
    public static EnemyResult EnemyAction(byte[] rom,int identity,byte attack,byte mode,int hp,int ki,byte cursor,byte latch,bool giantParty=false,int maxHp=60000,BattleRecord[]? players=null,byte adaptiveFlags=0,int formation=0,int onceFlags=0,int? randomSeed=null,int enemyCount=0,int rescanKey=0)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var at=0xE00+formation*32;
        m.WriteByte(at,0x40);m.WriteByte(at+1,identity);m.WriteWord(at+3,hp);m.WriteWord(at+10,maxHp);m.WriteWord(at+5,ki);m.WriteWord(0x1E,ki);m.WriteByte(at+20,attack);m.WriteByte(at+22,mode);m.WriteByte(at+19,cursor);m.WriteWord(0x2F,randomSeed??latch);m.WriteByte(0x10C3,adaptiveFlags);m.WriteByte(0x10C1,onceFlags);m.WriteByte(0xEA0,enemyCount);m.WriteByte(0xD84,rescanKey);
        if(players is not null)for(var i=0;i<players.Length;i++){var p=players[i];var a=0xB00+i*32;m.WriteByte(a,p.SlotFlags);m.WriteByte(a+1,p.CardId);m.WriteWord(a+3,p.CurrentHp);m.WriteWord(a+10,p.MaxHp);m.WriteWord(a+12,p.MaxKi);m.WriteByte(a+27,p.FavoriteCardStyle);m.WriteByte(a+28,p.OriginalRosterIndex);}
        if(giantParty){m.WriteByte(0x1BB,1);m.WriteByte(0xB00,0xC2);}
        var source=new OriginalBattleCardRefresh(new OriginalEffectData(rom),m);
        if(mode==5&&source.HasAffordableSkill(identity))source.SelectCursor(at);
        source.Materialize(1,formation*32);
        return new(m.ReadByte(at+18),m.ReadByte(at+29),m.ReadByte(at+30),m.ReadByte(at+19),m.ReadByte(at+24),m.ReadByte(0x10C3),m.ReadByte(0x10C1),m.ReadWord(0x2F),m.ReadByte(0xD84));
    }
    public sealed record KingKaiActionResult(int Action,int Metadata,int Scale);
    public static KingKaiActionResult KingKaiAction(byte[] rom,byte attack)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xE01,52);m.WriteWord(0xE05,65);
        m.WriteByte(0xE12,1);m.WriteByte(0xE14,attack);m.WriteByte(0xE16,5);
        new OriginalBattleCardRefresh(new OriginalEffectData(rom),m).Materialize(1,0);
        return new(m.ReadByte(0xE12),m.ReadByte(0xE1D),m.ReadByte(0xE1E));
    }

    public static Result Calculate(byte[] rom, BattleRecord actor, BattleRecord target, int scenario,
        byte staged, byte random, byte modifier, byte repeated, bool enemy, bool followUp=false, int? forcedHits=null,bool physicalSideData=true,byte gohanState=0)
    {
        var data = new OriginalEffectData(rom); var m = new EffectVmMemory(new byte[0x20000]);
        void Record(int at, BattleRecord r)
        {
            m.WriteByte(at, r.SlotFlags); m.WriteByte(at + 1, r.CardId); m.WriteByte(at + 2, r.Level);
            m.WriteWord(at + 3, r.CurrentHp); m.WriteWord(at + 5, r.CurrentKi);
            m.WriteWord(at + 7, (int)r.BaseBattlePower); m.WriteByte(at + 9, (int)(r.BaseBattlePower >> 16));
            m.WriteWord(at + 10, r.MaxHp); m.WriteByte(at + 14, r.PriorityValue);
            m.WriteByte(at + 18, r.ActionId); m.WriteByte(at + 20, r.CardAttack); m.WriteByte(at + 21, r.CardDefense);
            m.WriteByte(at + 22, r.Mode); m.WriteByte(at + 23, r.DefenseScale); m.WriteByte(at + 25, r.StatusCounter);
            m.WriteByte(at + 27, r.FavoriteCardStyle); m.WriteByte(at + 29, r.ActionMetadata); m.WriteByte(at + 30, r.ActionScale);
        }
        Record(enemy ? 0x1440 : 0x1400, actor); Record(enemy ? 0x1400 : 0x1440, target);
        m.WriteByte(0x14C2, (enemy ? 1 : 0)|(followUp&&physicalSideData?8:0)); m.WriteByte(0x14E8, staged); m.WriteByte(0x2F, random);
        m.WriteByte(0x14D3, modifier); m.WriteByte(0x14DF, repeated); m.WriteByte(0xEA3, scenario); m.WriteByte(0x14EA,gohanState);
        var hits = forcedHits??new OriginalBattleHitCalculation(data, m).Calculate();m.WriteByte(0x14CC,hits);
        if (hits == 0) m.WriteByte(0x14D3, 1);
        new OriginalBattleDamageCalculation(data, m).Calculate(followUp);
        if(followUp&&m.ReadByte(0x14CD)==0)m.WriteByte(0x14CD,1);
        return new(hits, m.ReadByte(0x14CD), m.ReadLong(0x14CF));
    }
}
