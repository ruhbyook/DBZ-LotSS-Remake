using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcGohanApeHudChecks
{
    internal static object Run(PcContent content,string root,string output)
    {
        var cases=new List<object>();var futures=0;var pictures=0;
        static void Check(bool value,string message){if(!value)throw new InvalidDataException(message);}
        static int Pink(byte[] rgba)
        {
            var count=0;
            for(var i=167*256*4;i<rgba.Length;i+=4)
                if(rgba[i]-rgba[i+1]>50&&rgba[i+2]-rgba[i+1]>50)count++;
            return count;
        }
        byte[] Picture(PcSession g)
        {
            var saved=g.Save();var picture=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));
            Check(g.Save()==saved,"Giant panel drawing mutated a saved game.");pictures++;return picture;
        }
        void Tick(PcSession g,bool restore)
        {
            if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();
            if(restore)
            {
                var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Noncanonical giant panel save.");
                g.TickBattlePresentation();copy.TickBattlePresentation();Check(g.Save()==copy.Save(),"Giant panel saved future changed.");futures++;
            }
            else g.TickBattlePresentation();
        }
        foreach(var variant in new[]{1,2})
        {
            var g=PcSession.Restore(content,File.ReadAllText(Path.Combine(root,$"connected-{variant}/bad-hud.pcsave.json")));
            var picture=Picture(g);var before=File.ReadAllBytes(Path.Combine(root,$"connected-{variant}/bad-hud.rgba"));
            Check(before.AsSpan(0,167*256*4).SequenceEqual(picture.AsSpan(0,167*256*4)),"Panel repair changed the attack arena.");
            Check(Pink(before)>2000&&Pink(picture)<100,"Saved giant attack retained the pink damaged panel.");
            File.WriteAllBytes(output+$".restored-{variant}.rgba",picture);
            var ev=g.State.Battle!.EventCursor;var ticks=0;
            while(g.State.Battle.EventCursor==ev&&ticks++<1500)
            {
                if(!g.BattlePresentationActive)g.BeginBattlePresentation();
                Tick(g,ticks==1||ticks%60==0);
            }
            Check(ticks<1500,"Repaired giant attack did not release.");cases.Add(new{RestoredAttack=variant,Ticks=ticks});
        }
        foreach(byte style in new byte[]{2,5})
        {
            var g=PcSession.Restore(content,File.ReadAllText(Path.Combine(root,"after-moon.pcsave.json")));
            g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,style)).ToList();g.CommitAutomaticRound();
            var b=g.State.Battle!;Check(b.Events[0] is{Actor:0,EnemyActor:false}&&b.Events[0].Action==(style==2?0:2),"Expected real physical/Ki giant order.");
            var ticks=0;var inspected=0;
            while(b.EventCursor<b.Events.Count&&ticks++<5000)
            {
                if(!g.BattlePresentationActive)g.BeginBattlePresentation();
                if(b.EventCursor==0&&ticks%5==0){Check(Pink(Picture(g))<100,"Post-Moon action damaged its battle panel.");inspected++;}
                Tick(g,ticks==1||ticks%120==0);
            }
            Check(ticks<5000&&g.State.Party[0].Id==16&&inspected>10,"Post-Moon public round did not complete.");
            Check(b.NativeGraphicsResidency is{} n&&(n.Memory[0x3008]|n.Memory[0x3009]<<8)==0x2832,"Giant round lost its fixed panel.");
            cases.Add(new{PublicCardStyle=style,Ticks=ticks,InspectedPictures=inspected});
        }
        var report=new{Passed=true,Cases=cases,SavedFutures=futures,Pictures=pictures,AssistedFixtures=true,EntireOriginalMovieParityAsserted=false};
        File.WriteAllText(output,JsonSerializer.Serialize(report));return report;
    }
}
