namespace DbzLotss.RemakeRuntime;
public static partial class PcFieldMenuRenderer
{
    public static bool PiccoloCardAvailable(PcSession game)=>Available(game)&&
        game.Data.FieldMenuArtwork!.Windows.ContainsKey(0x16)&&game.Data.FieldMenuArtwork.BattleItems?.Items.ContainsKey(29)==true;
    // 01:ED3E/EDB8/EDC6 retains the planning parent, window28, item
    // window16, and the selected enemy's card at00F2 throughout both48 waits.
    public static byte[] ComposePiccoloCard(PcSession game,byte[] frame,int slot,int target)
    {
        if(!PiccoloCardAvailable(game)||game.State.Battle is not{} battle||
            (uint)slot>=game.State.Inventory.Count||game.State.Inventory[slot].Id!=29||
            (uint)target>=battle.Enemies.Count)
            throw new InvalidOperationException("No original Piccolo-card target is available.");
        var art=game.Data.FieldMenuArtwork!;var text=game.Data.BattleUi!;
        var output=frame.ToArray();var words=new ushort[1024];
        var panel=art.BattleItems!.Items[29];
        DrawWindow(words,art.Windows[0x16]);
        for(var y=0;y<6;y++)for(var x=0;x<4;x++)
            words[0x5C8/2+y*32+x]=panel.Preview[0x128/2+y*32+x];
        DrawWindow(words,text.Windows[0x28]);Put(words,0x4B0,text.Labels[0x19]);
        foreach(var index in Enumerable.Range(0,battle.Enemies.Count).Where(i=>battle.Enemies[i].Hp>0&&!battle.Enemies[i].Unavailable&&battle.Enemies[i].BattlePresent))
        {
            var e=battle.Enemies[index];var destination=text.EnemyRows[e.FormationSlot];
            Put(words,destination,text.ActorLabels[e.Id]);
            var gauge=PcBattleUiNumbers.GaugeTiles(e.Hp,e.MaxHp);
            for(var i=0;i<gauge.Length;i++)words[(destination+16)/2+i]=gauge[i];
            if(index==target)words[(destination-2)/2]=CursorWord(game.FrameCounter);
        }
        var enemy=battle.Enemies[target];
        Resource(0x0827,0xF2);Resource(0x080F+enemy.Attack,0xF2);
        Resource(enemy.Style==7?0xFF43:0xFF20+enemy.Style,0x174);
        Resource(0x0817+enemy.Defense,0x1F6);
        var priority=new byte[256*239];
        PcBattleUiRenderer.Rasterize(text,words,output,pixelPriorities:priority);
        DrawBattleItemPortrait(panel.Portrait,output,priority,48,199);return output;
        void Resource(int key,int destination)
        {
            var r=text.Resources[key];
            for(var y=0;y<r.Rows;y++)for(var x=0;x<r.Columns;x++)words[destination/2+y*32+x]=r.Words[y*r.Columns+x];
        }
    }
}
