using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed record PcTrainingCaptionPlayback(byte[] Memory,bool Result,int Script,int Steps=0)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]public byte Confirm {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]public byte Cancel {get;init;}
}
public sealed partial class PcSession
{
    // 05:9768/93A9 announce A4/A5 before Jump; 05:A3C8/A410 maps its result.
    // The shared native message runner owns lettering, waits and input gates.
    private bool BeginTrainingCaption(PcBattleState battle,PcBattlePresentation p,bool result)
    {
        if(Data.BattleUi?.Results is not{JumpTraining:true}||
            battle.SkillVisuals?.GetValueOrDefault(p.Event) is not{Scene:PcJumpTrainingContext.Scene,TrainingRank:{} rank} visual)return false;
        var e=battle.Events[p.Event];var script=result?TrainingResultScript(e,rank):0xA4+(e.EnemyActor?1:0);
        if(script<0)return false;
        var m=new EffectVmMemory(new byte[0x20000]);
        for(var i=0;i<Data.BattleUi.CombatTiles.Length;i++)m.WriteWord(0x3000+i*2,Data.BattleUi.CombatTiles[i]);
        m.WriteByte(0xD66,0x1D);m.WriteByte(0x61,2);m.WriteByte(0x1D6,128);m.WriteByte(0x1E7,visual.Flags);
        m.WriteWord(0x4F,unchecked((ushort)State.Ticks));m.WriteWord(0x51,FrameCounter);
        m.WriteByte(0x1401,p.PlayerIdentity);m.WriteByte(0x1441,p.EnemyIdentity);
        m.WriteByte(0x14C2,e.EnemyActor?1:0);m.WriteByte(0x14CD,rank);
        var scriptOwner=new EffectBattleVisualScript(BattleResultMessageData(),m);scriptOwner.InitializeBattleTable();scriptOwner.StartSelected(script);
        if(script==0xA7){var value=(p.EnemyIdentity-85)&255;if(value==0)value=1;var doubled=(value*2)&255;new EffectBattleResultNumber(m).FormatValue((doubled*5)&255);}
        p.TrainingCaption=new(m.Bytes.ToArray(),result,script);return true;
    }
    public static int TrainingResultScript(PcBattleEvent e,int rank)
    {
        if(e.Ko)return e.EnemyActor?0xA7:-1;
        var index=e.Missed||rank==0?0:rank==1||e.Damage==0?1:rank==4?3:2;
        return new[]{0xA9,0xAA,0xAB,0xAC,0xAB,0xAA,0xA9}[index+(e.EnemyActor?3:0)];
    }
    private PcBattleEvent? TickTrainingCaption(PcBattleState battle,PcBattlePresentation p)
    {
        var saved=p.TrainingCaption!;if(saved.Steps>=4096)throw new InvalidDataException("Training caption exceeded its source message bound.");
        var m=new EffectVmMemory(saved.Memory);var messages=new EffectBattleMessages(BattleResultMessageData(),m);
        messages.SetInput(saved.Confirm,saved.Cancel);messages.ExecuteTick();
        m.WriteWord(0x4F,m.ReadWord(0x4F)+1);m.WriteWord(0x51,m.ReadWord(0x51)+1);
        if(!messages.Active){p.TrainingCaption=null;if(saved.Result){battle.Presentation=null;return AdvanceEvent();}return null;}
        p.TrainingCaption=saved with{Memory=m.Bytes.ToArray(),Steps=saved.Steps+1,Confirm=0,Cancel=0};return null;
    }
    private static void RepairTrainingCaption(PcContent content,PcSave state)
    {
        if(state.Battle?.Presentation is not{TrainingCaption:{Memory:{Length:0x20000}} c} p || c.Memory[0xD66]!=0)return;
        ValidateTrainingCaption(content,state,allowLegacyWindow:true);
        // Old messages began with the menu-window type0. Reopen only this
        // caption under source05:816E's battle type1D; combat is already committed.
        new PcSession(content,state).BeginTrainingCaption(state.Battle,p,c.Result);
    }

    private static void ValidateTrainingCaption(PcContent content,PcSave s,bool allowLegacyWindow=false)
    {
        if(s.Battle?.Presentation?.TrainingCaption is not{} c)return;
        var b=s.Battle;var p=b.Presentation;
        if(content.Data.BattleUi?.Results is not{JumpTraining:true}||c.Memory is not{Length:0x20000}||c.Steps is <0 or >=4096||
            (c.Confirm!=0&&c.Confirm!=128)||(c.Cancel!=0&&c.Cancel!=128)||
            p.NativeHeader is not null||p.NativeResult is not null||p.NativeSkill is not null||p.NativeGraphics is not null||
            (uint)p.Event>=b.Events.Count||p.Event!=b.EventCursor||
            b.SkillVisuals?.GetValueOrDefault(p.Event) is not{Scene:PcJumpTrainingContext.Scene,TrainingRank:<=4} visual||
            (!JumpTrainingOwner(s)&&!GravityTrainingPresentationOwner(s))||
            c.Script!=(c.Result?TrainingResultScript(b.Events[p.Event],visual.TrainingRank!.Value):0xA4+(b.Events[p.Event].EnemyActor?1:0))||
            p.Frame!=(c.Result?p.Frames-1:0))throw new InvalidDataException("Invalid native training caption owner.");
        var m=new EffectVmMemory(c.Memory);
        if((m.ReadByte(0xD66)!=0x1D&&!(allowLegacyWindow&&m.ReadByte(0xD66)==0))||m.ReadByte(0x71B)<128||m.ReadWord(0x14E4)!=c.Script||m.ReadWord(0x738)!=0xD79E||m.ReadByte(0x73A)!=7||
            m.ReadByte(0x1401)!=p.PlayerIdentity||m.ReadByte(0x1441)!=p.EnemyIdentity||m.ReadByte(0x1D6)!=128||m.ReadByte(0x1E7)!=visual.Flags||m.ReadByte(0x72E)!=0)
            throw new InvalidDataException("Invalid native training message state.");
    }
}
