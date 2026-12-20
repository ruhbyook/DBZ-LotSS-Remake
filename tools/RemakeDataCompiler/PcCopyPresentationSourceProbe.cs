using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

namespace DbzLotss.RemakeDataCompiler;

// Independent offline source owner; does not call the ordinary skill motion
// helper or legacy Copy animation builder (both currently seed wrong entry).
public static class PcCopyPresentationSourceProbe
{
    public sealed class Fixture
    {
        public string Name {get;set;}="";
        public string BeforeSave {get;set;}="";
        public string BeforeSha256 {get;set;}="";
        public string AfterSave {get;set;}="";
        public string AfterSha256 {get;set;}="";
        public int PlayerIndex {get;set;}
        public int SelectedEnemy {get;set;}
        public int ExpectedSourceIndex {get;set;}
        public int Map {get;set;}
        public int MapFlags {get;set;}
        public int FieldX {get;set;}
        public int FieldY {get;set;}
        public int Terrain {get;set;}
        public int? ScriptedBackground {get;set;}
        public int Background {get;set;}
        public string NativeVenueSha256 {get;set;}="";
        public bool Air {get;set;}
        public int DeclaredOfflineVisualLatch {get;set;}
        public BattleRecord[] Players {get;set;}=[];
        public BattleRecord[] Enemies {get;set;}=[];
        public BattleRecord Expected {get;set;}=new();
    }
    public static object Run(string reference,string fixturesPath,string destination)
    {
        if(Directory.Exists(destination))throw new IOException("Choose a fresh Copy source output.");Directory.CreateDirectory(destination);
        var bytes=File.ReadAllBytes(reference);var source=new OriginalEffectData(bytes);var fixturesBytes=File.ReadAllBytes(fixturesPath);
        var fixtures=JsonSerializer.Deserialize<Fixture[]>(fixturesBytes)??throw new InvalidDataException("Missing actual Copy fixtures.");
        var graphics=new OriginalBattleGraphics(bytes);var checks=0;var rows=new List<object>();var latchControls=new Dictionary<string,(string Frames,string Sounds,int Morph)>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        void Pin(int at,string hex)
        {var b=Convert.FromHexString(hex);Check(b.Select((v,i)=>source.ReadByte(at+i)==v).All(x=>x),$"Qualified Copy primary pin {at:X6}");}
        Check(Hash(bytes)=="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C","Pinned read-only source cartridge");
        Pin(0x0588EA,"C95FF006C95AF002D022209C89208698A91085B02045B09C29149C69142007CAA0FFFF8C2607201DB1E6AB6B");
        Pin(0x05B11D,"ADC21429018007ADC2142901490118690385B660");
        Pin(0x1E80BE,"EFB7");Pin(0x1E81B8,"1FB8");
        Pin(0x1EB7EF,"2B0027F204402427F3034027280240242B140E240A42336417350B2B16013C108F2D05013C3D100F011435FF2B180164001000");
        Pin(0x1EB81F,"00");
        foreach(var f in fixtures)
        {
            Check(f.PlayerIndex==0&&f.Players.Length is >0 and <=9&&(uint)f.SelectedEnemy<f.Enemies.Length&&f.Players[0].CardId==5&&f.Players[0].ActionId==64&&!f.Air&&f.Map==17,"Bounded actual captured-player Copy fixture");
            Check(Hash(File.ReadAllBytes(f.BeforeSave))==f.BeforeSha256&&Hash(File.ReadAllBytes(f.AfterSave))==f.AfterSha256,"Read-only native fixture hashes");
            var chosen=BattleRecordFlags.SelectStrongestCopySource(f.Players);
            Check(chosen==f.Players[f.ExpectedSourceIndex],"Actual physical player rows select the exported ally/self source");
            var m=new EffectVmMemory(new byte[0x20000]);var video=new OriginalVideoMemory();
            void B(int at,int v)=>m.WriteByte(at,v);void W(int at,int v)=>m.WriteWord(at,v);
            void Put(int at,BattleRecord p)
            {
                B(at,p.SlotFlags);B(at+1,p.CardId);B(at+2,p.Level);W(at+3,p.CurrentHp);W(at+5,p.CurrentKi);W(at+7,(int)p.BaseBattlePower);B(at+9,(int)(p.BaseBattlePower>>16));W(at+10,p.MaxHp);W(at+12,p.MaxKi);
                B(at+14,p.PriorityValue);B(at+18,p.ActionId);B(at+19,p.ActionCursor);B(at+20,p.CardAttack);B(at+21,p.CardDefense);B(at+22,p.Mode);B(at+23,p.DefenseScale);B(at+24,p.Control);B(at+25,p.StatusCounter);B(at+27,p.FavoriteCardStyle);B(at+28,p.OriginalRosterIndex);B(at+29,p.ActionMetadata);B(at+30,p.ActionScale);
            }
            for(var i=0;i<f.Players.Length;i++)Put(0xB00+i*32,f.Players[i]);
            for(var i=0;i<f.Enemies.Length;i++)Put(0xE00+i*32,f.Enemies[i]);
            Put(0x1400,f.Players[0]);Put(0x1440,f.Enemies[f.SelectedEnemy]);
            B(0x1420,5);B(0x1460,f.Enemies[f.SelectedEnemy].CardId);B(0x1480,128);B(0x14A0,128);
            B(0xAF,1);B(0xB1,1);B(0xB2,0x11);B(0x1A0,f.Map);B(0x1E7,f.MapFlags);B(0xD51,f.Terrain);B(0xEA3,63);B(0x14C2,0);W(0x14C3,0);W(0x14C5,f.SelectedEnemy*32);B(0x17D2,0);B(0xAB,2);W(0x2F,f.DeclaredOfflineVisualLatch);
            // Retain the actual nonempty venue, including color0, BEFORE
            // Copy disables BG planes. Zero VRAM/CGRAM is not its backdrop.
            if(f.ScriptedBackground is{} scripted)new PcBattleBackgroundReference(source,m).InitializeIndex(scripted,f.MapFlags);
            else new PcBattleBackgroundReference(source,m).Initialize();
            new OriginalBattleBackgroundUpload(m,video).Upload();B(0x715,1);new OriginalVideoTransfers(source,m,video).ExecuteBlankingUpload();
            var venue=PcBattleArtworkConverter.Background(source,f.Background);
            Check(Hash(venue)==f.NativeVenueSha256,"Actual converted venue equals retained source venue");
            var retainedVenue=OriginalMode0Renderer.Render(video,[new(0x3C,2),new(0x61,3),new(0x69,4),new(0x73,5)],12,0,true);
            Check(retainedVenue.AsSpan().SequenceEqual(venue),"Actual initialized source VRAM/CGRAM renders the native nonempty venue before Copy");
            Check(Enumerable.Range(0,venue.Length/4).Select(i=>Convert.ToHexString(venue.AsSpan(i*4,3))).Distinct().Take(2).Count()==2,"Actual venue control has nonempty varied source color");
            var initialBackdrop=m.ReadWord(0x200);var venuePaletteHash=Hash(video.Cgram.ToArray());var venueVramHash=Hash(video.Vram.ToArray());
            // Reuse only the retained common battle marker OBJ resource and
            // palette. PcBattleEffectReference.Initialize also loads tier5,
            // which does NOT belong to8887's immediate Copy path.
            var scratch=new EffectVmMemory(new byte[0x20000]);new OriginalGraphicsResourceLoader(source,scratch).LoadPlanar(0x08EB84,0x9000);
            foreach(var dst in new ushort[]{0x0F70,0x1F70})
            {video.SetVramAddress(dst,0x80);for(var i=0;i<scratch.ReadWord(0x89);i++)video.WriteVramPort((i&1)!=0,(byte)scratch.ReadByte(0x9000+i));}
            for(var i=0;i<32;i++)B(0x300+i,source.ReadByte(0x10827D+i));
            new OriginalBattleVisualScript(source,m).InitializeBattleTable();
            var screens=new byte[]{0x3C,0x61,0x69,0x73};var tiles=new byte[]{2,3,4,5};var setupWrites=new List<OriginalPpuWrite>();
            void Writes(IEnumerable<OriginalPpuWrite> writes)
            {
                foreach(var q in writes)
                {
                    setupWrites.Add(q);
                    if(q.Register is >=0x2107 and <=0x210A)screens[q.Register-0x2107]=q.Value;
                    else if(q.Register is 0x210B or 0x210C){var i=(q.Register-0x210B)*2;tiles[i]=(byte)(q.Value&7);tiles[i+1]=(byte)(q.Value>>4&7);}
                }
            }
            Writes(new OriginalBattleSelectionPresentation(source,m).Start());
            Check(m.ReadByte(0xB7)==0x5F&&m.ReadByte(0xB6)==3&&m.ReadByte(0xB0)==0x10&&m.ReadByte(0x1427)==2&&m.ReadByte(0x1467)==2&&m.ReadByte(0x1429)==0&&m.ReadByte(0x1469)==0&&m.ReadWord(0x726)==65535&&m.ReadByte(0x1541)==0,"Exact immediate Copy entry, not ordinary phase2/tier5");
            var setup=new{Effect=m.ReadByte(0xB7),Side=m.ReadByte(0x14C2),Phase=m.ReadByte(0xB6),B0=m.ReadByte(0xB0),Tier=m.ReadByte(0x1541),LeftY=m.ReadWord(0x1426),RightY=m.ReadWord(0x1466),LeftFade=m.ReadByte(0x1429),RightFade=m.ReadByte(0x1469),Range=m.ReadWord(0x17E5),Writes=setupWrites.ToArray()};
            var actors=new OriginalActorAnimation(source,m);var drawing=new OriginalBattleObjectPass(source,graphics,m);var camera=new OriginalBattleCamera(m);var upload=new OriginalVideoTransfers(source,m,video);
            var frames=new List<object>();var sounds=new List<object>();var frame=0;var morph=-1;var done=false;var beforeRng=m.ReadWord(0x2F);
            foreach(var slot in new[]{0x1400,0x1440,0x1460,0x1480})actors.Actor(slot).SoundEffectDispatcher=id=>sounds.Add(new{Frame=frame,Command=id});
            for(frame=0;frame<1800;frame++)
            {
                W(0x55,0);var flashed=m.ReadByte(0x153D)!=0;Writes(drawing.ExecuteDrawingPass().ObjectBackgrounds.PpuWrites);
                var end=m.ReadWord(0x55);Check(end<=512&&(end&3)==0,"Source OAM span");for(var i=end;i<512;i+=4)B(0x401+i,240);upload.ExecuteBlankingUpload();
                var layers=Enumerable.Range(0,4).Select(i=>new OriginalMode0Layer(screens[i],tiles[i],(ushort)m.ReadWord(0x17D7+i*4),(ushort)m.ReadWord(0x17D9+i*4))).ToArray();
                var mask=(byte)((m.ReadByte(0xB0)&14)|16);var display=new OriginalTrainingDisplay(layers,mask,(byte)m.ReadByte(0xAE),0x18,15,[(byte)m.ReadByte(0xAE),(byte)m.ReadByte(0xAF),mask,(byte)m.ReadByte(0xB1),(byte)m.ReadByte(0xB2)]);
                var pixels=OriginalTrainingRenderer.RenderArena(source,video,PcHumanTrainingEntry.HdmaSetup(),display,true);
                if(frame==0||frame==morph+1)File.WriteAllBytes(Path.Combine(destination,f.Name+"-frame"+frame+".rgba"),pixels);
                frames.Add(new{Frame=frame,Hash=Hash(pixels),ArenaHash=Hash(pixels.AsSpan(40*256*4,128*256*4).ToArray()),B0=m.ReadByte(0xB0),Backdrop=video.Cgram.Span[0]|video.Cgram.Span[1]<<8,Phase=m.ReadByte(0xB6),Player=m.ReadByte(0x1401),Display=m.ReadByte(0x1420),PlayerPose=m.ReadByte(0x1421),Sprites=end/4,Screens=screens.ToArray(),Tiles=tiles.ToArray()});
                camera.ExecuteTick();var old=m.ReadByte(0x143F);var l=actors.ExecuteActorUpdate(0x1400);var e=actors.ExecuteActorUpdate(0x1440);Writes(l.PpuWrites);Writes(e.PpuWrites);
                if(morph<0&&old!=5&&m.ReadByte(0x143F)==5)morph=frame;
                if((m.ReadByte(0xB8)&0xC0)==0xC0){done=true;break;}
                W(0x4F,m.ReadWord(0x4F)+1);W(0x51,m.ReadWord(0x51)+1);
            }
            Check(done&&morph>=0,$"Copy source did not reach3D/both ends:frames{frames.Count},morph{morph},phase{m.ReadByte(0xB6):X2},ready{m.ReadByte(0xB8):X2},sync{m.ReadByte(0xB9):X2},left{actors.Actor(0x1400).CurrentActorStreamCursor3536:X4},right{actors.Actor(0x1440).CurrentActorStreamCursor3536:X4}");
            Check(m.ReadByte(0x1401)==f.Expected.CardId&&m.ReadWord(0x1403)==f.Expected.CurrentHp&&m.ReadWord(0x140A)==f.Expected.MaxHp&&m.ReadLong(0x1407)==f.Expected.BaseBattlePower&&m.ReadWord(0x2F)==beforeRng,"Source3D final body/HP/BP matches actual native Copy and owns no random draw");
            var resultMessage=new OriginalBattleResultApplication(source,m).Apply();
            Check(resultMessage==0x4D&&m.ReadWord(0x1405)==f.Expected.CurrentKi,"Source completed Copy application zeroes active Ki and selects message4D");
            var latchKey=f.Name[..f.Name.LastIndexOf("-latch",StringComparison.Ordinal)];
            var control=(Frames:Hash(JsonSerializer.SerializeToUtf8Bytes(frames)),Sounds:Hash(JsonSerializer.SerializeToUtf8Bytes(sounds)),Morph:morph);
            if(latchControls.TryGetValue(latchKey,out var firstLatch))Check(firstLatch==control,"Second actual-compatible declared latch preserves full source pixels/geometry/clock/cues/morph");else latchControls.Add(latchKey,control);
            rows.Add(new{f.Name,Fixture=f,InitialBackdrop=initialBackdrop,VenuePaletteSha256=venuePaletteHash,VenueVramSha256=venueVramHash,VenueSha256=Hash(venue),InitializedVenueSha256=Hash(retainedVenue),Setup=setup,Frames=frames.Count,MorphCommandAfterFrame=morph,FirstDrawOfCopiedBody=morph+1,SourceFinal=new{Id=m.ReadByte(0x1401),Display=m.ReadByte(0x1420),Hp=m.ReadWord(0x1403),MaxHp=m.ReadWord(0x140A),Bp=m.ReadLong(0x1407),Ki=m.ReadWord(0x1405),Phase=m.ReadByte(0xB6)},Sounds=sounds,FrameStates=frames});
            Check(Hash(File.ReadAllBytes(f.BeforeSave))==f.BeforeSha256&&Hash(File.ReadAllBytes(f.AfterSave))==f.AfterSha256,"Native fixtures remain unchanged");
        }
        var report=new{Passed=true,Checks=checks,ReferenceSha256=Hash(bytes),FixtureSha256=Hash(fixturesBytes),Rows=rows,OriginalCpuExecuted=false,UsesOrdinarySkillHelper=false,Tier5Loaded=false,AssistedNativeFixtures=true,RuntimeConnected=false,MediaExported=false,WholeCampaignAccepted=false};
        File.WriteAllText(Path.Combine(destination,"report.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
    private static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
}
