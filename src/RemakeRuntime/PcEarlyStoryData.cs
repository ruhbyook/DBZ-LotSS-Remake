namespace DbzLotss.RemakeRuntime;

public sealed class PcEarlyStoryData
{
    public int[] Captions { get; set; } = [];
    public PcStorySetting[] Settings { get; set; } = [];
    public PcStoryActor[] Actors { get; set; } = [];
    public PcStoryActor[] Pods { get; set; } = [];
    public string SpaceImage { get; set; } = "";
}
public sealed record PcStorySetting(int Id, int Map, int CameraX, int CameraY, int PlayerX, int PlayerY, int Facing);
public sealed record PcStoryActor(int Type, int X, int Y, int Pose);
public enum PcEarlySceneKind { Aftermath, Caption, SaiyanPods, Survival, HumanTraining, SnakeWay, PlanetArrival, KingKaiFieldEntry, Revival, SaiyanArrival, EarthFieldEntry, GokuArrival, GokuFlight, VegetaRelocation, VegetaDeparture, NamekShipDeparture, NamekShipArrival, NamekFieldEntry, NamekVillage, NamekDodoria, NamekGokuShip, NamekVegetaCutaway, NamekFieldReturn, NamekZarbonSpaceCaption, NamekGinyuArrival, NamekGokuCapsule, NamekGinyuVictory, NamekNail, NamekDende, NamekFirstFrieza, NamekMap24, NamekFusion, NamekGuards, NamekChase, NamekThirdFrieza, NamekFinalFrieza, NamekEnding, Opening }
public sealed class PcEarlySceneState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? DragonFrame {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? SaiyanArrivalFrame {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcHumanTrainingPlayback? HumanTraining {get;set;}
    public PcVegetaDepartureState? Departure { get; set; }
    public PcEarlySceneKind Kind { get; set; }
    public int Step { get; set; }
    public int Timer { get; set; }
    public long Frames { get; set; }
    public int PlayerX { get; set; }
    public int PlayerY { get; set; }
    public int Takeoff { get; set; }
    public int ExitFadeTicks { get; set; }
    public List<PcStoryActor> Actors { get; set; } = [];
}
