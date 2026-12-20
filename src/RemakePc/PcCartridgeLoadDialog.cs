using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed class PcCartridgeLoadDialog:Form
{
    public PcSession? SelectedSession {get;private set;}
    public PcCartridgeLoadDialog(PcContent content,PcCartridgeImage image)
    {
        Text="Choose a saved slot";ClientSize=new Size(610,345);StartPosition=FormStartPosition.CenterParent;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
        AutoScaleMode=AutoScaleMode.Dpi;Font=new Font("Segoe UI",10f);
        Controls.Add(new Label{Text="Choose an original cartridge save. The original file stays unchanged.",AutoSize=false,Location=new Point(16,14),Size=new Size(580,34)});
        foreach(var slot in image.Slots)
        {
            var top=54+(slot.Number-1)*78;var title="Slot "+slot.Number;
            var issue=slot.Issue;
            if(slot.Readable)
            {
                if(slot.LeaderActorId is{} actorId)
                {
                    var actor=content.Data.Actors.FirstOrDefault(a=>a.Id==actorId);
                    title+="  -  "+(actor?.Name??"Saved party")+"  Lv "+slot.LeaderLevel;
                }
                if(slot.RecoveredFromBackup)title+="  (recovered copy)";
                issue=PcSession.CartridgeImportIssue(content,image,slot.Number);
            }
            else if(slot.Status==PcCartridgeSlotStatus.NoSignature)issue="Empty or unrecognized slot.";
            else issue="This slot is damaged and cannot be loaded.";
            Controls.Add(new Label{Text=title,Location=new Point(18,top),Size=new Size(435,24)});
            Controls.Add(new Label{Text=issue??"Ready to continue.",Location=new Point(18,top+26),Size=new Size(435,44),ForeColor=issue is null?Color.DarkGreen:Color.DimGray});
            var number=slot.Number;var load=new Button{Text="Load slot "+number,Location=new Point(466,top+4),Size=new Size(125,35),Enabled=slot.Readable&&issue is null};
            load.Click+=(_,_)=>
            {
                try{SelectedSession=PcSession.ImportCartridgeSlot(content,image,number);DialogResult=DialogResult.OK;Close();}
                catch(Exception error)when(error is InvalidDataException or ArgumentException or InvalidOperationException)
                {MessageBox.Show(this,"This slot cannot be loaded. "+error.Message,"Load save",MessageBoxButtons.OK,MessageBoxIcon.Information);}
            };
            Controls.Add(load);
        }
        var cancel=new Button{Text="Cancel",DialogResult=DialogResult.Cancel,Location=new Point(466,299),Size=new Size(125,30)};
        Controls.Add(cancel);CancelButton=cancel;
    }
}
