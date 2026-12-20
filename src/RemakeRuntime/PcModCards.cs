namespace DbzLotss.RemakeRuntime;

// IDs are permanent save keys. A 32x32 RGBA portrait travels with the definition.
public sealed record PcModCard(int Id,string Name,int Price,int Hp,int Ki,int Artwork,byte[]? Pixels=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? UseFlag {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Percent {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Key => Hp+Ki==0 && UseFlag==null;
    public static bool Custom(int id) => id is >=128 and <=191;
    public static PcGameData Catalog(PcGameData source,PcModCard[]? cards)
    {
        if (cards is not {Length:>0}) return source;
        var copy=source.SnapshotForMods();
        Install(copy,cards);
        return copy;
    }

    internal static void Install(PcGameData data,PcModCard[] cards)
    {
        if (cards.Length==0) return;
        var ui=data.BattleUi=data.BattleUi!.WithHeroLabels();
        ui.ItemLabels=new(ui.ItemLabels);
        var field=data.FieldMenuArtwork=data.FieldMenuArtwork!.CopyItemPanels();
        var panels=field.BattleItems!.Items;
        data.Items=[..data.Items];
        data.ProjectCards=[];
        foreach (var card in cards)
        {
            if (card==null || !Custom(card.Id) || data.Items.Any(i=>i.Id==card.Id) ||
                string.IsNullOrWhiteSpace(card.Name) || card.Name.Length>7 || card.Name.Any(c=>!ui.Glyphs.ContainsKey(c.ToString())) ||
                card.Price is <0 or >999 || card.Hp is <0 or >999 || card.Ki is <0 or >999 ||
                card.UseFlag!=null && !PcModFiles.ValidId(card.UseFlag) || card.Percent && (card.Hp>100 || card.Ki>100) || !PcModDropRule.CanDrop(card.Artwork) || Custom(card.Artwork) ||
                !panels.TryGetValue(card.Artwork,out var art) || card.Pixels is {Length:not 4096})
                throw new InvalidDataException("Choose a unique card ID (128-191), 1-7 game letters, a portrait and valid healing values or story flag.");
            data.ProjectCards.Add(card.Id,card);
            data.Items.Add(new(card.Id,card.Name,0xC8,card.Price,false));
            ui.ItemLabels[card.Id]=card.Name.Select(c=>(byte)ui.Glyphs[c.ToString()]).ToArray();
            var portrait=card.Pixels==null ? art.Portrait :
                new PcBattleUiSprite(32,32,-16,-16,card.Pixels){ Priority=Enumerable.Repeat((byte)12,1024).ToArray() };
            var model=panels[2];
            var preview=model.Preview.ToArray();
            PcFieldMenuRenderer.DrawShopPrice(preview,card.Price,0x228/2);
            var description=model.Description.ToArray();
            var chars=Enumerable.Range(0,description.Length).Where(i=>(description[i]&0xFC00)==0x2400).ToArray();
            foreach (int i in chars) description[i]=0x2401;
            if (chars.Length!=0)
            {
                string unit=card.Percent ? (ui.Glyphs.ContainsKey("%") ? "%" : "pc") : "";
                string line=card.Key ? "Quest item" : card.Hp+card.Ki==0 ? "Story item" :
                    (card.Hp>0 ? $"HP {card.Hp}{unit} " : "")+(card.Ki>0 ? $"KI {card.Ki}{unit}" : "");
                PcFieldMenuRenderer.Put(description,(chars[0]+32)*2,line.Trim().Select(c=>c==' ' ? (byte)1 : (byte)ui.Glyphs[c.ToString()]).ToArray());
            }
            panels[card.Id]=new(preview,description,portrait);
        }
    }

    internal (int Hp,int Ki) Restore(int hp,int ki,int maxHp,int maxKi) =>
        (Math.Min(maxHp,hp+(Percent ? (maxHp*Hp+99)/100 : Hp)),Math.Min(maxKi,ki+(Percent ? (maxKi*Ki+99)/100 : Ki)));
}

public sealed partial class PcFieldMenuArtwork
{
    internal PcFieldMenuArtwork CopyItemPanels()
    {
        var copy=(PcFieldMenuArtwork)MemberwiseClone();
        copy.BattleItems=BattleItems! with { Items=new(BattleItems.Items) };
        return copy;
    }
}

public sealed partial class PcSession
{
    private bool CuresStatus(int item)=>State.Ailments?.Any(a=>Condition(a.Id)?.Cure==item)==true;
    private bool CanSetCardFlag(int item)=>Data.ProjectCards.TryGetValue(item,out var card) &&
        card.UseFlag is {} flag && !HasModFlag(flag);
    private void ApplyCardFlag(int item)
    {
        State.Ailments?.RemoveAll(a=>Condition(a.Id)?.Cure==item);
        if(State.Battle is {} battle && CurrentModStep?.Boss?.Phases.Any(p=>p.When?.Kind=="Item used" && p.When.Value==item)==true)
            battle.ItemTrigger=item;
        if(Data.ProjectCards.TryGetValue(item,out var card) && card.UseFlag is {} flag)
        {
            State.StoryFlags.Add("mod-flag:"+flag);
            EnsureSagaLanding();
        }
    }

    private PcGameData? cardPreview;
    public static PcSession ShopPreview(PcContent content,PcGameData catalog)
    {
        var game=New(content,skipOpening:true);
        game.cardPreview=catalog;
        return game;
    }
}
