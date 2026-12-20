using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Data-only aliases over the default-class clips already qualified/published.
// Raw count/rank stay in each canonical selector and native saved owner.
public static partial class PcOrdinaryBarrageAliasPublisher
{
    private static readonly string[] RequiredInputHashes=
    [
        "E2E637C71002EC05903C92889B459B35F6EAC6DC3302ADD5EABE3723281031D6", //14392 result selectors
        "FC8A4F1D1E4C7A214CEF3F6872C04E3EF20C1965E8CBCCFEBD143DC7748B83E6", //14400 complete tails
        "B7C5996FFD683FBFA204514E65D2A48B56233D16B067C45D9529B7C4D2A18DC6", //14403 missing bytes
        "B11EBC1B2D3EBCDD97E4F10620FB194AEC57A9EAD81F6F249C14FF7DB7EB18B0", //14387 base miss
        "65012C9534F8C2B893C43909308B2B622622DA6B12FF59BD68A17863FEF660F3", //14394 actual h1/r2/m4
        "4875B2F716DA441797708D9D44C6387F5A7081114665DB10D7D3C2E9ADCC5EB9", //14395 raw rank3/4
        "27DD998BB32789030CECD18A7B749FD6B31BFCDF6BBC9806F7B6AB91DED56486", //14401 independent hit/miss witnesses
        "6221D298C2C6712EFEC84302950F3E20BC2565B62E2E1864F528DA8CAAA85E30", //14339 old weak h1/h4 basis
        "2A89FE15B5FFE70E3F75F813922AB218CDB7695C640AF06C1918798E7EBCE411", //14396 exact raw3/4 witness
        "165DB05833BEE11252FD9BCF7F7DA574A40341CE9D0D7EB05EF7D28D2A4D8E47"  //14405 retains palette/favorite guards
    ];
    public static void Upgrade(string previous,string proofReceipt,string expectedProofSha256,string destination)
        =>UpgradeCore(previous,proofReceipt,expectedProofSha256,null,null,destination);

    public static void Upgrade(string previous,string proofReceipt,string expectedProofSha256,string rankProofReceipt,string expectedRankProofSha256,string destination)
        =>UpgradeCore(previous,proofReceipt,expectedProofSha256,rankProofReceipt,expectedRankProofSha256,destination);

