using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcNamekGuardRewardChecks
{
    internal static object Run(PcContent content,string configPath)
    {
        using var config=JsonDocument.Parse(File.ReadAllBytes(configPath));var input=config.RootElement;var root=input.GetProperty("Root").GetString()!;
        var wave=input.TryGetProperty("Wave",out var waveNode)?waveNode.GetInt32():0;
        var expectedXp=input.TryGetProperty("Experience",out var xpNode)?xpNode.GetInt32():960;
        var startFrame=input.TryGetProperty("ReturnStart",out var startNode)?startNode.GetInt32():1322;
        var returnLength=wave==2?265:266;
        var nativePrefix=input.TryGetProperty("NativePrefix",out var prefixNode)?prefixNode.GetString()!:"native-guard";
        string Native(string suffix)=>Path.Combine(root,nativePrefix+suffix);
        string Json(object x)=>JsonSerializer.Serialize(x);string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var seedPath=input.GetProperty("Seed").GetString()!;var seed=File.ReadAllBytes(seedPath);
        if(!Hash(seed).Equals(input.GetProperty("SeedSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed guard seed.");
        var prefix=input.GetProperty("SourcePrefix").GetString()!;
        foreach(var file in input.GetProperty("Files").EnumerateArray())if(!Hash(File.ReadAllBytes(file.GetProperty("Path").GetString()!)).Equals(file.GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original guard input.");
        PcSession? selected=null;
        for(var random=0;random<32;random++)
        {
            var g=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(seed));g.State.TestAssisted=true;g.State.X=1632;g.State.Y=1424;g.State.Facing=1;
            for(var i=0;g.State.Story is null&&i<12;i++)g.Move(0,-1);
            if(g.State.Story?.Guards is not{Wave:0,Phase:PcNamekGuardPhase.Soldiers}||g.State.Battle?.Encounter!=75)throw new InvalidDataException("Public guard contact failed.");
            while(g.State.Battle.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
            for(var prior=0;prior<wave;prior++)
            {
                foreach(var e in g.State.Battle!.Enemies)e.Hp=0;g.State.Phase=PcPhase.Victory;g.CompleteVictory();
                while(g.State.Dialogue is not null)g.AdvanceDialogue();
                while(g.State.Story!.Guards!.Phase==PcNamekGuardPhase.Wait)g.TickStory();
                while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
            }
            if(random==0)File.WriteAllText(Native("-first-planning.pcsave.json"),g.Save());
            var finishingEnemy=g.State.Battle.Enemies.First(e=>!e.Unavailable);
            foreach(var e in g.State.Battle.Enemies){e.Hp=ReferenceEquals(e,finishingEnemy)?1:0;e.BodyFlags=(byte)(ReferenceEquals(e,finishingEnemy)?64:0);e.Unavailable=false;e.Status=255;e.Ki=0;}
            g.State.AttackRandom=(ushort)random;g.State.Hand[0]=new(1,8,1);
            var piccolo=g.PlanningPlayers.Single(i=>g.State.Party[i].Curve==2);var target=g.State.Battle.Enemies.IndexOf(finishingEnemy);
            g.CommitRound([new(piccolo,0,target,0)]);while(g.State.Battle.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
            if(g.State.Phase==PcPhase.Victory){selected=g;break;}
        }
        var game=selected??throw new InvalidDataException("Controlled guard finishing attack did not win.");game.State.AttackRandom=checked((ushort)(input.TryGetProperty("DropLatch",out var latchNode)?latchNode.GetInt32():15));
        var ram=File.ReadAllBytes(prefix+".wram");
        int Word(byte[] b,int at)=>b[at]|b[at+1]<<8;int Long(byte[] b,int at)=>Word(b,at)|b[at+2]<<16;
        game.State.X=game.State.Story!.Guards!.OriginX=1644;game.State.Y=game.State.Story.Guards.OriginY=1412;game.State.Facing=1;
        for(var i=0;i<game.State.Party.Count;i++)
        {var p=game.State.Party[i];var at=0xb00+i*32;p.Hp=Word(ram,at+3);p.Ki=Word(ram,at+5);p.Bp=Long(ram,at+7);p.BattlePowerBackup=p.Bp;p.Level=ram[at+2];p.Experience=Long(ram,at+15);p.MaxHp=Word(ram,at+10);p.MaxKi=Word(ram,at+12);}
        game.State.Inventory=Enumerable.Range(0,ram[0x1b2]).Select(i=>new PcInventoryItem(ram[0x100+i*2],ram[0x101+i*2])).ToList();
        var fullBag=input.TryGetProperty("FullBag",out var fullBagNode)&&fullBagNode.GetBoolean();
        if(fullBag)while(game.State.Inventory.Count<24)game.State.Inventory.Add(new(3,0));
        var registers=JsonSerializer.Deserialize<Dictionary<string,int>>(File.ReadAllText(prefix+".registers.json"))!;
        var video=new EffectVideoMemory(File.ReadAllBytes(prefix+".vram"),File.ReadAllBytes(prefix+".cgram"),File.ReadAllBytes(prefix+".oam"));
        var graphics=new EffectBattleGraphicsResidency(ram,video,Enumerable.Range(1,4).Select(i=>(byte)(registers[$"BG{i}_SCADDR"]|registers[$"BG{i}_SCSIZE"])).ToArray(),Enumerable.Range(1,4).Select(i=>(byte)registers[$"BG{i}_TDADDR"]).ToArray());
        game.State.Battle!.NativeGraphicsResidency=PcBattleGraphicsResidency.Capture(content.Data.NativeBattleGraphics!.Sha256,graphics);
        game.State.Battle.NativeGraphicsResidencyUnavailable=null;
        var futures=0;var guards=0;var xp=game.State.Party.Select(p=>p.Experience).ToArray();
        void Step(Action<PcSession> action)
        {var saved=game.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved)throw new InvalidDataException("Noncanonical guard caption.");action(game);action(copy);if(game.Save()!=copy.Save()||PcSession.Restore(content,game.Save()).Save()!=game.Save())throw new InvalidDataException("Divergent guard caption future.");futures++;}
        void Reject(Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Malformed guard caption accepted.");}
        Step(g=>{if(!g.BeginVictoryPresentation())throw new InvalidDataException("Guard XP caption still skipped.");});
        if(game.State.VictoryPresentation is not{} reward||reward.GuardWave!=wave||reward.Experience!=expectedXp)throw new InvalidDataException("Wrong original guard XP.");
        Reject(s=>s.VictoryPresentation!.GuardWave=(wave+1)%3);Reject(s=>s.VictoryPresentation!.GuardWave=3);
        var original=File.ReadAllBytes(input.GetProperty("SourceXpPicture").GetString()!);var best=int.MaxValue;var bestTick=0;byte[]? bestPicture=null;var pictures=0;var itemBest=int.MaxValue;byte[]? itemBestPicture=null;
        var sourceItem=input.TryGetProperty("SourceItemPicture",out var itemNode)?File.ReadAllBytes(itemNode.GetString()!):null;
        var levelImages=input.TryGetProperty("SourceLevelPictures",out var levelsNode)?levelsNode.EnumerateArray().Select(group=>group.EnumerateArray().Select(f=>File.ReadAllBytes(f.GetString()!)).ToArray()).ToArray():[];
        var levelBest=levelImages.Select(_=>int.MaxValue).ToArray();
        int Difference(byte[] pixels,byte[] source)
        {var result=0;for(var at=0;at<pixels.Length;at+=4)if((pixels[at]>>3)!=(source[at+2]>>3)||(pixels[at+1]>>3)!=(source[at+1]>>3)||(pixels[at+2]>>3)!=(source[at]>>3))result++;return result;}
        for(var tick=0;game.VictoryPresentationActive&&tick<400;tick++)
        {
            var before=game.Save();var picture=game.RenderVictoryPresentation()!;if(game.Save()!=before)throw new InvalidDataException("Guard caption rendering changed gameplay.");var different=0;
            for(var at=0;at<picture.Length;at+=4)if((picture[at]>>3)!=(original[at+2]>>3)||(picture[at+1]>>3)!=(original[at+1]>>3)||(picture[at+2]>>3)!=(original[at]>>3))different++;
            if(game.State.VictoryPresentation!.Page==PcVictoryPage.Experience&&different<best){best=different;bestTick=tick;bestPicture=picture;}
            if(game.State.VictoryPresentation!.Page==PcVictoryPage.Item&&sourceItem is not null)
            {var itemDiff=Difference(picture,sourceItem);if(itemDiff<itemBest){itemBest=itemDiff;itemBestPicture=picture;}}
            if(game.State.VictoryPresentation!.Page==PcVictoryPage.Level&&game.State.VictoryPresentation.LevelCursor<levelImages.Length)
            {var index=game.State.VictoryPresentation.LevelCursor;levelBest[index]=Math.Min(levelBest[index],levelImages[index].Min(source=>Difference(picture,source)));}
            pictures++;
            if(game.State.VictoryPresentation!.Page==PcVictoryPage.Experience&&!game.State.Party.Select(p=>p.Experience).SequenceEqual(xp))throw new InvalidDataException("Guard XP paid before caption confirmation.");
            Step(g=>{if(g.VictoryCaptionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmVictoryPresentation();g.TickVictoryPresentation();});
        }
        File.WriteAllBytes(Native("-xp.rgba"),bestPicture!);
        if(itemBestPicture is not null)File.WriteAllBytes(Native("-item.rgba"),itemBestPicture);
        if(input.TryGetProperty("ExpectedDrop",out var expectedDrop)&&game.State.Inventory[^1].Id!=expectedDrop.GetInt32())throw new InvalidDataException("Guard drop changed.");
        if(input.TryGetProperty("DropLatch",out _)&&game.State.Inventory.Count!=(fullBag?24:ram[0x1b2]+1))throw new InvalidDataException("Guard drop was not added exactly once.");
        if(game.VictoryPresentationActive||game.State.Story?.Guards is not{Phase:PcNamekGuardPhase.Wait} outcomeGuard||outcomeGuard.Wave!=wave+1||!game.State.Party.Select((p,i)=>p.Experience==xp[i]+expectedXp).All(v=>v))throw new InvalidDataException("Guard XP did not pay once and hand off.");
        var film=new List<object>();
        if(content.Data.NamekGuardCinematic?.Return is not null)
        {
            var sourceDirectory=Path.GetDirectoryName(prefix)!;
            var first=File.ReadAllBytes(Path.Combine(sourceDirectory,$"frame{startFrame:0000}.wram"));game.State.FieldClockOffset=checked(Word(first,0x4f)-2-(int)game.State.Ticks);game.State.FrameCounterOffset=unchecked((ushort)(Word(first,0x51)-game.State.Ticks));
            for(var f=startFrame;f<startFrame+returnLength;f++)
            {
                var pixels=PcEarlyStoryRenderer.Render(game);var expected=File.ReadAllBytes(Path.Combine(sourceDirectory,$"frame{f:0000}.argb32"));var memory=File.ReadAllBytes(Path.Combine(sourceDirectory,$"frame{f:0000}.wram"));var diff=0;
                for(var at=0;at<pixels.Length;at+=4)if((pixels[at]>>3)!=(expected[at+2]>>3)||(pixels[at+1]>>3)!=(expected[at+1]>>3)||(pixels[at+2]>>3)!=(expected[at]>>3))diff++;
                film.Add(new{Frame=f,Different=diff,ClockMatch=unchecked((ushort)(game.FieldDrawClock+2))==Word(memory,0x4f),CounterMatch=game.FrameCounter==Word(memory,0x51)});
                if(diff!=0||f is 1322 or 1333 or 1515 or 1560 or 1586 or 1587)File.WriteAllBytes(Native($"-return-{f}.rgba"),pixels);
                if(f==startFrame)
                {
                    File.WriteAllText(Native("-first-return.pcsave.json"),game.Save());
                    Reject(state=>state.Story!.Guards!.ReturnFrame=-1);
                    Reject(state=>state.Story!.Guards!.ReturnFrame=returnLength);
                    Reject(state=>state.Story!.Guards!.Timer=1);
                    Reject(state=>state.Story!.Guards!.ReturnFrame=null);
                }
                Step(g=>g.TickStory());
            }
            if(wave<2?(game.State.Story?.Guards is not{Phase:PcNamekGuardPhase.Soldiers} next||next.Wave!=wave+1||game.State.Battle?.Encounter!=PcNamekGuardRules.Encounter(wave+1)):
                game.State.Story?.Guards is not{Wave:3,Phase:PcNamekGuardPhase.FriezaThreat}||game.State.Dialogue?.Script!=275)
                throw new InvalidDataException("Guard return did not release the original next battle/dialogue.");
        }
        else File.WriteAllText(Native("-first-return.pcsave.json"),game.Save());
        if(input.TryGetProperty("ExpectedParty",out var expectedParty))
        {
            foreach(var row in expectedParty.EnumerateArray())
            {
                var player=game.State.Party.Single(p=>p.Curve==row.GetProperty("Curve").GetInt32());
                foreach(var name in new[]{"Level","Hp","Ki","Bp","Experience","MaxHp","MaxKi"})
                    if(Convert.ToInt64(typeof(PcFighter).GetProperty(name)!.GetValue(player))!=row.GetProperty(name).GetInt64())
                        throw new InvalidDataException($"Guard {wave} original resource mismatch: {player.Curve}/{name}.");
            }
        }
        var filmJson=Json(film);using var filmDoc=JsonDocument.Parse(filmJson);var filmGood=filmDoc.RootElement.EnumerateArray().All(v=>v.GetProperty("Different").GetInt32()==0&&v.GetProperty("ClockMatch").GetBoolean()&&v.GetProperty("CounterMatch").GetBoolean());
        return new{Passed=best==0&&filmGood&&(sourceItem is null||itemBest==0)&&levelBest.All(v=>v==0),Film=film,ItemDifferent=sourceItem is null?(int?)null:itemBest,LevelDifferent=levelBest,Wave=wave,Experience=expectedXp,BestPictureDifferent=best,BestPictureTick=bestTick,CaptionPictures=pictures,SavedFutures=futures,MalformedGuards=guards,AssistedFinishingAttack=true,SourceGraphicsComponent=true,EarnedCampaignClaim=false,PlayerFilesChanged=false};
    }
}
