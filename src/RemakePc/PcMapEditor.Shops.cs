using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private const int MerchantTool = 10;
    private PcModShopRow[]? pendingStock;
    private Button editStock = null!;
    private bool NativeShop => Door is int door && PcShopCatalog.Stock(door).Count>0 &&
        SelectedNpc is {} npc && Definition(npc).Rules.Any(r => r.Kind == "message" && r.Value==27);

    internal bool CancelMerchant()
    {
        if (mode.SelectedIndex is not (MerchantTool or TrainerTool)) return false;
        mode.SelectedIndex=0;
        return true;
    }

    private void OpenShops(bool create=false)
    {
        string? merchant = CurrentEvent?.Shop == null ? null : EventId;
        using var dialog = new PcShopDialog(content,story,Door,merchant,create);
        if (dialog.ShowDialog(this)!=DialogResult.OK) return;
        ApplyShop(dialog);
    }

    private void ApplyShop(PcShopDialog dialog)
    {
        var target = dialog.Current;
        if (target.New)
        {
            pendingStock=dialog.Result;
            mode.SelectedIndex=MerchantTool;
            Hint();
            return;
        }
        if (target.Door is int door)
        {
            var shops = new Dictionary<int,PcModShopRow[]>(story.Shops ?? []);
            if (dialog.Reset || dialog.Result.SequenceEqual(PcModShopRow.Original(content.CampaignData,door))) shops.Remove(door);
            else shops[door]=dialog.Result;
            Commit(story with { Shops=shops.Count==0 ? null : shops });
            Status.Text=$"Door {door} updated. Ctrl+S saves the project.";
            return;
        }
        var original=story.Field.Single(e => e.Id==target.Event);
        ReplaceEvent(original with { Shop=dialog.Result });
        Navigate("@"+original.Id);
    }

    private void PlaceMerchant(int x,int y)
    {
        if (pendingStock==null) OpenShops(true);
        if (pendingStock==null) return;
        var data=content.CampaignData;
        var image=data.Rooms.Single(r => r.Door==7).Npcs.First(n => n.Image!=null).Image!;
        string id=Enumerable.Range(1,PcModStoryBook.FieldLimit+1024).Select(i => "shop-"+i).First(key => story.Field.All(e => e.Id!=key)
            && story.Campaign.All(h => h.Id!=key));
        var merchant=new PcModFieldEvent(id,Field?.Id ?? data.InitialSpawn.Map,x,y,image,[])
        {
            Location=Field==null ? Area.Id : null, Door=Door, Repeat=true, Shop=pendingStock
        };
        var next=story with { Field=[..story.Field,merchant] };
        library.SaveStory(root,file,next,validateOnly:true);
        Commit(next);
        mode.SelectedIndex=0; EventId=id; ShowSteps(); CenterOn(x,y);
        Status.Text="Merchant placed. Use Edit event to change the sprite or Edit stock to change prices.";
    }
}
