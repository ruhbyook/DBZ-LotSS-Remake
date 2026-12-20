using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private static PcNativeSelectedSkillRequest? FirstTurnSuccessor(PcBattleState battle,int index)
    {
        var following=index+1;
        if((uint)following<battle.Events.Count&&battle.Events[following].Kind==PcBattleEventKind.GroupAttack)following++;
        var request=battle.NativeSkills?.GetValueOrDefault(following);
        return request?.Group is{Ordinal:>0}?null:request;
    }

    private static PcNativeSelectedSkillRequest NativePresentationRequest(PcBattleState battle, int index, PcNativeHeaderPlayback saved)
    {
        if (!saved.FirstTurn)
            return battle.NativeSkills?.GetValueOrDefault(index) ?? throw new InvalidDataException("Native selection lost its captured request.");
        if ((uint)index >= battle.Events.Count || battle.Events[index] is not {Kind:PcBattleEventKind.ForcedCardTurn,EnemyActor:false} notice ||
            FirstTurnSuccessor(battle,index) is not {Header: {},EnemyAttacks:false} request ||
            request.Player != notice.Actor || request.Enemy != notice.Target || request.Action != notice.Action ||
            request.Party.Single(row=>row.Index==request.Player).Record.CardId != 80 || saved.SharedZoom is not null)
            throw new InvalidDataException("First-turn notice lost its captured following action.");
        return request;
    }

    private static PcNativeSelectionHeader NativePresentationHeader(PcNativeHeaderPlayback saved, PcNativeSelectedSkillRequest request)
        => saved.FirstTurn ? request.Header! with {VisualId=0xEA,FormattedValue=[]} : request.Header!;

    private bool TryBeginNativeFirstTurn(PcBattleState battle)
    {
        if (Content.NativeBattleGraphics is not {} module || Data.NativeBattleGraphics is not {} asset ||
            battle.Events[battle.EventCursor] is not {Kind:PcBattleEventKind.ForcedCardTurn,EnemyActor:false} notice ||
            FirstTurnSuccessor(battle,battle.EventCursor) is not {Header:{},EnemyAttacks:false} request ||
            request.Player!=notice.Actor || request.Enemy!=notice.Target || request.Action!=notice.Action ||
            request.Party.Single(row=>row.Index==request.Player).Record.CardId!=80 || battle.NativeGraphicsResidencyUnavailable is not null)
            return false;
        var resident=battle.NativeGraphicsResidency?.Graphics();var memory=resident?.CreateMemory();
        var clock4F=memory is null?unchecked((ushort)State.Ticks):(ushort)memory.ReadWord(0x4F);
        var clock51=memory is null?FrameCounter:(ushort)memory.ReadWord(0x51);
        var input=request.SelectionInput(clock4F,clock51);
        resident ??= EffectBattleEntryInitializer.Initialize(module.Data,input);
        var seed=resident.CreateMemory();seed.WriteByte(0x1D0,request.CaptionSpeed);seed.WriteByte(0x14ED,0x83);
        resident=new(seed.Bytes.Span,resident.CreateVideo(),resident.CopyScreens(),resident.CopyTiles());
        var first=request.Header with{VisualId=0xEA,FormattedValue=[]};var sounds=new List<byte>();
        var lifecycle=module.CreateSelection(input,resident,first.Input(clock4F,clock51),NativeSelectionCallbacks(module,sounds.Add),sounds.Add);
        battle.Presentation=new(){Event=battle.EventCursor,Frames=1,PlayerIdentity=NativeSelectedPlayerIdentity(request),
            EnemyIdentity=request.Enemies.Single(row=>row.Index==request.Enemy).Record.CardId,
            NativeHeader=new(asset.Sha256,request.Identity(),PcBattleGraphicsResidency.Capture(asset.Sha256,lifecycle.Capture()),clock4F,clock51){FirstTurn=true}};
        RegisterNativeSelectionSounds(sounds);
        return true;
    }
}
