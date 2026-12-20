using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;

internal static class PcGuruCompanionChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string inputsPath,string output)
    {
        using var inputs=JsonDocument.Parse(File.ReadAllText(inputsPath));var origin=inputs.RootElement.GetProperty("GuruEntry").GetString()!;var original=File.ReadAllBytes(origin);
        var root=PcCapturePaths.Root(content,output);Console.WriteLine("Guru companion captures: "+root);var checks=0;var futures=0;var visits=0;var fixedForms=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession s,Action<PcSession> action)
        {var saved=s.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Guru companion save is canonical");action(s);action(copy);Check(copy.Save()==s.Save(),"Guru companion saved future is exact");_=PcSession.Restore(content,s.Save());futures++;}
        var source=new OriginalEffectData(rom);
        byte[] forms=[0,66,0,67,71,72,73];for(var i=0;i<forms.Length;i++)Check(source.ReadByte(0x03CFFC+i)==forms[i],"Literal seven-form Guru table");
        Check(source.ReadByte(0x03D003)==0x9C&&source.ReadByte(0x03D005)==1&&source.ReadByte(0x03D006)==0xA9,"Unmapped Guru indices read following instruction bytes");
        Check(source.ReadByte(0x03850E+9)==0&&source.ReadByte(0x03850E+10)==0,"Optional Nameks have zero scripted growth caps");
        var routine=Convert.FromHexString("A00000B9000B1024A900EBB91C0BC908F01AC90BB0168D4C16AABFFCCF0399010BA9028D4D165A224AC6037A22F18A00C0200190CE22EEE806AD830109208D83016B");
        for(var i=0;i<routine.Length;i++)Check(source.ReadByte(0x03CFBA+i)==routine[i],"IDA Guru grant scan and seven-entry table access");
        PcFighter Construct(int curve,int level)
        {if(curve==12)return new(){Id=84,Curve=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6};var f=PcGuruReference.Construct(rom,curve,level);return new(){Curve=curve,Id=f.Id,Level=f.Level,Hp=f.Hp,Ki=f.Ki,MaxHp=f.MaxHp,MaxKi=f.MaxKi,Bp=f.Bp,Experience=f.Xp,BattleDefense=(byte)f.Defense,BattleFavorite=(byte)f.Favorite};}
        PcSession Fixture(int[] companions,int level,int availability,bool full=false)
        {
            var s=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(original));s.State.TestAssisted=true;s.State.Story=null;s.State.Dialogue=null;s.State.PendingFieldScript=null;s.State.Map=52;s.State.RoomDoor=50;s.State.X=128;s.State.Y=120;s.State.Facing=1;s.State.Flying=false;s.State.GuruRoom=new();
            foreach(var flag in new[]{2,3,24,27,157})s.State.StoryFlags.Remove("quest:"+flag);
            s.State.Party=[Construct(1,level),Construct(3,level)];foreach(var curve in companions)s.State.Party.Add(Construct(curve,level));s.State.Party.Add(Construct(11,1));s.State.Party.Add(Construct(12,1));
            foreach(var p in s.State.Party.Where(p=>p.Curve is not(11 or 12))){p.Hp=availability==1?0:Math.Min(5,p.MaxHp);p.Ki=0;p.Unavailable=availability==2;p.Status=0x85;p.ActionCursor=3;}
            s.State.Inventory=full?Enumerable.Range(0,24).Select(_=>new PcInventoryItem(0,content.Data.Items.Single(i=>i.Id==0).Attributes)).ToList():s.State.Inventory.Where(i=>i.Id!=33).Take(20).ToList();
            return PcSession.Restore(content,s.Save());
        }
        foreach(var companions in new[]{new[]{9},new[]{10},new[]{9,10},new[]{7},new[]{7,9,10},Array.Empty<int>()})foreach(var level in new[]{28,47})foreach(var availability in new[]{0,1,2})
        {
            var s=Fixture(companions,level,availability);var before=s.Save();var expected=PcGuruReference.Grant(rom,content.Data,s.State);var priorIds=s.State.Party.ToDictionary(p=>p.Curve!.Value,p=>p.Id);var conserved=Json(new{s.State.Zeni,s.State.AttackRandom,s.State.DefenseRandom,s.State.StoredGravityWins});
            if(visits==0)File.WriteAllText(Path.Combine(root,"companion-before-gift.pcsave.json"),before);
            Step(s,x=>x.Move(0,0));Check(s.State.Story?.Guru is{Phase:PcGuruPhase.Gift}&&s.State.Dialogue?.Script==232,"Optional companions can begin Guru gift without throwing");
            var ticks=0;
            while(s.State.Story?.Guru?.Phase!=PcGuruPhase.Farewell)
            {
                Check(++ticks<250,"Companion visit reaches actual grant");
                if(s.State.Dialogue is not null)Step(s,x=>x.AdvanceDialogue());else if(ticks%16==0)Step(s,x=>x.TickStory());else s.TickStory();
            }
            Check(s.State.Party.Count==expected.Party.Length,"Guru removes only Dende andrescued child");
            for(var i=0;i<s.State.Party.Count;i++)
            {
                var p=s.State.Party[i];var e=expected.Party[i];var b=p.ToRecord(content.Data);
                if(e.Curve is 7 or 9 or 10)
                {
                    var id=priorIds[e.Curve];var actor=content.Data.Actor(id);
                    Check(p.Id==id,"Unmapped forms retain their valid identity");fixedForms++;
                    e=e with{Id=id,Defense=(e.Flags&64)!=0?actor.Defense:e.Defense,Favorite=(e.Flags&64)!=0?actor.Favorite:e.Favorite};
                }
                Check((p.Curve,p.Id,p.Level,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Experience,p.Status,p.ActionCursor,b.DefenseScale,b.FavoriteCardStyle,b.SlotFlags)==((int?)e.Curve,e.Id,e.Level,e.Hp,e.Ki,e.MaxHp,e.MaxKi,(long)e.Bp,e.Xp,(byte)e.Status,(byte)e.Cursor,e.Defense,(byte)e.Favorite,(byte)e.Flags),"Source stats/caps/availability plus explicit valid-form policy match");
            }
            Check(conserved==Json(new{s.State.Zeni,s.State.AttackRandom,s.State.DefenseRandom,s.State.StoredGravityWins})&&s.State.Inventory.Count(i=>i.Id==33)==1&&s.QuestFlag(2)&&s.QuestFlag(157),"Gift andgrant consume no money,RNG ortraining resources");
            var sourcePages=content.Data.Messages.Single(m=>m.Id==s.State.Dialogue!.Script).Operations.Sum(o=>o.Pages?.Length??0);var farewellPages=0;while(s.State.Dialogue is not null){Check(++farewellPages<=sourcePages,"Farewell follows its complete bundled source page count");Step(s,x=>x.AdvanceDialogue());}Check(farewellPages==sourcePages,"Every source farewell page is acknowledged");
            Check(s.State.Story is null&&s.State.Party.Count(p=>p.Curve==8)==1,"Nail joins after the complete farewell without replacing optional companions");
            var granted=s.Save();Step(s,x=>x.Move(0,0));Check(s.State.Story is null&&s.State.Inventory.Count(i=>i.Id==33)==1&&s.State.Party.Count(p=>p.Curve==8)==1,"Revisit cannot duplicate gift,growth orNail");
            if(availability==0&&level==28&&companions.Length==2)File.WriteAllText(Path.Combine(root,"optional-nameks-guru-complete.pcsave.json"),s.Save());visits++;
        }
        if(inputs.RootElement.TryGetProperty("BaselineBeforeGift",out var baseline))
        {
            var path=baseline.GetString()!;var raw=File.ReadAllBytes(path);var resumed=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(raw));
            Check(resumed.State.Party.Any(p=>p.Curve==9)&&resumed.State.Story is null,"Exact older before-gift fixture retains optional Namek");Step(resumed,x=>x.Move(0,0));
            for(var i=0;resumed.State.Story is not null;i++){Check(i<250,"Exact old Guru fixture resumes completely");if(resumed.State.Dialogue is not null)Step(resumed,x=>x.AdvanceDialogue());else if(i%16==0)Step(resumed,x=>x.TickStory());else resumed.TickStory();}
            Check(resumed.State.Party.Any(p=>p.Curve==9)&&resumed.QuestFlag(2)&&resumed.State.Party.Any(p=>p.Curve==8),"Exact old fixture completes Guru andNail without losing Namek");
            Check(SHA256.HashData(File.ReadAllBytes(path)).SequenceEqual(SHA256.HashData(raw)),"Exact baseline input remains unchanged");
        }
        Check(SHA256.HashData(File.ReadAllBytes(origin)).SequenceEqual(SHA256.HashData(original)),"Retained Guru input stays unchanged");
        return [$"Guru companion visits:{checks} checks/{futures} saved futures/{visits} controlled visits/{fixedForms} valid unmapped forms. Tsumuri/Maima/Vegeta,ordinary-only rosters,level caps,KO/unavailable records,Dende/child removal,gift,grant,Nail andone-time revisit pass.","Intentional PC correction:keep existing identities for the original form-table overread. All other grant stats follow the original routine. Constructed roster/level/availability fixtures are assisted components,not earned campaign acceptance."];
    }
}
