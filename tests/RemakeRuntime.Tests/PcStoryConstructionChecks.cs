using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;

internal static class PcStoryConstructionChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string inputsPath,string output,bool baseline)
    {
        using var inputs=JsonDocument.Parse(File.ReadAllText(inputsPath));var guruPath=inputs.RootElement.GetProperty("Guru").GetString()!;var zarbonPath=inputs.RootElement.GetProperty("Zarbon").GetString()!;
        var guruBytes=File.ReadAllBytes(guruPath);var zarbonBytes=File.ReadAllBytes(zarbonPath);var checks=0;var futures=0;var cases=0;var oldFailures=0;
        var root=PcCapturePaths.Root(content,output);Console.WriteLine("Story construction captures: "+root);
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        var source=new OriginalEffectData(rom);var routine=Convert.FromHexString("A20000BD000B29C0F00C22FC8A00E0200190F0A200002203B203EEBB014CD7AC");
        for(var i=0;i<routine.Length;i++)Check(source.ReadByte(0x03B1E3+i)==routine[i],"Original opcode1C vacancy scan/slot0 fallback");
        Check(source.ReadByte(0x06D880)==28&&source.ReadWord(0x06D881)==0x2408&&source.ReadByte(0x06D89F)==28&&source.ReadWord(0x06D8A0)==0x1907,"Original Nail8/36 andVegeta7/25 construction operands");
        PcFighter Construct(int curve)
        {var e=PcGuruReference.Construct(rom,curve,28);return new(){Curve=curve,Id=e.Id,Level=e.Level,Hp=e.Hp,Ki=e.Ki,MaxHp=e.MaxHp,MaxKi=e.MaxKi,Bp=e.Bp,Experience=e.Xp,BattleDefense=(byte)e.Defense,BattleFavorite=(byte)e.Favorite};}
        PcDialogueState FinalPage(int id,int? from=null,string? kind=null,int? target=null)
        {var m=content.Data.Messages.Single(m=>m.Id==id);var at=m.Operations.Select((op,i)=>(op,i)).Last(x=>x.op.Kind=="text"&&x.op.Pages is{Length:>0});return new(){Script=id,Operation=at.i,Page=at.op.Pages!.Length-1,SourceValue=from,SourceKind=kind,TargetValue=target};}
        PcSession Fixture(bool guru,int size,int vacant=-1,int flags=0,bool existingVegeta=false)
        {
            var s=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(guru?guruBytes:zarbonBytes));s.State.TestAssisted=true;s.State.Phase=PcPhase.Field;s.State.Battle=null;s.State.PendingFieldScript=null;
            var curves=new[]{0,1,2,3,4,5,6,9,10}.Take(size).ToArray();if(existingVegeta)curves[^1]=7;
            s.State.Party=curves.Select(Construct).ToList();for(var i=0;i<s.State.Party.Count;i++){var p=s.State.Party[i];p.Hp=Math.Min(p.MaxHp,13+i);p.Ki=i;p.Status=(byte)(i+1);p.ActionCursor=(byte)(i%6);p.QueuedAction=(byte)(i+2);p.Attack=(byte)(i%8+1);p.Defense=(byte)(8-i%8);p.Style=(byte)(i%6);p.StatusGate=(byte)(i%2);}
            if(vacant>=0)s.State.Party[vacant].BodyFlags=(byte)flags;
            if(guru)
            {
                s.State.Story=new(){Stage=PcStoryStage.NamekGuru,Guru=new(){Phase=PcGuruPhase.Farewell,OriginX=s.State.X,OriginY=s.State.Y,Granted=true,GiftGiven=true,Dialogue=234}};
                s.State.StoryFlags.Remove("quest:3");s.State.StoryFlags.Add("quest:24");s.State.Dialogue=FinalPage(234,97,"actor",84);
            }
            else
            {var n=s.State.Story!.Zarbon!;n.Phase=PcZarbonPhase.Introduction;n.Timer=0;n.Victories=0;s.State.Dialogue=FinalPage(235);}
            return PcSession.Restore(content,s.Save());
        }
        void Step(PcSession s,Action<PcSession> action)
        {var before=s.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Canonical story construction input");action(s);action(copy);Check(copy.Save()==s.Save(),"Exact construction saved future");_=PcSession.Restore(content,s.Save());futures++;}
        if(baseline)
        {
            foreach(var guru in new[]{true,false})
            {var s=Fixture(guru,9,existingVegeta:!guru);File.WriteAllText(Path.Combine(root,(guru?"guru":"zarbon")+"-before-join.pcsave.json"),s.Save());try{s.AdvanceDialogue();}catch(NotSupportedException e)when(e.Message.Contains(guru?"full physical-roster":"Nonstandard post-Guru Vegeta",StringComparison.Ordinal)){oldFailures++;continue;}throw new InvalidOperationException("Old roster construction exception was not reproduced");}
            return [$"Old runtime baseline:{oldFailures} expected unsupported story-construction cases reproduced;no fix accepted."];
        }
        PcFighter Persistent(PcFighter p,bool battle)
        {var c=JsonSerializer.Deserialize<PcFighter>(Json(p))!;if(battle){c.BattlePowerBackup=null;c.BattleDefense=null;}return c;}
        var definitions=Json(new{content.Data.Guru.Nail,content.Data.Zarbon.Vegeta});
        foreach(var guru in new[]{true,false})foreach(var variant in new[]{(3,-1,0,false),(8,-1,0,false),(9,-1,0,false),(9,0,0,false),(9,4,0,false),(9,8,0,false),(9,4,128,false),(9,4,64,false),(3,-1,0,true),(9,-1,0,true)})
        {
            var(size,vacant,flags,existing)=variant;var s=Fixture(guru,size,vacant,flags,existing);var before=s.State.Party.Select(p=>Persistent(p,!guru)).ToArray();var bank=Json(s.State.StoredParty);var money=s.State.Zeni;var hand=Json(s.State.Hand);var inventory=Json(s.State.Inventory);var random=Json(new{s.State.AttackRandom,s.State.DefenseRandom});
            var target=Enumerable.Range(0,s.State.Party.Count).FirstOrDefault(i=>(s.State.Party[i].ToRecord(content.Data).SlotFlags&0xC0)==0,-1);if(target<0)target=size<9?size:0;
            Step(s,x=>x.AdvanceDialogue());Check(s.State.Party.Count==Math.Min(9,size+1-(target<size?1:0)),"Construction keeps nine physical slots");
            var e=PcGuruReference.Construct(rom,guru?8:7,guru?36:25);var actor=s.State.Party[target];var b=actor.ToRecord(content.Data);
            Check((actor.Curve,actor.Id,actor.Level,actor.Hp,actor.Ki,actor.MaxHp,actor.MaxKi,actor.Bp,actor.Experience,b.SlotFlags,b.DefenseScale,b.FavoriteCardStyle)==((int?)e.Curve,e.Id,e.Level,e.Hp,e.Ki,e.MaxHp,e.MaxKi,(long)e.Bp,e.Xp,(byte)e.Flags,e.Defense,(byte)e.Favorite),"Joined fighter matches original construction inselected physical slot");
            var raw=new byte[32];var prior=target<before.Length?before[target]:null;
            if(prior is not null){raw[0x12]=prior.QueuedAction;raw[0x13]=prior.ActionCursor;raw[0x14]=prior.Attack;raw[0x15]=prior.Defense;raw[0x16]=prior.Style;raw[0x19]=prior.Status;}
            var literal=PcGuruReference.ConstructRecord(rom,guru?8:7,guru?36:25,raw);
            Check((actor.QueuedAction,actor.ActionCursor,actor.Attack,actor.Defense,actor.Style,actor.Status,actor.StatusGate)==(literal[0x12],literal[0x13],literal[0x14],literal[0x15],literal[0x16],literal[0x19],prior?.StatusGate??0),"Reused physical slot retains every mapped unwritten action/card/status byte andindexed status gate");
            for(var i=0;i<before.Length;i++)if(i!=target)Check(Json(Persistent(s.State.Party[i],!guru))==Json(before[i]),"Other physical fighter records retain allpersistent fields");
            Check(Json(s.State.StoredParty)==bank&&s.State.Zeni==money&&Json(s.State.Hand)==hand&&Json(s.State.Inventory)==inventory,"Constructor doesnot store/discard inventory,banked fighters ormoney");
            if(guru){Check(s.State.Story is null&&s.QuestFlag(3)&&Json(new{s.State.AttackRandom,s.State.DefenseRandom})==random,"Nail construction returns field control without RNG changes");Step(s,x=>x.Move(0,0));Check(s.State.Story is null,"Completed Guru grant cannot rejoin Nail twice");}
            else{Check(s.State.Story?.Zarbon?.Phase==PcZarbonPhase.FirstBattle&&s.State.Battle is{Encounter:56,Round:1},"Vegeta construction enters original Zarbon battle");if(existing)Check(s.State.Party.Count(p=>p.Curve==7)==2,"Original constructor creates a new physical record,not a deduplicated replacement");}
            if(size==9&&vacant==-1&&!existing)File.WriteAllText(Path.Combine(root,(guru?"guru":"zarbon")+"-full-party-after-join.pcsave.json"),s.Save());cases++;
        }
        Check(Json(new{content.Data.Guru.Nail,content.Data.Zarbon.Vegeta})==definitions,"Shared converted fighter definitions stay unchanged");
        Check(SHA256.HashData(File.ReadAllBytes(guruPath)).SequenceEqual(SHA256.HashData(guruBytes))&&SHA256.HashData(File.ReadAllBytes(zarbonPath)).SequenceEqual(SHA256.HashData(zarbonBytes)),"Retained input saves stay unchanged");
        return [$"Story construction:{checks} checks/{futures} exact saved futures/{cases} controlled owner transitions. First vacant slot,full-party slot0,KO/positive presence flags,duplicate Vegeta,Nail field return andZarbon encounter56 pass.","Constructed roster/presence fixtures are assisted components,not full campaign acceptance. Constructor opcode1C andstored restoration opcode2B have different vacancy/full-party rules;the latter remains separate."];
    }
}
