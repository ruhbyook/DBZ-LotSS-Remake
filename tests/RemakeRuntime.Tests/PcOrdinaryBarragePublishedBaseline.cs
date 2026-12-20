using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    // This is an explicit alternative to the original direct-component
    // Baseline branch. It does not relax or replace that branch's checks.
    private static (HashSet<(int,int,int)> Pairs,object Evidence) VerifyPublishedBaseline(PcContent content,string currentContent,string componentManifest,JsonElement pin)
    {
        var checks=0;var payloads=0;void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        string FileHash(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
        byte[] Pinned(JsonElement owner,string key){var bytes=File.ReadAllBytes(owner.GetProperty(key).GetString()!);Check(Hash(bytes)==owner.GetProperty(key+"Sha256").GetString(),"Published baseline pin changed: "+key);return bytes;}
        byte[] Entry(ZipArchive zip,string name){using var stream=(zip.GetEntry(name)??throw new InvalidDataException("Missing retained payload "+name)).Open();using var bytes=new MemoryStream();stream.CopyTo(bytes);return bytes.ToArray();}
        var qualified=pin.GetProperty("QualifiedComponent");var qualifiedPath=qualified.GetProperty("Content").GetString()!;var qualifiedHash=FileHash(qualifiedPath);
        Check(qualifiedHash==qualified.GetProperty("ContentSha256").GetString(),"Pinned14396 qualified component archive");
        var qualifiedProofBytes=Pinned(qualified,"ComponentProof");var qualifiedNativeBytes=Pinned(qualified,"NativeProof");
        using var qualifiedProof=JsonDocument.Parse(qualifiedProofBytes);using var qualifiedNative=JsonDocument.Parse(qualifiedNativeBytes);using var qualifiedContent=new PcContent(qualifiedPath);
        // Reuse the unchanged old branch on its actual direct14390->14396 edge.
        var inherited=VerifyBaseline(qualifiedContent,qualifiedPath,qualified.GetProperty("ComponentProof").GetString()!,pin.GetProperty("RetainedComponentBaseline"));
        var pairs=new HashSet<(int,int,int)>(inherited.Pairs);var component=qualifiedProof.RootElement;var native=qualifiedNative.RootElement;
        Check(component.GetProperty("Passed").GetBoolean()&&component.GetProperty("ContentSha256").GetString()==qualifiedHash&&native.GetProperty("Passed").GetBoolean()&&
            native.GetProperty("RetainedBaseline").GetProperty("ContentSha256").GetString()==pin.GetProperty("RetainedComponentBaseline").GetProperty("ContentSha256").GetString()&&
            native.GetProperty("RetainedBaseline").GetProperty("NativeProofSha256").GetString()==pin.GetProperty("RetainedComponentBaseline").GetProperty("NativeProofSha256").GetString(),"14397 native proof retains the exact14390/14391 baseline");
        var componentRows=component.GetProperty("Contexts").EnumerateArray().ToArray();var nativeRows=native.GetProperty("ResolvedComponentCases").EnumerateArray().ToArray();
        Check(componentRows.Length==nativeRows.Length&&nativeRows.Length>0,"14397 covers every14396 added component");
        foreach(var c in nativeRows)
        {
            var actor=c.GetProperty("Actor").GetInt32();var target=c.GetProperty("Target").GetInt32();var map=c.GetProperty("Map").GetInt32();
            var row=componentRows.Single(r=>r.GetProperty("Actor").GetInt32()==actor&&r.GetProperty("Target").GetInt32()==target&&r.GetProperty("Map").GetInt32()==map&&
                r.GetProperty("Action").GetInt32()==c.GetProperty("Action").GetInt32()&&r.GetProperty("Hits").GetInt32()==c.GetProperty("RawHits").GetInt32()&&r.GetProperty("Rank").GetInt32()==c.GetProperty("Rank").GetInt32()&&r.GetProperty("Modifier").GetInt32()==c.GetProperty("Modifier").GetInt32());
            var clip=c.GetProperty("Clip").GetInt32();Check(row.GetProperty("SourceEqual").GetBoolean()&&row.GetProperty("NativeClip").GetInt32()==clip&&row.GetProperty("FrameHashes").GetArrayLength()==c.GetProperty("Frames").GetInt32()&&
                qualifiedContent.Data.BattleArtwork!.Skills!.Clips[clip].Motion.Frames.Length==c.GetProperty("Frames").GetInt32(),"Native14397 pair/profile/frame/clip binding remains exact");pairs.Add((actor,target,map));
        }
        Check(pairs.Contains((0,2,0))&&pairs.Contains((9,6,9)),"Combined14391/14397 native evidence retains both real body/venue controls");
        var published=pin.GetProperty("PublishedParent");var parentPath=published.GetProperty("Content").GetString()!;var parentHash=FileHash(parentPath);
        Check(parentHash==published.GetProperty("ContentSha256").GetString(),"Pinned14410 published parent archive");
        var publicationBytes=Pinned(published,"PublicationProof");var publicBytes=Pinned(published,"PublicNativeProof");var aliasBytes=Pinned(published,"AliasProof");var aliasNativeBytes=Pinned(published,"AliasNativeProof");
        using var publication=JsonDocument.Parse(publicationBytes);using var publicNative=JsonDocument.Parse(publicBytes);using var aliases=JsonDocument.Parse(aliasBytes);using var aliasNative=JsonDocument.Parse(aliasNativeBytes);
        var p=publication.RootElement;var a=aliases.RootElement;
        Check(p.GetProperty("Passed").GetBoolean()&&p.GetProperty("ParentSha256").GetString()==qualifiedHash&&p.GetProperty("Existing17PriorityPreserved").GetBoolean()&&p.GetProperty("ExistingTracksUnchanged").GetBoolean()&&
            a.GetProperty("Passed").GetBoolean()&&a.GetProperty("ParentSha256").GetString()==p.GetProperty("ContentSha256").GetString()&&a.GetProperty("ContentSha256").GetString()==parentHash&&
            a.GetProperty("BasisProofSha256").GetString()==Hash(publicationBytes)&&a.GetProperty("BasisProfilesVerified").GetInt32()==7&&a.GetProperty("OldCanonicalProfiles").GetInt32()==7&&a.GetProperty("CanonicalProfiles").GetInt32()==30,
            "14396->14406 publication->14410 alias archive/qualified-basis chain");
        Check(publicNative.RootElement.GetProperty("Passed").GetBoolean()&&publicNative.RootElement.GetProperty("SourceFramesRendered").GetInt32()==583&&publicNative.RootElement.GetProperty("RetiredHudCanonical").GetBoolean()&&
            publicNative.RootElement.GetProperty("SecondTurnParentEqual").GetBoolean()&&aliasNative.RootElement.GetProperty("Passed").GetBoolean()&&aliasNative.RootElement.GetProperty("CanonicalProfiles").GetInt32()==30&&
            aliasNative.RootElement.GetProperty("MalformedRank4MissPairsRefused").GetInt32()==3&&aliasNative.RootElement.GetProperty("SamePcmBank").GetBoolean(),"Pinned14408 public and14411 alias native checks passed; neither is rerun");
        using var publishedContent=new PcContent(parentPath);using var qualifiedZip=ZipFile.OpenRead(qualifiedPath);using var parentZip=ZipFile.OpenRead(parentPath);
        var qualifiedJson=Entry(qualifiedZip,"game.json");var parentJson=Entry(parentZip,"game.json");
        JsonObject PublishedDomain(byte[] json){var node=JsonNode.Parse(json)!.AsObject();node.Remove("PreviousContentIdentities");node["BattleArtwork"]!["Skills"]!.AsObject().Remove("Tracks");return node;}
        Check(JsonNode.DeepEquals(PublishedDomain(qualifiedJson),PublishedDomain(parentJson)),"Published14410 and qualified14396 data differ only in explicit tracks/ancestry");
        Check(qualifiedZip.Entries.Select(e=>e.FullName).Order().SequenceEqual(parentZip.Entries.Select(e=>e.FullName).Order()),"Published parent has the exact qualified non-game entry set");
        foreach(var e in qualifiedZip.Entries.Where(e=>e.FullName!="game.json"))
        {var target=parentZip.GetEntry(e.FullName)!;using var left=e.Open();using var right=target.Open();Check(e.Length==target.Length&&SHA256.HashData(left).SequenceEqual(SHA256.HashData(right)),"Published parent retained qualified payload "+e.FullName);payloads++;}
        var expected=qualifiedContent.Data.BattleArtwork!.Skills!.Tracks.ToList();
        foreach(var row in p.GetProperty("CanonicalProfiles").EnumerateArray())
        {
            var track=new PcSkillTrack(0,3,false,false,row.GetProperty("Flags").GetInt32(),row.GetProperty("Result").GetInt32(),row.GetProperty("Clip").GetInt32()){Scene=20,Context=row.GetProperty("Context").GetInt32()};
            if(!expected.Contains(track))expected.Add(track);
        }
        foreach(var row in a.GetProperty("Aliases").EnumerateArray())
        {
            var basis=expected.Single(t=>t.Scene==20&&t.Flags==row.GetProperty("Flags").GetInt32()&&t.Context==row.GetProperty("SourceContext").GetInt32());
            var track=basis with{Context=row.GetProperty("Context").GetInt32(),Result=row.GetProperty("Result").GetInt32()};Check(track.Clip==row.GetProperty("Clip").GetInt32(),"Alias retained its qualified clip");expected.Add(track);
        }
        Check(expected.SequenceEqual(publishedContent.Data.BattleArtwork!.Skills!.Tracks)&&expected.Count(t=>t.Scene==20)==30,"Published track changes are exactly the pinned14406/14410 selectors");
        Check(publishedContent.Data.PreviousContentIdentities.Contains(qualifiedContent.Identity)&&qualifiedContent.Data.PreviousContentIdentities.All(publishedContent.Data.PreviousContentIdentities.Contains),"Published parent retains qualified component save ancestry");
        // The newly converted pack must be a direct extension of THIS published
        // parent, preserving its tracks, world, body metadata and old payloads.
        using var addition=JsonDocument.Parse(File.ReadAllBytes(componentManifest));var added=addition.RootElement;var currentHash=FileHash(currentContent);
        Check(added.GetProperty("Passed").GetBoolean()&&added.GetProperty("ParentSha256").GetString()==parentHash&&added.GetProperty("ContentSha256").GetString()==currentHash&&
            added.GetProperty("ActualTracksAdded").GetInt32()==0&&added.GetProperty("ExistingOwnerTracksUnchanged").GetBoolean()&&added.GetProperty("OldAnimationPayloadPreserved").GetBoolean(),"New component pack directly extends pinned14410 without track/gameplay edits");
        using var currentZip=ZipFile.OpenRead(currentContent);var currentJson=Entry(currentZip,"game.json");Check(Hash(currentJson)==content.Identity,"Loaded new content matches its conversion archive");
        var parentData=JsonSerializer.Deserialize<PcGameData>(parentJson)!;var oldBank=parentData.BattleArtwork!.Skills!.BinaryBank!;var newBank=content.Data.BattleArtwork!.Skills!.BinaryBank!;
        var oldPayload=Entry(parentZip,oldBank.Entry);var newPayload=Entry(currentZip,newBank.Entry);
        Check(Hash(oldPayload)==oldBank.Sha256&&Hash(newPayload)==newBank.Sha256&&oldPayload.Length>=18&&newPayload.Length>=oldPayload.Length&&oldPayload.AsSpan(18).SequenceEqual(newPayload.AsSpan(18,oldPayload.Length-18))&&
            added.GetProperty("OldClips").GetInt32()==oldBank.ClipCount&&JsonSerializer.Serialize(oldBank.Audio)==JsonSerializer.Serialize(newBank.Audio.Take(oldBank.Audio.Length)),"Current14410 animation/clip/audio-clock prefix is exact");
        JsonObject AdditionalDomain(byte[] json){var node=JsonNode.Parse(json)!.AsObject();node.Remove("Images");node.Remove("ImageMasks");node.Remove("PreviousContentIdentities");var skills=node["BattleArtwork"]!["Skills"]!.AsObject();skills.Remove("BinaryBank");skills.Remove("Clips");return node;}
        Check(JsonNode.DeepEquals(AdditionalDomain(parentJson),AdditionalDomain(currentJson))&&publishedContent.Data.BattleArtwork.Skills.Tracks.SequenceEqual(content.Data.BattleArtwork.Skills.Tracks),"New pack preserves current published world/body metadata and ALL30 canonical selectors");
        Check(content.Data.PreviousContentIdentities.Contains(publishedContent.Identity)&&publishedContent.Data.PreviousContentIdentities.All(content.Data.PreviousContentIdentities.Contains),"New component save ancestry retains the published parent");
        var masks=parentData.ImageMasks!;var oldImages=PcImageMaskCodec.Read(Entry(parentZip,masks.Entry),masks,parentData.Images);Check(content.Data.Images.Count>=oldImages.Count,"Published image prefix is not truncated");
        bool Same(byte[]? left,byte[]? right)=>left is null?right is null:right is not null&&left.AsSpan().SequenceEqual(right);
        for(var i=0;i<oldImages.Count;i++)
        {var left=oldImages[i];var right=content.Data.Images[i];Check(left.Id==right.Id&&left.Entry==right.Entry&&left.Width==right.Width&&left.Height==right.Height&&left.OriginX==right.OriginX&&left.OriginY==right.OriginY&&left.Sha256==right.Sha256&&Same(left.Priority,right.Priority)&&Same(left.Columns,right.Columns),"Published image/mask prefix changed at "+i);}
        foreach(var e in parentZip.Entries.Where(e=>e.FullName!="game.json"&&e.FullName!=oldBank.Entry&&e.FullName!=masks.Entry))
        {var target=currentZip.GetEntry(e.FullName)??throw new InvalidDataException("Missing published payload "+e.FullName);using var left=e.Open();using var right=target.Open();Check(e.Length==target.Length&&SHA256.HashData(left).SequenceEqual(SHA256.HashData(right)),"New pack retained published non-animation payload "+e.FullName);payloads++;}
        return(pairs,new{Kind="ExplicitPublishedBaseline",ValidationChecks=checks,QualifiedComponent=qualifiedPath,QualifiedComponentSha256=qualifiedHash,NativeProofSha256=Hash(qualifiedNativeBytes),InheritedComponentBaseline=inherited.Evidence,
            PublishedParent=parentPath,PublishedParentSha256=parentHash,PublicationProofSha256=Hash(publicationBytes),PublicNativeProofSha256=Hash(publicBytes),AliasProofSha256=Hash(aliasBytes),AliasNativeProofSha256=Hash(aliasNativeBytes),
            NativeCasesCombined=JsonSerializer.SerializeToElement(inherited.Evidence).GetProperty("NativeCases").GetInt32()+nativeRows.Length,RetainedPayloadComparisons=payloads,PublishedCanonicalProfiles=30,CurrentDirectParentVerified=true,PublishedPayloadEqualsQualifiedComponent=true,CurrentAnimationImageWorldTrackPrefixPreserved=true,OldNativeFramesRenderedAgain=0,OldPublicPlaybackRepeated=false});
    }
}
