using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyTrainingWindow(PcContent content,string fixture,string output)
    {
        Directory.CreateDirectory(output);var g=PcSession.Restore(content,File.ReadAllText(fixture));
        var repaired=g.State.Battle!.Presentation?.TrainingCaption?.Steps==0;
        if(g.State.Battle.EventCursor==g.State.Battle.Events.Count)
        {
            var planning=g.Save();var found=false;
            for(var seed=0;seed<128&&!found;seed++)
            {
                g=PcSession.Restore(content,planning);g.State.TestAssisted=true;g.State.AttackRandom=(byte)seed;
                g.ChooseKingKaiCommand(0);g.CommitKingKaiCard(0);
                var b=g.State.Battle!;
                found=b.SkillVisuals!.Any(v=>v.Value.TrainingRank is{} rank && PcSession.TrainingResultScript(b.Events[v.Key],rank)==0xAC);
            }
            if(!found)throw new InvalidDataException("Public training orders did not produce Keep trying coverage.");
            File.WriteAllText(Path.Combine(output,"keep-trying-resolved.json"),g.Save());
        }
        if(PcSession.Restore(content,g.Save()).Save()!=g.Save())throw new InvalidDataException("Repaired caption restart was not canonical.");
        var ticks=0;var captions=0;var saves=0;var stages=new HashSet<string>();
        var view=new PcBattleUiSelection(PcBattleUiMode.Playback,0,0,0,0,0,[]);
        while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)
        {
            if(++ticks>8000)throw new InvalidDataException("Training transition did not release.");
            if(!g.BattlePresentationActive)g.BeginBattlePresentation();
            var p=g.State.Battle.Presentation!;
            if(p.TrainingCaption is{} c)
            {
                if(c.Memory[0xD66]!=0x1D)throw new InvalidDataException("Training caption is still using a menu window.");
                captions++;var before=g.Save();var actual=PcBattleUiRenderer.Render(g,view);
                var tiles=new ushort[1024];for(var i=0;i<tiles.Length;i++)tiles[i]=(ushort)(c.Memory[0x3000+i*2]|c.Memory[0x3001+i*2]<<8);
                var expected=new byte[actual.Length];PcBattleUiRenderer.Rasterize(content.Data.BattleUi!,tiles,expected,8,0,166,mode0:true);
                for(var y=167;y<239;y++)for(var x=48;x<208;x++)
                {
                    var at=(y*256+x)*4;
                    if(expected[at+3]!=0&&!actual.AsSpan(at,4).SequenceEqual(expected.AsSpan(at,4)))throw new InvalidDataException("Training box differs from its live source window tilemap.");
                }
                if(before!=g.Save())throw new InvalidDataException("Training window drawing mutated the save.");
                var key=c.Script+"-"+c.Memory[0xD66]+"-"+c.Memory[0x71B];
                if(stages.Add(key))
                {
                    File.WriteAllText(Path.Combine(output,key+".json"),before);File.WriteAllBytes(Path.Combine(output,key+".rgba"),actual);
                    var copy=PcSession.Restore(content,before);
                    if(!actual.SequenceEqual(PcBattleUiRenderer.Render(copy,view)))throw new InvalidDataException("Saved window transition changed pixels.");saves++;
                }
                if(g.NativeSelectionGate is not null)g.ConfirmNativeSelection();
            }
            if(g.State.Phase==PcPhase.Battle)g.TickBattleClock();g.TickBattlePresentation();
        }
        if(captions==0||saves<2)throw new InvalidDataException("Training message transition was not exercised.");
        return new{Passed=true,Ticks=ticks,CaptionFrames=captions,SavedStages=saves,LegacyCaptionReopened=repaired,Stages=stages};
    }
}
