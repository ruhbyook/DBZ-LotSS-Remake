using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using DbzLotss.RemakeRuntime;

internal static class PcItemTargetRosterChecks
{
    internal static object Run(PcContent content,string baseline,string output)
    {
        Directory.CreateDirectory(output);using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(baseline,"baseline.json")));
        var reviewed = new Dictionary<string,string>
        {
            ["battle-krillin-0"]="21063ADBA2F174C20ACE11EDFD09580FE3BBBB624C88FFD2E371DEED9BACC622",
            ["battle-krillin-4"]="3E3584BC8CB495DBD7B4ADFE414F30C74FC1A2334EDE4BEE35B00EA6C4AC07EA",
            ["battle-first-0"]="242E9B14D1F436738A06910E7CFAD29FF89C9BC2A8AA58329C592DA0A1668ED3"
        };
        var checks=0;var pictures=0;var changed=0;var futures=0;var uses=0;var refusals=0;var rows=new List<object>();
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        void Check(bool value,string why){checks++;if(!value)throw new Exception(why);}
        var window=content.Data.FieldMenuArtwork!.Windows[0x14];var left=window.Destination%64/2*8;var top=window.Destination/64*8-1;
        foreach(var test in doc.RootElement.EnumerateArray())
        {
            var label=test.GetProperty("Label").GetString()!;var context=test.GetProperty("Context").GetString()!;var kind=test.GetProperty("Kind").GetString()!;
            var g=PcSession.Restore(content,File.ReadAllText(Path.Combine(baseline,label+"-entry.pcsave.json")));var count=g.State.Party.Count;
            PcBattleItemMenuController? menu=null;PcFieldMenuController? field=null;
            if(context is not("field" or "dende"))
            {
                menu=new(g);menu.Update(new(Confirm:true));menu.Update(new(Confirm:true));
                if(context=="wish"){menu.Update(new(Down:true));menu.Update(new(Confirm:true));}
            }
            else if(context=="field")
            {
                field=new(g);var at=g.FieldCommands.ToList().IndexOf(PcFieldCommand.Items);for(var i=0;i<at;i++)field.Update(new(Down:true));field.Update(new(Confirm:true));field.Update(new(Confirm:true));field.Update(new(Confirm:true));
            }
            var targets=context=="dende"?g.DendeRecoveryTargets(6).ToArray():menu?.View.Targets??field!.View.Targets;
            var expected=Enumerable.Range(0,count).Where(i=>!(kind is "krillin" or "absent" or "unavailable" or "multiple"&&i==2)&&!(kind=="first"&&i==0)&&!(kind=="multiple"&&i==3)&&!(context=="wish"&&i==0)).ToArray();
            Check(targets.SequenceEqual(expected),"Wrong physical target order: "+label);
            foreach(var shot in test.GetProperty("Shots").EnumerateArray())
            {
                var name=shot.GetProperty("Label").GetString()!;var row=shot.GetProperty("Row").GetInt32();var target=shot.GetProperty("Target").GetInt32();
                Check((menu?.View.Target??(field is null?targets[row]:field.View.Targets[field.View.Cursor]))==target,"Cursor chooses wrong retained actor: "+name);
                var saved=g.Save();Check(Hash(Encoding.UTF8.GetBytes(saved))==shot.GetProperty("StateHash").GetString(),"Menu state changed: "+name);
                var background=context=="field"?PcFieldRenderer.Render(g,height:239):PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
                byte[] Draw(PcSession session,bool compact=false)
                {
                    var index=compact?row:target;
                    if(context=="dende")return PcFieldMenuRenderer.ComposeDendeRecovery(session,background,compact?Array.IndexOf(targets,6):6,index,true);
                    if(menu is not null)return PcFieldMenuRenderer.ComposeBattleItems(session,background,compact?menu.View with{Target=row,Targets=Enumerable.Range(0,targets.Length).ToArray()}:menu.View);
                    return PcFieldMenuRenderer.Compose(session,background,compact?field!.View with{Targets=Enumerable.Range(0,targets.Length).ToArray()}:field!.View,session.FrameCounter);
                }
                var picture=Draw(g);Check(g.Save()==saved,"Drawing mutated retained party: "+name);
                var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&picture.SequenceEqual(Draw(copy)),"Saved menu picture differs: "+name);futures++;
                // Independent packed physical-roster oracle, matching AA18's
                // row schedule. Only this disposable display clone is compacted.
                var packed=PcSession.Restore(content,saved);packed.State.Party=targets.Select(i=>packed.State.Party[i]).ToList();
                var oracle=Draw(packed,true);
                // Compacting the entire field clone also changes its command
                // underlay. The oracle owns only the changed roster rectangle;
                // every pixel outside it must retain the actual old picture.
                Check(Enumerable.Range(top,(count*2+2)*8).All(y=>picture.AsSpan((y*256+left)*4,window.Width*8*4).SequenceEqual(oracle.AsSpan((y*256+left)*4,window.Width*8*4))),"Displayed roster disagrees with packed physical rows: "+name);
                if(reviewed.TryGetValue(name,out var golden))Check(Hash(picture)==golden,"Reviewed target picture differs: "+name);
                var old=File.ReadAllBytes(Path.Combine(baseline,name+".rgba"));
                for(var y=0;y<239;y++)for(var x=0;x<256;x++)
                {
                    if(x>=left&&x<left+window.Width*8&&y>=top&&y<top+(count*2+2)*8)continue;
                    if(!picture.AsSpan((y*256+x)*4,4).SequenceEqual(old.AsSpan((y*256+x)*4,4)))throw new Exception("Pixels outside target list changed: "+name);
                }
                checks++;
                if(!picture.SequenceEqual(old))changed++;
                File.WriteAllBytes(Path.Combine(output,name+".rgba"),picture);File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);
                rows.Add(new{Label=name,Context=context,Target=target,Targets=targets,Sha256=Hash(picture),BattleView=menu?.View,FieldView=field?.View});pictures++;
                if(menu is not null)menu.Update(new(Down:true));else field?.Update(new(Down:true));
            }
            if(menu is not null)Check(menu.View.Target==targets[0],"Down did not wrap to first visible fighter");
            var cancelled=g.Save();menu?.Update(new(Cancel:true));field?.Update(new(Cancel:true));Check(g.Save()==cancelled,"Cancelling changed party, stock or RNG");
            if(context=="battle")
            {
                var selected=PcSession.Restore(content,File.ReadAllText(Path.Combine(baseline,label+"-entry.pcsave.json")));var chooser=new PcBattleItemMenuController(selected);chooser.Update(new(Confirm:true));chooser.Update(new(Confirm:true));
                for(var i=1;i<targets.Length;i++)chooser.Update(new(Down:true));var last=targets[^1];var before=selected.State.Party.Select(p=>p.Hp).ToArray();
                var picked=PcFieldMenuRenderer.ComposeBattleItems(selected,PcBattleUiRenderer.Render(selected,new(PcBattleUiMode.Commands,0,0,0,0,0,[])),chooser.View);
                chooser.Update(new(Confirm:true));
                Check(selected.State.BattleRecovery?.Target==last,"Confirmed compact row healed a different physical actor");uses++;
                File.WriteAllText(Path.Combine(output,"confirmed-"+label+".pcsave.json"),selected.Save());
                var healing=PcFieldMenuRenderer.RenderBattleRecovery(selected,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
                var cx=window.Cursor%64/2*8;var cy=(window.Cursor+(targets.Length-1)*0x80)/64*8-1;
                Check(Enumerable.Range(top,targets.Length*16+16).All(y=>Enumerable.Range(left,window.Width*8).All(x=>x>=cx&&x<cx+8&&y>=cy&&y<cy+8||healing.AsSpan((y*256+x)*4,4).SequenceEqual(picked.AsSpan((y*256+x)*4,4)))),"A removed fighter reappeared during item recovery");
                File.WriteAllBytes(Path.Combine(output,"recovery-"+label+".rgba"),healing);
                var future=PcSession.Restore(content,selected.Save());selected.TickBattleRecovery();future.TickBattleRecovery();Check(selected.Save()==future.Save(),"Saved confirmed item future differs");futures++;
                Check(selected.State.Party.Where((p,i)=>i!=last).Select(p=>p.Hp).SequenceEqual(before.Where((_,i)=>i!=last)),"Item altered another fighter");
                foreach(var hidden in Enumerable.Range(0,count).Except(targets))
                {
                    var blocked=PcSession.Restore(content,File.ReadAllText(Path.Combine(baseline,label+"-entry.pcsave.json")));var state=blocked.Save();
                    try{blocked.UseBattleItem(0,hidden);throw new Exception("Hidden actor accepted an item");}catch(ArgumentException){}
                    Check(blocked.Save()==state,"Rejected target spent inventory or changed resources");refusals++;
                }
            }
        }
        Check(changed>0,"Removed rows were not repaired");
        var report=new{Passed=true,Checks=checks,FullPictures=pictures,ReviewedPictures=reviewed.Count,ChangedRosterPictures=changed,CanonicalSavedPictures=futures-uses,ConfirmedUses=uses,SavedFutureTicks=uses,RefusedHiddenTargets=refusals,Cases=doc.RootElement.GetArrayLength(),Rows=rows,AssistedFixtures=true,ActualPlayerFilesTouched=false,NoGameWindow=true,NoAudioDevice=true,WholeHardwareFilmClaimed=false};
        File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return new{report.Passed,report.Checks,report.FullPictures,report.ChangedRosterPictures,report.CanonicalSavedPictures,report.ConfirmedUses,report.SavedFutureTicks,report.RefusedHiddenTargets,report.Cases};
    }
}
