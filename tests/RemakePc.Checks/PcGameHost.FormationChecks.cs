using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyEnemyFormations(PcContent content,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh formation evidence.");
        Directory.CreateDirectory(output);
        var checks=0;var pictures=0;var futures=0;var visible=0;var targetRows=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var selection=new PcBattleUiSelection(PcBattleUiMode.Commands,0,0,0,0,0,[]);
        PcSession Open(int encounter,bool air)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            if(air)g.ToggleFlight();g.BeginBattle(encounter);return g;
        }
        byte[] Picture(PcSession g,string name)
        {
            var save=g.Save();var frame=PcBattleUiRenderer.Render(g,selection);var copy=PcSession.Restore(content,save);
            Check(g.Save()==save&&copy.Save()==save&&frame.SequenceEqual(PcBattleUiRenderer.Render(copy,selection)),"Formation drawing and restoring preserve gameplay and the picture.");
            File.WriteAllBytes(Path.Combine(output,name+".rgba"),frame);pictures++;futures++;return frame;
        }
        foreach(var air in new[]{false,true})
        foreach(var count in Enumerable.Range(1,5))
        {
            var encounter=count==4?8:content.Data.Encounters.First(e=>e.Slots.Count(id=>id.HasValue)==count).Id;
            var g=Open(encounter,air);var art=content.Data.BattleUi!;
            Check(g.State.Battle!.Enemies.Count==count,"The public encounter retains all physical enemies.");
            Picture(g,$"formation-{count}-"+(air?"air":"ground"));
            foreach(var enemy in g.State.Battle.Enemies)
            {
                var life=g.State.Battle.Enemies.Select(e=>e.Hp).ToArray();foreach(var other in g.State.Battle.Enemies)if(!ReferenceEquals(other,enemy))other.Hp=0;
                var frame=PcBattleUiRenderer.Render(g,selection);
                var sprite=art.PlanningActors[enemy.Id];var position=PcPlanningFormation.BodyPosition(art,enemy.Id,enemy.FormationSlot);
                Check(position is not null,"Every ordinary occupied formation slot has its original body layout.");
                var matches=0;var expected=0;
                for(var y=0;y<sprite.Height;y++)for(var x=0;x<sprite.Width;x++)
                {
                    var at=(y*sprite.Width+x)*4;var px=position!.Value.X+x;var py=position.Value.Y+y;
                    if(sprite.Pixels[at+3]==0||sprite.Pixels[at]+sprite.Pixels[at+1]+sprite.Pixels[at+2]==0||px<0||px>=256||py<80||py>=175)continue;
                    expected++;if(frame.AsSpan((py*256+px)*4,4).SequenceEqual(sprite.Pixels.AsSpan(at,4)))matches++;
                }
                Check(expected>20&&matches==expected,"Each enemy body, including both rear slots, is visible with its original colored pixels.");visible++;
                for(var i=0;i<life.Length;i++)g.State.Battle.Enemies[i].Hp=life[i];
            }
            using(var chooser=new PcGameHost(content,""))
            {
                chooser.title=false;chooser.session=g;chooser.ResetOrders();
                var favorite=g.State.Party[0].ToRecord(content.Data).FavoriteCardStyle;
                g.State.Hand[0]=new(2,8,(byte)Enumerable.Range(0,5).First(style=>style!=favorite));
                for(var step=0;step<4;step++)chooser.UpdateOriginalBattlePlanning(new(Confirm:true));
                var topToBottom=new[]{3,1,0,2,4}.Where(slot=>g.State.Battle!.Enemies.Any(enemy=>enemy.FormationSlot==slot))
                    .Select(slot=>g.State.Battle!.Enemies.FindIndex(enemy=>enemy.FormationSlot==slot)).ToArray();
                Check(chooser.originalBattleMode==PcBattleUiMode.Targets&&chooser.selectedTarget==topToBottom[0],"Every formation opens on its first displayed enemy, on ground and in flight.");
                var visited=new List<int>();
                for(var step=0;step<count;step++){visited.Add(chooser.selectedTarget);chooser.UpdateOriginalBattlePlanning(new(Direction:1));}
                Check(visited.SequenceEqual(topToBottom)&&chooser.selectedTarget==topToBottom[0],"Down visits visible enemy rows in order and wraps to the top.");
                chooser.UpdateOriginalBattlePlanning(new(Direction:-1));
                Check(chooser.selectedTarget==topToBottom[^1],"Up from the first row wraps to the last displayed enemy.");targetRows+=count;
            }
            if(count==4)
            {
                Check(g.State.Battle.Enemies.Select(e=>e.FormationSlot).SequenceEqual(new[]{1,2,3,4}),"The reported first mini-boss is the real four-Saibai encounter8.");
                Check(PcPlanningFormation.BodyPosition(art,4,3)==(32,103)&&PcPlanningFormation.BodyPosition(art,4,4)==(184,103),"Rear Saibai use the original BG3 tile origins.");
                var enemy=g.State.Battle.Enemies.Single(e=>e.FormationSlot==3);enemy.Hp=0;
                var dead=Picture(g,"four-one-defeated-"+(air?"air":"ground"));
                enemy.Hp=1;var alive=PcBattleUiRenderer.Render(g,selection);
                Check(!dead.SequenceEqual(alive),"Defeating a rear enemy hides its body and ground shadow.");
            }
        }
        // The four-enemy chooser reaches all actual targets. A round aimed
        // at the rear slots keeps its canonical saved gameplay future.
        using var host=new PcGameHost(content,"");host.title=false;host.session=Open(8,false);
        // This fixture checks individual rear targets; favorite/Z cards now
        // correctly bypass that cursor and queue a whole-formation attack.
        for(var player=0;player<2;player++)
        {
            var favorite=host.session.State.Party[player].ToRecord(content.Data).FavoriteCardStyle;
            var style=Enumerable.Range(0,5).First(value=>value!=favorite);
            host.session.State.Hand[player]=new(2,8,(byte)style);
        }
        host.ResetOrders();
        Check(host.UpdateOriginalBattlePlanning(new(Confirm:true)),"Four-enemy battle owns the public command handler.");
        Check(host.UpdateOriginalBattlePlanning(new(Confirm:true)),"Pick opens the real fighter chooser in the four-enemy battle.");
        for(var step=0;host.originalBattleMode!=PcBattleUiMode.Targets&&step<8;step++)host.UpdateOriginalBattlePlanning(new(Confirm:true));
        Check(host.originalBattleMode==PcBattleUiMode.Targets,"The actual four-enemy menu reaches the target selector.");
        Check(host.selectedTarget==2,"The actual four-Saibai chooser starts on the top row, enemy2 in physical slot3.");
        File.WriteAllBytes(Path.Combine(output,"four-saibai-first-target.rgba"),PcBattleUiRenderer.Render(host.session,host.OriginalBattleSelection()));pictures++;
        var targets=new HashSet<int>();
        for(var step=0;step<4;step++){targets.Add(host.selectedTarget);host.UpdateOriginalBattlePlanning(new(Direction:1));}
        Check(targets.SetEquals(Enumerable.Range(0,4)),"Both visible rear enemies are selectable through the actual target controls.");
        host.UpdateOriginalBattlePlanning(new(Direction:1));
        host.UpdateOriginalBattlePlanning(new(Cancel:true));host.UpdateOriginalBattlePlanning(new(Confirm:true));
        Check(host.selectedTarget==2,"Reopening attack selection resets to the first displayed enemy.");
        var topHp=host.session.State.Battle!.Enemies[2].Hp;host.session.State.Battle.Enemies[2].Hp=0;
        host.UpdateOriginalBattlePlanning(new(Cancel:true));host.UpdateOriginalBattlePlanning(new(Confirm:true));
        Check(host.selectedTarget==0,"When the first displayed enemy is defeated, selection starts at the next available displayed row.");
        host.session.State.Battle.Enemies[2].Hp=topHp;
        File.WriteAllText(Path.Combine(output,"four-saibai.pcsave.json"),host.session.Save());
        var saved=host.session.Save();var copy=PcSession.Restore(content,saved);
        PcOrder[] round=[new(0,0,0,3),new(1,1,0,2)];
        host.session.CommitRound(round);copy.CommitRound(round);
        Check(host.session.Save()==copy.Save()&&PcSession.Restore(content,copy.Save()).Save()==copy.Save(),"A public round targeting both rear enemies has the same canonical restored future.");futures++;

        return new{Passed=true,Checks=checks,Pictures=pictures,SavedFutures=futures,VisibleBodies=visible,FormationSizes=5,TargetRows=targetRows,GroundAndAir=true,ReportedEncounter=8,NoWindow=true,NoAudioDevice=true,AssistedFixtures=true};
    }
}
