using System.Text.Json;
using System.Security.Cryptography;
using System.IO.Compression;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcVegetaDepartureChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var routes=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Departure canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Departure saved future");futures++;}
        void Reject(PcSession g,Action<PcSave> mutation,string name)
        {var saved=JsonSerializer.Deserialize<PcSave>(g.Save())!;mutation(saved);try{PcSession.Restore(content,JsonSerializer.Serialize(saved));}catch(Exception e)when(e is InvalidDataException or InvalidOperationException or ArgumentException){return;}throw new InvalidOperationException("Accepted "+name);}
        void Bytes(int address,string hex)
        {var b=Convert.FromHexString(hex);for(var i=0;i<b.Length;i++)Check(source.ReadByte(address+i)==b[i],$"Departure source {address+i:X6}");}
        Check(source.ReadWord(0x009A77+7*3)==0xB102&&source.ReadByte(0x009A79+7*3)==4,"Actual cinematic7 controller");
        Check(Enumerable.Range(0,11).Select(i=>(int)source.ReadWord(0x04B10C+i*2)).SequenceEqual(new[]{0xB122,0xB139,0xB144,0xB174,0xB189,0xB1AF,0xB1C5,0xB226,0xB255,0xB26A,0xB277}),"Original departure stage dispatch");
        Bytes(0x04B122,"AD2112C960900AA04D0022AC8900EE2012EE2112");
        Bytes(0x04B189,"AD1B07F0068D2E129C1B07AD7316C988");
        Check(source.ReadWord(0x01D43B+50*2)==0xDB9D,"Original Moon-card event50");
        Bytes(0x01DB9D,"A91422B5DB012219E403ADBB01C901F00422D1E4034C6BD5");
        Check(source.ReadByte(0x049A46+7)==12&&source.ReadByte(0x04D997+12)==9&&data.VegetaDeparture.Caption==source.ReadWord(0x04D937+24),"Exact caption12 and following cinematic9");
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x716,0x82);m.WriteByte(0x29,15);var fade=new List<byte>();var services=new OriginalFrameServices(source,m);
        while(m.ReadByte(0x716)!=0){services.ExecuteScreenFade();fade.Add((byte)m.ReadByte(0x29));}
        Check(fade.SequenceEqual(data.VegetaDeparture.FadeOut)&&fade.Count==48,"All48 source fade-out brightness samples");
        var setting=data.VegetaDeparture.Setting;var at=0x040000|source.ReadWord(0x049C32+14);
        Check(setting.CameraX==source.ReadWord(at)&&setting.CameraY==source.ReadWord(at+2)&&setting.Map==source.ReadByte(at+4),"Source departure camera placement");
        foreach(var id in data.VegetaDeparture.Images)Check(content.Pixels(id).Length==content.Image(id).Width*content.Image(id).Height*4,"All decoded departure images load");
        PcSession Fixture(int count,bool solo=false)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=5;g.State.X=1896;g.State.Y=1866;g.State.WorldPlayerGroup=0;
            g.State.Party=[PcFighter.Create(data,57,0,9)];g.State.Party[0].Hp=7;g.State.Party[0].Ki=3;
            var survivors=new List<PcFighter>();int[] actors=[9,1,10,11,12,13];
            for(var i=0;i<count;i++){var p=PcFighter.Create(data,actors[i],i+1,9);p.Hp=3+i;p.Ki=1;survivors.Add(p);}
            if(!solo)g.State.Party.AddRange(survivors.Select(Clone));
            g.State.StoredParty=g.State.Party.Concat(solo?survivors:[]).Select(Clone).ToList();g.BeginBattle(21);
            g.State.Story=new(){Stage=PcStoryStage.SaiyanCampaign,Saiyan=new(){OriginalOrder=g.State.Party.Select(p=>p.Curve!.Value).ToArray(),SourceStage=solo?10:11,Phase=solo?PcSaiyanPhase.VegetaSoloBattle:PcSaiyanPhase.VegetaRejoinedBattle,
                Vegeta=new(){Rejoined=!solo,OriginX=1312,OriginY=1178,RouteClock=488,Survivors=survivors}}};
            g.State.Battle!.Enemies[0].Hp=0;g.State.Phase=PcPhase.Victory;Step(g,x=>PcBattleDropChecks.FinishVictory(x));
            Check(g.State.Story.Saiyan.Phase==PcSaiyanPhase.VegetaVictoryBoundary,"Actual reward callback retains departure boundary");return g;
        }
        void Drain(PcSession g){for(var i=0;g.State.Dialogue is not null&&i<20;i++)Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue is null,"Departure dialogue completes");}
        var images=new Dictionary<string,string>();
        void Raster(PcSession g,string tag)
        {var pixels=PcEarlyStoryRenderer.Render(g);Check(pixels.Length==256*224*4,"Departure raster dimensions");var hash=Convert.ToHexString(SHA256.HashData(pixels));images[tag]=hash;File.WriteAllBytes(Path.Combine(output,"pc-departure-"+tag+".rgba"),pixels);}
        foreach(var variant in new[]{(0,false),(2,false),(6,false),(2,true)})
        {
            var g=Fixture(variant.Item1,variant.Item2);g.State.Inventory=[new(1,0x40),new(20,0x55),new(2,0x40),new(20,0x66)];
            var order=g.State.Story!.Saiyan!.OriginalOrder.ToArray();var stats=JsonSerializer.Serialize(g.State.Party);var money=g.State.Zeni;var xp=g.State.Party.Select(p=>p.Experience).ToArray();
            var economy=JsonSerializer.Serialize(new{g.State.Hand,g.State.EnemyCardIdentities,g.State.AttackRandom,g.State.DefenseRandom});
            Step(g,x=>x.TickStory());var scene=g.State.Story!.Scene!;var d=scene.Departure!;
            Check(scene.Kind==PcEarlySceneKind.VegetaDeparture&&g.State.Story.Saiyan!.Phase==PcSaiyanPhase.VegetaDeparture,"Victory enters independent departure");
            Reject(g,s=>s.Story!.Scene!.Departure=null,"missing departure owner");Reject(g,s=>s.Story!.Scene!.Step=12,"foreign departure stage");Reject(g,s=>s.Story!.Scene!.Departure!.PodY=865,"invalid pod placement");
            for(var i=0;i<96;i++)Step(g,x=>x.TickStory());Check(g.State.Dialogue is null&&scene.Timer==96,"Source96 counter does not fire early");Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Script==77,"Source97th tick starts Vegeta departure line");Drain(g);
            for(var i=0;i<127;i++)Step(g,x=>x.TickStory());Check(d.PodY==863&&g.State.Dialogue is null,"Pod lands over128 source increments");Step(g,x=>x.TickStory());Check(d.PodY==864&&g.State.Dialogue?.Script==78&&scene.Step==3,"Landed pod starts4E before walking");
            if(routes==0)Raster(g,"pod-arrived");
            Reject(g,s=>s.Story!.Scene!.Step=4,"walking without retained message");
            Step(g,x=>x.AdvanceDialogue());
            Check(scene.Step==4&&g.State.Dialogue is null&&d.HiddenDialogue is {Script:78,Operation:2}&&g.State.Inventory.SequenceEqual(new[]{new PcInventoryItem(1,0x40),new(2,0x40),new(20,0x66)}),"First confirm consumes only the first Moon card and suspends the remaining dialogue");
            Check(g.State.Party.All(p=>JsonSerializer.Serialize(p)==JsonSerializer.Serialize(g.State.StoredParty.Single(s=>s.Curve==p.Curve)))&&d.StoredOrder.SequenceEqual(g.State.Party.Count==1?[]:g.State.Party.Select(p=>p.Curve!.Value)),"Source event stores actual party and conditional order");
            Reject(g,s=>s.Story!.Scene!.Departure!.HiddenDialogue!.Operation=0,"replayed Moon event");Reject(g,s=>s.Story!.Scene!.Departure!.HiddenDialogue!.Script=79,"foreign retained message");
            Reject(g,s=>s.Story!.Scene!.Departure!.StoredOrder=[0,0],"duplicate retained order");
            var walkTicks=0;while(scene.Step==4&&walkTicks++<55){Step(g,x=>x.TickStory());if(routes==0&&d.VegetaX==124)Raster(g,"walking");}
            Check(d.VegetaX==136&&walkTicks is >=48 and <=49&&scene.Step==5&&g.State.Dialogue is{Script:78,Operation:2},"Half-speed walk resumes the remaining message at the pod");Drain(g);
            Check(scene.Step==6&&g.State.Inventory.Count(i=>i.Id==20)==1,"Conversation finishes without consuming a second Moon");
            for(var i=0;scene.Step==6&&i<150;i++)Step(g,x=>x.TickStory());Check(scene.Step==7&&d.PodY==639,"Source slow lift,pause and fast ascent reach the fade boundary");
            for(var i=0;i<48;i++)Step(g,x=>x.TickStory());Check(scene.Step==8,"Full departure fade completes");Step(g,x=>x.TickStory());Check(scene.Step==9,"Source King Kai cutaway is selected");
            if(routes==0)Raster(g,"king-kai");Step(g,x=>x.TickStory());Check(scene.Step==10&&g.State.Dialogue?.Script==79,"King Kai warning line is displayed");Drain(g);
            for(var i=0;i<64;i++)Step(g,x=>x.TickStory());Check(scene.Step==11&&scene.ExitFadeTicks==0,"Original64 tick completion hold");
            for(var i=0;i<48;i++)Step(g,x=>x.TickStory());Check(g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.VegetaDepartureCaption&&g.State.Dialogue?.Script==124,"Victory reaches all original Namek-departure caption pages");
            var captions=0;while(g.State.Dialogue is not null){captions++;Step(g,x=>x.AdvanceDialogue());}
            Check(g.State.Story!.Saiyan!.OriginalOrder.SequenceEqual(g.State.Party.Count==1?order:g.State.Party.Select(p=>p.Curve!.Value)),"Source party order survives caption handoff for the next chapter");
            Check(captions==5&&g.State.Story.Saiyan.Phase==PcSaiyanPhase.NamekDepartureBoundary&&g.StoryNeedsTicks&&g.State.Story.Scene is null,"Caption12 retains cinematic9 boundary without pretending Namek is complete");
            Check(JsonSerializer.Serialize(g.State.Party)==stats&&g.State.Party.Select(p=>p.Experience).SequenceEqual(xp)&&g.State.Zeni==money&&g.State.X==1896&&g.State.Y==1866&&g.State.Map==5&&economy==JsonSerializer.Serialize(new{g.State.Hand,g.State.EnemyCardIdentities,g.State.AttackRandom,g.State.DefenseRandom}),"Entire departure preserves earned stats,rewards,economy and restored field context");routes++;
        }
        // Event50 still resumes when no Moon was carried.
        var absent=Fixture(0);Step(absent,x=>x.TickStory());var a=absent.State.Story!.Scene!;a.Step=3;a.Timer=97;a.Departure!.PodY=864;
        absent.State.Dialogue=new(){Script=78,Operation=0};absent.State.Inventory.Clear();Step(absent,x=>x.AdvanceDialogue());Check(absent.State.Inventory.Count==0&&a.Step==4,"Absent Moon is not an error or manufactured item");
        File.WriteAllText(Path.Combine(output,"pc-departure-rasters.json"),JsonSerializer.Serialize(images));
        return [$"Independent Vegeta departure passes {futures} canonical saved futures across {routes} solo/rejoined roster variants,all48 source fade samples and eight decoded sprites.",
            "Victory now connects Vegeta dialogue,pod landing,first-Moon removal/source party storage,half-speed pod entry,resumed threats,liftoff,King Kai warning and five Namek-departure caption pages. Damage/Ki/XP/cards/RNG survive; no emulator or player files used.",
            "Synthetic victory/roster fixtures are component evidence. Following cinematic9,Namek campaign,full dialogue frame/input timing,scene transitions/audio and full independent campaign acceptance remain unfinished."];
    }
    private static PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!;
}
