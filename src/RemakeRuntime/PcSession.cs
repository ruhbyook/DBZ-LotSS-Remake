using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public enum PcPhase { Field, Battle, Victory, Defeat, TrainingTimeout }
public sealed class PcFighter
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcModForm? ActiveForm { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int NamekHpBonus { get; set; }
    internal int FormHp(int hp)=>Math.Min(65535,hp+NamekHpBonus+(ActiveForm?.Hp ?? 0));
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ZoneEnemy { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int ZoneTurn { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? CopyOrigin {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? BodyChangeOrigin {get;set;}
    public byte? PowerCard { get; set; }
    public PcKaiokenState? Kaioken { get; set; }
    public long? BattlePowerBackup { get; set; }
    public byte? BattleDefense { get; set; }
    public byte? BattleFavorite { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte? BattleRage { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte? BodyFlags { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool BattlePresent => BodyFlags is null||(BodyFlags.Value&64)!=0;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsVegetaSupport => Id==74||BodyChangeOrigin==74;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool CanReceiveOrders => Curve != 12 && Id != 74 && !Unavailable;
    public bool Unavailable { get; set; }
    public int Id { get; set; }
    public int? RosterIdentity { get; set; }
    public int FormationSlot { get; set; } = -1;
    public int? Curve { get; set; }
    public int Level { get; set; } = 1;
    public int Experience { get; set; }
    public int Hp { get; set; }
    public int Ki { get; set; }
    public long Bp { get; set; }
    public int MaxHp { get; set; }
    public int MaxKi { get; set; }
    public byte Status { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte QueuedAction { get; set; }
    public byte ActionCursor { get; set; }
    public byte StatusGate { get; set; }
    public byte Attack { get; set; }
    public byte Defense { get; set; }
    public byte Style { get; set; }
    public static PcFighter Create(PcGameData data, int id, int? curve = null, int level = 1)
    {
        var record = data.CreateActor(id, curve, level);
        return new() { Id = id, Curve = curve, Level = record.Level, Experience = curve is {} c ? data.Curves.Single(v => v.Id == c).Levels.Single(l => l.Level == level).Experience : 0, Hp = record.CurrentHp, Ki = record.CurrentKi,
            MaxHp = record.MaxHp, MaxKi = record.MaxKi, Bp = record.BaseBattlePower };
    }
    public BattleRecord ToRecord(PcGameData data)
    {
        if (data.ZoneOpponent(this) is {} opponent) data = opponent.View.Value;
        var record = BodyChangeOrigin is not null
            ? new BattleRecord {SlotFlags=Curve.HasValue?(byte)0xC0:(byte)0x40,Level=checked((byte)Level),
                Defense=data.Actor(Id).Defense,DefenseScale=data.Actor(Id).Defense,FavoriteCardStyle=checked((byte)data.Actor(Id).Favorite),
                PriorityValue=checked((byte)(Curve is{} curve?data.Curves.SingleOrDefault(c=>c.Id==curve)?.Levels.FirstOrDefault(l=>l.Level==Level)?.Rage??data.Actor(Id).Rage:data.Actor(Id).Rage))}
            : Curve is null&&BattleRage is not null&&data.Actor(PcGiantForms.NormalIdentity(Id)).Hp==0
            ? new BattleRecord { SlotFlags=0x40,Level=checked((byte)Level),Defense=data.Actor(Id).Defense,DefenseScale=data.Actor(Id).Defense,FavoriteCardStyle=checked((byte)data.Actor(Id).Favorite) }
            : Curve == 12 && Id == 84 && Level == 0
            ? new BattleRecord { SlotFlags = 0xC0, Level = 0, PriorityValue = 1 }
            : data.CreateActor(PcGiantForms.NormalIdentity(Id), Curve is >=8 and <=10?null:Curve, Level);
        if(Curve is >=8 and <=10){record.SlotFlags=0xC0;record.Level=checked((byte)Level);}
        if(CopyOrigin is not null)record.Level=checked((byte)Level);
        if(BodyFlags is{} bodyFlags)record.SlotFlags=bodyFlags;
        if(PowerCard is{} powerCard)record.SlotFlags|=(byte)(powerCard==6?0x24:0x20);
        record.CardId=record.QueuedCardId=checked((byte)Id);if(PcGiantForms.IsGiant(Id)&&CopyOrigin is null)record.SlotFlags|=2;
        if (Hp == 0 || Unavailable) record.SlotFlags &= 0xBF;
        record.OriginalRosterIndex = checked((byte)(RosterIdentity ?? Curve ?? 0));
        if(BattleDefense is {} defense)record.Defense=record.DefenseScale=defense;
        if(BattleFavorite is {} favorite)record.FavoriteCardStyle=favorite;
        if(BattleRage is{} rage)record.PriorityValue=rage;
        record.ActionId = QueuedAction; record.ActionCursor = ActionCursor; record.OriginalStatusGate = StatusGate;
        record.CurrentHp = Hp; record.CurrentKi = Ki; record.BaseBattlePower = Bp;
        record.MaxHp = MaxHp; record.MaxKi = MaxKi; record.StatusCounter = Status;
        record.CardAttack = Attack; record.CardDefense = Defense; record.Mode = Style;
        record.EffectiveBattlePower = CardBattlePower.CalculateEffectiveBattlePower(record);
        return record;
    }
}
public sealed record PcCard(byte Attack, byte Defense, byte Style);
public sealed record PcOrder(int Player, int Card, int Skill, int Target);
public enum PcBattleEventKind { Damage, Grab, StatusSkipped, HoldDamage, Sacrifice, SolarFlare, SelfDestruct, Transformation, TailCut, FollowUp, PowerBoost, PowerRestored, SupportArrival, EscapeAttempt, EnemyEscape, Pursuit, TimeFreeze, StoryDeparture, BodySwitch, Frog, Paralysis, DefenseBoost, HpDrain, PsychoBeam, SuperSaiyan, SpiritCharge, SpiritThrow, KiDrain, ItemDrop, GohanFear, GohanRage, GroupAttack, Counterattack, GohanSupport, YajirobeSupport, CardRefused, CardTransfer, ForcedCardTurn, Copy, NappaSacrifice }
public enum PcRaditzStage { Free, GrabQueued, Held, Released }
public sealed record PcBattleEvent(int Actor, bool EnemyActor, int Target, int Action, int Damage, bool Missed, bool Ko,
    PcBattleEventKind Kind = PcBattleEventKind.Damage);
public sealed partial class PcBattleState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int,PcPhysicalVisual>? PhysicalVisuals { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int,PcSkillVisual>? SkillVisuals { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int,PcSuperSaiyanVisual>? SuperSaiyanVisuals {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcBattlePresentation? Presentation { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte GohanState { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte CardTransferState { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MoonPending { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte GohanSupportFlags { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? YajirobeTarget { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcScouterScan? ScouterScan { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleRewardReceipt? RewardReceipt { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? LegacyRewardExperience {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSpiritBombState? SpiritBomb { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte SpiritRescanKey { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte EnemyOnceFlags { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte EnemyAdaptiveFlags { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public HashSet<int>? EnemyPowerBoosted { get; set; }
    public HashSet<int> EscapedSlots { get; set; } = [];
    public byte EscapePowerHighByte { get; set; }
    public byte RetainedAttackModifier { get; set; }
    public bool VegetaSupportUsed { get; set; }
    public bool SupportDisplacedChild { get; set; }
    public HashSet<int> AcidTargets { get; set; } = [];
    public PcRaditzStage RaditzStage { get; set; }
    public int? Holder { get; set; }
    public byte RepeatedSide { get; set; } = 255;
    public ushort RepeatedTarget { get; set; }
    public byte RepeatedCount { get; set; }
    public int Encounter { get; set; }
    public int Round { get; set; } = 1;
    public HashSet<int> UsedCards { get; set; } = [];
    public List<PcFighter> Enemies { get; set; } = [];
    public List<PcBattleEvent> Events { get; set; } = [];
    public int EventCursor { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool RunFailureLatched { get; set; }
    public bool RewardsGranted { get; set; }
}
public sealed partial class PcSave
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcLegacyImport? LegacyImport { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte? TextSpeed { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcRadarState? Radar { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSearchObjectChanges? SearchObjects { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcRadarOrigin? RadarOrigin { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte EncounterAvoidance { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcCardUtilityState? CardUtility { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldTravel? FieldTravel { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool TestAssisted { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcScouterEffect? Scouter { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFirstFriezaField? FirstFriezaField { get; set; }
    public PcGuruRoomState? GuruRoom { get; set; }
    public PcNamekPiccoloField? PiccoloField { get; set; }
    public PcGokuShipFieldState? GokuShipField { get; set; }
    public byte[]? StoredGravityWins { get; set; }
    public PcNamekCaveBoulderState? CaveBoulder { get; set; }
    public PcNamekFieldState? NamekField { get; set; }
    public PcSaiyanState? SaiyanField { get; set; }
    public string Format { get; set; } = "lotss-pc-save-1";
    public PcNamekCaveProgress? CaveProgress { get; set; }
    public string Content { get; set; } = "";
    public PcPhase Phase { get; set; }
    public int Map { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Facing { get; set; }
    public int? WorldPlayerGroup { get; set; }
    public bool Flying { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldFlight? FieldFlight { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ushort? FrameCounterOffset { get; set; }
    public long Ticks { get; set; }
    public long LastMovedTick { get; set; } = -1;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public long? FastFlightTick { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldFlightMotion? FlightMotion { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekChaseField? ChaseField { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcLateFriezaField? LateFriezaField { get; set; }
    public byte EncounterDelay { get; set; } = 59;
    public byte EncounterRate { get; set; }
    public int Region { get; set; }
    public int Zeni { get; set; }
    public ushort AttackRandom { get; set; }
    public ushort DefenseRandom { get; set; }
    public byte KingKaiStage { get; set; }
    public byte KingKaiCardsUsed { get; set; }
    public PcKingKaiMenu KingKaiMenu { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int TrainingStopChoice { get; set; }
    public PcFighter? TrainingOpponent { get; set; }
    public byte TrainingLosses { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcTrainingAllowance? TrainingAllowance { get; set; }
    public List<PcFighter> StoredParty { get; set; } = [];
    public List<PcFighter> Party { get; set; } = [];
    public List<PcCard> Hand { get; set; } = [];
    public int[] EnemyCardIdentities { get; set; } = new int[5];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? FieldClockOffset { get; set; }
    public PcBattleState? Battle { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool CardExchangeRoomOpen { get; set; }
    public int? RoomDoor { get; set; }
    public PcDialogueState? Dialogue { get; set; }
    public List<PcInventoryItem> Inventory { get; set; } = [];
    public int? PendingFieldScript { get; set; }
    public PcStoryState? Story { get; set; }
    public HashSet<string> StoryFlags { get; set; } = [];
}

// Owns PC game state. All transitions are explicit C# operations over named
// fields; no WRAM, original CPU, PPU/SPC registers or instruction interpreter.
public sealed partial class PcSession
{
    public PcContent Content { get; }
    public PcGameData Data => cardPreview ?? ModOpponent?.View.Value ?? Content.Data;
    public PcSave State { get; private set; }
    public bool CampaignPortComplete => false;
    private PcSession(PcContent content, PcSave state) { Content = content; State = state; }

    // Power-on clears both original random words. Nonzero explicit seeds retain development fixture behavior.
    public static PcSession New(PcContent content, ushort seed = 0, bool skipOpening = false)
    {
        var state = new PcSave { Content = content.Identity, FrameCounterOffset=0, RadarOrigin=new(), FieldEncounterCount=0, AttackRandom = seed, DefenseRandom = seed==0?(ushort)0:(ushort)(seed ^ 0xA537),
            Party = [PcFighter.Create(content.Data, 0, 0), PcFighter.Create(content.Data, 1, 2)], Flying = false };
        var spawn = content.Data.InitialSpawn;
        state.Map = spawn.Map; state.X = spawn.X; state.Y = spawn.Y; state.Facing = spawn.Facing;
        var session = new PcSession(content, state); session.SeedFieldTravel(state.Map); session.RefillHand();
        if(!skipOpening && content.ModStory?.Saga.Opening is {} opening)
        {
            session.TravelMod(opening.Map,null);
            state.Party.Clear();
            session.SwitchTeam(opening.Team);
            if(opening.Event is {} key)
            {
                state.ModEvent=new(){Id=key};
                session.EnterModStep(state.ModEvent);
            }
            return session;
        }
        skipOpening |= content.Mod?.SkipOpening ?? false;
        if(!skipOpening&&content.Data.Opening is not null)session.BeginOpening();
        else if(!skipOpening&&content.Data.Messages.Any(m=>m.Id==0x2F))session.StartMessage(0x2F);
        if (skipOpening && content.Mod?.IntroScript is {} intro) session.StartMessage(intro);
        return session;
    }

    private OriginalRandomState Random() => new(State.AttackRandom, State.DefenseRandom);
    private void Keep(OriginalRandomState random) { State.AttackRandom = random.Attack; State.DefenseRandom = random.Defense; }
    private void RefillHand()
    {
        var random = Random(); State.Hand.Clear();
        for (var i = 0; i < 5; i++)
        { var c = random.GenerateCompactCard(Data.HandProfile,CardStyleSeed); State.Hand.Add(new(c.Attack, c.Defense, c.Mode)); }
        Keep(random);
    }

    public bool Move(int dx, int dy, bool fastFlight = false)
    {
        var before = State.Ticks;
        var moved = MoveStep(dx, dy, fastFlight);
        // Existing mechanics callers request explicit steps, including idle0/0.
        if (State.Ticks != before) State.FlightMotion = null;
        return moved;
    }

    private bool MoveStep(int dx, int dy, bool fastFlight = false, Action? afterMovement = null)
    {
        if (dx is < -1 or > 1 || dy is < -1 or > 1) throw new ArgumentOutOfRangeException(nameof(dx));
        if(ContentModuleActive||HandChangeActive||ItemActivationActive||FullBagGiftActive)return false;
        gokuShipExitRequested=false;
        if(NamekCaveBoulderActive){TickNamekCaveBoulder(dx,dy);return true;}
        if (FieldFlightActive || RadarActive || HandChangeActive || CardUtilityActive || State.Phase != PcPhase.Field || State.Dialogue is not null || State.PendingFieldScript is not null || State.Story is not null) return false;
        if (State.ModLocation != null) return MoveMod(dx,dy,fastFlight,afterMovement);
        RepairPrematureCargoFlag();
        if(TryBeginNamekCaveBoulder()){TickNamekCaveBoulder(dx,dy);return true;}
        InitializeFieldEncounterRegion();
        State.Ticks++;AdvanceNamekFieldCounter();
        State.FastFlightTick = State.Flying && fastFlight ? State.Ticks : null;
        UpdateEarthReadiness();
        if(TryRaditzLevelEvent()||TryNailDoubleFieldEvent()||TryFinalFieldTrigger()||TryGuruFieldEvent()||TryRejoinVegeta()||TryNamekFieldEvent())return true;
        var direction = dx > 0 ? 3 : dx < 0 ? 2 : dy > 0 ? 0 : dy < 0 ? 1 : -1;
        if (direction < 0)
        {
            if(State.Flying){RefreshPeriodicFieldEncounterRegion();return false;}
            // A landing can release control inside a cave entrance. The source
            // checks that footprint without requiring a new directional input.
            return TryFieldTransition();
        }
        State.Facing = direction;
        if(TryGokuGravityTrigger())return true;
        var distance = State.Flying ? fastFlight ? 4 : 2 : 1;
        // 00:976A probes the current pose, then01:82E3 applies the whole
        // displacement. Probing the destination stops one pixel too soon
        // at Search targets and changes fast-flight collision boundaries.
        if(TryGuruTerrain(direction,State.X,State.Y))return true;
        if(TryHealingTankTerrain(direction))return true;
        bool BlockedWalkingStep()
        {
            // Held walking input services encounters even if displacement is
            // blocked. It does not perform a successful-move region refresh.
            if(State.ModLocation != null) return true;
            if(!State.Flying)EncounterTick(refreshRegion:false);
            else RefreshPeriodicFieldEncounterRegion();
            return false;
        }
        if(!CanStand(State.X,State.Y,State.Flying,direction))return BlockedWalkingStep();
        if(!State.Flying && TryHouseDoor(direction))return true;
        if(!State.Flying && (InsideHouseFootprint(State.X + (direction==2?-1:direction==3?1:0),
            State.Y + (direction==1?-1:direction==0?1:0)) || BlockedByWorld(direction)))return BlockedWalkingStep();
        if(!CanAdvanceField(direction))return BlockedWalkingStep();
        State.X+=(direction==3?1:direction==2?-1:0)*distance;
        State.Y+=(direction==0?1:direction==1?-1:0)*distance;
        State.LastMovedTick=State.Ticks;
        afterMovement?.Invoke();
        if(TryStepEvent()||TryRejoinVegeta()||TryFieldTransition())return true;
        EncounterTick();return true;
    }

    private bool CanAdvanceField(int direction)
    {
        var map=Data.Map(State.Map);
        return direction switch{0=>State.Y<map.Height-16,1=>State.Y>=16,2=>State.X>=16,3=>State.X<map.Width-16,_=>false};
    }

    public bool ToggleFlight()
    {
        // Retained direct mechanics callers keep their existing immediate API.
        // The desktop command menu uses BeginFieldFlight and its source ticks.
        if (!TryPrepareFlight()) return false;
        State.Flying = !State.Flying;
        State.FlightMotion = null;
        return true;
    }

    private bool CanStand(int x, int y, bool flying, int direction) =>
        PcFieldTerrain.CanStep(Data.Map(State.Map), x, y, flying, direction);

    private void EncounterTick(bool refreshRegion=true)
    {
        if (ContentModuleSafeArea) return;
        var map = Data.Map(State.Map);
        if(refreshRegion)RefreshPeriodicFieldEncounterRegion();
        if (TryZoneEncounter()) return;
        if (State.Map >= 32 || State.Map is 0 or 2 && (State.Party.Any(p => p.Curve == 0 && p.Level >= 5) || State.Party.Any(p => p.Curve == 2 && p.Level >= 4))) return;
        var encounterClock=FrameCounter;
        if (State.Region == 0 || !EncounterDue() || State.EncounterRate == 0) return;
        if (State.EncounterRate < (encounterClock & 15) + 1) { State.EncounterRate++; return; }
        if (EncounterPrevented(true)) return;
        var row = map.Regions.First(r => r.Region == State.Region);
        BeginOrdinaryEncounter(row.Groups[(int)(encounterClock & 7)]);
    }

    public void BeginBattle(int encounter)
    {
        if (ItemActivationActive||HandChangeActive||FieldFlightActive||RadarActive||CardUtilityActive||State.Story is not null) throw new InvalidOperationException("An item or story owns field control.");
        BeginBattleCore(encounter,advanceScouter:true);
    }

    private void BeginBattleCore(int encounter,bool advanceScouter=false,PcEncounter? formation=null,PcModEnemy[]? members=null)
    {
        if (FullBagGiftActive || ItemActivationActive || HandChangeActive || RadarActive || CardUtilityActive || State.Phase != PcPhase.Field || State.Dialogue is not null || State.PendingFieldScript is not null) throw new InvalidOperationException("Field control is busy.");
        var group = formation ?? Data.Encounters.Single(e => e.Id == encounter);
        if(advanceScouter&&State.Scouter is{} scanner)scanner.Counter=PcScouterRules.Advance(scanner.Item,scanner.Counter);
        foreach(var player in State.Party){player.BattleDefense=null;player.BattlePowerBackup=player.Bp;}
        var random = Random(); var enemies = new List<PcFighter>();
        foreach (var entry in group.Slots.Select((id, slot) => (id, slot)).Where(e => e.id.HasValue))
        {
            var training = State.Story?.Stage == PcStoryStage.PiccoloBattle;
            var member = members?[enemies.Count];
            var custom = member?.Fighter is {} id ? Content.ModStory!.Cast[id][member.Level] : null;
            var enemy = training ? CloneFighter(State.TrainingOpponent!) : PcFighter.Create(custom?.View.Value ?? Data,entry.id!.Value);
            if (custom != null)
            {
                enemy.ZoneEnemy = member!.Fighter;
                enemy.BattleFavorite = (byte)custom.Actor.Favorite;
            }
            enemy.FormationSlot = entry.slot;
            State.EnemyCardIdentities[entry.slot] = enemy.Id;
            var adjusted = EnemyBattlePowerSetup.Adjust(checked((int)(training ? Data.Actor(enemy.Id).Bp : enemy.Bp)), random.AdvanceAttack(), Data.EnemyBpOffsets);
            if (!training && enemy.Bp<=0xFFFFFF) enemy.Bp = adjusted;
            enemies.Add(enemy);
        }
        if (enemies.Count == 0) throw new InvalidOperationException("Empty encounter.");
        var planningCamera=PcFieldRenderer.Camera(this);
        State.Battle = new() { Encounter = encounter, Enemies = enemies,PlanningFieldOrigin=Data.BattleUi?.PlanningBackgrounds?.RetainedField is null?null:new(State.Map,planningCamera.X,planningCamera.Y){FillTile=PlanningRetainedFillTile} }; State.Phase = PcPhase.Battle;
        // Returning from any battle reconstructs the field with interrupts disabled.
        State.FieldEncounterInitialized=false;
        // Source80:8FF1 sets airborne stop before the first battle round.
        if (State.Flying)
            State.FlightMotion = new()
            {
                Direction = State.FlightMotion?.Direction ?? State.Facing,
                Stopped = true,
                Turbo = State.FlightMotion?.Turbo ?? State.FastFlightTick == State.Ticks
            };
        Keep(random); DrawEnemyCards();EnsureGeneralBodyChange();
        if(ScouterActive&&!InKingKaiTraining&&!InGravityTraining&&!InPiccoloTraining)State.Battle.ScouterScan=new();
        if (State.Story?.Stage == PcStoryStage.KingKaiDuel) State.KingKaiCardsUsed = unchecked((byte)(State.KingKaiCardsUsed + 1));
    }

    private void DrawEnemyCards()
    {
        var random = Random();
        for (var i = 0; i < 5; i++)
        {
            var enemy = State.Battle!.Enemies.SingleOrDefault(e => e.FormationSlot == i);
            var card = random.GenerateBattlerCard(Data.Actor(enemy?.Id??State.EnemyCardIdentities[i]).CardPolicy, Data.CardProfiles, Data.CardStyles);
            if (enemy is not null) { enemy.Attack = card.Attack; enemy.Defense = card.Defense; enemy.Style = card.Mode; }
        }
        Keep(random);
    }

    public PcBattleEvent? AdvanceEvent()
    {
        var battle = State.Battle;
        if(GameOverActive)throw new InvalidOperationException("The loss presentation owns this state.");
        if(SaiyanAmbushActive)throw new InvalidOperationException("The scripted contact owns battle events.");
        if(BattleRecoveryActive)throw new InvalidOperationException("Finish battle recovery first.");
        if(HandChangeActive||ItemActivationActive)throw new InvalidOperationException("Finish the item confirmation first.");
        if(DendeRecoveryActive)throw new InvalidOperationException("Finish Dende recovery first.");
        if(battle?.Presentation is not null)throw new InvalidOperationException("Finish the current battle presentation first.");
        if (battle is not null && battle.EventCursor < battle.Events.Count)
            RetireNativeGraphicsEvent(battle.EventCursor);
        var result=battle is not null&&battle.EventCursor<battle.Events.Count?battle.Events[battle.EventCursor++]:null;
        if(battle is not null&&battle.EventCursor==battle.Events.Count)
        {
            battle.Hud=null;
            RetireCompletedCopyVisuals(battle);
            RefillExhaustedTrainingHand();
            RepairPendingStockPower();
        }
        if(result?.Kind==PcBattleEventKind.ItemDrop){ContinueBattleDrops();return result;}
        if(InBountyCourse&&State.Phase==PcPhase.Battle&&battle is not null&&battle.EventCursor==battle.Events.Count)State.Story!.OptionalTraining!.ChoosingCards=false;
        TryBeginNappaRoundStory();TryBeginLateVegetaStory();TryFinishVegetaSoloRound();TryFinishGinyuSoloRound();TryFinishCopyFriezaRound();TryFirstFriezaRound();TryFriezaIntervention();TryGuardRunnerExit();TryNamekChaseRoundExit();TryThirdFriezaArrival();return result;
    }

    public void CompleteVictory()
    {
        var battle = State.Battle;
        if (State.Phase != PcPhase.Victory || battle is null || battle.EventCursor != battle.Events.Count || battle.RewardsGranted)
            throw new InvalidOperationException("No completed victory awaiting rewards.");
        if(InBountyCourse){CompleteBountyVictory();return;}
        if(State.Story?.Frieza?.Phase==PcFirstFriezaPhase.Battle){RetainFirstFriezaEarlyVictory();return;}
        if(InFinalFrieza){CompleteFinalFriezaVictory();return;}
        if(InThirdFrieza){CompleteThirdFriezaVictory();return;}
        if(InNamekChase){CompleteNamekChaseVictory();return;}
        if(InNamekGuards){CompleteGuardVictory();return;}
        if(InFriezaCombat){CompleteFriezaCombatVictory();return;}
        if(InNailBattle){CompleteNailOutcome(true);return;}
        if(InPiccoloTraining){CompletePiccoloTraining();return;}
        if(InGravityTraining){CompleteGravityAttempt();return;}
        if (State.Story?.Stage == PcStoryStage.KingKaiTraining) { CompleteKingKaiAttempt(); return; }
        if (State.Story?.Stage == PcStoryStage.PiccoloBattle) State.TrainingOpponent = CloneFighter(battle.Enemies.Single());
        if(State.Story?.Zarbon is{Phase:PcZarbonPhase.FirstBattle} zarbon)
            zarbon.Transformation??=PrepareTransformation(battle,30);
        RestoreBattlePower();
        battle.SpiritBomb=null;
        if(TryBeginBattleDrops())return;
        FinishOrdinaryVictory();
    }
    private void FinishOrdinaryVictory()
    {
        // Item receipts still belong to the physical Ginyu battle. Retire its
        // Rage overrides only when the last receipt returns to the story.
        if(InGinyuCombat)foreach(var p in State.Party)p.BattleRage=null;
        var battle=State.Battle!;var reward=OrdinaryReward(Data,State,battle);
        // A save resumed mid-fight keeps its original power through the last turn.
        AlignSavedHeroPower();
        if(reward>0)AwardExperience(reward);
        RemoveVegetaSupport(battle);
        if (battle.Encounter == 5 && battle.RaditzStage == PcRaditzStage.Held && battle.Holder is {} holder && State.Party[holder].Hp == 0)
            State.StoryFlags.Add("raditz:goku-sacrificed");
        if (State.Story is not null) foreach(var player in State.Party)player.BattleDefense=null;
        RetainGinyuDuoOutcome(battle);RetainCopyFriezaVictory(battle);
        if (State.Story is null) CleanupOrdinaryVictory();
        var exitCaption=State.VictoryPresentation?.Caption??(battle.NativeGraphicsResidency is{} exitResidency?new PcNativeResultPlayback(exitResidency):null);
        RetainBoboExitCaption(exitCaption);RetainCopyFriezaExitCaption(exitCaption);
        battle.RewardsGranted = true; State.Battle = null; State.Phase = PcPhase.Field;
        State.EncounterDelay = 59;
        FinishModVictory();
        ReturnFromStoryVictory();
    }

    private void AwardExperience(int reward,int? trainee=null)
    {
        foreach (var player in State.Party.Where(p => (trainee==null || p.Curve==trainee) && p.Hp > 0 && !p.Unavailable && p.Id!=74 && p.Curve.HasValue&&p.BattlePresent))
        {
            player.Experience = Math.Min(0xFFFFFF, player.Experience + reward);
            var cap = Data.Combat.LevelCaps[player.Curve!.Value];
            if (cap == 0) continue;
            var curve = Data.Curves.Single(c => c.Id == player.Curve);
            // BP/Ki rows after construction are increments. HP/threshold/Rage
            // are absolute. The original fills HP and Ki on every earned level.
            while (player.Level < cap)
            {
                var next = curve.Levels.Single(l => l.Level == player.Level + 1);
                if (next.Experience > player.Experience) break;
                player.Level = next.Level; player.Bp = Content.ModStory==null ? (player.Bp + next.Bp) & 0xFFFFFF : Math.Min(999999999,player.Bp + next.Bp);
                player.MaxHp = player.FormHp(next.Hp); player.MaxKi = (player.MaxKi + next.Ki) & 65535;
                // 03:841E updates the physical Rage byte on every earned level.
                // A retained override must follow it; null already derives this row.
                if (player.BattleRage is not null) player.BattleRage = checked((byte)next.Rage);
                player.Hp = player.MaxHp; player.Ki = player.MaxKi;
            }
        }
    }

    private static readonly JsonSerializerOptions SaveOptions=new(){Converters={new PcFlagSetConverter(),new PcNativeBattleRecordSnapshotConverter()}};
    public string Save()
    { State.ModRevision = Content.Mod?.Revision; return JsonSerializer.Serialize(State,SaveOptions); }
    public static PcSession Restore(PcContent content, string json)
    {
        var state = ReadSaveWithNailPower(content,json);
        // A story mod can continue a completed PC campaign without requiring
        // another playthrough. Only adopt a stock END card, never another mod.
        if (content.BaseStoryIdentity is {} stock && state.Content == stock && state.ModRevision is null &&
            state.ModEvent is null && state.ContentModule is null && state.Phase == PcPhase.Field &&
            (state.Story?.FinalFrieza?.Ending ?? state.Story?.ThirdFrieza?.Ending)?.Phase == PcEndingPhase.EndCard &&
            content.ModStory!.Events.ContainsKey(PcModStoryBook.Ending))
            state.Content = content.Identity;
        if (content.Mod is not null && state.Content != content.Identity)
            throw new InvalidDataException("This save belongs to the normal game or a different mod.");
        if (content.Mod is {} mod && state.ModRevision != mod.Revision)
        {
            // Text edits may shorten the current page. Restart its reveal rather
            // than treating a previously valid saved cursor as corrupt.
            if (state.Dialogue?.Reveal is not null) state.Dialogue.Reveal = new();
            if (state.GiftMenu?.Reveal is not null) state.GiftMenu.Reveal = new();
            state.ModRevision = mod.Revision;
        }
        if (state.Format != "lotss-pc-save-1" || state.Content != content.Identity && !content.Data.PreviousContentIdentities.Contains(state.Content) || !Enum.IsDefined(state.Phase))
            throw new InvalidDataException("Save is not for this PC content version.");
        if (state.Hand is null || state.Hand.Count != 5 || state.Hand.Any(card => card is null) ||
            state.Party is null || state.Party.Any(fighter => fighter is null) ||
            state.StoredParty is null || state.StoredParty.Any(fighter => fighter is null) ||
            state.Inventory is null || state.Inventory.Any(item => item is null) || state.StoryFlags is null)
            throw new InvalidDataException("Invalid PC save collections.");
        if(state.FieldClockOffset is < -131072 or >131072)throw new InvalidDataException("Invalid field drawing clock.");
        RepairGuruNameReveal(content.Data,state);
        NormalizeRecruitmentGiftAttributes(content.Data,state);
        RepairLegacyNappaSurvivor(state);
        RepairNailDoubleReturn(state);RepairBoboReturn(state);RepairZarbonArrivalVisuals(state);
        var repairedGinyuExit=RepairGinyuForcedExit(state);
        if (state.TrainingStopChoice is < 0 or > 1) throw new InvalidDataException("Invalid training Stop choice.");
        if (state.Dialogue is { SelectedChoice: < 0 or > 7 })
            throw new InvalidDataException("Invalid saved dialogue selection.");
        if (state.StoredParty.Count > 13 || state.StoredParty.Any(p => p.Curve is null or <0 or >12) || state.StoredParty.Select(p => p.Curve).Distinct().Count() != state.StoredParty.Count)
            throw new InvalidDataException("Invalid stored PC roster.");
        // The earlier map24 fusion owner inverted opcode0C. The retained
        // removed physical NPCs prove fusion already completed; repair only
        // its two hide flags, without granting growth/rewards or touching files.
        if(state.Map==24&&state.NamekField?.RemovedNpcs?.IsSupersetOf(new[]{95,96})==true&&(state.Story is null||state.Story.NamekFusion?.Phase>=PcNamekFusionPhase.BeforeDende))
        {state.StoryFlags.Add("quest:16");state.StoryFlags.Add("quest:17");}
        PcStockExperience.RestorePending(content.Data,state);
        var legacyOpeningCaption=state.Content!=content.Identity;
        var previousContent=state.Content!=content.Identity&&state.Content!=content.Data.Opening?.PreservedParentIdentity&&!(content.Data.Opening?.CompatibleParentIdentities.Contains(state.Content)??false);
        if(previousContent&&state.Story?.Gravity is{SceneRequested:true,Phase:PcGravityPhase.Instructions} oldGravity){oldGravity.Phase=PcGravityPhase.Entry;oldGravity.StartDay=Enumerable.Range(0,8).Sum(bit=>state.StoryFlags.Contains($"quest:{128+bit}")?1<<bit:0);}
        state.Content=content.Identity;
        var map = content.Data.Map(state.Map);
        if (state.X < 0 || state.Y < 0 || state.ModLocation == null && (state.X >= map.Width || state.Y >= map.Height) || state.Hand.Count != 5 ||
            state.Party.Count>9 || state.Party.Count==0&&!EmptyGuruDeparture(state)&&!(state.Story?.Stage==PcStoryStage.SaiyanCampaign&&state.Story.Saiyan?.Phase is PcSaiyanPhase.ContactReturn or PcSaiyanPhase.VegetaReturnMessage||state.SaiyanField?.Phase==PcSaiyanPhase.VegetaRejoinField) || state.Phase == PcPhase.Field && state.Battle is not null ||
            state.Phase != PcPhase.Field && state.Battle is null) throw new InvalidDataException("Invalid PC save state.");
        foreach (var fighter in state.Party.Concat(state.ModReserve ?? []).Concat(state.StoredParty).Concat(state.Story?.ThirdFrieza?.Ending?.OptionalOpponent is{} earlyOptional?new[]{earlyOptional}:[]).Concat(state.Story?.FinalFrieza?.Ending?.OptionalOpponent is{} optional?new[]{optional}:[]).Concat(state.Story?.FinalFrieza?.Opponent is{} final?new[]{final}:[]).Concat(state.Story?.ThirdFrieza?.SuspendedBattle?.Enemies??[]).Concat(state.Story?.ThirdFrieza?.ThirdOpponent is{} third?new[]{third}:[]).Concat(state.Story?.ThirdFrieza?.SurrogateOpponent is{} surrogate?new[]{surrogate}:[]).Concat(state.LateFriezaField is{} late?new[]{late.Opponent}:[]).Concat(state.Story?.Chase?.Opponent is{} chased?new[]{chased}:[]).Concat(state.Story?.Guards?.Preview is{} guardPreview?new[]{guardPreview}:[]).Concat(state.Story?.Guards?.Runner is{} guardRunner?new[]{guardRunner}:[]).Concat(state.Story?.Frieza?.Combat?.SuspendedBattle?.Enemies??[]).Concat(state.Story?.Frieza?.Combat?.Opponent is{} retainedFrieza?new[]{retainedFrieza}:[]).Concat(state.FirstFriezaField?.Opponent is{} firstFrieza?new[]{firstFrieza}:[]).Concat(state.Story?.Dende?.Nail.WaitingParty??[]).Concat(state.Story?.Dende?.Nail.Outcome is{} dendeNail?new[]{dendeNail}:[]).Concat(state.Story?.Nail?.WaitingParty??[]).Concat(state.Story?.Nail?.Outcome is{} nailOutcome?new[]{nailOutcome}:[]).Concat(state.TrainingOpponent is {} retained ? new[] { retained } : []).Concat(state.Battle?.Enemies ?? []).Concat(state.Story?.CopyFrieza?.Opponent is{} copyFrieza?new[]{copyFrieza}:[]).Concat(state.Story?.Saiyan?.SuspendedBattle?.Enemies??[]).Concat(state.Story?.Saiyan?.Vegeta?.Survivors??[]).Concat(state.Story?.Saiyan?.Vegeta?.RetainedBattle?.Enemies??[]).Concat(state.Story?.Saiyan?.Vegeta?.WaitingGoku is {} bench?new[]{bench}:[]).Concat(state.SaiyanField?.Vegeta?.WaitingGoku is {} waiting?new[]{waiting}:[]).Concat(state.SaiyanField?.Vegeta?.Survivors??[]).Concat(state.SaiyanField?.Vegeta?.RetainedBattle?.Enemies??[]))
        {
            _ = content.Data.Actor(fighter.Id);ValidateKaioken(fighter,content.ModStory!=null);ValidatePowerCard(fighter);
            if(fighter.BodyChangeOrigin is{} origin)
            {
                _=content.Data.Actor(origin);
                if(fighter.Curve is null&&(fighter.FormationSlot is <0 or >4||fighter.BodyFlags is null||fighter.BattleRage is null||fighter.BattleFavorite is null))
                    throw new InvalidDataException("Invalid retained Body Change opponent.");
            }
            // 05:A6BA heals Gur on either side without a max-HP clamp.
            // A retained borrowed player body keeps its source word HP too.
            if (fighter.MaxHp <= 0 || fighter.Hp < 0 || fighter.Hp > fighter.MaxHp&&!(fighter.Id==50&&fighter.Hp<=65535&&(fighter.Curve is null&&state.Battle?.Enemies.Contains(fighter)==true||fighter.Curve is not null&&fighter.BodyChangeOrigin is not null)) || fighter.Ki is <0 or >65535 || fighter.MaxKi is <0 or >65535 || fighter.Bp < 0 || fighter.Bp > (content.ModStory==null ? 0xFFFFFF : 999999999))
                throw new InvalidDataException("Invalid saved fighter.");
        }
        if (state.Battle is {} battle && (battle.EventCursor < 0 || battle.EventCursor > battle.Events.Count || battle.Enemies.Count is < 1 or > 5))
            throw new InvalidDataException("Invalid saved battle.");
        ValidateLegacyImport(state);ValidateCartridgeImport(state);ValidateFieldEncounterCount(state);
        ValidateRadar(content.Data,state);ValidateFieldSearch(content.Data,state);
        ValidateCardUtility(state);ValidateItemActivation(state,content.Data);ValidateHandChange(content,state);
        ValidateScouter(state);ValidateEncounterIntroduction(content.Data,state);ValidatePlanningFieldOrigin(content.Data,state);ValidateFinalPlanning(state,content.Data);
        ValidateRunResult(state);
        PcStockExperience.ValidatePending(content.Data,state);
        ValidateBattleDrops(content,state);
        ValidateVictoryPresentation(content,state);
        ValidateTrainingState(state);
        ValidateKingKaiState(state);
        if(state.StoredGravityWins is{} wins&&(wins.Length!=10||state.GokuShipField is not null||state.PiccoloField is not null))throw new InvalidDataException("Invalid stored gravity counters.");
        RestoreFrameCounter(state);
        RepairPiccoloInterludePresence(state);RepairPiccoloTravel(state,content.Data);RepairEarlyGokuPresence(state,content.Data);
        ValidateGokuShipField(state);ValidatePiccoloField(state,content.Data);
        ValidateGuruRoom(state);ValidateNamekCaveProgress(state);ValidateWorldSave(content.Data, state);ValidateFieldFlight(content.Data,state);ValidatePhysicalVisuals(content.Data,state);ValidateSkillVisuals(content.Data,state);ValidateSuperSaiyanVisuals(state);RepairTrainingCaption(content,state);RepairCompletedCometCaption(content,state);ValidateBattlePresentation(content,state);ValidateMotionAudioRelease(content.Data,state);ValidateNativeFiniteAudioReleases(content.Data,state);ValidateNativeEffectAudio(content.Data,state);ValidateBattleHud(content.Data,state);ValidateNappaFinale(state);ValidateNativeSelectedSkills(content,state);ValidateNativeKiTraining(content,state);ValidateShop(content,state);ValidateFieldTravel(content.Data,state);ValidateNamekField(content.Data,state);ValidateNamekCave(state);
        ValidateLateFriezaField(state);
        ValidateNamekChaseField(state);ValidateIslandArrival(state,content.Data);
        if(legacyOpeningCaption)MigrateOpeningCaption(content.Data,state);
        ValidateTransformations(content.Data,state);
        if(state.Story?.Scene?.HumanTraining is not null&&content.Data.HumanTraining is null)throw new InvalidDataException("Missing human training content for saved playback.");
        RepairHumanTraining(content.Data,state);RepairHumanTrainingAudio(content.Data,state);
        if(state.Story?.Scene?.HumanTraining is not null&&state.Story is not{Stage:PcStoryStage.RaditzAftermath,Scene:{Kind:PcEarlySceneKind.HumanTraining}})throw new InvalidDataException("Orphaned human training playback.");
        if(state.Story?.Scene?.DragonFrame is not null&&state.Story is not{Stage:PcStoryStage.EarthReturn,Scene.Kind:PcEarlySceneKind.Revival})throw new InvalidDataException("Orphaned Earth dragon playback.");
        if(state.Story?.Scene?.SaiyanArrivalFrame is not null&&state.Story is not{Stage:PcStoryStage.EarthReturn,Scene.Kind:PcEarlySceneKind.SaiyanArrival})throw new InvalidDataException("Orphaned Saiyan arrival playback.");
        RepairNamekArrivalScratch(state);
        NormalizeSummoningBallPosition(state,content.Data);ValidateStorySave(content.Data, state);ValidateBoboExitCaption(content,state);ValidateCopyFriezaExitCaption(content,state);ValidateSaiyanField(content.Data,state);
        RestoreFullBagGift(content,state);ValidateFullBagGift(content,state);
        ValidateCombatSave(content.Data, state);ValidateVegetaSupport(state);ValidateEnemyEscape(state);ValidateDendeRecovery(state,content.Data);ValidateBattleRecovery(content,state);ValidateSaiyanAmbush(content,state);
        var session=new PcSession(content,state);ValidateGameOver(session);ValidateRaditzDialogue(session);ValidateRaditzPendingRound(session);
        if(repairedGinyuExit&&state.Battle is{Presentation:null} oldGinyu&&oldGinyu.EventCursor==oldGinyu.Events.Count)session.TryFinishGinyuSoloRound();
        // Earlier content could retain unfinished Dodoria/fairy requests.
        // Resume their named PC owners instead of trapping migrated players.
        if(previousContent&&(state.PendingFieldScript==26||state.Map==12&&state.PendingFieldScript is 31 or 32||state.Map==15&&state.PendingFieldScript==40||state.Map==11&&state.RoomDoor is null&&state.PendingFieldScript is 44 or 81 or 46))session.StartPendingStory();
        if(state.Story is null&&state.Map==16&&state.RoomDoor is null&&state.PendingFieldScript is 48 or 49 or 50)session.StartPendingStory();
        if(state.Story is null&&state.Map==17&&state.RoomDoor is null&&state.PendingFieldScript==51)session.StartPendingStory();
        if(state.Story is null&&state.Map==24&&state.RoomDoor is null&&state.PendingFieldScript==64&&state.LateFriezaField is not null)session.StartPendingStory();
        if(state.Story is null&&state.Map==24&&state.RoomDoor is null&&state.PendingFieldScript==60)session.StartPendingStory();
        if(state.Story is null&&state.Map==24&&state.RoomDoor is null&&state.PendingFieldScript==62)session.StartPendingStory();
        if(state.Story is null&&state.Map==24&&state.RoomDoor is null&&state.PendingFieldScript is 61 or 63&&state.ChaseField?.IslandArrival is null)session.StartPendingStory();
        if(session.PendingDodoriaAftermath)session.BeginGokuShipAftermath();
        session.TryPreArrivalNailWarning();
        session.ResumeCuiContact();session.ResumeNamekWarriors();session.ResumeCaveGuard();
        session.ResumeSupportedService();session.ResumeSearchService();session.ResumeShopGreeting();
        session.RepairSaiyanArrival();session.RepairEarthDragon();session.RepairPopoBattleEnvironment();session.RepairKnownBattleEnvironment();
        session.ValidateContentModuleSave();
        session.ValidateModEvent();
        if(state.Dialogue is {} dChoice && dChoice.SelectedChoice >= (dChoice.Choice==7 && session.Responses.Length>0?session.Responses.Length:2))throw new InvalidDataException("Invalid response.");
        session.ValidateFilmCursor();
        if (state.Phase == PcPhase.Field && state.Battle == null) session.AlignSavedHeroPower();
        session.RefillExhaustedTrainingHand();session.EnsureVillageAudio();session.EnsureDodoriaBeamAudio();session.RepairNamekSurvivorCopies();session.RepairPrematureCargoFlag();
        return session;
    }
}
