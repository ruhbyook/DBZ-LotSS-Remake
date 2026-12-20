using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

// This driver owns player decisions and its own output manifest only. All game
// changes are public inputs on a cold native New Game or its own saved prefix.
internal static class PcNativeCampaignRouteChecks
{
    private const int FormatVersion=1;
    private const int ControllerPolicyVersion=8;
    private const string ReviewedRuntime="E12ED0BAB1013D1F7DA54502C46551F6A0E6C452AF83A10635517DFB043377CB";
    private const string ReviewedContent="CD1E27586E69CD8A0434F01345A3743A588BF5B9AA9D6F2D1F3E17A7429EF44D";
    private const string ParentReportHash="D67F940A25A9B899B35633F3FF483A4134C9AA4A8997F663D5142400DB216939";
    private const string ParentManifestHash="F8AC5DAF887B9E17F9F6DDB90BEFA3D79D1E7FF1693D19BE18C1F086E35BFDD8";
    private const string AncestorHash="1168CF05CA80CBC9633FB93B40B63632D4944B0A5CF0AFB0A0EA7F45BF06A31B";
    private const string AncestorHead="CC6588C26B9AF5974762C826B60485466818220218FB573779045FE0B4E46F47";
    private const string LatestParentReportHash="968D1AACCD78936F22BFB557868893DC59EE676160FF15389D404198771DE55C";
    private const string LatestParentManifestHash="98B1E421545960B71D7994088DB39DB885A60B43B24C490153FF239F89D3930F";
    private const string LatestStateHash="D4E544B3E1854DA6E7D54BA4FCC9B6569FC418AAAFA148919E87254CEC93FACB";
    private const string LatestActionHead="D112D41F6D673FB83D5F495140F6AEC813EBE73649E8C860947749CAF5683172";
    private sealed class ReviewedLatestContinuation
    {
        public ReviewedLatestContinuation() { }
        public string ParentReport {get;set;}="";
        public string ParentReportSha256 {get;set;}="";
        public string ParentManifestSha256 {get;set;}="";
        public string ExactLatestCheckpointSha256 {get;set;}="";
        public string ExactLatestActionHash {get;set;}="";
        public int ExactLatestAction {get;set;}
        public int FromControllerPolicyVersion {get;set;}
        public int ToControllerPolicyVersion {get;set;}
        public string RuntimeSha256 {get;set;}="";
        public string Reason {get;set;}="";
    }
    private sealed class ContinuationReceipt
    {
        public ContinuationReceipt() { }
        public string File {get;set;}="";
        public string Sha256 {get;set;}="";
        public ReviewedLatestContinuation Transition {get;set;}=new();
    }
    private sealed class PlanDiagnostic
    {
        public PlanDiagnostic() { }
        public int Map {get;set;}
        public string Start {get;set;}="";
        public string Goal {get;set;}="";
        public bool Found {get;set;}
        public int AirNodes {get;set;}
        public int GroundNodes {get;set;}
        public int MinX {get;set;}
        public int MaxX {get;set;}
        public int MinY {get;set;}
        public int MaxY {get;set;}
        public int ClosestX {get;set;}
        public int ClosestY {get;set;}
        public bool ClosestFlying {get;set;}
        public int ClosestDistance {get;set;}
        public int PlannedToggles {get;set;}
        public int PlannedWalkingMoves {get;set;}
        public int PlannedNormalFlightMoves {get;set;}
        public int PlannedFastFlightMoves {get;set;}
        public string[] TogglePoses {get;set;}=[];
    }
    private sealed class ReviewedRetry
    {
        public ReviewedRetry() { }
        public string ParentReport {get;set;}="";
        public string ParentReportSha256 {get;set;}="";
        public string ParentManifestSha256 {get;set;}="";
        public string ParentStoppedStateSha256 {get;set;}="";
        public string AncestorSha256 {get;set;}="";
        public string AncestorActionHash {get;set;}="";
        public int AncestorAction {get;set;}
        public int PreservedFailedSuffixFirst {get;set;}
        public int PreservedFailedSuffixLast {get;set;}
        public int FromControllerPolicyVersion {get;set;}
        public int ToControllerPolicyVersion {get;set;}
        public string FromRuntimeSha256 {get;set;}="";
        public string ToRuntimeSha256 {get;set;}="";
        public bool InitialAndAncestorCanonicalCurrentRuntimeVerified {get;set;}
        public bool HistoricalPrefixReplayed {get;set;}
        public string Reason {get;set;}="";
    }
    private sealed class Segment
    {
        public Segment() { }
        public string File {get;set;}="";
        public string Sha256 {get;set;}="";
        public int First {get;set;}
        public int Last {get;set;}
    }
    private sealed class Checkpoint
    {
        public Checkpoint() { }
        public string File {get;set;}="";
        public string Sha256 {get;set;}="";
        public int Action {get;set;}
        public string ActionHash {get;set;}="";
        public string Reason {get;set;}="";
    }
    private sealed class ActionRow
    {
        public ActionRow() { }
        public int Sequence {get;set;}
        public string Label {get;set;}="";
        public string Arguments {get;set;}="";
        public string Before {get;set;}="";
        public string After {get;set;}="";
        public string Previous {get;set;}="";
        public string Hash {get;set;}="";
    }
    private sealed class Progress
    {
        public Progress() { }
        public int Format {get;set;}=FormatVersion;
        public int ControllerPolicyVersion {get;set;}
        public string Content {get;set;}="";
        public string RuntimeSha256 {get;set;}="";
        public string InitialFile {get;set;}="";
        public string InitialSha256 {get;set;}="";
        public string ActionHash {get;set;}="";
        public string StateHash {get;set;}="";
        public string Status {get;set;}="InProgress";
        public string Reason {get;set;}="";
        public ReviewedRetry? DeclaredAncestorRetry {get;set;}
        public ReviewedLatestContinuation? DeclaredLatestContinuation {get;set;}
        public List<ContinuationReceipt> LatestContinuationHistory {get;set;}=[];
        public PlanDiagnostic? LastPathDiagnostic {get;set;}
        public int CounterOriginAction {get;set;}
        public string CounterScope {get;set;}="Whole branch";
        public int ProcurementStage {get;set;}
        public bool MoneyGiftObserved {get;set;}
        public int KamiBought {get;set;}
        public bool SuppliesPrepared {get;set;}
        public bool PreRaditzRestored {get;set;}
        public int AwaitOrders {get;set;}
        public int Leg {get;set;}
        public int HealingStage {get;set;}
        public int HealerVisits {get;set;}
        public int HealerServices {get;set;}
        public int Actions {get;set;}
        public int Moves {get;set;}
        public int FlightMoves {get;set;}
        public int FlightToggles {get;set;}
        public string TravelGoal {get;set;}="";
        public bool GroundApproach {get;set;}
        public int? LandingX {get;set;}
        public int? LandingY {get;set;}
        public int StoryTicks {get;set;}
        public int TextTicks {get;set;}
        public int BattleClockFrames {get;set;}
        public int PresentationFrames {get;set;}
        public int Rounds {get;set;}
        public int ItemsUsed {get;set;}
        public int Futures {get;set;}
        public int PathPlans {get;set;}
        public int RenderSamples {get;set;}
        public int PopoVictories {get;set;}
        public bool EarnedGohanCard {get;set;}
        public bool UsedGohanSupport {get;set;}
        public bool SawGohanSupport {get;set;}
        public bool SawGrab {get;set;}
        public bool OrderedHeldBeam {get;set;}
        public bool SawSacrifice {get;set;}
        public int CaveTransit {get;set;}
        public int CaveGuardVictories {get;set;}
        public string LastKey {get;set;}="";
        public List<Segment> Segments {get;set;}=[];
        public List<Checkpoint> Checkpoints {get;set;}=[];
    }
    internal static object Run(PcContent content,string report,int inputBudget=10000)
    {
        if(inputBudget is <1 or >100000)throw new ArgumentOutOfRangeException(nameof(inputBudget),"Choose1..100000 public action batches per invocation.");
        return new Runner(content,report,inputBudget).Run();
    }
    internal static object RunReviewedAncestor1306Retry(PcContent content,string parentReport,string newReport,int inputBudget=10000)
    {
        throw new InvalidOperationException("Ancestor1306 selection belongs to frozen policy3; no new retry or rollback is admitted.");
    }
    internal static object RunReviewedLatest14278Continuation(PcContent content,string parentReport,string newReport,int inputBudget=10000)
    {
        throw new InvalidOperationException("The stop-specific policy4 entry is frozen. Use reviewed exact-latest continuation with explicit expected report and manifest hashes.");
    }
    internal static object RunReviewedLatestContinuation(PcContent content,string parentReport,string expectedParentReportSha256,string expectedParentManifestSha256,string newReport,int inputBudget=10000)
    {
        if(inputBudget is <1 or >100000)throw new ArgumentOutOfRangeException(nameof(inputBudget));
        if(!IsSha256(expectedParentReportSha256)||!IsSha256(expectedParentManifestSha256))throw new ArgumentException("Explicit SHA256 pins are required for the reviewed parent report and manifest.");
        return new Runner(content,newReport,inputBudget,Path.GetFullPath(parentReport),expectedParentReportSha256.ToUpperInvariant(),expectedParentManifestSha256.ToUpperInvariant()).Run();
    }
    private static bool IsSha256(string value)=>value is{Length:64}&&value.All(Uri.IsHexDigit);
    private static string Json(object value)=>JsonSerializer.Serialize(value);
    private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string FileHash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    private static string RowHash(ActionRow row)=>Hash(Json(new{row.Sequence,row.Label,row.Arguments,row.Before,row.After,row.Previous}));
    private sealed class Runner
    {
        private readonly PcContent content;
        private readonly string report,folder,manifest,runtimeHash;
        private readonly int budget;
        private readonly bool resumed;
        private readonly Progress progress;
        private readonly PcSession game;
        private readonly List<ActionRow> pending=[];
        private readonly List<(int X,int Y,int Dx,int Dy,bool FastFlight,bool Flying,bool Toggle)> path=[];
        private string pathKey="";
        private int invocationActions;
        private bool replayNext=true;
        private string? attemptedLabel;
        private string attemptedArguments="";
        internal Runner(PcContent content,string report,int budget,string? reviewedParent=null,string? expectedReportHash=null,string? expectedManifestHash=null)
        {
            this.content=content;this.report=Path.GetFullPath(report);this.budget=budget;
            folder=this.report+".route";manifest=Path.Combine(folder,"progress.json");
            runtimeHash=FileHash(typeof(PcSession).Assembly.Location);
            var initial=PcSession.New(content,seed:0x1234,skipOpening:false);
            Require(content.Data.Opening is not null&&initial.OpeningActive,"This native route requires the full packaged opening.");
            var initialSave=initial.Save();var initialHash=Hash(initialSave);
            resumed=File.Exists(manifest);
            if(resumed)
            {
                progress=JsonSerializer.Deserialize<Progress>(File.ReadAllText(manifest))??throw new InvalidDataException("Empty native route manifest.");
                Require(progress.Format==FormatVersion&&progress.ControllerPolicyVersion==ControllerPolicyVersion&&progress.Content==content.Identity&&progress.RuntimeSha256==runtimeHash,"Resume belongs to a different format, controller policy, content or runtime; no silent migration or restart.");
                Require(progress.InitialSha256==initialHash&&ReadOwn(progress.InitialFile)==initialSave,"Resume begins at the exact native New Game seed1234, including its opening.");
                VerifyHistory();
                var latest=progress.Checkpoints.Last();
                Require(latest.Action==progress.Actions&&latest.ActionHash==progress.ActionHash&&latest.Sha256==progress.StateHash,"Latest checkpoint and native action chain disagree.");
                var saved=ReadOwn(latest.File);Require(Hash(saved)==latest.Sha256,"Latest native checkpoint hash changed.");
                game=PcSession.Restore(content,saved);Require(game.Save()==saved,"Latest native checkpoint is not canonical.");
                if(reviewedParent is not null)Require(progress.LatestContinuationHistory.LastOrDefault()?.Transition is{} continuation&&continuation.ParentReport==reviewedParent&&continuation.ParentReportSha256==expectedReportHash&&continuation.ParentManifestSha256==expectedManifestHash,"Reviewed latest resume belongs to a different explicitly pinned parent.");
            }
            else if(reviewedParent is not null)
            {
                Require(!File.Exists(this.report)&&!Directory.Exists(folder),"Reviewed latest continuation needs a fresh report/output folder.");
                var admitted=AdmitReviewedLatest(reviewedParent,expectedReportHash!,expectedManifestHash!,initialSave);progress=admitted.Progress;game=admitted.Game;
                Capture("reviewed-exact-latest-admission");
            }
            else
            {
                throw new InvalidOperationException("Ordinary Run only resumes its own current-policy latest manifest. First entry requires explicitly pinned exact-latest live continuation; no New Game restart.");
            }
            CleanAncestry();
            VerifyPreservedParent();
        }
        private static void Require(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        private static string ArtifactPath(string directory,string name)
        {
            Require(!Path.IsPathRooted(name)&&!name.Contains('/')&&!name.Contains('\\')&&name is not("" or "." or ".."),"Route manifest refers outside its own output directory.");
            return Path.Combine(directory,name);
        }
        private string OwnPath(string name)=>ArtifactPath(folder,name);
        private string ReadOwn(string name)=>File.ReadAllText(OwnPath(name));
        private void WriteNew(string name,string value)
        {
            var dest=OwnPath(name);
            if(File.Exists(dest)){Require(File.ReadAllText(dest)==value,"An immutable native route artifact changed.");return;}
            File.WriteAllText(dest,value,new UTF8Encoding(false));
        }
        private void VerifyHistory()=>VerifyHistory(progress,folder);
        private static void VerifyHistory(Progress audited,string directory)
        {
            string Read(string name)=>File.ReadAllText(ArtifactPath(directory,name));
            var sequence=0;var previous=audited.InitialSha256;var state=audited.InitialSha256;
            foreach(var segment in audited.Segments)
            {
                Require(segment.First==sequence+1&&segment.Last>=segment.First,"Native action segment sequence changed.");
                var text=Read(segment.File);Require(Hash(text)==segment.Sha256,"Immutable native action segment hash changed.");
                foreach(var line in text.Split('\n',StringSplitOptions.RemoveEmptyEntries))
                {
                    var row=JsonSerializer.Deserialize<ActionRow>(line)??throw new InvalidDataException("Empty native action.");
                    Require(row.Sequence==++sequence&&row.Previous==previous&&row.Before==state&&row.Hash==RowHash(row),"Native input/state hash ancestry changed.");
                    previous=row.Hash;state=row.After;
                }
                Require(sequence==segment.Last,"Native action segment length changed.");
            }
            Require(sequence==audited.Actions&&previous==audited.ActionHash&&state==audited.StateHash,"Native manifest does not match its complete committed action history.");
            Require(audited.Checkpoints.Count>0,"Native manifest has no checkpoint.");
            var byAction=new Dictionary<int,(string State,string Chain)>{{0,(audited.InitialSha256,audited.InitialSha256)}};
            foreach(var segment in audited.Segments)foreach(var line in Read(segment.File).Split('\n',StringSplitOptions.RemoveEmptyEntries))
            {var row=JsonSerializer.Deserialize<ActionRow>(line)!;byAction[row.Sequence]=(row.After,row.Hash);}
            foreach(var saved in audited.Checkpoints)
            {
                Require(byAction.TryGetValue(saved.Action,out var at)&&at.State==saved.Sha256&&at.Chain==saved.ActionHash,"Checkpoint is not a member of this native action chain.");
                Require(Hash(Read(saved.File))==saved.Sha256,"An earlier native checkpoint changed; no prefix replacement is accepted.");
            }
        }
        private (Progress Progress,PcSession Game) AdmitReviewedLatest(string parentReport,string expectedReportHash,string expectedManifestHash,string initialSave)
        {
            Require(runtimeHash==ReviewedRuntime&&content.Identity==ReviewedContent,"Reviewed latest continuation requires the exact unchanged qualified runtime/content.");
            Require(FileHash(parentReport)==expectedReportHash,"Explicitly pinned stopped parent report changed.");
            var parentFolder=parentReport+".route";var parentManifest=Path.Combine(parentFolder,"progress.json");
            Require(!report.StartsWith(parentFolder+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Continuation output cannot be inside its preserved parent branch.");
            Require(FileHash(parentManifest)==expectedManifestHash,"Explicitly pinned parent manifest changed.");
            var parent=JsonSerializer.Deserialize<Progress>(File.ReadAllText(parentManifest))??throw new InvalidDataException("Empty latest parent manifest.");
            Require(parent.Format==FormatVersion&&parent.ControllerPolicyVersion>=4&&parent.ControllerPolicyVersion<ControllerPolicyVersion&&parent.Content==ReviewedContent&&parent.RuntimeSha256==ReviewedRuntime&&parent.Status=="StoppedFailure","Only an explicitly reviewed older-policy live controller stop under the unchanged runtime/content may continue.");
            using(var document=JsonDocument.Parse(File.ReadAllText(parentReport)))
            {
                var reported=JsonSerializer.Deserialize<Progress>(document.RootElement.GetProperty("Progress").GetRawText());
                Require(reported is not null&&Json(reported)==Json(parent),"Pinned stopped report and manifest describe different controller histories.");
            }
            VerifyHistory(parent,parentFolder);VerifyPreservedParent(parent,parentFolder);
            Require(parent.InitialSha256==Hash(initialSave)&&File.ReadAllText(ArtifactPath(parentFolder,parent.InitialFile))==initialSave,"Current New Game verification does not match the native ancestry.");
            var latest=parent.Checkpoints.Last();
            Require(latest.Action==parent.Actions&&latest.Sha256==parent.StateHash&&latest.ActionHash==parent.ActionHash&&latest.Reason=="stopped-failure","Only the exact latest stopped checkpoint is admitted; no ancestor selection.");
            var saved=File.ReadAllText(ArtifactPath(parentFolder,latest.File));Require(Hash(saved)==latest.Sha256,"Latest live checkpoint changed.");
            var live=PcSession.Restore(content,saved);Require(live.Save()==saved,"Exact latest checkpoint is not canonical under the unchanged runtime.");
            Require(live.State is{Phase:PcPhase.Field,Story:null,Dialogue:null,Battle:null,PendingFieldScript:null}&&live.State.Party.All(p=>p.Hp>0)&&!live.State.TestAssisted&&live.State.LegacyImport is null,"Reviewed controller continuation requires a canonical living neutral field boundary, never a game Defeat or assisted/imported state.");
            var transition=new ReviewedLatestContinuation{ParentReport=parentReport,ParentReportSha256=expectedReportHash,ParentManifestSha256=expectedManifestHash,
                ExactLatestCheckpointSha256=latest.Sha256,ExactLatestActionHash=latest.ActionHash,ExactLatestAction=latest.Action,FromControllerPolicyVersion=parent.ControllerPolicyVersion,ToControllerPolicyVersion=ControllerPolicyVersion,
                RuntimeSha256=ReviewedRuntime,Reason="Explicit reviewed exact-latest controller continuation: take the actual southern cave warp, earn the native guard victory and use its northern exit before the local Raditz approach. Earlier failed direct-air branches and all receipts remain preserved; no rollback or game-state migration."};
            Directory.CreateDirectory(folder);
            foreach(var name in new[]{parent.InitialFile,"reviewed-ancestor1306-retry.json","reviewed-latest14278-continuation.json"}.Concat(parent.LatestContinuationHistory.Select(r=>r.File)).Concat(parent.Segments.Select(s=>s.File)).Concat(parent.Checkpoints.Select(c=>c.File)).Distinct())
            {var original=ArtifactPath(parentFolder,name);var copied=OwnPath(name);File.Copy(original,copied);Require(FileHash(original)==FileHash(copied),"Immutable full parent history copy changed bytes.");}
            // Controller metadata only: all earned proof/counters and exact
            // latest game state remain intact. No earlier save is selected.
            parent.ControllerPolicyVersion=ControllerPolicyVersion;parent.Status="InProgress";parent.Reason=transition.Reason;
            var receiptText=Json(transition);var receiptName=$"reviewed-latest-policy{ControllerPolicyVersion}-action{latest.Action:D9}.json";
            WriteNew(receiptName,receiptText);parent.LatestContinuationHistory.Add(new(){File=receiptName,Sha256=Hash(receiptText),Transition=transition});return(parent,live);
        }
        private static void VerifyOriginalAncestor(Progress audited,string directory)
        {
            Require(audited.DeclaredAncestorRetry is not null,"Reviewed native branch lost its declared historical retry.");var retry=audited.DeclaredAncestorRetry!;
            Require(retry.ParentReportSha256==ParentReportHash&&retry.ParentManifestSha256==ParentManifestHash&&retry.AncestorSha256==AncestorHash&&retry.AncestorActionHash==AncestorHead&&retry.AncestorAction==1306&&
                retry.ParentStoppedStateSha256=="3D4D4FAD607C188EF6A00AAC2FCEBB0CBFFC3FF4CE95F8A2E5C734E4131EAB2B"&&retry.PreservedFailedSuffixFirst==1307&&retry.PreservedFailedSuffixLast==2094&&
                retry.FromControllerPolicyVersion==2&&retry.ToControllerPolicyVersion==3&&retry.FromRuntimeSha256=="0B9AA62E612B6ED0BF6DDA85F2DBBCCC086A7DE557F60ADC31DFD5250F9DC973"&&
                retry.ToRuntimeSha256==ReviewedRuntime&&retry.InitialAndAncestorCanonicalCurrentRuntimeVerified&&!retry.HistoricalPrefixReplayed&&audited.CounterOriginAction==1306,"Historical retry provenance changed.");
            Require(File.ReadAllText(ArtifactPath(directory,"reviewed-ancestor1306-retry.json"))==Json(retry),"Immutable historical retry receipt changed.");
            Require(FileHash(retry.ParentReport)==ParentReportHash&&FileHash(Path.Combine(retry.ParentReport+".route","progress.json"))==ParentManifestHash,"Preserved failed parent report or manifest changed.");
        }
        private void VerifyPreservedParent()=>VerifyPreservedParent(progress,folder);
        private static void VerifyPreservedParent(Progress audited,string directory)
        {
            VerifyOriginalAncestor(audited,directory);
            Require(audited.DeclaredLatestContinuation is not null,"Native branch requires its historical policy4 latest-state continuation receipt.");var transition=audited.DeclaredLatestContinuation!;
            Require(transition.ParentReportSha256==LatestParentReportHash&&transition.ParentManifestSha256==LatestParentManifestHash&&transition.ExactLatestCheckpointSha256==LatestStateHash&&transition.ExactLatestActionHash==LatestActionHead&&
                transition.ExactLatestAction==4465&&transition.FromControllerPolicyVersion==3&&transition.ToControllerPolicyVersion==4&&transition.RuntimeSha256==ReviewedRuntime,"Historical policy4 transition changed.");
            Require(File.ReadAllText(ArtifactPath(directory,"reviewed-latest14278-continuation.json"))==Json(transition),"Immutable historical latest continuation receipt changed.");
            Require(FileHash(transition.ParentReport)==LatestParentReportHash&&FileHash(Path.Combine(transition.ParentReport+".route","progress.json"))==LatestParentManifestHash,"Preserved14278 stopped report or manifest changed.");
            var version=4;var action=4465;var receiptIndex=0;
            foreach(var receipt in audited.LatestContinuationHistory)
            {
                var t=receipt.Transition;var text=File.ReadAllText(ArtifactPath(directory,receipt.File));
                Require(Hash(text)==receipt.Sha256&&text==Json(t)&&t.FromControllerPolicyVersion==version&&t.ToControllerPolicyVersion>version&&t.ExactLatestAction>=action&&t.RuntimeSha256==ReviewedRuntime,"Reviewed continuation receipt/version chain changed.");
                Require(FileHash(t.ParentReport)==t.ParentReportSha256,"Preserved controller-stop report changed.");
                var parentDirectory=t.ParentReport+".route";var parentManifest=Path.Combine(parentDirectory,"progress.json");
                Require(FileHash(parentManifest)==t.ParentManifestSha256,"Preserved controller-stop manifest changed.");
                var parent=JsonSerializer.Deserialize<Progress>(File.ReadAllText(parentManifest))??throw new InvalidDataException("Empty preserved controller-stop manifest.");
                VerifyHistory(parent,parentDirectory);
                Require(parent.InitialSha256==audited.InitialSha256&&Json(parent.DeclaredAncestorRetry!)==Json(audited.DeclaredAncestorRetry!)&&Json(parent.DeclaredLatestContinuation!)==Json(audited.DeclaredLatestContinuation!)&&Json(parent.LatestContinuationHistory)==Json(audited.LatestContinuationHistory.Take(receiptIndex).ToArray()),"Continuation replaced or dropped an earlier ancestry receipt.");
                Require(parent.ControllerPolicyVersion==t.FromControllerPolicyVersion&&parent.Status=="StoppedFailure"&&parent.RuntimeSha256==ReviewedRuntime&&parent.Content==ReviewedContent&&parent.Actions==t.ExactLatestAction&&parent.StateHash==t.ExactLatestCheckpointSha256&&parent.ActionHash==t.ExactLatestActionHash,"Continuation receipt does not identify its exact latest parent history.");
                var latest=parent.Checkpoints.Last();Require(latest.Action==parent.Actions&&latest.Sha256==parent.StateHash&&latest.ActionHash==parent.ActionHash,"Historical transition selected an earlier checkpoint.");
                version=t.ToControllerPolicyVersion;action=t.ExactLatestAction;receiptIndex++;
            }
            Require(version==audited.ControllerPolicyVersion,"Controller policy has no complete preserved transition chain.");
        }
        private void CleanAncestry()
        {
            Require(!game.State.TestAssisted&&game.State.LegacyImport is null,"Cold native route forbids imported or assisted ancestry.");
            Require(!game.InKingKaiTraining&&!game.InGravityTraining&&!game.InPiccoloTraining&&game.State.Story?.Stage!=PcStoryStage.OptionalTraining,"Initial native prefix cannot consume optional or later training sessions.");
        }
        private string Key()=>Json(new{progress.Leg,progress.CaveTransit,progress.ProcurementStage,progress.KamiBought,progress.SuppliesPrepared,progress.HealingStage,progress.TravelGoal,progress.GroundApproach,game.State.Map,game.State.RoomDoor,game.State.Flying,game.State.Phase,Stage=game.State.Story?.Stage,Opening=game.State.Story?.Opening?.Phase,Scene=game.State.Story?.Scene?.Kind,Step=game.State.Story?.Scene?.Step,Encounter=game.State.Battle?.Encounter,Round=game.State.Battle?.Round,Event=game.State.Battle?.EventCursor,Dialogue=game.State.Dialogue?.Script,Shop=game.State.Dialogue?.Shop?.Mode});
        private void Capture(string reason,bool canonical=true)
        {
            var saved=game.Save();if(canonical)Require(PcSession.Restore(content,saved).Save()==saved,"Native checkpoint is not canonical: "+reason);
            Require(Hash(saved)==progress.StateHash,"Game changed outside the public action runner.");
            if(pending.Count>0)
            {
                var text=string.Join('\n',pending.Select(Json))+"\n";var hash=Hash(text);
                var name=$"actions-{pending[0].Sequence:D9}-{pending[^1].Sequence:D9}-{hash[..12]}.jsonl";
                WriteNew(name,text);progress.Segments.Add(new(){File=name,Sha256=hash,First=pending[0].Sequence,Last=pending[^1].Sequence});pending.Clear();
            }
            var file=$"{progress.Checkpoints.Count:D5}-{progress.Actions:D9}-{reason}.pcsave.json";
            WriteNew(file,saved);progress.Checkpoints.Add(new(){File=file,Sha256=Hash(saved),Action=progress.Actions,ActionHash=progress.ActionHash,Reason=reason});
            progress.LastKey=Key();
            var next=manifest+".next";File.WriteAllText(next,Json(progress),new UTF8Encoding(false));File.Move(next,manifest,true);replayNext=true;
        }
        private static bool ClockEligible(PcSession g)=>g.State.Phase==PcPhase.Battle&&!g.CardUtilityActive&&!g.DendeRecoveryActive&&g.State.Battle?.ScouterScan is not{Phase:not PcScouterPhase.Broken}&&g.State.Dialogue is not{WaitTicks:>0};
        private void Step(string label,Action<PcSession> input,object? arguments=null,bool clock=true)
        {
            Require(progress.Actions<250000,"Native initial-prefix action bound reached; no automatic restart.");
            CleanAncestry();var before=game.Save();Require(Hash(before)==progress.StateHash,"Game changed without a public input.");
            var oldHealer=game.HealerServiceActive;var oldBattle=game.State.Battle;var oldStage=game.State.Story?.Stage;var oldNpc=game.State.Dialogue?.Npc;var oldZeni=game.State.Zeni;
            var tickClock=clock&&ClockEligible(game);var replay=replayNext||(progress.Actions+1)%257==0;
            void Apply(PcSession g){if(tickClock)g.TickBattleClock();input(g);}
            var copy=replay?PcSession.Restore(content,before):null;
            if(copy is not null)Require(copy.Save()==before,"Native input predecessor is not canonical.");
            attemptedLabel=label;attemptedArguments=Json(new{Input=arguments??new{},TickBattleClock=tickClock});
            Apply(game);var after=game.Save();
            var row=new ActionRow{Sequence=++progress.Actions,Label=label,Arguments=attemptedArguments,Before=progress.StateHash,After=Hash(after),Previous=progress.ActionHash};
            row.Hash=RowHash(row);pending.Add(row);progress.StateHash=row.After;progress.ActionHash=row.Hash;invocationActions++;
            attemptedLabel=null;attemptedArguments="";
            if(tickClock)progress.BattleClockFrames++;replayNext=false;
            if(copy is not null){Apply(copy);Require(copy.Save()==after,"Native public input has a different saved continuation: "+label);Require(PcSession.Restore(content,after).Save()==after,"Native public successor is not canonical: "+label);progress.Futures++;}
            CleanAncestry();
            if(!oldHealer&&game.HealerServiceActive)progress.HealerServices++;
            if(oldNpc==1&&game.State.Zeni==oldZeni+40)progress.MoneyGiftObserved=true;
            if(label=="purchase-Kami")progress.KamiBought++;
            if(label=="earned-Gohan-support")progress.UsedGohanSupport=true;
            if(oldBattle is{Encounter:8}&&oldStage==PcStoryStage.PopoBattle&&game.State.Story?.Stage==PcStoryStage.PopoReward)progress.PopoVictories++;
            if(oldBattle is{Encounter:14}&&oldStage==PcStoryStage.CaveGuard&&game.State.Story?.CaveGuard?.Phase==PcCaveGuardPhase.BeforeDisguise)progress.CaveGuardVictories++;
            if(progress.PopoVictories>0&&game.State.Inventory.Any(i=>i.Id==26))progress.EarnedGohanCard=true;
            if(game.State.Battle is{Encounter:5} b)
            {progress.SawGohanSupport|=b.Events.Any(e=>e.Kind==PcBattleEventKind.GohanSupport);progress.SawGrab|=b.Events.Any(e=>e.Kind==PcBattleEventKind.Grab);progress.SawSacrifice|=b.Events.Any(e=>e.Kind==PcBattleEventKind.Sacrifice);}
            if(label is not("walk" or "fly" or "route-flight-toggle")){path.Clear();pathKey="";}
            if(Key()!=progress.LastKey||progress.Actions%250==0)Capture("handoff");
        }
        private void Sample(string name)
        {
            var saved=game.Save();var pixels=game.State.Battle is not null?PcBattleRenderer.Render(game):game.State.Story?.Scene is not null?PcEarlyStoryRenderer.Render(game):PcFieldRenderer.Render(game);
            Require(game.Save()==saved,"Native representative renderer changed gameplay.");
            var path=OwnPath($"sample-{progress.RenderSamples++:D4}-{name}.rgba");File.WriteAllBytes(path,pixels);
        }
        private object Report()
        {
            VerifyPreservedParent();
            var result=new{Passed=progress.Status=="GohanFieldReached",Status=progress.Status,progress.Reason,InitialLegComplete=progress.Status=="GohanFieldReached",WholeCampaignAccepted=false,
                RemainingScope="Continue this same native ancestry through Gohan/Piccolo, King Kai, Saiyans, Namek and the ending; none is accepted by this initial milestone.",
                Provenance=progress.DeclaredAncestorRetry is null?"Cold PcSession.New(seed1234,skipOpening:false), followed only by recorded public gameplay inputs; no imported old-host prefix.":"Explicitly reviewed saved retry from earned action1306 of a cold native New Game. The failed later14246 branch is preserved separately; this is not an uninterrupted successful first attempt.",
                Resumed=resumed,InvocationActionBatches=invocationActions,InputBudget=budget,Progress=progress,
                CounterScope=progress.CounterScope,AdoptedNativePrefixActions=progress.CounterOriginAction,PublicActionBatchesAfterCounterOrigin=progress.Actions-progress.CounterOriginAction,
                ExactLatestPolicyContinuation=progress.LatestContinuationHistory.LastOrDefault()?.Transition??progress.DeclaredLatestContinuation,
                PublicActionBatchesAfterLatestTransition=progress.Actions-(progress.LatestContinuationHistory.LastOrDefault()?.Transition.ExactLatestAction??4465),
                State=new{game.State.Map,game.State.X,game.State.Y,game.State.Facing,game.State.Flying,game.State.Phase,game.State.RoomDoor,game.State.PendingFieldScript,Stage=game.State.Story?.Stage,
                    Battle=game.State.Battle is{} b?new{b.Encounter,b.Round,b.RaditzStage,b.EventCursor,Events=b.Events.Count,EnemyHp=b.Enemies.Select(e=>e.Hp).ToArray()}:null,
                    Party=game.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp,p.Experience}).ToArray()},
                StatEdits=false,FlagEdits=false,PositionEdits=false,CardEdits=false,CounterEdits=false,RandomStateEdits=false,OptionalKiSessions=0,HiddenRetries=0,FailureEstablishesGameBug=false,
                OriginalCpuExecuted=false,RomRead=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false};
            File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
        }
        internal object Run()
        {
            if(progress.Status!="InProgress")
            {
                // Resuming a terminal manifest does not alter its negative or
                // milestone report, let alone reload an earlier live state.
                if(File.Exists(report))return JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(report));
                return Report();
            }
            try
            {
                while(invocationActions<budget&&progress.Status=="InProgress")
                {
                    if(GohanField())
                    {
                        Require(progress.CaveTransit==3&&progress.CaveGuardVictories==1,"Gohan field lacks this route's actual cave guard and northern transit history.");
                        Require(progress.PopoVictories==1&&progress.EarnedGohanCard&&progress.UsedGohanSupport&&progress.SawGohanSupport&&progress.SawGrab&&progress.OrderedHeldBeam&&progress.SawSacrifice&&game.State.StoryFlags.Contains("raditz:goku-sacrificed"),"Gohan field lacks the required actual Popo/support/grab/beam/sacrifice history.");
                        Require(game.State.StoredParty.Any(p=>p.Curve==0&&p.Hp==0)&&game.State.StoredParty.Any(p=>p.Curve==2&&p.Hp==p.MaxHp&&p.Ki==p.MaxKi),"Native Gohan entry must retain dead Goku and earned restored Piccolo.");
                        progress.Leg=4;progress.Status="GohanFieldReached";progress.Reason=(progress.DeclaredAncestorRetry is null?"Initial cold native prefix":"Native prefix with declared saved retry")+" reached released Gohan field through the actual earned Raditz route.";Sample("gohan-field");break;
                    }
                    if(ServiceOne())continue;
                    RouteOne();
                }
                if(progress.Status=="InProgress")progress.Reason="Invocation budget reached; resume this report's exact latest native checkpoint.";
                Capture(progress.Status=="InProgress"?"budget-boundary":progress.Status.ToLowerInvariant(),canonical:progress.Status!="SourceInvalidRequiredSurvivor");
            }
            catch(Exception ex)when(ex is InvalidOperationException or InvalidDataException or ArgumentException or NotSupportedException)
            {
                progress.Status="StoppedFailure";progress.Reason=ex.GetType().Name+": "+ex.Message;
                // Retain the actual failed branch. Never recover by loading an
                // earlier checkpoint or silently constructing a second New Game.
                var saved=game.Save();if(attemptedLabel is not null||Hash(saved)!=progress.StateHash)
                {
                    var row=new ActionRow{Sequence=++progress.Actions,Label=attemptedLabel is{} failed?"failed:"+failed:"unexpected-unlogged-mutation",Arguments=Json(new{Attempt=attemptedArguments,Error=progress.Reason}),Before=progress.StateHash,After=Hash(saved),Previous=progress.ActionHash};
                    row.Hash=RowHash(row);pending.Add(row);progress.StateHash=row.After;progress.ActionHash=row.Hash;
                    invocationActions++;attemptedLabel=null;attemptedArguments="";
                }
                Capture("stopped-failure",canonical:false);
            }
            return Report();
        }
        private bool GohanField()=>game.State is{Map:3,Phase:PcPhase.Field,Story:null,Battle:null,Dialogue:null,PendingFieldScript:null,RoomDoor:null,Flying:false,X:128,Y:56}&&game.State.Party is[{Curve:1,Level:5}];
        private bool ServiceOne()
        {
            if(game.OpeningActive)
            {
                if(game.CanAdvanceOpening)Step("opening-confirm",g=>g.ConfirmDialogue());
                else{Step("opening-tick",g=>g.TickStory());progress.StoryTicks++;}return true;
            }
            if(game.HumanTrainingActive)
            {if(game.CanAdvanceHumanTraining)Step("human-training-confirm",g=>g.ConfirmDialogue());else{Step("human-training-tick",g=>g.TickStory());progress.StoryTicks++;}return true;}
            if(game.CardUtilityActive){Step("card-utility-tick",g=>g.TickCardUtility());return true;}
            if(game.State.Dialogue is{} d)
            {
                Require(d.UnportedEvent is null,"Unowned native dialogue: "+d.UnportedEvent);
                if(d.Shop is not null){ShopOne();return true;}
                Require(d.Choice is null,"Unexpected choice in the bounded opening route; preserve it for review.");
                if(d.WaitTicks>0)Step("dialogue-wait",g=>g.TickDialogue());
                else if(d.PendingGift is not null)
                {var slot=game.State.Inventory.FindIndex(i=>i.Id!=26&&PcSession.CanDiscard(i));Require(slot>=0,"Actual full bag has no legal reward replacement.");Step("gift-replacement",g=>g.ReplaceForGift(slot),new{Slot=slot,Gift=d.PendingGift});}
                else if(game.DialogueTextRevealing){Step("text-tick",g=>g.TickDialogueText());progress.TextTicks++;}
                else Step("dialogue-confirm",g=>g.ConfirmDialogue(),new{d.Script,d.Operation,d.Page});
                return true;
            }
            if(game.State.Battle is{} b)
            {
                if(SourceInvalidCaveSurvivor())return true;
                if(game.BattlePresentationActive)
                {
                    var frames=Math.Min(16,b.Presentation!.Frames-b.Presentation.Frame);Require(frames>0,"Invalid native presentation boundary.");
                    var clocks=game.State.Phase==PcPhase.Battle?frames:0;
                    Step("battle-presentation",g=>{for(var i=0;i<frames;i++){if(ClockEligible(g))g.TickBattleClock();g.TickBattlePresentation();}},new{Frames=frames},clock:false);
                    progress.PresentationFrames+=frames;progress.BattleClockFrames+=clocks;return true;
                }
                if(b.EventCursor<b.Events.Count)
                {
                    if(b.RewardReceipt is null){Require(content.Data.BattleArtwork is not null,"Full native battle artwork is required.");Step("battle-presentation-begin",g=>g.BeginBattlePresentation(),new{b.Encounter,Event=b.EventCursor});}
                    else Step("battle-reward-receipt",g=>g.AdvanceEvent());return true;
                }
                if(game.State.Phase==PcPhase.Defeat)
                {progress.Status="StoppedDefeat";progress.Reason=$"Actual native defeat in encounter{b.Encounter},round{b.Round}; this branch is terminal and is not retried automatically.";Sample("actual-defeat");return true;}
                if(game.State.Phase==PcPhase.Victory){Step("victory",g=>g.CompleteVictory(),new{b.Encounter});return true;}
                Require(game.State.Phase==PcPhase.Battle,"Unexpected early training/outcome owner.");
                if(BattleRecovery())return true;
                if(b.Encounter==5){RaditzRound();return true;}
                OrdinaryRound();return true;
            }
            if(game.State.PendingFieldScript is not null)
            {Step("pending-story",g=>Require(g.ContinuePendingStory(),"Pending opening route script has no native owner."),new{game.State.PendingFieldScript});return true;}
            if(game.StoryNeedsTicks){Step("story-tick",g=>g.TickStory());progress.StoryTicks++;return true;}
            Require(game.State.Story is null,"Unexpected non-ticking native story boundary: "+game.State.Story?.Stage);return false;
        }
        private bool BattleRecovery()
        {
            if(!game.CanOpenBattleItems)return false;
            if(game.State.Party.Any(p=>p.Curve is 0 or 2&&p.Hp*4<p.MaxHp))
            {
                var dragon=Enumerable.Range(0,game.State.Inventory.Count).FirstOrDefault(game.CanUseShenron,-1);
                if(dragon>=0){Step("held-Shenron-recovery",g=>g.UseBattleItem(dragon,-1),new{Slot=dragon,Item=14});progress.ItemsUsed++;return true;}
            }
            foreach(var player in game.PlanningPlayers.OrderBy(i=>(double)game.State.Party[i].Hp/Math.Max(1,game.State.Party[i].MaxHp)))
            {
                var actor=game.State.Party[player];if(actor.Hp*5>actor.MaxHp*3)continue;
                foreach(var item in new[]{0,1,2,8})
                {var slot=Enumerable.Range(0,game.State.Inventory.Count).FirstOrDefault(i=>game.State.Inventory[i].Id==item&&game.BattleItemTargets(i).Contains(player),-1);if(slot<0)continue;Step("held-recovery",g=>g.UseBattleItem(slot,player),new{Slot=slot,Item=item,Player=player});progress.ItemsUsed++;return true;}
            }
            return false;
        }
        private void RaditzRound()
        {
            var b=game.State.Battle!;Require(game.State.Story?.Stage==PcStoryStage.RaditzBattle&&b.Enemies.Count==1,"Expected native Raditz story encounter.");
            var goku=game.PlanningPlayers.FirstOrDefault(i=>game.State.Party[i].Curve==0,-1);
            var piccolo=game.PlanningPlayers.FirstOrDefault(i=>game.State.Party[i].Curve==2,-1);
            if(b.RaditzStage!=PcRaditzStage.Held)Require(goku>=0,"Actual Goku is unavailable for the required grab; no invented resurrection or forced Raditz victory.");
            Require(piccolo>=0,"Actual Piccolo is unavailable for Special Beam Cannon.");
            if(b.GohanSupportFlags==0)
            {
                var slot=Enumerable.Range(0,game.State.Inventory.Count).FirstOrDefault(game.CanUseGohanSupport,-1);
                Require(progress.EarnedGohanCard&&slot>=0,"Required actual Popo Gohan card is not held.");
                Step("earned-Gohan-support",g=>g.UseBattleItem(slot,-1),new{Slot=slot,Item=26});progress.ItemsUsed++;progress.UsedGohanSupport=true;return;
            }
            var ki=Enumerable.Range(0,game.State.Hand.Count).Where(c=>game.AvailableSkills(piccolo,c).Contains(4)).OrderByDescending(c=>game.State.Hand[c].Attack).ThenByDescending(c=>game.State.Hand[c].Defense).FirstOrDefault(-1);
            if(ki<0)
            {
                var card=Enumerable.Range(0,game.State.Hand.Count).OrderByDescending(c=>game.State.Hand[c].Attack).ThenByDescending(c=>game.State.Hand[c].Defense).First();
                var chi=Enumerable.Range(0,game.State.Inventory.Count).FirstOrDefault(i=>game.State.Inventory[i].Id==12&&game.BattleItemTargets(i).Contains(card),-1);
                if(chi>=0){Step("held-ChiChi",g=>g.UseBattleItem(chi,card),new{Slot=chi,Card=card});progress.ItemsUsed++;return;}
                Require(b.RaditzStage!=PcRaditzStage.Held,"Held Raditz has no actual affordable Piccolo Ki card; preserve the boundary, without replacing cards.");
                // Reserve any existing Ki card; cycle real non-Ki cards before
                // committing Goku, rather than consuming the held beam card.
                var orders=new List<PcOrder>();var free=Enumerable.Range(0,game.State.Hand.Count).Where(c=>game.State.Hand[c].Style!=5).OrderByDescending(c=>game.State.Hand[c].Defense).ThenBy(c=>game.State.Hand[c].Attack).ToList();
                foreach(var player in new[]{goku,piccolo}){if(free.Count==0)break;var c=free[0];free.RemoveAt(0);Require(game.AvailableSkills(player,c).Contains(0),"No public physical cycling order.");orders.Add(new(player,c,0,0));}
                Require(orders.Count>0,"Piccolo has insufficient actual Ki and no disposable non-Ki cards; no synthetic refill.");Commit(orders,"raditz-find-Ki-card");return;
            }
            if(b.RaditzStage==PcRaditzStage.Held)
            {Require(game.BattleOrderTargets(piccolo,ki,4).Contains(0),"No public held-beam target.");progress.OrderedHeldBeam=true;Commit([new(piccolo,ki,4,0)],"held-Special-Beam-Cannon");return;}
            var grabCard=Enumerable.Range(0,game.State.Hand.Count).Where(c=>c!=ki&&game.AvailableSkills(goku,c).Contains(PcSession.GrabSkill)).OrderByDescending(c=>game.State.Hand[c].Defense).ThenByDescending(c=>game.State.Hand[c].Attack).FirstOrDefault(-1);
            Require(grabCard>=0,"No legal public Goku grab preserving the actual Piccolo beam card.");
            Commit([new(goku,grabCard,PcSession.GrabSkill,0)],"Goku-grab-reserve-beam-card");
        }
        private void Commit(IReadOnlyList<PcOrder> orders,string name)
        {
            Require(progress.Rounds<200,"Native initial-prefix200-round bound reached.");
            Step(name,g=>g.CommitRound(orders),new{Encounter=game.State.Battle!.Encounter,Round=game.State.Battle.Round,Orders=orders});progress.Rounds++;
            SourceInvalidCaveSurvivor();
        }
        private bool SourceInvalidCaveSurvivor()
        {
            if(game.State.Map!=2||!game.State.Party.Any(p=>p.Curve is 0 or 2&&p.Hp==0))return false;
            progress.Status="SourceInvalidRequiredSurvivor";
            progress.Reason="Source map2 requires both Goku and Piccolo to survive. The pinned historical E12 runtime omitted that defeat guard; this exact KO state is preserved without accepting native victory, rewards, rollback or retry.";
            return true;
        }
        private void OrdinaryRound()
        {
            var b=game.State.Battle!;Require(game.State.Story is null||game.State.Story.Stage is PcStoryStage.PopoBattle or PcStoryStage.CaveGuard,"Unexpected story battle before Raditz.");
            var players=game.PlanningPlayers.OrderByDescending(i=>game.State.Party[i].Bp).Take(5).ToList();
            if(players.Count>1)
            {
                var injured=players.OrderBy(i=>(double)game.State.Party[i].Hp/game.State.Party[i].MaxHp).First();var p=game.State.Party[injured];
                if(p.Hp*5<=p.MaxHp*3&&players.Any(i=>i!=injured&&(long)game.State.Party[i].Hp*p.MaxHp>(long)p.Hp*game.State.Party[i].MaxHp))
                {players.Remove(injured);progress.AwaitOrders++;}
            }
            Require(players.Count is >0 and <=2,"Initial-prefix joint card policy requires one or two actual ready fighters.");
            int[] damage=[0,1,2,3,5,6,7,8,9,10,12,14,17,18,19,20,21,22,23,24,25,28,29,32,38,39,40,41,43,48,50,52,55,63];
            var candidates=new Dictionary<int,List<(PcOrder Order,int Score)>>();
            foreach(var player in players)
            {
                var choices=new List<(PcOrder,int)>();var p=game.State.Party[player];
                for(var card=0;card<game.State.Hand.Count;card++)foreach(var skill in game.AvailableSkills(player,card).Where(s=>s>=0))
                {
                    var hand=game.State.Hand[card];var action=content.Data.ResolveAction(p.Id,skill,hand.Attack);if(!damage.Contains(action.ActionId))continue;
                    var kiCost=game.SkillCost(player,card,skill);
                    if(progress.Leg==2&&p.Curve==2&&kiCost>0&&p.Ki-kiCost<10)continue;
                    var targets=game.BattleOrderTargets(player,card,skill);if(targets.Count==0)continue;
                    var grouped=targets.Contains(PcSession.AllBattleTargets);var target=grouped?PcSession.AllBattleTargets:targets.OrderBy(i=>b.Enemies[i].Hp).ThenByDescending(i=>b.Enemies[i].Attack).First();
                    var coverage=grouped?b.Enemies.Count(e=>e.Hp>0&&e.BattlePresent&&!e.Unavailable):1;
                    // Rank visible legal choices only. No trial rounds, damage
                    // roll forecasts, random-state reads or generated cards.
                    var score=coverage*100+hand.Defense*15+hand.Attack*10+action.Scale*2-kiCost*3-(hand.Defense<4?400:0);
                    choices.Add((new(player,card,skill,target),score));
                }
                Require(choices.Count>0,"No real affordable ordinary battle choice.");candidates[player]=choices.OrderByDescending(c=>c.Item2).ThenBy(c=>c.Item1.Card).ThenBy(c=>c.Item1.Skill).ToList();
            }
            var best=int.MinValue;var orders=new List<PcOrder>();var draft=new List<PcOrder>();var used=new HashSet<int>();
            void Select(int index,int score)
            {
                if(index==players.Count){if(score>best){best=score;orders=[..draft];}return;}
                foreach(var candidate in candidates[players[index]])
                {if(!used.Add(candidate.Order.Card))continue;draft.Add(candidate.Order);Select(index+1,score+candidate.Score);draft.RemoveAt(draft.Count-1);used.Remove(candidate.Order.Card);}
            }
            Select(0,0);Require(orders.Count==players.Count,"No unique real card assignment for the selected ready fighters.");Commit(orders,"ordinary-round");
        }
        private void RouteOne()
        {
            Require(game.State.Phase==PcPhase.Field,"Initial route needs released field control.");
            Require(game.State.Party.Where(p=>p.Curve is 0 or 2).All(p=>p.Hp>0),"A required first-map fighter is KO outside its permitted scripted aftermath; no invalid-success recovery branch is admitted.");
            if(progress.Leg==0){Require(game.State.Map==0&&game.State.RoomDoor is null,"Opening did not release the original first field.");progress.Leg=1;Sample("opening-field");Capture("opening-field");return;}
            if(progress.HealingStage!=0){HealOne();return;}
            if(progress.CaveTransit<2&&game.State.Map==0&&game.State.RoomDoor is null&&game.State.Party.Any(p=>p.Curve is 0 or 2&&p.Hp>0&&
                (p.Hp*5<=p.MaxHp*3||progress.Leg==2&&(p.Ki<Math.Min(10,p.MaxKi)||!progress.PreRaditzRestored&&(p.Hp<p.MaxHp||p.Ki<p.MaxKi)))))
            {
                Require(progress.HealerVisits<6,"Six actual healer detours exhausted; preserve current progress for player strategy review.");
                progress.HealerVisits++;progress.HealingStage=1;Capture("healer-detour");return;
            }
            if(!progress.SuppliesPrepared){ProcurementOne();return;}
            Require(game.State.Map==0||progress.Leg==2&&game.State.Map==2||game.State.RoomDoor==4,"Walking prefix reached an unexpected map/room.");
            if(game.State.RoomDoor==4)
            {Require(progress.PopoVictories==1&&progress.EarnedGohanCard,"Popo room did not grant the actually earned Gohan card.");ExitOne();return;}
            if(progress.Leg==1&&progress.EarnedGohanCard){progress.Leg=2;Capture("earned-Gohan-card-field");return;}
            if(progress.Leg==1){var room=content.Data.Rooms.Single(r=>r.Door==4);TravelToward(room.ReturnX,room.ReturnY,targetDoor:4);return;}
            Require(progress.Leg==2,"Unexpected prefix leg.");
            if(progress.CaveTransit<3){CaveTransitOne();return;}
            if(HeldFieldRecoveryForRaditz())return;
            // Cave damage is earned. The historical full-restoration marker
            // cannot demand a south-healer backtrack from the northern island.
            var raditz=game.VisibleNpcs.Single(n=>n.TriggerScript==1);TravelToward(raditz.X,raditz.Y,targetNpc:raditz.Id);
        }
        private void CaveTransitOne()
        {
            if(progress.CaveTransit==0)
            {
                Require(game.State.Map==0&&game.State.RoomDoor is null&&!game.QuestFlag(10),"New cave transit needs its actual southern field and unbeaten guard; no invented prior cave history.");
                progress.CaveTransit=1;Capture("cave-south-route");return;
            }
            if(progress.CaveTransit==1)
            {
                if(game.State.Map==2){progress.CaveTransit=2;Capture("actual-cave-south-entry");return;}
                Require(game.State.Map==0&&game.State.RoomDoor is null,"Southern cave approach lost its actual map0 field.");
                var warp=game.Data.Map(0).Warps.Single(w=>w.X==856&&w.Y==864&&w.DestinationMap==2&&w.DestinationX==1152&&w.DestinationY==1240);
                TravelToward(warp.X,warp.Y,targetWarp:warp);return;
            }
            Require(progress.CaveTransit==2,"Unexpected cave transit stage.");
            if(game.State.Map==0)
            {
                Require((game.State.X,game.State.Y)==(800,784)&&!game.State.Flying&&game.QuestFlag(10)&&progress.CaveGuardVictories==1,"Cave north return lacks its actual exit and earned guard victory.");
                progress.CaveTransit=3;Capture("actual-cave-north-return");return;
            }
            Require(game.State.Map==2&&game.State.RoomDoor is null&&!game.State.Flying,"Cave transit lost its walking map2 owner.");
            if(!game.QuestFlag(10))
            {
                var guard=game.VisibleNpcs.Single(n=>n.Id==49);Require(guard.TriggerScript==3,"Actual cave guard does not own source script3.");
                Navigate(640,324,targetNpc:guard.Id);return;
            }
            var north=game.Data.Map(2).Warps.Single(w=>w.X==640&&w.Y==16&&w.Direction==0x20&&w.DestinationMap==0&&w.DestinationX==800&&w.DestinationY==784);
            Navigate(north.X,north.Y,targetWarp:north);
        }
        private bool HeldFieldRecoveryForRaditz()
        {
            if(!game.CanOpenFieldItems)return false;
            foreach(var player in Enumerable.Range(0,game.State.Party.Count).OrderBy(i=>(double)game.State.Party[i].Hp/Math.Max(1,game.State.Party[i].MaxHp)))
            {
                var actor=game.State.Party[player];var needsHp=actor.Hp*5<=actor.MaxHp*4;var needsKi=actor.Curve==2&&actor.Ki<10;
                if(!needsHp&&!needsKi)continue;
                foreach(var item in needsKi?new[]{4,3,8,14}.Concat(needsHp?new[]{0,1,2}:[]):new[]{0,1,2,8,14})
                {
                    var target=item==14?PcSession.WholeFieldParty:player;
                    var slot=Enumerable.Range(0,game.State.Inventory.Count).FirstOrDefault(i=>game.State.Inventory[i].Id==item&&game.FieldItemTargets(i).Contains(target),-1);
                    if(slot<0)continue;
                    Step("held-post-cave-field-recovery",g=>g.BeginFieldRecovery(slot,target),new{Slot=slot,Item=item,Target=target});progress.ItemsUsed++;return true;
                }
            }
            return false;
        }
        private void ProcurementOne()
        {
            var home=content.Data.Rooms.Single(r=>r.Door==0);var merchant=content.Data.Rooms.Single(r=>r.Door==7);
            switch(progress.ProcurementStage)
            {
                case 0:progress.ProcurementStage=1;Capture("supplies-route");return;
                case 1:
                    if(game.State.RoomDoor==0){progress.ProcurementStage=2;Capture("starting-house-entered");return;}
                    Require(game.State.Map==0&&game.State.RoomDoor is null,"Starting-money route reached an unexpected owner.");TravelToward(home.ReturnX,home.ReturnY,targetDoor:0);return;
                case 2:
                    Require(game.State.RoomDoor==0,"Starting gift requires the actual first house.");TalkNorth(game.VisibleNpcs.Single(n=>n.Id==1),3,"starting-40-Zeni-Talk");return;
                case 3:
                    Require(progress.MoneyGiftObserved&&game.QuestFlag(1)&&game.State.Zeni>=40,"Unclaimed source NPC1 gift must award its actual40Zeni before shopping.");
                    if(game.State.RoomDoor is null){progress.ProcurementStage=4;Capture("starting-gift-field-return");return;}
                    Require(game.State.RoomDoor==0,"Starting house exit lost its source room.");ExitOne();return;
                case 4:
                    if(game.State.RoomDoor==7){progress.ProcurementStage=5;Capture("merchant7-entered");return;}
                    Require(game.State.Map==0&&game.State.RoomDoor is null,"Merchant route reached an unexpected owner.");TravelToward(merchant.ReturnX,merchant.ReturnY,targetDoor:7);return;
                case 5:
                    Require(game.State.RoomDoor==7,"Supplies require the actual merchant7.");TalkNorth(game.VisibleNpcs.Single(n=>n.Id==14),6,"merchant7-Talk");return;
                case 6:throw new InvalidOperationException("Merchant preparation has no active public shop owner; preserve its exact state.");
                case 7:
                    Require(progress.KamiBought==4,"Four actual purchases are required; no supplied stock.");
                    if(game.State.RoomDoor is null){progress.SuppliesPrepared=true;progress.ProcurementStage=8;Capture("purchased-supplies-field-return");return;}
                    Require(game.State.RoomDoor==7,"Merchant exit lost its source room.");ExitOne();return;
                default:throw new InvalidOperationException("Unexpected preparation stage without completed supplies.");
            }
        }
        private void ShopOne()
        {
            Require(progress.ProcurementStage==6&&game.State.RoomDoor==7&&game.State.Dialogue?.Shop is{Door:7},"Unexpected merchant in bounded supply route.");
            var shop=game.State.Dialogue!.Shop!;
            if(progress.KamiBought==4){Require(game.State.Inventory.Count(i=>i.Id==0)>=4,"The completed real cart must contain its four purchased Kami before leaving the shop.");progress.ProcurementStage=7;Step("leave-supply-shop",g=>g.LeaveShop());return;}
            Require(progress.MoneyGiftObserved&&progress.KamiBought is >=0 and <4,"Supply cart lacks the actual earned money gift.");
            if(shop.Mode==PcShopMode.Menu){Step("choose-supply-Buy",g=>g.ChooseShopMode(PcShopMode.Buy));return;}
            Require(shop.Mode==PcShopMode.Buy,"Supply preparation never sells held cards.");
            var entry=game.ShopStock.Single(e=>e.Item==0);Require(entry.Price==10&&game.CanBuyShopItem(entry.Slot),"Actual merchant must have room/funds for the next10Zeni Kami.");
            if(shop.Cursor!=entry.Slot){Step("select-Kami",g=>g.SelectShopRow(entry.Slot),new{entry.Slot});return;}
            Step("purchase-Kami",g=>g.TradeShop(entry.Slot,false),new{entry.Slot,entry.Item,entry.Price});
        }
        private void TalkNorth(PcNpcPlacement npc,int nextStage,string label)
        {
            if(!ApproachNorthService(npc))return;
            progress.ProcurementStage=nextStage;Step(label,g=>g.Talk(),new{Npc=npc.Id});
        }
        private bool ApproachNorthService(PcNpcPlacement npc)
        {
            var map=game.Data.Map(game.State.Map);
            bool Contact(int x,int y)
            {
                var py=y-8;if((uint)x>=map.Width||(uint)py>=map.Height)return false;
                if(map.TerrainAt(x,py)==0x44)py-=16;
                return Hit(x,py,npc.X,npc.Y,npc.HalfWidth,npc.HalfHeight);
            }
            if(Contact(game.State.X,game.State.Y))
            {
                if(game.State.Facing!=1){Step("face-service-NPC",g=>g.Move(0,-1),new{Npc=npc.Id});return false;}
                return true;
            }
            var can=TerrainQuery();var poses=Enumerable.Range(npc.Y+8,41).Where(y=>Contact(npc.X,y)&&ClearGround(npc.X,y,can)).ToArray();
            Require(poses.Length>0,"Controller found no source-valid walking/Talk pose for the actual service NPC.");
            var ty=poses.OrderBy(y=>Math.Abs(y-game.State.Y)).ThenByDescending(y=>y).First();Navigate(npc.X,ty);return false;
        }
        private void HealOne()
        {
            var room=content.Data.Rooms.Single(r=>r.Door==1);
            if(progress.HealingStage==1)
            {
                if(game.State.RoomDoor==1){progress.HealingStage=2;Capture("healer-entered");return;}
                Require(game.State.Map==0&&game.State.RoomDoor is null,"Healer detour left its actual field.");TravelToward(room.ReturnX,room.ReturnY,targetDoor:1);return;
            }
            Require(game.State.RoomDoor==1,"Healer service lost its actual room.");
            if(progress.HealingStage==2)
            {
                var npc=game.VisibleNpcs.Single(n=>n.Id==3);if(!ApproachNorthService(npc))return;
                progress.HealingStage=3;Step("healer-Talk",g=>g.Talk());return;
            }
            Require(progress.HealingStage==3,"Unknown healer detour stage.");ExitOne();
            if(game.State.RoomDoor is null){progress.HealingStage=0;if(progress.Leg==2)progress.PreRaditzRestored=game.State.Party.Where(p=>p.Curve is 0 or 2).All(p=>p.Hp==p.MaxHp&&p.Ki==p.MaxKi);Capture("healer-field-return");}
        }
        private void ExitOne()
        {
            var map=game.Data.Map(game.State.Map);var exits=new List<(int X,int Y)>();
            for(var y=16;y<=map.Height-16;y+=8)for(var x=16;x<=map.Width-16;x+=8)if(map.TerrainAt(x,y)==0x10)exits.Add((x,y));
            Require(exits.Count>0,"Actual interior has no walkable source exit tile.");
            var exit=exits.OrderBy(p=>Math.Abs(p.X-game.State.X)+Math.Abs(p.Y-game.State.Y)).First();
            if(map.TerrainAt(game.State.X,game.State.Y)==0x10){Step("walk-room-exit",g=>g.Move(0,1));progress.Moves++;return;}
            Navigate(exit.X,exit.Y);
        }
        private static bool Hit(int x,int y,int ox,int oy,int w,int h)=>unchecked((ushort)(ox-x+w))<((w*2)&255)&&unchecked((ushort)(oy-y+h))<((h*2)&255);
        private Func<int,int,bool,int,bool> TerrainQuery()=>typeof(PcSession).GetMethod("CanStand",BindingFlags.NonPublic|BindingFlags.Instance)!.CreateDelegate<Func<int,int,bool,int,bool>>(game);
        private bool ClearGround(int x,int y,Func<int,int,bool,int,bool> can)
        {
            var map=game.Data.Map(game.State.Map);
            // Source flight gate checks terrain0 at the ground position and
            // fixed12x12 objects/actual actor type bounds. All-facing terrain
            // clearance also makes the eventual live arrival facing safe.
            return x>=16&&x<=map.Width-16&&y>=16&&y<=map.Height-16&&map.TerrainAt(x,y)==0&&
                Enumerable.Range(0,4).All(d=>can(x,y,false,d))&&
                !game.VisibleObjects.Any(o=>Hit(x,y,o.X,o.Y,12,12))&&
                !game.VisibleNpcs.Any(n=>Hit(x,y,n.X,n.Y,n.HalfWidth,n.HalfHeight));
        }
        private (int X,int Y) ClearPose(int cx,int cy,bool flightLattice)
        {
            var saved=game.Save();var can=TerrainQuery();var candidates=new List<(int X,int Y)>();
            for(var y=cy-32;y<=cy+32;y++)for(var x=cx-32;x<=cx+32;x++)
            {
                // Actual public flight moves4 fast or2 normal, never1. A
                // landing needs the two-pixel parity, not a four-pixel lattice.
                if(flightLattice&&(((x-game.State.X)&1)!=0||((y-game.State.Y)&1)!=0))continue;
                candidates.Add((x,y));
            }
            var found=candidates.OrderBy(p=>Math.Abs(p.X-cx)+Math.Abs(p.Y-cy)).ThenByDescending(p=>p.Y).ThenBy(p=>p.X).FirstOrDefault(p=>ClearGround(p.X,p.Y,can),(X:-1,Y:-1));
            Require(game.Save()==saved,"Read-only flight clearance planning changed native state.");
            Require(found.X>=0,"Controller found no clear nearby flight staging pose; this is not proof of a native traversal bug.");return found;
        }
        private void TravelToward(int tx,int ty,int? targetDoor=null,int? targetNpc=null,PcWarp? targetWarp=null)
        {
            Require(game.State.Map==0&&game.State.RoomDoor is null,"Outdoor initial travel stays on its actual first map.");
            var key=Json(new{tx,ty,targetDoor,targetNpc,targetWarp});
            if(progress.TravelGoal!=key)
            {progress.TravelGoal=key;progress.GroundApproach=false;progress.LandingX=null;progress.LandingY=null;path.Clear();pathKey="";}
            if(!game.State.Flying)
            {
                // A geometry route may temporarily land to walk around a
                // flight barrier or change parity. Its saved air waypoint is
                // still the goal; this is not the final ground approach.
                if(!progress.GroundApproach&&progress.LandingX is{} ax&&progress.LandingY is{} ay)
                {Navigate(ax,ay,goalFlying:true);return;}
                if(progress.GroundApproach||Math.Abs(game.State.X-tx)+Math.Abs(game.State.Y-ty)<=96)
                {progress.GroundApproach=true;Navigate(tx,ty,targetDoor,targetNpc,targetWarp:targetWarp);return;}
                if(ClearGround(game.State.X,game.State.Y,TerrainQuery()))
                {Step("public-takeoff",g=>Require(g.ToggleFlight(),"Public takeoff refused its read-only clear staging pose."));progress.FlightToggles++;return;}
                // A returned doorway may still occupy the source-sized object
                // bounds. Walk clear through the same public collision owner.
                var clear=ClearPose(game.State.X,game.State.Y,false);Navigate(clear.X,clear.Y);return;
            }
            if(progress.LandingX is null||progress.LandingY is null)
            {
                var clearance=targetNpc is{} id?game.VisibleNpcs.Single(n=>n.Id==id).HalfHeight:0;
                var landing=ClearPose(tx,ty+clearance+32,true);progress.LandingX=landing.X;progress.LandingY=landing.Y;
            }
            var lx=progress.LandingX??throw new InvalidOperationException("Controller has no flight landing X.");
            var ly=progress.LandingY??throw new InvalidOperationException("Controller has no flight landing Y.");
            if(game.State.X==lx&&game.State.Y==ly)
            {
                Require(ClearGround(game.State.X,game.State.Y,TerrainQuery()),"Live landing pose is no longer source-clear; controller must not force landing.");
                progress.GroundApproach=true;Step("public-landing",g=>Require(g.ToggleFlight(),"Public landing refused its read-only clear staging pose."));progress.FlightToggles++;return;
            }
            Navigate(lx,ly,goalFlying:true);
        }
        private void Navigate(int tx,int ty,int? targetDoor=null,int? targetNpc=null,bool? goalFlying=null,PcWarp? targetWarp=null)
        {
            var map=game.Data.Map(game.State.Map);var flying=game.State.Flying;var airGoal=goalFlying??flying;var key=Json(new{map.Id,game.State.RoomDoor,airGoal,tx,ty,targetDoor,targetNpc,targetWarp});
            if((game.State.X,game.State.Y)==(tx,ty)&&flying==airGoal)
            {
                Require(!flying,"Controller reached its flight waypoint without its public landing continuation.");
                if(targetWarp is not null){Step("walk-warp-contact",g=>g.Move(0,-1),new{Warp=targetWarp});progress.Moves++;return;}
                if(targetDoor is not null){Step("walk-door-contact",g=>g.Move(0,-1),new{Door=targetDoor});progress.Moves++;return;}
                if(targetNpc is not null){Step("walk-NPC-contact",g=>g.Move(0,-1),new{Npc=targetNpc});progress.Moves++;return;}
                throw new InvalidOperationException("Reached a walking waypoint without a route continuation.");
            }
            if(path.Count==0||pathKey!=key)Plan(tx,ty,targetDoor,targetNpc,key,airGoal,targetWarp);
            Require(path.Count>0,"Read-only controller planner found no next public movement input.");
            var move=path[0];var before=(game.State.Map,game.State.X,game.State.Y,game.State.Flying);
            if(move.Toggle)
            {Step("route-flight-toggle",g=>Require(g.ToggleFlight(),"Source-clear planned public flight toggle was refused."),new{ToFlying=move.Flying});progress.FlightToggles++;}
            else
            {Step(flying?"fly":"walk",g=>g.Move(move.Dx,move.Dy,fastFlight:move.FastFlight),new{move.Dx,move.Dy,move.FastFlight});progress.Moves++;if(flying)progress.FlightMoves++;}
            if(game.State.Map==before.Map&&game.State.X==move.X&&game.State.Y==move.Y&&game.State.Flying==move.Flying)path.RemoveAt(0);
            else
            {
                path.Clear();pathKey="";
                Require((game.State.Map,game.State.X,game.State.Y,game.State.Flying)!=before||game.State.Story is not null||game.State.Battle is not null||game.State.PendingFieldScript is not null,"Public movement was blocked despite the controller plan; preserve the exact field boundary without inferring a game bug.");
            }
        }
        private void Plan(int tx,int ty,int? targetDoor,int? targetNpc,string key,bool airGoal,PcWarp? targetWarp)
        {
            var before=game.Save();var map=game.Data.Map(game.State.Map);
            var start=(X:game.State.X,Y:game.State.Y,Flying:game.State.Flying);var goal=(X:tx,Y:ty,Flying:airGoal);
            // Walking routes stay walking; outdoor air travel may temporarily
            // land, walk and take off through actual public input owners.
            var multimode=airGoal&&game.State.RoomDoor is null&&!map.Interior;
            var can=TerrainQuery();var objects=game.VisibleObjects;var npcs=game.VisibleNpcs;
            var toggles=new Dictionary<(int,int),bool>();
            bool CanToggle(int x,int y)
            {if(!toggles.TryGetValue((x,y),out var clear)){clear=ClearGround(x,y,can);toggles[(x,y)]=clear;}return clear;}
            int Distance((int X,int Y,bool Flying) p)=>Math.Abs(tx-p.X)+Math.Abs(ty-p.Y);
            int Estimate((int X,int Y,bool Flying) p)=>multimode?(Math.Abs(tx-p.X)+3)/4+(Math.Abs(ty-p.Y)+3)/4:Distance(p);
            var frontier=new PriorityQueue<(int X,int Y,bool Flying),(int F,int H,int Slow,int Order)>();
            var costs=new Dictionary<(int X,int Y,bool Flying),(int Steps,int Slow)>{{start,(0,0)}};
            var previous=new Dictionary<(int X,int Y,bool Flying),((int X,int Y,bool Flying) At,int Dx,int Dy,bool FastFlight,bool Toggle)>();
            var order=0;var found=false;var limited=false;
            var diagnostic=new PlanDiagnostic{Map=map.Id,Start=start.ToString(),Goal=goal.ToString(),MinX=start.X,MaxX=start.X,MinY=start.Y,MaxY=start.Y,ClosestX=start.X,ClosestY=start.Y,ClosestFlying=start.Flying,ClosestDistance=Distance(start)};
            progress.LastPathDiagnostic=diagnostic;
            void Offer((int X,int Y,bool Flying) from,(int X,int Y,bool Flying) next,int dx,int dy,bool fast,bool toggle)
            {
                var atCost=costs[from];var cost=(Steps:atCost.Steps+1,Slow:atCost.Slow+(toggle||!next.Flying||!fast?1:0));
                if(costs.TryGetValue(next,out var old)&&(old.Steps<cost.Steps||old.Steps==cost.Steps&&old.Slow<=cost.Slow))return;
                if(!costs.ContainsKey(next))
                {
                    if(next.Flying)diagnostic.AirNodes++;else diagnostic.GroundNodes++;
                    diagnostic.MinX=Math.Min(diagnostic.MinX,next.X);diagnostic.MaxX=Math.Max(diagnostic.MaxX,next.X);diagnostic.MinY=Math.Min(diagnostic.MinY,next.Y);diagnostic.MaxY=Math.Max(diagnostic.MaxY,next.Y);
                    var distance=Distance(next);if(distance<diagnostic.ClosestDistance){diagnostic.ClosestDistance=distance;diagnostic.ClosestX=next.X;diagnostic.ClosestY=next.Y;diagnostic.ClosestFlying=next.Flying;}
                }
                costs[next]=cost;previous[next]=(from,dx,dy,fast,toggle);var h=Estimate(next);frontier.Enqueue(next,(cost.Steps+h,h,cost.Slow,order++));
            }
            if(start.Flying)diagnostic.AirNodes=1;else diagnostic.GroundNodes=1;
            frontier.Enqueue(start,(Estimate(start),Estimate(start),0,order++));
            while(frontier.TryDequeue(out var at,out var priority))
            {
                var current=costs[at];if(priority.F!=current.Steps+Estimate(at)||priority.Slow!=current.Slow)continue;
                if(at==goal){found=true;break;}
                if(costs.Count>=1500000){limited=true;break;}
                foreach(var (dx,dy,direction) in new[]{(0,-1,1),(-1,0,2),(1,0,3),(0,1,0)})
                {
                    if(direction==0?at.Y>=map.Height-16:direction==1?at.Y<16:direction==2?at.X<16:at.X>=map.Width-16)continue;
                    if(!can(at.X,at.Y,at.Flying,direction))continue;
                    var px=at.X+(direction==2?-4:direction==3?4:0);var py=at.Y+(direction==0?4:direction==1?-8:0);
                    if(!at.Flying&&objects.Any(o=>Hit(px,py,o.X,o.Y,o.HalfWidth,o.HalfHeight)&&!(o.Id==targetDoor&&direction==1)))continue;
                    if(!at.Flying&&npcs.Any(n=>Hit(px,py,n.X,n.Y,n.HalfWidth,n.HalfHeight)&&n.Id!=targetNpc))continue;
                    foreach(var distance in at.Flying?new[]{4,2}:new[]{1})
                    {
                        var next=(X:at.X+dx*distance,Y:at.Y+dy*distance,Flying:at.Flying);
                        if(!at.Flying&&game.State.RoomDoor is null&&map.Warps.Any(w=>HitsWarp(map.Id,w,next.X,next.Y)&&w!=targetWarp))continue;
                        Offer(at,next,dx,dy,at.Flying&&distance==4,false);
                    }
                }
                if(multimode&&CanToggle(at.X,at.Y))Offer(at,(at.X,at.Y,!at.Flying),0,0,false,true);
            }
            Require(game.Save()==before,"Read-only field planning changed the native game.");progress.PathPlans++;diagnostic.Found=found;
            Require(found,$"Controller {(limited?"planner node limit":"no multimode path")} onmap{map.Id} from{start} to{goal}; geometry diagnostic retained; no position assistance or native traversal-bug claim.");
            path.Clear();for(var at=goal;at!=start;){var p=previous[at];path.Add((at.X,at.Y,p.Dx,p.Dy,p.FastFlight,at.Flying,p.Toggle));at=p.At;}path.Reverse();
            diagnostic.PlannedToggles=path.Count(p=>p.Toggle);diagnostic.PlannedWalkingMoves=path.Count(p=>!p.Toggle&&!p.Flying);diagnostic.PlannedNormalFlightMoves=path.Count(p=>!p.Toggle&&p.Flying&&!p.FastFlight);diagnostic.PlannedFastFlightMoves=path.Count(p=>!p.Toggle&&p.FastFlight);
            diagnostic.TogglePoses=path.Where(p=>p.Toggle).Select(p=>$"({p.X},{p.Y})->{(p.Flying?"flight":"walking")}").ToArray();pathKey=key;
        }
        private static bool HitsWarp(int map,PcWarp warp,int x,int y)=>map is 2 or 10 or 17
            ?warp.Direction==0x20&&y<=warp.Y&&unchecked((ushort)(warp.X-x+16))<32
            :Hit(x,y,warp.X,warp.Y,8,8);
    }
}
