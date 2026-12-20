namespace DbzLotss.RemakeRuntime;

public sealed class PcScouterEffect
{
    public int Item { get; set; }
    public byte Counter { get; set; }
}
public enum PcScouterPhase { Opening,Counting,Reading,Overload,Broken }
public sealed record PcScouterTarget(int Slot,int Identity,long Power);
public sealed class PcScouterScan
{
    public PcScouterPhase Phase { get; set; }
    public int Remaining { get; set; }=48;
    public List<PcScouterTarget> Targets { get; set; }=[];
    public int Cursor { get; set; }
    public long Reading { get; set; }
}
public static class PcScouterRules
{
    // Original02:D314 increments only on ordinary encounter events.
    public static byte Advance(int item,byte counter)
    {
        if(counter<128)return counter;
        var value=(byte)(counter+1);return(value&7)>=(item==16?4:7)?(byte)0:value;
    }
    public static int Limit(int item)=>item switch{16=>22000,17=>300000,_=>throw new ArgumentException("Unknown Scouter.")};
    // 01:E735 compares the high and middle bytes, deliberately ignoring
    // the low byte at each threshold. E769 supplies these nine increments.
    public static int Increment(long power)=>power switch
    {>=0x4C0000=>44444,>=0x0F0000=>33333,>=0x080000=>7777,>=0x020000=>3333,>=0x00C300=>777,>=0x002700=>333,>=0x001400=>88,>=0x000400=>22,_=>5};
}
public sealed partial class PcSession
{
    public bool ScouterActive=>State.Scouter is{Counter:>=128};
    public bool ScouterScanning=>State.Phase==PcPhase.Battle&&State.Battle?.ScouterScan is not null;
    public bool CanUseBattleScouter(int slot) => CanOpenBattleItems &&
        (uint)slot < State.Inventory.Count && State.Inventory[slot].Id is 16 or 17;

    private PcBattleItemResult UseBattleScouter(int slot)
    {
        if (!CanUseBattleScouter(slot)) throw new ArgumentException("Choose an available Scouter card.");
        var candidate = new PcSession(Content, System.Text.Json.JsonSerializer.Deserialize<PcSave>(Save())!);
        var item = candidate.State.Inventory[slot].Id;
        // Original battle item activation leaves the same 81/item lifetime as
        // field activation, and reads the enemies already in this battle.
        candidate.State.Scouter = new() { Item = item, Counter = 129 };
        candidate.State.Inventory.RemoveAt(slot);
        candidate.State.Battle!.ScouterScan = new();
        State = candidate.State;
        return new(item, -1, 0, 0, 0, 0);
    }

