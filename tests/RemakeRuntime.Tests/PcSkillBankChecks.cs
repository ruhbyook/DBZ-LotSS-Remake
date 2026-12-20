using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
internal static class PcSkillBankChecks
{
    internal static string Run()
    {
        var images=Enumerable.Range(0,3).Select(i=>new PcImage("image"+i,"images/"+i+".rgba",1,1,0,0,"fixture")).ToArray();
        var frame=new PcMotionFrame(65535,123,127,255,128,65534,126,254,-123,456,7,8,9,10,31);
        var effect=new PcEffectFrame([new(images[0].Id,-256,255,true,false){Depth=12}],[new(images[1].Id,255,0,false,true){Depth=3}]){Shadows=new(false,true,false)};
        var clip=new PcSkillClip{Motion=new(){Frames=[frame,frame with {LeftX=0,CameraY=-300}],Cues=[new(0,255),new(1,128)]},Effects=[effect,new([],[]){Shadows=new(true,false,true)}],Visuals=new(){Frames=[new([images[2].Id],[new(1,2,255)],17,85,true,true,12),new([null],[null],255,0,false,false,0)]}};
        var raw=PcSkillBankCodec.Write([clip],images);var audio=new[]{new PcSkillAudioClock(2,clip.Motion.Cues)};
        PcSkillBankAsset Asset(byte[] b)=>new(PcSkillBankCodec.Entry,Convert.ToHexString(SHA256.HashData(b)),1,audio);
        var restored=PcSkillBankCodec.Read(raw,Asset(raw),images);var checks=0;var rejected=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        Check(JsonSerializer.Serialize(restored[0])==JsonSerializer.Serialize(clip),"Native bank preserves every nondefault frame, sprite, cue, visibility, fill, shadow and terrain field");
        Check(PcSkillBankCodec.Write(restored,images).SequenceEqual(raw),"Native bank has an exact canonical byte round trip");
        void Reject(byte[] bytes,PcSkillBankAsset? asset=null)
        {try{PcSkillBankCodec.Read(bytes,asset??Asset(bytes),images);}catch(InvalidDataException){rejected++;return;}throw new InvalidOperationException("Malformed native animation bank accepted");}
        void Integer(int at,int n){var copy=raw.ToArray();BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(at,4),n);Reject(copy);}
        void Byte(int at,byte n){var copy=raw.ToArray();copy[at]=n;Reject(copy);}
        Byte(0,0);Reject(raw[..^1]);Reject(raw.Concat(new byte[]{0}).ToArray());Integer(10,-1);Integer(14,4);Integer(18,0);Integer(26,2);
        // Header18 + clip counts8 + two cues16 = first frame42. Geometry60;
        // front/back entries each have count4 + image/X/Y12 + flags/depth2.
        Integer(42+6*4,128);Integer(102,-1);Integer(106,3);Byte(118,4);Byte(119,0);Integer(139,-2);Byte(149,4);
        Reject(raw,Asset(raw) with {Sha256=new string('0',64)});Reject(raw,Asset(raw) with {Entry="unexpected"});Reject(raw,Asset(raw) with {Audio=[]});Reject(raw,Asset(raw) with {Audio=[new(1,clip.Motion.Cues)]});
        Check(rejected==18,"Native asset rejects corrupt header/count/pose/texture/flags/depth, truncated/trailing data, hash and audio mismatches");
        return $"Native PC animation codec: {checks} field/canonical checks and {rejected} malformed-asset rejections; resolved data only, no ROM, instruction engine, window or audio device.";
    }
}
