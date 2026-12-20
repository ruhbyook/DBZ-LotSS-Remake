using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
internal static class PcImageMaskChecks
{
    internal static string Run()
    {
        byte[] priority=[0,1,2,12],columns=[0,1,2,7];
        PcImage[] images=[new("a","a.rgba",2,2,1,-1,"source",priority,columns),new("b","b.rgba",2,2,-2,3,"other",priority),new("c","c.rgba",1,1,0,0,"empty")];
        var clean=images.Select(i=>i with {Priority=null,Columns=null}).ToArray();var raw=PcImageMaskCodec.Write(images);var checks=0;var rejected=0;
        PcImageMaskBankAsset Asset(byte[] b)=>new(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(b)),3);
        var restored=PcImageMaskCodec.Read(raw,Asset(raw),clean);
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        Check(JsonSerializer.Serialize(images)==JsonSerializer.Serialize(restored),"Native masks preserve nullness, dimensions, origins, identifiers, priority and column bytes");
        Check(ReferenceEquals(restored[0].Priority,restored[1].Priority)&&PcImageMaskCodec.Write(restored).SequenceEqual(raw),"Identical masks share native storage and have an exact canonical round trip");
        void Reject(byte[] bytes,PcImageMaskBankAsset? asset=null,IReadOnlyList<PcImage>? input=null)
        {try{PcImageMaskCodec.Read(bytes,asset??Asset(bytes),input??clean);}catch(InvalidDataException){rejected++;return;}throw new InvalidOperationException("Malformed native mask bank accepted");}
        void Integer(int at,int n){var b=raw.ToArray();BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(at,4),n);Reject(b);}
        void Byte(int at,byte n){var b=raw.ToArray();b[at]=n;Reject(b);}
        Byte(0,0);Reject(raw[..^1]);Reject(raw.Concat(new byte[]{0}).ToArray());Integer(10,4);Integer(14,99);Integer(18,0);Integer(34,2);Integer(34,-2);Byte(22,13);Byte(30,8);
        Reject(raw,Asset(raw) with {Sha256=new string('0',64)});Reject(raw,Asset(raw) with {Entry="unexpected"});Reject(raw,Asset(raw) with {Images=2});Reject(raw,input:images);Reject(raw,input:clean.Select((i,n)=>n==0?i with {Width=1}:i).ToArray());
        Check(rejected==15,"Native masks reject malformed counts/references/values/shape, hash, entry, ownership and truncated/trailing data");
        return $"Native image masks: {checks} byte/metadata/pooling checks and {rejected} malformed-asset rejections. No ROM, source interpreter, window or audio device.";
    }
}
