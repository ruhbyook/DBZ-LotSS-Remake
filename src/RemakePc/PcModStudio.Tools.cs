using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;
namespace DbzLotss.RemakePc;

internal sealed partial class PcModStudio
{
    private void AllTools()=>ShowTools(null);
    internal void ShowTools(Action<Form>? capture)
    {
        if(selected==null || package==null)return;
        var tools=new List<(string Title,string Help,Action Open)>();
        void Page(string name,string help,string tab)
        {
            if(tabs[tab].Enabled)tools.Add((name,help,()=>OpenPage(tab)));
        }
        void Map(string name,string help,Action<PcMapEditor> run)
        {
            if(package.Manifest.Story!=null)tools.Add((name,help,()=>MapTool(run)));
        }
        Page("Maps","Paint terrain, move buildings and connect exits. Select an event to preview its dialogue.","Maps");
        Map("Chapters and events","See story order and navigate to an event step.",m=>m.StoryOverview());
        Map("World states","Switch between different versions of the same location with story flags.",m=>m.WorldsTool());
        Page("Characters and enemies","Edit stats, portraits and AI. Use Duplicate to create a fighter.","Characters");
        if(tabs["Characters"].Enabled)tools.Add(("Sprite frames","Import 64 x 64 PNG frames. Drag files onto the preview to assemble a sheet.",()=>{
            OpenPage("Characters");if(page is PcCharacterEditor c)c.Frames();
        }));
        Page("Attacks","Select a key. Drag the fighter or either end of a shot in the preview. Press Play to watch the move.","Attacks");
        Map("Transformations","Edit the form, stat boosts and conditions on a story step.",m=>m.EditStoryAction(false));
        Map("Story battles","Pick an event step and set Base battle. Boss battle opens the lineup, triggers, films and rewards.",m=>m.EditStoryAction(true));
        Map("Random encounters","Select a zone to paint enemy groups on the current map.",m=>m.EncounterTools());
        Map("Quests","Define objectives here, then use Rules on a step. F10 opens the journal in game.",m=>m.JournalEditor(false));
        Map("Status effects","Attach an effect to enemy attacks or story steps. Choose duration and a cure.",m=>m.JournalEditor(true));
        Page("Cutscenes","Arrange actors on the timeline. Shot effects includes zoom, tracking and timed sound.","Cutscenes");
        Page("Game text and dialogue","Edit the original campaign text. For new lines use Chapters and events.","Dialogue");
        Page("Campaign stats","Change campaign character stats.","Stats");
        Map("Add a hero","Create a playable character for your story.",m=>m.MakeHero());
        Map("Continue after Namek","Add your first step after the campaign ending.",m=>m.Navigate("@"+PcModStoryBook.Ending));
        Map("Campaign scripts","Change how an original event plays.",m=>m.ChangeScript());
        Map("Items","Define a card and its effects before adding it to a shop or event.",m=>m.ItemCards());
        Map("Shops","Choose prices and stock, or place a merchant on the map.",m=>m.ShopTools());
        Map("Training","Set up a course and its rewards.",m=>m.CourseTools());
        Map("Music and sound","Import an audio file, preview and assign it to the selected location or scene.",m=>m.AudioTools());
        Map("Game rules","Set the opening party, growth, abilities, attacks and enemy tactics.",m=>m.CampaignSettings());
        tools.Add(("Check project and diagnostics","Review unsaved edits, connections and missing dependencies. Double-click a warning to inspect it.",ReviewProject));
        tools.Add(("Keyboard shortcuts","Every Studio shortcut in one list. Press F1 from anywhere in Studio.",()=>ShowShortcuts()));
        Map("Test scenarios","Prepare an isolated start. In the game use F6 and T to explore the event branches.",TestHere);
        using var form=new StudioForm{Text="All tools    /    Ctrl+P",ClientSize=new(694,640),MinimumSize=new(600,415),
            StartPosition=FormStartPosition.CenterParent,Font=Body,BackColor=Ink,ForeColor=TextColor};
        var search=Box(320);search.PlaceholderText="Find a tool or task";
        var list=Choices();StyleList(list);list.Dock=DockStyle.Left;list.Width=286;
        // Show whole rows only; the panel behind the list fills the remainder.
        list.IntegralHeight=true;
        var detail=new Label{Dock=DockStyle.Fill,Padding=new(20),ForeColor=TextColor,Font=Body,BackColor=StudioUi.Panel};
        var title=Heading("");var pane=new Panel{Dock=DockStyle.Fill};pane.Controls.AddRange([detail,title]);
        var open=Tool("Open",()=>{if(list.SelectedIndex>=0)form.DialogResult=DialogResult.OK;},Blue);
        var cancel=Tool("Cancel",()=>form.DialogResult=DialogResult.Cancel);
        var bar=Bar(open,cancel);bar.Dock=DockStyle.Bottom;
        var visible=tools.ToArray();
        void Filter()
        {
            visible=tools.Where(t=>(t.Title+" "+t.Help).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
            list.Items.Clear();list.Items.AddRange(visible.Select(t=>t.Title).ToArray());open.Enabled=visible.Length>0;
            if(open.Enabled)list.SelectedIndex=0;
            else{title.Text="No results";detail.Text="Try a shorter search.";}
        }
        list.SelectedIndexChanged+=(_,_)=>{if(list.SelectedIndex>=0){var t=visible[list.SelectedIndex];title.Text=t.Title;detail.Text=t.Help;}};
        search.TextChanged+=(_,_)=>Filter();
        search.KeyDown+=(_,e)=>{if(e.KeyCode is Keys.Up or Keys.Down && visible.Length>0){
            list.SelectedIndex=Math.Clamp(list.SelectedIndex+(e.KeyCode==Keys.Down?1:-1),0,visible.Length-1);e.SuppressKeyPress=true;}};
        list.DoubleClick+=(_,_)=>open.PerformClick();
        form.Controls.AddRange([pane,list,bar,Bar(search)]);form.CancelButton=cancel;form.AcceptButton=open;
        Filter();form.ActiveControl=search;
        // Tall enough for every tool on a 1080p screen, never taller than the screen.
        form.HandleCreated+=(_,_)=>form.Height=Math.Min(form.Height,Screen.FromControl(this).WorkingArea.Height-StudioUi.S(40));
        if(capture!=null){capture(form);return;}
        if(form.ShowDialog(this)==DialogResult.OK)visible[list.SelectedIndex].Open();
    }
}

internal sealed partial class PcMapEditor
{
    internal void FindEvent()=>PickEvent();
    internal void ChangeScript()=>EditScript(null);
    internal void CampaignSettings()=>CampaignTools();
    internal void WorldsTool()=>WorldState();
    internal void EncounterTools()=>mode.SelectedIndex=EncounterTool;
    internal void ShopTools()=>OpenShops();
    internal void AudioTools()=>EditSound();
    internal void CourseTools()=>EditTraining();
    internal void EditStoryAction(bool battle)
    {
        var rows=story.Field.Select(e=>(e.Id,e.Steps)).Concat(story.Campaign.Select(e=>(e.Id,e.Steps)))
            .Concat((story.Residents??[]).Where(n=>n.Custom).Select(n=>(Id:"#"+n.Key,n.Steps)))
            .Append((Id:PcModStoryBook.Ending,Steps:story.AfterNamek))
            .SelectMany(e=>e.Steps.Select((s,i)=>(e.Id,Step:i,Action:s)))
            .Select(x=>(x.Id,x.Step,Set:battle?x.Action.Encounter!=null || x.Action.Opponent!=null:x.Action.Transform!=null,
                Text:battle ? BattleName(x.Action) ?? x.Action.Pages.FirstOrDefault()?.Replace('\n',' ') : x.Action.Pages.FirstOrDefault()?.Replace('\n',' ')))
            .OrderByDescending(x=>x.Set).ToArray();
        if(rows.Length==0)throw new InvalidDataException("Add an event with a step first.");
        var pick=Pick(260,rows.Select(x=>$"{(x.Set?"* ":"")}{x.Id} / {x.Step+1}   {x.Text}").ToArray());
        using var form=Prompt(battle?"Story battles":"Transformations",("Event step",pick),("Existing *",Note(battle?"Base battle > Boss battle":"Select Form to change the party member.")));
        if(ShowChapter(form)!=DialogResult.OK)return;
        var row=rows[pick.SelectedIndex];Navigate(row.Id.StartsWith('#') ? row.Id : "@"+row.Id);
        if(steps.Items.Count<=row.Step)return;
        steps.SelectedIndex=row.Step;EditStep(false);
    }
}