    public void TickScouter()
    {
        if(!ScouterScanning||State.Dialogue is not null)throw new InvalidOperationException("No automatic Scouter scan is ready.");
        var scan=State.Battle!.ScouterScan!;
        // Older saves froze on Broken with Remaining0. Preserve those bytes
        // when loading; their first service begins a fresh full native wait.
        if(scan.Phase==PcScouterPhase.Broken&&scan.Remaining==0)scan.Remaining=97;
        State.Ticks++;
        switch(scan.Phase)
        {
            case PcScouterPhase.Opening:
                if(--scan.Remaining!=0)return;
                // Chapter owners may finish materializing enemies after
                // BeginBattleCore. Read their final occupied records now.
                scan.Targets=State.Battle.Enemies.Where(p=>p.Hp>0&&!p.Unavailable&&p.BattlePresent).OrderBy(p=>p.FormationSlot).Select(p=>new PcScouterTarget(p.FormationSlot,p.Id,p.Bp)).ToList();
                if(scan.Targets.Count==0){State.Battle.ScouterScan=null;return;}
                scan.Phase=PcScouterPhase.Counting;break;
            case PcScouterPhase.Counting:
                var power=scan.Targets[scan.Cursor].Power;var next=scan.Reading+PcScouterRules.Increment(power);scan.Reading=Math.Min(power,next);
                var limit=PcScouterRules.Limit(State.Scouter!.Item);
                // F410 overloads strictly above the limit, not at equality.
                if(scan.Reading>limit){scan.Reading=limit-1;scan.Phase=PcScouterPhase.Overload;scan.Remaining=49;}
                else if(next>power){scan.Phase=PcScouterPhase.Reading;scan.Remaining=48;}
                break;
            case PcScouterPhase.Reading:
                if(--scan.Remaining!=0)return;
                if(++scan.Cursor==scan.Targets.Count){State.Battle.ScouterScan=null;return;}
                scan.Reading=0;scan.Phase=PcScouterPhase.Counting;break;
            case PcScouterPhase.Overload:
                // DD54 waits48, then E83A performs one setup frame.
                if(--scan.Remaining==0){scan.Phase=PcScouterPhase.Broken;scan.Remaining=97;}break;
            case PcScouterPhase.Broken:
                // E86A waits96, then E871 clears the effect on its own tick.
                if(--scan.Remaining==0)ConfirmBrokenScouter();break;
        }
    }
    public void ConfirmBrokenScouter()
    {
        if(State.Battle?.ScouterScan is not{Phase:PcScouterPhase.Broken})throw new InvalidOperationException("No broken Scouter message.");
        State.Scouter=null;State.Battle.ScouterScan=null;
    }
    private static void ValidateScouter(PcSave state)
    {
        if(state.Scouter is{} effect&&(effect.Item is not(16 or 17)||effect.Counter!=0&&
            !(effect.Counter==128&&state.ItemActivation is{Context:PcPhase.Field} activation&&activation.Item==effect.Item)&&
            (effect.Counter<129||effect.Counter>(effect.Item==16?131:134))))
            throw new InvalidDataException("Invalid retained Scouter lifetime.");
        var battles=new[]{state.Battle,state.Story?.Saiyan?.SuspendedBattle,state.Story?.Saiyan?.Vegeta?.RetainedBattle,state.Story?.Frieza?.Combat?.SuspendedBattle,state.Story?.ThirdFrieza?.SuspendedBattle}.Where(b=>b is not null).Distinct();
        foreach(var battle in battles)
        {
            if(battle!.ScouterScan is not{} scan)continue;
            if(battle==state.Battle&&state.Phase!=PcPhase.Battle)throw new InvalidDataException("Scouter scan outside battle planning.");
            if(state.Scouter is not{Counter:>=128} scanner||!Enum.IsDefined(scan.Phase)||scan.Targets is null||scan.Reading<0||scan.Targets.Count>5||scan.Targets.Select(t=>t.Slot).Distinct().Count()!=scan.Targets.Count||scan.Targets.Any(t=>!battle.Enemies.Any(e=>e.FormationSlot==t.Slot&&e.Id==t.Identity&&e.Bp==t.Power)||t.Power is <0 or >999999999))
                throw new InvalidDataException("Invalid retained Scouter scan.");
            if(scan.Phase==PcScouterPhase.Opening)
            {if(scan.Remaining is <1 or >48||scan.Cursor!=0||scan.Reading!=0||scan.Targets.Count!=0)throw new InvalidDataException("Invalid Scouter opening.");continue;}
            if(!scan.Targets.Select(t=>t.Slot).SequenceEqual(battle.Enemies.Where(e=>e.Hp>0&&!e.Unavailable&&e.BattlePresent).OrderBy(e=>e.FormationSlot).Select(e=>e.FormationSlot)))throw new InvalidDataException("Scouter scan lost an occupied slot.");
            if((uint)scan.Cursor>=scan.Targets.Count)throw new InvalidDataException("Invalid Scouter target.");
            var target=scan.Targets[scan.Cursor];var limit=PcScouterRules.Limit(scanner.Item);
            var valid=scan.Phase switch
            {
                PcScouterPhase.Counting=>scan.Remaining==0&&scan.Reading<=target.Power&&scan.Reading<=limit,
                PcScouterPhase.Reading=>scan.Remaining is >=1 and <=48&&scan.Reading==target.Power&&target.Power<=limit,
                PcScouterPhase.Overload=>scan.Remaining is >=1 and <=96&&scan.Reading==limit-1&&target.Power>limit,
                PcScouterPhase.Broken=>scan.Remaining is >=0 and <=97&&scan.Reading==limit-1&&target.Power>limit,
                _=>false
            };
            if(!valid)throw new InvalidDataException("Invalid Scouter reading/timer.");
        }
    }
}
