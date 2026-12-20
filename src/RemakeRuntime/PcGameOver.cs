using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public enum PcGameOverPhase { Warning, Lettering, Hold, Entrance }
public sealed class PcGameOverState
{
    public PcGameOverPhase Phase { get; set; }
    public int Selector { get; set; }
    public int Frame { get; set; }
    public bool Confirm { get; set; }
    public bool Cancel { get; set; }
    public int Map { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public bool FieldTrap { get; set; }
    public int Encounter { get; set; }
    public int Round { get; set; }
    public int WarningPage { get; set; }
    public int WarningSteps { get; set; }
    public byte Speed { get; set; }
    public PcRaditzSpInput[] Inputs { get; set; }=[];
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcGameOverEntranceState? Entrance { get; set; }
}
public sealed partial class PcSave
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcGameOverState? GameOver { get; set; }
}
public sealed partial class PcSession
{
    public bool GameOverActive=>State.GameOver is not null;
    private bool GameOverTrapReady=>SearchDefeated&&State.Dialogue is null&&State.Story is{Scene:null,RemainingTicks:0}&&!StoryNeedsTicks;
    public bool GameOverLossReady=>!SaiyanAmbushActive&&(GameOverTrapReady||EmptyGuruDeparture(State)||State.Phase==PcPhase.Defeat&&State.Dialogue is null&&State.Battle is{} b&&
        b.EventCursor==b.Events.Count&&b.Presentation is null&&b.RewardReceipt is null&&b.ScouterScan is null&&
        !DendeRecoveryActive&&!BattleRecoveryActive&&!ItemActivationActive&&!CanCompletePiccoloTraining&&!CanCompleteGravityAttempt&&!CanCompleteKingKaiAttempt&&
        !CanReturnFromNailLoss&&!CanReturnFromSaiyanContactLoss&&!CanReturnFromTrainingLoss);
    public bool CanBeginGameOver=>!GameOverActive&&GameOverLossReady&&Data.GameOver is not null;
    private bool GameOverNamekWarning=>State.Phase==PcPhase.Defeat&&State.Battle is{Encounter:0x26} b&&
        ((b.Enemies.SingleOrDefault(p=>p.FormationSlot==1)?.ToRecord(Data).SlotFlags??0) &
         (b.Enemies.SingleOrDefault(p=>p.FormationSlot==2)?.ToRecord(Data).SlotFlags??0) & 0x40)==0;
    private int GameOverSelector()
    {
        var flags=BattleVisualFlags;if((flags&0x10)!=0)return 2;if((flags&1)==0)return 0;
        var enemy=State.Battle?.Enemies.SingleOrDefault(p=>p.FormationSlot==0)?.Id??State.EnemyCardIdentities[0];
        return enemy switch{0x35 or 0x63=>2,0x36=>3,0x37 or 0x64=>4,0x38 or 0x68=>5,0x4B=>1,_=>2};
    }
    public void BeginGameOver()
    {
        if(!CanBeginGameOver)throw new InvalidOperationException("No completed original loss is ready.");
        State.GameOver=new(){Phase=GameOverNamekWarning?PcGameOverPhase.Warning:PcGameOverPhase.Lettering,
            Selector=GameOverSelector(),Map=State.Map,X=State.X,Y=State.Y,FieldTrap=SearchDefeated,
            Encounter=State.Battle?.Encounter??0,Round=State.Battle?.Round??0,Speed=checked((byte)TextSpeed)};
        if(State.GameOver.Phase!=PcGameOverPhase.Warning)BeginGameOverEntrance(State.GameOver);
    }
    private void BeginGameOverEntrance(PcGameOverState n)
    {
        if(Data.GameOver?.Prelude is null){n.Phase=PcGameOverPhase.Lettering;return;}
        n.Phase=PcGameOverPhase.Entrance;n.Entrance=PcGameOverEntranceState.Begin(State.AttackRandom,State.Ticks);
        State.AttackRandom=n.Entrance.Particles.Random;
    }
    public static EffectVmMemory StartGameOverWarning(IEffectGraphicsData data,byte speed,int page)
    {
        if(speed>4||page is<0 or>1)throw new InvalidDataException("Invalid source GameOver warning setting.");
        var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x1D0,speed);memory.WriteByte(0x61,2);
        memory.WriteByte(0x25,4);memory.WriteByte(0x27,2);memory.WriteByte(0xD66,0x1D);memory.WriteByte(0xB6,5);
        new EffectMessageWindows(data,memory).Redraw();var script=new EffectBattleVisualScript(data,memory);
        script.InitializeBattleTable();script.StartSelected(0x107+page);return memory;
    }
    private EffectVmMemory ReplayGameOverWarning(PcGameOverState n)
    {
        var data=new EffectGraphicsData(Data.GameOver!.WarningResources);var memory=StartGameOverWarning(data,n.Speed,n.WarningPage);
        var messages=new EffectBattleMessages(data,memory,sound:_=>{});
        for(var tick=0;tick<n.WarningSteps;tick++)
        {
            if(!messages.Active)throw new InvalidDataException("Saved GameOver warning passed its source completion.");
            var input=n.Inputs.FirstOrDefault(i=>i.Step==tick);memory.WriteWord(0x4F,tick);memory.WriteWord(0x51,tick);
            if(messages.PendingGate is not null&&input is null)throw new InvalidDataException("Saved warning skipped a source confirmation.");
            messages.SetInput(input?.Confirm??0,input?.Cancel??0);messages.ExecuteTick();
        }
        return memory;
    }
    public void ConfirmGameOverWarning(bool cancel=false)
    {var n=State.GameOver??throw new InvalidOperationException("No GameOver is active.");if(n.Phase!=PcGameOverPhase.Warning)return;if(cancel)n.Cancel=true;else n.Confirm=true;}
    public void TickGameOver(bool confirm=false,bool cancel=false)
    {
        var n=State.GameOver??throw new InvalidOperationException("No original GameOver is active.");
        if(n.Entrance?.ManualWait!=true)State.Ticks++;
        confirm|=n.Confirm;cancel|=n.Cancel;n.Confirm=n.Cancel=false;
        if(n.Phase==PcGameOverPhase.Warning)
        {
            var data=new EffectGraphicsData(Data.GameOver!.WarningResources);var memory=ReplayGameOverWarning(n);var messages=new EffectBattleMessages(data,memory,sound:_=>{});
            if(messages.PendingGate is not null&&!confirm&&!cancel)return;
            if(confirm||cancel)n.Inputs=[..n.Inputs,new(n.WarningSteps,confirm?(byte)128:(byte)0,cancel?(byte)128:(byte)0)];
            messages.SetInput(confirm?(byte)128:(byte)0,cancel?(byte)128:(byte)0);messages.ExecuteTick();n.WarningSteps++;
            if(!messages.Active)
            {
                n.Inputs=[];n.WarningSteps=0;
                if(n.WarningPage++==1){n.WarningPage=0;BeginGameOverEntrance(n);}
            }
            return;
        }
        if(n.Entrance is{} entrance)
        {
            entrance.Advance(Content.GameOverEntranceArtwork().Sine);
            State.AttackRandom=entrance.Particles.Random;
            if(n.Phase==PcGameOverPhase.Entrance)
            {if(entrance.Frames==641)n.Phase=PcGameOverPhase.Lettering;return;}
            if(n.Phase==PcGameOverPhase.Lettering&&++n.Frame==43)n.Phase=PcGameOverPhase.Hold;
            return;
        }
        // A/B/Start do not leave the original unconditional A7B9 loop.
        if(n.Phase==PcGameOverPhase.Lettering&&++n.Frame==43)n.Phase=PcGameOverPhase.Hold;
    }
    public byte[] RenderGameOver(PcBattleUiSelection? selection=null)
    {
        var n=State.GameOver??throw new InvalidOperationException("No original GameOver is active.");
        if(n.Phase==PcGameOverPhase.Warning)
        {
            var result=PcBattleUiRenderer.Render(this,selection??new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
            var memory=ReplayGameOverWarning(n);var data=new EffectGraphicsData(Data.GameOver!.WarningResources);
            if(new EffectBattleMessages(data,memory).PendingGate is not null){memory.WriteWord(0x4F,unchecked((ushort)State.Ticks));new EffectBattleMessages(data,memory).ExecuteTick();}
            var tiles=Enumerable.Range(0,1024).Select(i=>(ushort)memory.ReadWord(0x3000+i*2)).ToArray();
            PcBattleUiRenderer.Rasterize(Data.BattleUi!,tiles,result,scrollY:8,mode0:true);return result;
        }
        var output=new byte[256*239*4];for(var i=3;i<output.Length;i+=4)output[i]=255;
        var pixels=n.Entrance is{} entrance?PcGameOverEntranceRenderer.Render(Content.GameOverEntranceArtwork(),entrance,n.Selector,
            entrance.Frames>=641?Content.GameOverPixels(n.Selector,n.Frame):null):Content.GameOverPixels(n.Selector,n.Frame);
        pixels.CopyTo(output,0);return output;
    }
    private static void ValidateGameOver(PcSession game)
    {
        var s=game.State;if(s.GameOver is not{} n)return;
        if(game.Data.GameOver is null||!game.GameOverLossReady||!Enum.IsDefined(n.Phase)||n.Selector!=game.GameOverSelector()||n.Map!=s.Map||n.X!=s.X||n.Y!=s.Y||n.FieldTrap!=game.SearchDefeated||n.Encounter!=(s.Battle?.Encounter??0)||n.Round!=(s.Battle?.Round??0)||
            n.Speed>4||n.Frame is<0 or>43||n.Phase==PcGameOverPhase.Hold&&n.Frame!=43||n.Phase!=PcGameOverPhase.Hold&&n.Frame==43||n.WarningPage is<0 or>1||n.WarningSteps is<0 or>2048||n.Inputs is null||n.Inputs.Length>n.WarningSteps||
            n.Inputs.Any(i=>i is null||i.Step<0||i.Step>=n.WarningSteps||i.Confirm is not(0 or 128)||i.Cancel is not(0 or 128)||(i.Confirm|i.Cancel)==0)||!n.Inputs.Select(i=>i.Step).SequenceEqual(n.Inputs.Select(i=>i.Step).Distinct().Order())||
            n.Phase==PcGameOverPhase.Warning&&(!game.GameOverNamekWarning||n.Frame!=0)||n.Phase!=PcGameOverPhase.Warning&&(n.WarningPage!=0||n.WarningSteps!=0||n.Inputs.Length!=0||n.Confirm||n.Cancel))
            throw new InvalidDataException("Invalid saved GameOver presentation.");
        if(n.Phase==PcGameOverPhase.Entrance&&n.Entrance is null||n.Entrance is not null&&game.Data.GameOver.Prelude is null)
            throw new InvalidDataException("Missing native GameOver entrance owner/assets.");
        n.Entrance?.Validate(n,s,game.Content.GameOverEntranceArtwork());
        if(n.Phase==PcGameOverPhase.Warning&&new EffectBattleMessages(new EffectGraphicsData(game.Data.GameOver.WarningResources),game.ReplayGameOverWarning(n)).Active==false)
            throw new InvalidDataException("Completed warning retained its modal owner.");
    }
}
