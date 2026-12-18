using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ThumbKey {
internal sealed class ShortcutDialog : ThemedDialog {
    internal Keys Selected { get; private set; }
    internal ShortcutDialog(Keys initial, int theme) : base(theme) {
        Selected = initial;
        Configure(save,"Save",DialogResult.OK);
        Configure(cancel,"Cancel",DialogResult.Cancel);
        AcceptButton = save;
        CancelButton = cancel;
        AccessibleDescription = Tray.FormatKeys(initial);
        LayoutDialog();
    }
    protected override void LayoutDialog() {
        ClientSize = new Size(U(438),U(244));
        save.Bounds = Box(308,180,106,40);
        cancel.Bounds = Box(192,180,106,40);
        Invalidate(true);
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        var g=e.Graphics;
        Draw(g,"Thumb button shortcut",Box(24,17,390,33),22,ink,false,true);
        Draw(g,"Press the keys you want the M720 to send.",Box(24,51,390,25),16,muted,false,false);
        Round(g,Box(24,90,390,72),10,panel,line);
        string[] keys=Tray.FormatKeys(Selected).Split('+');
        int gap=U(26), total=gap*(keys.Length-1);
        int[] widths=new int[keys.Length];
        using(var font=new Font("Segoe UI Semibold",17*scale,GraphicsUnit.Pixel))
            for(int i=0;i<keys.Length;i++) {
                widths[i]=Math.Max(U(54),TextRenderer.MeasureText(g,keys[i],font,Size.Empty,TextFormatFlags.NoPadding).Width+U(26));
                total+=widths[i];
            }
        float fit=Math.Min(1f,U(368)/(float)total);
        int x=(ClientSize.Width-(int)(total*fit))/2;
        for(int i=0;i<keys.Length;i++) {
            var key=new Rectangle(x,U(106),(int)(widths[i]*fit),U(38));
            Round(g,key,6,BackColor,line);
            Draw(g,keys[i],key,(int)(17*fit),ink,true,true);
            x=key.Right;
            int space=(int)(gap*fit);
            if(i+1<keys.Length) Draw(g,"+",new Rectangle(x,key.Top,space,key.Height),18,accent,true,true);
            x+=space;
        }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys data) {
        if(data==Keys.Escape || data==Keys.Tab || data==(Keys.Shift|Keys.Tab) || data==Keys.Enter ||
            (ShowFocusCues && data==Keys.Space) || data==(Keys.Alt|Keys.F4)) return base.ProcessCmdKey(ref msg,data);
        Keys key=data & Keys.KeyCode;
        if(key!=Keys.ControlKey && key!=Keys.ShiftKey && key!=Keys.Menu && key!=Keys.None && key!=Keys.LWin && key!=Keys.RWin) {
            Selected=data;
            AccessibleDescription=Tray.FormatKeys(data);
            Invalidate();
        }
        return true;
    }
}
}
