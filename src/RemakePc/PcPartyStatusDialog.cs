using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;

internal sealed class PcPartyStatusDialog : Form
{
    internal bool OrderApplied { get; private set; }
    internal PcPartyStatusDialog(PcSession session)
    {
        Text="Party status";Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(1100,530);MinimumSize=new Size(980,430);StartPosition=FormStartPosition.CenterParent;
        var grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,
            RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,SelectionMode=DataGridViewSelectionMode.FullRowSelect,
            MultiSelect=false,BackgroundColor=Color.FromArgb(20,31,30),BorderStyle=BorderStyle.None,EnableHeadersVisualStyles=false};
        grid.DefaultCellStyle.BackColor=Color.FromArgb(34,49,46);grid.DefaultCellStyle.ForeColor=Color.FromArgb(230,239,235);
        grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(63,102,105);grid.DefaultCellStyle.SelectionForeColor=Color.White;
        grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(13,24,23);grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
        grid.RowTemplate.Height=34;grid.ColumnHeadersHeight=38;
        var headers=new[]{"Character","Level","HP","Ki","BP","XP","Next level at","Defense","State"};
        var weights=new[]{150,55,105,105,100,95,110,70,70};
        for(var i=0;i<headers.Length;i++){var at=grid.Columns.Add("column"+i,headers[i]);grid.Columns[at].FillWeight=weights[i];grid.Columns[at].SortMode=DataGridViewColumnSortMode.NotSortable;}
        foreach(var p in session.PartyStatus)
        {
            var row=grid.Rows.Add(p.Name,p.Level,$"{p.Hp}/{p.MaxHp}",$"{p.Ki}/{p.MaxKi}",p.Bp.ToString("N0"),p.Experience.ToString("N0"),p.NextLevelExperience?.ToString("N0")??"—",p.Defense,p.State);
            grid.Rows[row].Tag=p.Index;
        }
        var ordering=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=48,Padding=new Padding(6),WrapContents=false};
        var up=new Button{Text="Move up",Width=110,Height=34};
        var down=new Button{Text="Move down",Width=110,Height=34};
        var apply=new Button{Text="Apply order",Width=125,Height=34};
        var hint=new Label{Text=session.CanReorderParty?"Changes take effect only with Apply order.":"Order can be changed while walking or choosing battle orders.",AutoSize=true,Padding=new Padding(8)};
        void Move(int offset)
        {
            if(grid.CurrentRow is not{} row)return;
            var target=row.Index+offset;if(target<0||target>=grid.Rows.Count||!session.CanSwapPartyOrderRows((int)row.Tag!,(int)grid.Rows[target].Tag!))return;
            grid.Rows.Remove(row);grid.Rows.Insert(target,row);grid.CurrentCell=row.Cells[0];row.Selected=true;
        }
        void RefreshOrderButtons()
        {
            var at=grid.CurrentRow?.Index??-1;
            up.Enabled=at>0&&session.CanSwapPartyOrderRows((int)grid.Rows[at].Tag!,(int)grid.Rows[at-1].Tag!);
            down.Enabled=at>=0&&at<grid.Rows.Count-1&&session.CanSwapPartyOrderRows((int)grid.Rows[at].Tag!,(int)grid.Rows[at+1].Tag!);
            apply.Enabled=session.CanReorderParty&&!grid.Rows.Cast<DataGridViewRow>().Select(r=>(int)r.Tag!).SequenceEqual(Enumerable.Range(0,grid.Rows.Count));
        }
        up.Click+=(_,_)=>{Move(-1);RefreshOrderButtons();};down.Click+=(_,_)=>{Move(1);RefreshOrderButtons();};
        grid.SelectionChanged+=(_,_)=>RefreshOrderButtons();
        apply.Click+=(_,_)=>
        {
            try
            {
                session.ReorderParty(grid.Rows.Cast<DataGridViewRow>().Select(r=>(int)r.Tag!).ToArray());
                OrderApplied=true;DialogResult=DialogResult.OK;Close();
            }
            catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or InvalidDataException)
            {MessageBox.Show(this,"This lineup cannot be applied in the current scene. Your party has not changed.","Party order",MessageBoxButtons.OK,MessageBoxIcon.Information);}
        };
        ordering.Controls.AddRange([up,down,apply,hint]);RefreshOrderButtons();
        var speedRow=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=42,Padding=new Padding(6),WrapContents=false};
        var speed=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=180};
        speed.Items.AddRange(Enumerable.Range(0,5).Select(i=>(object)PcTextPacing.Name(i)).ToArray());speed.SelectedIndex=session.TextSpeed;
        speed.SelectionChangeCommitted+=(_,_)=>session.SetTextSpeed(speed.SelectedIndex);
        speedRow.Controls.Add(new Label{Text="Text speed",AutoSize=true,Padding=new Padding(0,5,12,0)});speedRow.Controls.Add(speed);
        var close=new Button{Text="Return / cancel order",Dock=DockStyle.Bottom,Height=44,DialogResult=DialogResult.OK};
        var summary=new Label{Text=$"Zeni: {session.State.Zeni}   Items: {session.State.Inventory.Count}/24     G / Esc / Enter: close",Dock=DockStyle.Bottom,Height=36,TextAlign=ContentAlignment.MiddleLeft};
        Controls.Add(grid);Controls.Add(ordering);Controls.Add(speedRow);Controls.Add(summary);Controls.Add(close);AcceptButton=close;CancelButton=close;
        KeyPreview=true;KeyDown+=(_,e)=>{if(e.KeyCode is Keys.Escape or Keys.G or Keys.P||e.KeyCode==Keys.Enter&&ActiveControl!=apply&&ActiveControl!=up&&ActiveControl!=down){DialogResult=DialogResult.OK;Close();e.Handled=true;e.SuppressKeyPress=true;}};
    }
}