    private static void UpgradeCore(string previous,string proofReceipt,string expectedProofSha256,string? rankProofReceipt,string? expectedRankProofSha256,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".ordinary-barrage-aliases.json"))throw new IOException("Choose fresh canonical-alias outputs.");
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var proofBytes=File.ReadAllBytes(proofReceipt);if(Hash(proofBytes)!=expectedProofSha256.ToUpperInvariant())throw new InvalidDataException("The explicit reviewed hit-alias proof hash changed.");
        using var proofDocument=JsonDocument.Parse(proofBytes);var proof=proofDocument.RootElement;
        if(proof.GetProperty("Format").GetString()==Raw7AliasProofFormat)
        {
            if(rankProofReceipt is not null)throw new InvalidDataException("Raw7 rank witnesses belong to its combined explicit proof.");
            UpgradeRaw7Core(previous,proofReceipt,proofBytes,proof,destination);return;
        }
        if(expectedProofSha256.ToUpperInvariant()!="1B54E4744A026C9C72FB3B7BC19312C40622DB957D533A26231BA1F51430A22E")throw new InvalidDataException("The explicit reviewed hit-alias proof hash changed.");
        if(proof.GetProperty("Format").GetString()!="lotss-ordinary-barrage-hit-alias-proof-1"||!proof.GetProperty("Passed").GetBoolean()||!proof.GetProperty("NoNewGameplayOrSourceVmRun").GetBoolean()||proof.GetProperty("OriginalCpuExecuted").GetBoolean()||proof.GetProperty("OtherActionAliasesQualified").GetBoolean())throw new InvalidDataException("Expected read-only hit-alias closure.");
        var inputs=proof.GetProperty("Inputs").EnumerateArray().ToArray();var inputHashes=new HashSet<string>(StringComparer.Ordinal);
        foreach(var input in inputs)
        {
            var path=input.GetProperty("Path").GetString()!;var sha=input.GetProperty("Sha256").GetString()!;
            if(Hash(File.ReadAllBytes(path))!=sha)throw new InvalidDataException("A pinned source/primary hit-alias input changed.");inputHashes.Add(sha);
        }
        if(RequiredInputHashes.Any(sha=>!inputHashes.Contains(sha)))throw new InvalidDataException("Hit aliases require the complete reviewed source and primary witnesses.");
        var coverage=proof.GetProperty("PrimaryHitReadClosure").EnumerateArray().ToArray();
        foreach(var (start,end) in new[]{("9E93ED","9E95AF"),("9E95B0","9E979D"),("9E81F7","9E82FF")})
        {
            var matches=coverage.Where(r=>r.GetProperty("Start").GetString()==start&&r.GetProperty("End").GetString()==end).ToArray();
            if(matches.Length!=1||!matches[0].GetProperty("Complete").GetBoolean()||matches[0].GetProperty("MissingBytes").GetArrayLength()!=0||matches[0].GetProperty("Any79Or7ABytes").GetArrayLength()!=0)throw new InvalidDataException("Incomplete primary hit-magnitude closure.");
        }
        foreach(var (hits,rank,modifier,referenceHits,referenceRank) in new[]{(4,2,4,1,2),(4,3,4,1,3),(0,4,1,0,0)})
        {
            var matches=proof.GetProperty("WitnessAliases").EnumerateArray().Where(a=>a.GetProperty("Hits").GetInt32()==hits&&a.GetProperty("Rank").GetInt32()==rank&&a.GetProperty("Modifier").GetInt32()==modifier&&a.GetProperty("ReferenceHits").GetInt32()==referenceHits&&a.GetProperty("ReferenceRank").GetInt32()==referenceRank).ToArray();
            if(matches.Length!=1||!matches[0].GetProperty("Passed").GetBoolean()||!matches[0].GetProperty("NoMagnitudeRead").GetBoolean()||matches[0].GetProperty("Equal").EnumerateObject().Any(p=>!p.Value.GetBoolean())||
                matches[0].GetProperty("Consumers").GetArrayLength()==0||matches[0].GetProperty("Consumers").EnumerateArray().Any(v=>v.GetInt32() is not(8 or 46)))throw new InvalidDataException("Missing complete independent hit/miss equality witness.");
        }
        var rules=proof.GetProperty("AliasRules");var positive=rules.GetProperty("Positive");var miss=rules.GetProperty("Miss");
        if(!rules.GetProperty("OnlyExistingQualifiedProfiles").GetBoolean()||!rules.GetProperty("SameCasterTargetAndOwner").GetBoolean()||!rules.GetProperty("SameFlagsAndPalette").GetBoolean()||
            !rules.GetProperty("PreserveRawModifier").GetBoolean()||!rules.GetProperty("PreserveRawRank").GetBoolean()||!rules.GetProperty("PreserveRawHitCount").GetBoolean()||!rules.GetProperty("NoNewImageOrClipRequired").GetBoolean()||
            !rules.GetProperty("RawActions").EnumerateArray().Select(v=>v.GetInt32()).SequenceEqual(new[]{3})||!rules.GetProperty("EffectIds").EnumerateArray().Select(v=>v.GetInt32()).SequenceEqual(new[]{34})||
            positive.GetProperty("ExistingRawHits").GetInt32()!=1||!positive.GetProperty("AliasRawHits").EnumerateArray().Select(v=>v.GetInt32()).SequenceEqual(new[]{2,3,4})||
            !positive.GetProperty("RawRanks").EnumerateArray().Select(v=>v.GetInt32()).SequenceEqual(new[]{0,1,2,3,4})||!positive.GetProperty("RawModifiers").EnumerateArray().Select(v=>v.GetInt32()).SequenceEqual(new[]{1,2,3,4})||
            miss.GetProperty("ExistingRawHits").GetInt32()!=0||miss.GetProperty("ExistingRawRank").GetInt32()!=0||miss.GetProperty("ExistingRawModifier").GetInt32()!=1||miss.GetProperty("AliasRawHits").GetInt32()!=0||miss.GetProperty("AliasRawModifier").GetInt32()!=1||
            !miss.GetProperty("AliasRawRanks").EnumerateArray().Select(v=>v.GetInt32()).SequenceEqual(new[]{1,2,3,4})||proof.GetProperty("GuardsPreserved").EnumerateObject().Any(v=>!v.Value.GetBoolean())||
            proof.GetProperty("ClockAndAudio").EnumerateObject().Any(v=>!v.Value.GetBoolean())||proof.GetProperty("ForbiddenMagnitudeConsumers").GetProperty("PresentAsBytesInCompleteClosure").GetBoolean()||
            proof.GetProperty("ZeroOrPositiveHitSelectors").GetProperty("Opcode2E").GetString()!="85D858"||proof.GetProperty("ZeroOrPositiveHitSelectors").GetProperty("Opcode08").GetString()!="85D873")throw new InvalidDataException("Changed reviewed hit-only alias rules or preserved source guards.");
        using var parent=new PcContent(previous);var data=parent.Data;var bank=data.BattleArtwork!.Skills!;var original=bank.Tracks.ToArray();var canonical=original.Where(t=>t.Scene==PcOrdinaryBarrageContext.Scene).ToArray();var basis=canonical.Where(IsSourceBasis).ToArray();if(basis.Length==0)throw new InvalidDataException("Expected published canonical barrage basis.");
        if(canonical.Any(t=>t.Actor!=PcOrdinaryBarrageContext.DefaultClass||t.Action!=3||t.Target is not null||t.Enemy||t.Air||t.Flags is not(0 or 1)))throw new InvalidDataException("Existing aliases cannot widen canonical source classes.");
        var basisProofPath=previous+".ordinary-barrage-tracks.json";var basisProofBytes=File.ReadAllBytes(basisProofPath);using var basisDocument=JsonDocument.Parse(basisProofBytes);var basisProof=basisDocument.RootElement;
        if(!basisProof.GetProperty("Passed").GetBoolean()||basisProof.GetProperty("ContentSha256").GetString()!=Hash(File.ReadAllBytes(previous)))throw new InvalidDataException("Canonical basis package differs from its qualified publication sidecar.");
        foreach(var source in basis)
            if(!basisProof.GetProperty("CanonicalProfiles").EnumerateArray().Any(p=>p.GetProperty("Flags").GetInt32()==source.Flags&&p.GetProperty("Context").GetInt32()==source.Context&&p.GetProperty("Result").GetInt32()==source.Result&&p.GetProperty("Clip").GetInt32()==source.Clip))
                throw new InvalidDataException("An alias basis tuple has no existing qualified publication profile.");
        var tracks=original.ToList();var aliases=new List<object>();
        void Alias(PcSkillTrack source,int hits,int rank)
        {
            var modifier=PcOrdinaryBarrageContext.Modifier(source.Context);var palette=PcOrdinaryBarrageContext.Palette(source.Context);var context=PcOrdinaryBarrageContext.Create(hits,rank,modifier,palette);var kind=PcOrdinaryBarrageContext.Result(hits,rank);
            if(!PcOrdinaryBarrageContext.Valid(source.Actor,source.Target,source.Enemy,source.Air,source.Flags,source.Action,kind,context))throw new InvalidDataException("Invalid bounded canonical alias selector.");
            var existing=tracks.Where(t=>t.Scene==source.Scene&&t.Actor==source.Actor&&t.Target==source.Target&&t.Action==source.Action&&t.Enemy==source.Enemy&&t.Air==source.Air&&t.Flags==source.Flags&&t.Result==kind&&t.Context==context).ToArray();
            if(existing.Length>1||existing.Length==1&&existing[0].Clip!=source.Clip)throw new InvalidDataException("Conflicting previously published hit alias.");if(existing.Length==1)return;
            tracks.Add(source with{Context=context,Result=kind});aliases.Add(new{Class=source.Actor,Palette=palette,Flags=source.Flags,SourceHits=PcOrdinaryBarrageContext.Hits(source.Context),SourceRawRank=PcOrdinaryBarrageContext.RawRank(source.Context),RawHits=hits,RawRank=rank,Modifier=modifier,SourceContext=source.Context,Context=context,Result=kind,Clip=source.Clip,SameClip=true,SamePalette=true,SameFlags=true});
        }
        string? rankProofSha256=null;
        if(rankProofReceipt is not null)
        {
            rankProofSha256=ValidateRankProof(rankProofReceipt,expectedRankProofSha256!);
            foreach(var modifier in new[]{1,2,3,4})
            {
                var matches=basis.Where(t=>t.Flags==1&&PcOrdinaryBarrageContext.Palette(t.Context)==0&&PcOrdinaryBarrageContext.Hits(t.Context)==1&&PcOrdinaryBarrageContext.RawRank(t.Context)==3&&PcOrdinaryBarrageContext.Modifier(t.Context)==modifier).ToArray();
                if(matches.Length!=1)throw new InvalidDataException("Rank aliases require an existing qualified flags1/P0 rank3 basis for each modifier.");
                if(modifier==4&&!canonical.Any(t=>t.Flags==1&&t.Context==PcOrdinaryBarrageContext.Create(1,4,4,0)&&t.Result==4&&t.Clip==matches[0].Clip))throw new InvalidDataException("The retained modifier4 rank3/4 witness must already share its qualified clip.");
                if(modifier<4)Alias(matches[0],1,4);
            }
        }
        foreach(var source in tracks.Where(t=>t.Scene==PcOrdinaryBarrageContext.Scene&&IsSourceBasis(t)).ToArray())
        {
            if(source.Actor!=PcOrdinaryBarrageContext.DefaultClass||source.Action!=3||source.Target is not null||source.Enemy||source.Air||source.Flags is not(0 or 1))throw new InvalidDataException("Hit-only aliases cannot expand source body/side/flag classes.");
            var hits=PcOrdinaryBarrageContext.Hits(source.Context);var rank=PcOrdinaryBarrageContext.RawRank(source.Context);
            if(hits==1)foreach(var count in new[]{2,3,4})Alias(source,count,rank);
            if(hits==0&&rank==0&&PcOrdinaryBarrageContext.Modifier(source.Context)==1)foreach(var missedRank in new[]{1,2,3,4})Alias(source,0,missedRank);
        }
        if(aliases.Count==0)throw new InvalidDataException("All bounded hit/miss aliases were already present.");bank.Tracks=tracks.ToArray();PcOrdinaryBarrageContext.Validate(data);
        if(!original.SequenceEqual(bank.Tracks.Take(original.Length)))throw new InvalidDataException("An existing canonical/saved selector changed.");data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var preserved=0;using(var input=ZipFile.OpenRead(previous))using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in input.Entries){if(entry.FullName=="game.json")continue;using var from=entry.Open();using var to=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();from.CopyTo(to);preserved++;}
            var clips=bank.Clips;var images=data.Images;bank.Clips=[];data.Images=images.Select(i=>i with{Priority=null,Columns=null}).ToList();try{using var entry=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(entry,data);}finally{bank.Clips=clips;data.Images=images;}
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".ordinary-barrage-aliases.json",JsonSerializer.Serialize(new{Passed=true,ParentSha256=Hash(File.ReadAllBytes(previous)),ContentSha256=Hash(File.ReadAllBytes(destination)),ProofReceipt=proofReceipt,ProofReceiptSha256=Hash(proofBytes),BasisProof=basisProofPath,BasisProofSha256=Hash(basisProofBytes),BasisProfilesVerified=basis.Length,PinnedInputCount=inputHashes.Count,OldTracks=original.Length,NewTracks=aliases.Count,OldCanonicalProfiles=canonical.Length,RankProofReceipt=rankProofReceipt,RankProofReceiptSha256=rankProofSha256,CanonicalProfiles=bank.Tracks.Count(t=>t.Scene==PcOrdinaryBarrageContext.Scene),Aliases=aliases,ExistingTrackPrefixUnchanged=true,AllImageAnimationAudioEntriesUnchanged=true,PreservedEntries=preserved,NewClips=0,NewImages=0,NewCueKeys=0,FramesRerendered=0,PaletteAdmissionUnchanged=true,FavoriteGuardsUnchanged=true,BodyClassesUnchanged=true,GroupedOrEnemyOrAirAdded=false,RawInputsPreserved=true,OriginalCpuExecuted=false,PublicNativeAcceptancePending=true,FullOrdinaryBarrageComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
    private static bool IsSourceBasis(PcSkillTrack track)
        =>PcOrdinaryBarrageContext.Hits(track.Context)==1||PcOrdinaryBarrageContext.Hits(track.Context)==0&&PcOrdinaryBarrageContext.RawRank(track.Context)==0&&PcOrdinaryBarrageContext.Modifier(track.Context)==1;

    private static string ValidateRankProof(string path,string expectedSha256)
    {
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var bytes=File.ReadAllBytes(path);var sha=Hash(bytes);
        if(sha!=expectedSha256.ToUpperInvariant())throw new InvalidDataException("The explicitly selected rank-alias proof changed.");
        using var document=JsonDocument.Parse(bytes);var proof=document.RootElement;
        if(proof.GetProperty("Format").GetString()!="lotss-ordinary-barrage-rank-alias-proof-2"||!proof.GetProperty("Passed").GetBoolean()||!proof.GetProperty("GuardsPreserved").GetBoolean()||!proof.GetProperty("NoNewClipImageOrAudio").GetBoolean()||!proof.GetProperty("SameModifierRequired").GetBoolean()||!proof.GetProperty("MetadataOnlyProofBuild").GetBoolean()||proof.GetProperty("OriginalCpuExecuted").GetBoolean()||proof.GetProperty("NativeLibraryCalls").GetInt32()!=0||proof.GetProperty("RawAction").GetInt32()!=3||proof.GetProperty("Effect").GetInt32()!=34||proof.GetProperty("Flags").GetInt32()!=1||proof.GetProperty("Palette").GetInt32()!=0||proof.GetProperty("SourceCasesCompared").GetInt32()!=8||proof.GetProperty("NewRank4Witnesses").GetInt32()!=3||!proof.GetProperty("RawRanks").EnumerateArray().Select(v=>v.GetInt32()).SequenceEqual(new[]{3,4})||!proof.GetProperty("RawModifiers").EnumerateArray().Select(v=>v.GetInt32()).SequenceEqual(new[]{1,2,3,4}))throw new InvalidDataException("Changed bounded rank-alias protocol.");
        var inputs=proof.GetProperty("Inputs").EnumerateArray().ToArray();
        JsonDocument Open(string role,string? requiredSha=null)
        {
            var rows=inputs.Where(i=>i.GetProperty("Role").GetString()==role).ToArray();if(rows.Length!=1)throw new InvalidDataException("Missing unique rank proof input: "+role);
            var input=rows[0];var raw=File.ReadAllBytes(input.GetProperty("Path").GetString()!);var digest=Hash(raw);
            if(digest!=input.GetProperty("Sha256").GetString()||requiredSha is not null&&digest!=requiredSha)throw new InvalidDataException("Changed rank source/primary input: "+role);
            return JsonDocument.Parse(raw);
        }
        using var basisDocument=Open("Basis","645B5597943C5E765BDD0692FEE589D57B4D17A55B4DC83359DA98DAF20EF816");
        using var newDocument=Open("NewRank4Source");
        using var oldDocument=Open("Modifier4Source","4875B2F716DA441797708D9D44C6387F5A7081114665DB10D7D3C2E9ADCC5EB9");
        using var oldProofDocument=Open("Modifier4Proof","2A89FE15B5FFE70E3F75F813922AB218CDB7695C640AF06C1918798E7EBCE411");
        using var hitDocument=Open("HitOnlyProof","1B54E4744A026C9C72FB3B7BC19312C40622DB957D533A26231BA1F51430A22E");
        using var primaryDocument=Open("PrimaryRankBranch","E2E637C71002EC05903C92889B459B35F6EAC6DC3302ADD5EABE3723281031D6");
        const string context="3BCF0438C855232F0257DC610DAB1F645EF30C9816236060700A258623A752E9";
        const string checkpoint="BB334DAB4F9ADE7DCA8C2176F0174A8FE3BC8EB4A4097A7CCEAB5099444AE145";
        if(proof.GetProperty("NativeContextSha256").GetString()!=context||proof.GetProperty("NativeCheckpointSha256").GetString()!=checkpoint)throw new InvalidDataException("Rank proof context changed.");
        var basis=basisDocument.RootElement;var fresh=newDocument.RootElement;var old=oldDocument.RootElement;
        bool Equal(JsonElement a,JsonElement b)=>JsonSerializer.Serialize(a)==JsonSerializer.Serialize(b);
        foreach(var source in new[]{basis,fresh,old})
        {
            if(!source.GetProperty("Passed").GetBoolean()||source.GetProperty("Failures").GetArrayLength()!=0||source.GetProperty("DeterministicRepeats").GetInt32()<2||source.GetProperty("Actor").GetInt32()!=9||source.GetProperty("Target").GetInt32()!=6||source.GetProperty("Action").GetInt32()!=3||source.GetProperty("Map").GetInt32()!=9||source.GetProperty("Flags").GetInt32()!=1||source.GetProperty("Air").GetBoolean()||source.GetProperty("Encounter").GetInt32()!=19||source.GetProperty("NativeContextSha256").GetString()!=context||source.GetProperty("NativeCheckpointSha256").GetString()!=checkpoint||source.GetProperty("NativeLibraryCalls").GetInt32()!=0||source.GetProperty("OriginalCpuExecuted").GetBoolean()||source.GetProperty("DamageRulesExecuted").GetBoolean()||source.GetProperty("RawFlow14C7").GetInt32()!=2||source.GetProperty("OrdinaryPhase").GetInt32()!=2||!source.GetProperty("OrdinaryTier5Unconditional").GetBoolean()||source.GetProperty("ReferenceAssemblySha256").GetString()!="1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953"||source.GetProperty("ReferenceCoreSha256").GetString()!="533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85"||source.GetProperty("ReferenceSha256").GetString()!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C"||!Equal(source.GetProperty("NormalizedContext"),basis.GetProperty("NormalizedContext")))throw new InvalidDataException("Unqualified or changed independent rank source context.");
        }
        if(fresh.GetProperty("SourceCases").GetInt32()!=3||fresh.GetProperty("Cases").GetArrayLength()!=3||proof.GetProperty("Aliases").GetArrayLength()!=4)throw new InvalidDataException("Expected exactly three new rank4 witnesses and four modifier pairs.");
        string[] fields=["Frames","FrameHashes","Sounds","DrawGeometryPaletteHashes","MotionFields","DrawComponents","PlaneChanges","PaletteEvents","VramTransfers","ExecutedModifierBranches"];
        JsonElement Row(JsonElement source,int rank,int modifier)
        {
            var rows=source.GetProperty("Cases").EnumerateArray().Where(r=>r.GetProperty("Hits").GetInt32()==1&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier).ToArray();
            if(rows.Length!=1)throw new InvalidDataException("Missing unique rank source profile.");var row=rows[0];
            if(row.GetProperty("RawHits").GetInt32()!=1||row.GetProperty("Actor").GetInt32()!=9||row.GetProperty("Target").GetInt32()!=6||row.GetProperty("Action").GetInt32()!=3||row.GetProperty("Flags").GetInt32()!=1||row.GetProperty("Map").GetInt32()!=9||row.GetProperty("Air").GetBoolean()||row.GetProperty("Encounter").GetInt32()!=19||row.GetProperty("Flow14C7").GetInt32()!=2||row.GetProperty("BackgroundIndex").GetInt32()!=0||!row.GetProperty("CompleteOam").GetBoolean()||!row.GetProperty("OpaqueSourceArena").GetBoolean()||row.GetProperty("GroupedCast").GetBoolean()||row.GetProperty("DamageRulesExecuted").GetBoolean()||row.GetProperty("Setup").GetProperty("Effect").GetInt32()!=34||row.GetProperty("Setup").GetProperty("Modifier").GetInt32()!=modifier||row.GetProperty("Setup").GetProperty("FlowFlags").GetInt32()!=2)throw new InvalidDataException("Rank source profile changed ordinary owner/effect/modifier.");
            var frames=row.GetProperty("Frames").GetInt32();if(frames<=0||new[]{"FrameHashes","DrawGeometryPaletteHashes","MotionFields","DrawComponents"}.Any(f=>row.GetProperty(f).GetArrayLength()!=frames))throw new InvalidDataException("Incomplete rank source frame evidence.");return row;
        }
        foreach(var modifier in new[]{1,2,3,4})
        {
            var a=Row(modifier<4?basis:old,3,modifier);var b=Row(modifier<4?fresh:old,4,modifier);
            var aliases=proof.GetProperty("Aliases").EnumerateArray().Where(r=>r.GetProperty("Modifier").GetInt32()==modifier).ToArray();if(aliases.Length!=1)throw new InvalidDataException("Missing unique rank alias pair.");var alias=aliases[0];
            if(alias.GetProperty("RawHits").GetInt32()!=1||alias.GetProperty("ReferenceRawRank").GetInt32()!=3||alias.GetProperty("RawRank").GetInt32()!=4||alias.GetProperty("Frames").GetInt32()!=a.GetProperty("Frames").GetInt32()||!alias.GetProperty("SameFlagsAndPalette").GetBoolean()||!alias.GetProperty("RawRankPreserved").GetBoolean()||alias.GetProperty("BasisRole").GetString()!=(modifier<4?"Basis":"Modifier4Source")||alias.GetProperty("WitnessRole").GetString()!=(modifier<4?"NewRank4Source":"Modifier4Source")||!Equal(a.GetProperty("Setup"),b.GetProperty("Setup"))||fields.Any(f=>!alias.GetProperty("Equal").GetProperty(f).GetBoolean()||!Equal(a.GetProperty(f),b.GetProperty(f))))throw new InvalidDataException("Rank3/4 whole-raster/component/cue equality did not hold for the same modifier.");
        }
        return sha;
    }
}
