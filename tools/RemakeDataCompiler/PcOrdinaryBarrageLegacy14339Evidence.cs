using System.Security.Cryptography;
using System.Text.Json;

namespace DbzLotss.RemakeDataCompiler;

// One exact older independent proof format, not an optional-field path for
// modern evidence. Original rows/context remain original hashed inputs.
public static class PcOrdinaryBarrageLegacy14339Evidence
{
    public const string Kind="Legacy14339Raw3Flag0Weak";
    public const string ProofSha="6221D298C2C6712EFEC84302950F3E20BC2565B62E2E1864F528DA8CAAA85E30";
    public const string ContextSha="E779D80014985AD8777B88D83D269942648A3F71D0B083B7485E58D3D48BD743";
    public const string CheckpointSha="11F7D0214AB6E02B068F44E1280E712B481E7F9438079A1D4EE82B52A6332EDB";
    public sealed record Evidence(JsonElement Context,JsonElement[] Rows,string CheckpointPath);
    public static Evidence Open(byte[] contextBytes,byte[] proofBytes)
    {
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        if(Hash(contextBytes)!=ContextSha||Hash(proofBytes)!=ProofSha)throw new InvalidDataException("Only exact independent14339 source and its original native record context may use this adapter.");
        using var c=JsonDocument.Parse(contextBytes);using var p=JsonDocument.Parse(proofBytes);var context=c.RootElement;var proof=p.RootElement;
        var checkpoint=context.GetProperty("NativeCheckpoint").GetString()!;
        if(Hash(File.ReadAllBytes(checkpoint))!=CheckpointSha||context.GetProperty("NativeCheckpointSha256").GetString()!=CheckpointSha||proof.GetProperty("NativeCheckpointSha256").GetString()!=CheckpointSha||proof.GetProperty("NativeContextSha256").GetString()!=ContextSha||
            !proof.GetProperty("Passed").GetBoolean()||proof.GetProperty("SourceCases").GetInt32()!=42||proof.GetProperty("FamilyCasesIncludingLegacyControls").GetInt32()!=44||proof.GetProperty("DeterministicRepeats").GetInt32()!=3||proof.GetProperty("OriginalCpuExecuted").GetBoolean()||proof.GetProperty("NativeLibraryCalls").GetInt32()!=0||
            !proof.GetProperty("OrdinaryTier5Unconditional").GetBoolean()||!proof.GetProperty("SetupNmiOutsideMovie").GetBoolean()||proof.GetProperty("ReferenceAssemblySha256").GetString()!="1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953"||proof.GetProperty("ReferenceCoreSha256").GetString()!="533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85"||proof.GetProperty("ReferenceSha256").GetString()!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C"||
            context.GetProperty("Map").GetInt32()!=0||context.GetProperty("Flags").GetInt32()!=0||context.GetProperty("Air").GetBoolean()||context.GetProperty("BackgroundIndex").GetInt32()!=7||context.GetProperty("Encounter").GetInt32()!=5||context.GetProperty("StoryStage").GetString()!="RaditzBattle"||context.GetProperty("RaditzStage").GetString()!="Free")throw new InvalidDataException("Legacy source provenance/owner changed.");
        var rows=new List<JsonElement>();
        foreach(var rank in new[]{0,1})foreach(var modifier in new[]{1,2,3,4})
        {
            var source=proof.GetProperty("Cases").EnumerateArray().Single(r=>r.GetProperty("Actor").GetInt32()==0&&r.GetProperty("Action").GetInt32()==3&&r.GetProperty("Hits").GetInt32()==1&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier);
            var hitAlias=proof.GetProperty("HitAliases").EnumerateArray().Single(r=>r.GetProperty("Actor").GetInt32()==0&&r.GetProperty("Action").GetInt32()==3&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier);
            if(!hitAlias.GetProperty("Hits1And4FullEqual").GetBoolean()||source.GetProperty("Target").GetInt32()!=2||source.GetProperty("Map").GetInt32()!=0||source.GetProperty("Flags").GetInt32()!=0||source.GetProperty("Air").GetBoolean()||source.GetProperty("Encounter").GetInt32()!=5||source.GetProperty("RaditzStage").GetString()!="Free"||source.GetProperty("BackgroundIndex").GetInt32()!=7||source.GetProperty("GroupedCast").GetBoolean()||!source.GetProperty("CompleteOam").GetBoolean()||!source.GetProperty("OpaqueSourceArena").GetBoolean()||source.GetProperty("InputGates").GetArrayLength()!=0||source.GetProperty("Setup").GetProperty("FlowFlags").GetInt32()!=2||source.GetProperty("Setup").GetProperty("Modifier").GetInt32()!=modifier||source.TryGetProperty("MotionFields",out _))throw new InvalidDataException("Legacy selected raw3 source profile changed.");
            if(rank==1&&modifier==4)continue; // already qualified by14388/14390
            rows.Add(source.Clone());
        }
        if(rows.Count!=7)throw new InvalidDataException("Expected only seven missing weak flag0 profiles.");
        return new(context.Clone(),rows.ToArray(),checkpoint);
    }
}
