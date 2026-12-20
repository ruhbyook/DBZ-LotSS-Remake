using System.Text.Json;
using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public enum PcBattleRecoveryPhase { Restoring, Wait, Power, Level, Bridge }
public sealed class PcBattleRecovery
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool LegacyGohanGrowthReward {get;set;}
    public PcBattleRecoveryPhase Phase { get; set; }
    public int Slot { get; set; }
    public int Item { get; set; }
    public int Target { get; set; }
    public PcInventoryItem[] Inventory { get; set; } = [];
    public PcFighter[] Before { get; set; } = [];
    public PcFighter[] Goals { get; set; } = [];
    public int[] Targets { get; set; } = [];
    public int[] Critical { get; set; } = [];
    public int Cursor { get; set; }
    public int RestoreTicks { get; set; }
    public int Remaining { get; set; }
    public int GrowthCursor { get; set; }
    public int Encounter { get; set; }
    public int Round { get; set; }
    public int Map { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public long StartTicks { get; set; }
    public ushort AttackRandom { get; set; }
    public ushort DefenseRandom { get; set; }
    public int NativeSteps { get; set; }
    public bool Confirm { get; set; }
    public bool Cancel { get; set; }
    public bool GraphicsDone { get; set; }
    public PcBattleGraphicsResidency? Native { get; set; }
}
public sealed partial class PcSave
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleRecovery? BattleRecovery { get; set; }
}
public sealed partial class PcSession
{
    private static long CountPower(long value,long target)=>target>0xFFFFFF-44444 || value>0xFFFFFF ? Math.Min(target,value+Math.Max(1,target/60)) : PcPowerItemCount.Step(value,target);
    public bool BattlePowerItemWaiting => State.BattleRecovery is{Item:5 or 6,Phase:PcBattleRecoveryPhase.Wait};
    private static bool BattleRecoveryItem(int item)=>PcFieldRecoveryRules.Supported(item)||item is 5 or 6;
    public bool BattleRecoveryActive => State.BattleRecovery is not null;
    public bool CanPresentBattleRecovery(int slot) => CanOpenBattleItems &&
        (uint)slot<State.Inventory.Count && BattleRecoveryItem(State.Inventory[slot].Id) &&
        PcFieldMenuRenderer.RecoveryAvailable(this) && Content.NativeBattleGraphics is not null && Data.BattleUi?.Results is not null;
    private static T RecoveryCopy<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value,SaveOptions))!;
    private static bool RecoveryEqual<T>(T left,T right) => JsonSerializer.Serialize(left,SaveOptions)==JsonSerializer.Serialize(right,SaveOptions);
    private static bool CriticalRecoveryEligible(PcGameData data,PcFighter p) => p.Hp<6 &&
        (p.RosterIdentity??p.Curve) is 0 or 1 or 7 &&
        (p.Level>=data.Combat.LevelCaps[(p.RosterIdentity??p.Curve)!.Value] ||
         (p.ToRecord(data).SlotFlags&0x22)==0 && !((p.RosterIdentity??p.Curve)==0&&p.Kaioken is{Active:true}));
    private static int[] RecoveryCritical(PcGameData data,PcBattleRecovery n)
    {
        if(n.Item is not(0 or 8 or 14))return [];
        if(n.Item!=14)return CriticalRecoveryEligible(data,n.Before[n.Target])?[n.Target]:[];
        var result=new List<int>();
        foreach(var identity in new[]{0,1,7})
        {
            var index=Array.FindIndex(n.Before,p=>(p.RosterIdentity??p.Curve)==identity&&p.ToRecord(data).SlotFlags>=0xC0);
            if(index>=0&&(n.Before[index].ToRecord(data).SlotFlags&0x22)==0&&CriticalRecoveryEligible(data,n.Before[index]))result.Add(index);
        }
        return result.ToArray();
    }
    public void BeginBattleRecovery(int slot,int target)
    {
        if(!CanPresentBattleRecovery(slot) || (State.Inventory[slot].Id==14?target!=-1:!BattleItemTargets(slot).Contains(target)))
            throw new ArgumentException("Choose a recovery card and eligible battle target.");
        var copy=new PcSession(Content,RecoveryCopy(State));
        var n=new PcBattleRecovery{Slot=slot,Item=State.Inventory[slot].Id,Target=target,Inventory=RecoveryCopy(State.Inventory.ToArray()),
            Before=RecoveryCopy(State.Party.ToArray()),Encounter=State.Battle!.Encounter,Round=State.Battle.Round,
            Map=State.Map,X=State.X,Y=State.Y,StartTicks=State.Ticks,AttackRandom=State.AttackRandom,DefenseRandom=State.DefenseRandom};
        copy.ApplyBattleItem(slot,target);n.Goals=RecoveryCopy(copy.State.Party.ToArray());
        n.Targets=n.Item==14?Enumerable.Range(0,n.Before.Length).Where(i=>n.Before[i].Hp>0&&!n.Before[i].Unavailable&&n.Before[i].BattlePresent).ToArray():[target];
        n.Critical=RecoveryCritical(Data,n);
        copy.State.Inventory=RecoveryCopy(State.Inventory);copy.State.Party=RecoveryExpectedParty(n,Data).ToList();
        copy.State.BattleRecovery=n;copy.State.Battle!.Hud=null;
        if(n.Targets.Length==0)copy.FinishBattleRecovery();
        State=copy.State;
    }
    private static (int Hp,int Ki) RecoveryGoals(PcGameData data,PcBattleRecovery n,int index) => PcFieldRecoveryRules.Goals(data,n.Item,
        n.Before[index].Hp,n.Before[index].Ki,n.Goals[index].MaxHp,n.Goals[index].MaxKi);
    private static PcFighter[] RecoveryExpectedParty(PcBattleRecovery n,PcGameData data)
    {
        var party=RecoveryCopy(n.Before);
        if(n.Item is 5 or 6)
        {
            var p=party[n.Target];p.PowerCard=n.Goals[n.Target].PowerCard;
            for(var tick=0;tick<n.RestoreTicks;tick++)p.Bp=CountPower(p.Bp,n.Goals[n.Target].Bp);
            return party;
        }
        foreach(var index in n.Critical)
        {
            var p=party[index];var goal=n.Goals[index];
            p.MaxHp=goal.MaxHp;p.MaxKi=goal.MaxKi;p.Bp=goal.Bp;p.BattlePowerBackup=goal.BattlePowerBackup;p.BattleRage=goal.BattleRage;
        }
        for(var row=0;row<n.Targets.Length;row++)
        {
            var index=n.Targets[row];var p=party[index];var goal=RecoveryGoals(data,n,index);
            if(row<n.Cursor||n.Phase is PcBattleRecoveryPhase.Power or PcBattleRecoveryPhase.Level or PcBattleRecoveryPhase.Bridge ||row==n.Cursor&&n.Phase==PcBattleRecoveryPhase.Wait)
            {p.Hp=goal.Hp;p.Ki=goal.Ki;}
            else if(row==n.Cursor)
                for(var tick=0;tick<n.RestoreTicks;tick++)
                {if(PcFieldRecoveryRules.HpItem(n.Item))p.Hp=PcFieldRecoveryRules.Step(p.Hp,goal.Hp,11);if(PcFieldRecoveryRules.KiItem(n.Item))p.Ki=PcFieldRecoveryRules.Step(p.Ki,goal.Ki,4);}
        }
        if(n.Phase is PcBattleRecoveryPhase.Power or PcBattleRecoveryPhase.Level or PcBattleRecoveryPhase.Bridge)
            for(var row=0;row<n.Critical.Length;row++)
            {
                var index=n.Critical[row];var p=party[index];var goal=n.Goals[index];
                if(row<n.GrowthCursor||row==n.GrowthCursor&&n.Phase!=PcBattleRecoveryPhase.Bridge)p.Ki=goal.Ki;
                if(row<n.GrowthCursor||row==n.GrowthCursor&&n.Phase==PcBattleRecoveryPhase.Level){p.Level=goal.Level;p.Experience=goal.Experience;}
            }
        return party;
    }
    public EffectCaptionGate? BattleRecoveryGate => State.BattleRecovery is{Native:{}} n ? RecoveryPlayer(n).Messages.PendingGate:null;
    public void ConfirmBattleRecovery(bool cancel=false)
    {if(State.BattleRecovery is not{} n)throw new InvalidOperationException("No battle recovery is active.");if(n.Native is not null||n.Item is 5 or 6){if(cancel)n.Cancel=true;else n.Confirm=true;}}
    public void TickBattleRecovery(bool confirm=false,bool cancel=false)
    {
        var n=State.BattleRecovery??throw new InvalidOperationException("No battle recovery is active.");
        confirm|=n.Confirm;cancel|=n.Cancel;n.Confirm=n.Cancel=false;
        TickIdleNativeGraphicsClock();State.Ticks=checked(State.Ticks+1);
        if(n.Item is 5 or 6)
        {
            if(n.Phase==PcBattleRecoveryPhase.Restoring)
            {
                n.RestoreTicks++;var p=State.Party[n.Target];p.Bp=CountPower(p.Bp,n.Goals[n.Target].Bp);State.Battle!.Hud=null;
                if(((State.Ticks-1)&7)==0)RegisterNativeSelectionSounds([0x23]);
                if(p.Bp==n.Goals[n.Target].Bp)n.Phase=PcBattleRecoveryPhase.Wait;
            }
            else if(confirm||cancel)FinishBattleRecovery();
            return;
        }
        if(n.Phase==PcBattleRecoveryPhase.Restoring)
        {
            n.RestoreTicks++;
            var p=State.Party[n.Targets[n.Cursor]];var goal=RecoveryGoals(Data,n,n.Targets[n.Cursor]);
            if(PcFieldRecoveryRules.HpItem(n.Item))p.Hp=PcFieldRecoveryRules.Step(p.Hp,goal.Hp,11);
            if(PcFieldRecoveryRules.KiItem(n.Item))p.Ki=PcFieldRecoveryRules.Step(p.Ki,goal.Ki,4);
            if((p.Hp,p.Ki)==goal){n.Phase=PcBattleRecoveryPhase.Wait;n.Remaining=n.Item==14?24:48;}
            return;
        }
        if(n.Phase==PcBattleRecoveryPhase.Wait)
        {
            if(--n.Remaining>0)return;
            if(++n.Cursor<n.Targets.Length){n.Phase=PcBattleRecoveryPhase.Restoring;n.RestoreTicks=0;return;}
            if(n.Critical.Length==0){FinishBattleRecovery();return;}
            StartRecoveryPower(n,first:true);return;
        }
        var sounds=new List<byte>();var (player,messages)=RecoveryPlayer(n,sounds.Add);
        messages.SetInput(confirm?(byte)128:(byte)0,cancel?(byte)128:(byte)0);messages.ExecuteTick();
        if(!n.GraphicsDone)n.GraphicsDone=player.Advance(render:false).Completed;
        else
        {
            new EffectBattleHud(Content.NativeBattleGraphics!.Data,player.Memory).ExecuteTick();player.DrawOnly(render:false);
            player.Memory.WriteWord(0x4F,player.Memory.ReadWord(0x4F)+1);player.Memory.WriteWord(0x51,player.Memory.ReadWord(0x51)+1);
        }
        RegisterNativeSelectionSounds(sounds);
        n.Native=PcBattleGraphicsResidency.Capture(n.Native!.ModuleSha256,player.CaptureResidency());n.NativeSteps++;
        State.FrameCounterOffset=unchecked((ushort)(player.Memory.ReadWord(0x51)-State.Ticks));
        if(!n.GraphicsDone||messages.Active)return;
        if(n.Phase==PcBattleRecoveryPhase.Bridge){StartRecoveryPower(n,first:false);return;}
        if(n.Phase==PcBattleRecoveryPhase.Power)
        {
            var index=n.Critical[n.GrowthCursor];
            if(n.Goals[index].Level>n.Before[index].Level)
            {
                n.Phase=PcBattleRecoveryPhase.Level;n.GraphicsDone=true;
                EffectCriticalRecoveryGraphics.StartLevelCaption(BattleResultMessageData(),player.Memory,n.Goals[index].Level);
                n.Native=PcBattleGraphicsResidency.Capture(n.Native.ModuleSha256,player.CaptureResidency());
                State.Party=RecoveryExpectedParty(n,Data).ToList();return;
            }
        }
        if(++n.GrowthCursor==n.Critical.Length){FinishBattleRecovery();return;}
        n.Phase=PcBattleRecoveryPhase.Bridge;n.GraphicsDone=false;
        var graphics=EffectCriticalRecoveryGraphics.Continue(Content.NativeBattleGraphics!.Data,n.Native.Graphics(),n.Before[n.Critical[n.GrowthCursor]].Id,bridge:true);
        n.Native=PcBattleGraphicsResidency.Capture(n.Native.ModuleSha256,graphics);State.Party=RecoveryExpectedParty(n,Data).ToList();
    }
    private void StartRecoveryPower(PcBattleRecovery n,bool first)
    {
        n.Phase=PcBattleRecoveryPhase.Power;n.GraphicsDone=false;
        var module=Content.NativeBattleGraphics!;var index=n.Critical[n.GrowthCursor];
        State.Party=RecoveryExpectedParty(n,Data).ToList();
        EffectBattleGraphicsResidency graphics;
        if(first)
        {
            var fighter=RecoveryCopy(State.Party[index]);fighter.Level=n.Before[index].Level;fighter.Experience=n.Before[index].Experience;
            var record=BattleRecordSnapshot.FromRecord(fighter.ToRecord(Data));
            var terrain=BattleTerrain;
            var input=new EffectOrdinarySkillInput([new(index,0,record)],[new(0,0,new BattleRecordSnapshot{CardId=0x1B,SlotFlags=0xC0,CurrentHp=1,MaxHp=1})],index,0,false,0,0x6C,
                new(new(0,0,0),0,0,2,0,0),new(checked((byte)State.Map),BattleVisualFlags,checked((byte)State.Battle!.Encounter),CombatBackgroundIndex(terrain),checked((byte)terrain),State.Flying,unchecked((ushort)State.Ticks),FrameCounter,false));
            graphics=EffectCriticalRecoveryGraphics.Initialize(module.Data,input,checked((byte)TextSpeed));
        }
        else graphics=EffectCriticalRecoveryGraphics.Continue(module.Data,n.Native!.Graphics(),n.Before[index].Id,bridge:false);
        n.Native=PcBattleGraphicsResidency.Capture(Data.NativeBattleGraphics!.Sha256,graphics);
    }
    private (EffectBattleFramePlayer Player,EffectBattleMessages Messages) RecoveryPlayer(PcBattleRecovery n,Action<byte>? sound=null,bool display=false)
    {
        var graphics=display?RecoveryCaptionDisplayGraphics(n):n.Native!.Graphics();var module=Content.ResolveNativeBattleGraphics(n.Native.ModuleSha256);var messages=BattleResultMessageData();
        var services=new EffectActorPresentationServices(messages,_=>{},request=>sound?.Invoke(request.Sound));
        var player=module.CreatePlayer(new(graphics.CreateMemory().Bytes.Span),graphics.CreateVideo(),services);player.ApplyWrites(graphics.SettingsWrites());
        player.InterfaceData=messages;player.SourceFrameCommit=true;player.UpdateBattleHud=true;player.CaptureFullRaster=true;player.FullRasterHeight=239;
        return(player,new EffectBattleMessages(messages,player.Memory,sound:id=>sound?.Invoke(id)));
    }
    public byte[]? RenderBattleRecoveryGraphics()
    {
        if(State.BattleRecovery is not{Native:{}} n)return null;
        return RecoveryPlayer(n,display:true).Player.DrawOnly(render:true).FullRaster?.Pixels;
    }
    private void FinishBattleRecovery()
    {
        var n=State.BattleRecovery!;State.Party=RecoveryCopy(n.Goals).ToList();State.Inventory.RemoveAt(n.Slot);ApplyCardFlag(n.Item);State.BattleRecovery=null;State.Battle!.Hud=null;RepairPendingStockPower();
        if(State.Battle.NativeGraphicsResidency is{} retained)
        {var memory=retained.Memory;var elapsed=unchecked((ushort)State.Ticks);var clock=FrameCounter;memory[0x4F]=(byte)elapsed;memory[0x50]=(byte)(elapsed>>8);memory[0x51]=(byte)clock;memory[0x52]=(byte)(clock>>8);}
        // The planning residency belongs to the suspended command screen. The
        // scene1E scratch display must not replace it on returning to commands.
    }
    private static void ValidateBattleRecovery(PcContent content,PcSave state)
    {
        if(state.BattleRecovery is not{} n)return;
        var b=state.Battle;
        if(!Enum.IsDefined(n.Phase)||state.Phase!=PcPhase.Battle||b is null||state.Dialogue is not null||state.PendingFieldScript is not null||state.ItemActivation is not null||state.CardUtility is not null||state.RunResult is not null||b.Introduction is not null||b.DendeRecovery is not null||b.ScouterScan is not null||b.Presentation is not null||b.EventCursor!=b.Events.Count||
            n.Encounter!=b.Encounter||n.Round!=b.Round||n.Map!=state.Map||n.X!=state.X||n.Y!=state.Y||n.StartTicks<0||n.StartTicks>state.Ticks||state.AttackRandom!=n.AttackRandom||state.DefenseRandom!=n.DefenseRandom||
            n.Inventory is null||!RecoveryEqual(n.Inventory,state.Inventory.ToArray())||(uint)n.Slot>=n.Inventory.Length||n.Inventory[n.Slot].Id!=n.Item||!BattleRecoveryItem(n.Item)||
            n.Before is null||n.Goals is null||n.Before.Length!=state.Party.Count||n.Goals.Length!=state.Party.Count||n.Before.Any(p=>p is null)||n.Goals.Any(p=>p is null)||n.Targets is not{Length:>0}||n.Critical is null||n.Cursor<0||n.Cursor>n.Targets.Length||n.GrowthCursor<0||n.GrowthCursor>n.Critical.Length||n.RestoreTicks is<0 or>65536||n.NativeSteps is<0 or>65536)
            throw new InvalidDataException("Invalid saved battle recovery owner.");
        var before=RecoveryCopy(state);before.BattleRecovery=null;before.Party=RecoveryCopy(n.Before).ToList();
        var simulation=new PcSession(content,before);
        if(!simulation.CanPresentBattleRecovery(n.Slot)||(n.Item==14?n.Target!=-1:!simulation.BattleItemTargets(n.Slot).Contains(n.Target)))throw new InvalidDataException("Invalid saved battle recovery selection.");
        simulation.UseBattleItem(n.Slot,n.Target);
        if(n.LegacyGohanGrowthReward)
        {
            if(!state.PendingStockPowerRepair||n.Item is not(0 or 8 or 14)||content.Data.Curves.Single(c=>c.Id==1).Levels.Single(l=>l.Level==48).Bp!=758250)
                throw new InvalidDataException("Invalid retained legacy growth reward.");
            var found=false;
            for(var i=0;i<n.Before.Length;i++)
                if((n.Before[i].RosterIdentity??n.Before[i].Curve)==1&&n.Before[i].Level==47&&simulation.State.Party[i].Level==48)
                {var p=simulation.State.Party[i];p.Bp=(p.Bp+2000000)&0xFFFFFF;if(p.BattlePowerBackup is{} backup)p.BattlePowerBackup=(backup+2000000)&0xFFFFFF;found=true;}
            if(!found)throw new InvalidDataException("Legacy growth reward has no retained Gohan.");
        }
        var targets=n.Item==14?Enumerable.Range(0,n.Before.Length).Where(i=>n.Before[i].Hp>0&&!n.Before[i].Unavailable&&n.Before[i].BattlePresent).ToArray():[n.Target];
        if(!RecoveryEqual(n.Goals,simulation.State.Party.ToArray())||!targets.SequenceEqual(n.Targets)||!RecoveryCritical(content.Data,n).SequenceEqual(n.Critical))throw new InvalidDataException("Invalid saved battle recovery outcomes.");
        var native=n.Phase is PcBattleRecoveryPhase.Power or PcBattleRecoveryPhase.Level or PcBattleRecoveryPhase.Bridge;
        if((native?(n.Cursor!=n.Targets.Length||n.GrowthCursor>=n.Critical.Length||n.Native is null||n.Phase==PcBattleRecoveryPhase.Level&&!n.GraphicsDone):
            (n.Cursor>=n.Targets.Length||n.GrowthCursor!=0||n.Native is not null||n.NativeSteps!=0||n.GraphicsDone||(n.Confirm||n.Cancel)&&n.Item is not(5 or 6)))||
            (n.Item is 5 or 6?n.Remaining!=0:n.Phase==PcBattleRecoveryPhase.Wait?n.Remaining<1||n.Remaining>(n.Item==14?24:48):n.Remaining!=0)||
            !RecoveryEqual(state.Party.ToArray(),RecoveryExpectedParty(n,content.Data)))
            throw new InvalidDataException("Invalid saved battle recovery progress.");
        if(n.Item is 5 or 6)
        {
            var bp=n.Before[n.Target].Bp;var goal=n.Goals[n.Target].Bp;var steps=0;
            do{steps++;bp=PcPowerItemCount.Step(bp,goal);}while(bp!=goal&&steps<65536);
            if(n.Phase==PcBattleRecoveryPhase.Wait?n.RestoreTicks!=steps:n.RestoreTicks>=steps)throw new InvalidDataException("Invalid BP item count clock.");
        }
        else if(!native)
        {
            var index=n.Targets[n.Cursor];var start=n.Before[index];var goal=RecoveryGoals(content.Data,n,index);var hp=start.Hp;var ki=start.Ki;var steps=0;
            do{steps++;if(PcFieldRecoveryRules.HpItem(n.Item))hp=PcFieldRecoveryRules.Step(hp,goal.Hp,11);if(PcFieldRecoveryRules.KiItem(n.Item))ki=PcFieldRecoveryRules.Step(ki,goal.Ki,4);}while((hp,ki)!=goal&&steps<65536);
            if(n.Phase==PcBattleRecoveryPhase.Wait?n.RestoreTicks!=steps:n.RestoreTicks>=steps)throw new InvalidDataException("Invalid recovery restoration clock.");
        }
        if(n.Native is{} saved)
        {
            if(saved.ModuleSha256!=content.Data.NativeBattleGraphics?.Sha256)throw new InvalidDataException("Invalid recovery graphics module.");
            var memory=saved.Graphics().CreateMemory();
            if(memory.ReadByte(0x14C1)!=0x1E||memory.ReadByte(0x1401)!=n.Before[n.Critical[n.GrowthCursor]].Id||memory.ReadByte(0x1D0)>4||
                memory.ReadByte(0xB7)!=(n.Phase==PcBattleRecoveryPhase.Bridge?0x1F:0x6C)||n.GraphicsDone!=((memory.ReadByte(0xB8)&0xC0)==0xC0)||n.Phase==PcBattleRecoveryPhase.Level&&memory.ReadWord(0x14E4)!=0x65)
                throw new InvalidDataException("Invalid recovery graphics continuation.");
        }
    }
}
