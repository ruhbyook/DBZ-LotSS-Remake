using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private int? PiccoloCardPreviewTarget()
    {
        if(session.State.CardUtility is{Item:29,EnemyTarget:{} target})return target.Index;
        if(originalBattleItems is{Active:true} menu && menu.View is{Page:PcBattleItemMenuPage.Target} view &&
            (uint)view.Item<session.State.Inventory.Count&&session.State.Inventory[view.Item].Id==29)return view.Target;
        return null;
    }
    private byte[]? RenderOriginalPiccoloCard()=>session.State.CardUtility is{Item:29} n&&PcFieldMenuRenderer.PiccoloCardAvailable(session)
        ?PcFieldMenuRenderer.ComposePiccoloCard(session,PcBattleUiRenderer.Render(session,OriginalBattleSelection()),n.Slot,n.EnemyTarget!.Index):null;
}
