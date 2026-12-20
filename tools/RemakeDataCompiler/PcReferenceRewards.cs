using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcReferenceRewards
{
    public static int[] SelectDrops(byte[] rom,int encounter,int latch)=>OriginalBattleDropSelection.Select(new OriginalEffectData(rom),encounter,latch).Where(id=>id!=255).ToArray();
}
