using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ThumbKey {
internal abstract class ThemedDialog : Form {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    protected readonly Button save = new Button(), cancel = new Button();
    readonly bool dark, contrast;
    protected readonly Color accent, panel, line, ink, muted;
    protected float scale = 1;
    protected int U(int n) { return (int)Math.Round(n*scale); }
    protected Rectangle Box(int x,int y,int w,int h) { return new Rectangle(U(x),U(y),U(w),U(h)); }
    protected ThemedDialog(int theme) {
        Text = "ThumbKey";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        MenuTheme.ApplyDialog(this, theme);
        contrast = SystemInformation.HighContrast;
        dark = BackColor.GetBrightness() < .5;
        ink = ForeColor;
        muted = contrast ? ink : dark ? Color.FromArgb(202,214,225) : Color.FromArgb(57,74,88);
        panel = contrast ? SystemColors.Window : dark ? Color.FromArgb(32,43,55) : Color.FromArgb(237,245,246);
        line = contrast ? ink : dark ? Color.FromArgb(73,92,108) : Color.FromArgb(169,191,197);
        accent = contrast ? SystemColors.Highlight : dark ? Color.FromArgb(80,226,201) : Color.FromArgb(0,105,94);
    }
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        int value = dark ? 1 : 0;
        if(!contrast && DwmSetWindowAttribute(Handle,20,ref value,4)!=0)
            DwmSetWindowAttribute(Handle,19,ref value,4);
        ResizeFor((int)GetDpiForWindow(Handle));
    }
    protected override void WndProc(ref Message m) {
        base.WndProc(ref m);
        if(m.Msg==0x02E0) ResizeFor((int)m.WParam & 65535);
    }
    void ResizeFor(int dpi) {
        scale = dpi/96f;
        LayoutDialog();
        Invalidate(true);
    }
    protected abstract void LayoutDialog();
    protected void Configure(Button b,string caption,DialogResult result) {
        b.Text=caption;
        b.DialogResult=result;
        b.FlatStyle=FlatStyle.Flat;
        b.FlatAppearance.BorderSize=0;
        b.Cursor=Cursors.Hand;
        b.Paint += delegate(object sender,PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(BackColor);
            bool primary=b==save;
            bool hover=b.ClientRectangle.Contains(b.PointToClient(Cursor.Position));
            Color bg=primary ? accent : panel;
            if(hover && !contrast) bg=(Control.MouseButtons & MouseButtons.Left)!=0 ? ControlPaint.Dark(bg,.15f) :
                (dark ? ControlPaint.Light(bg,.15f) : ControlPaint.Dark(bg,.08f));
            Color fg=primary ? (contrast ? SystemColors.HighlightText : dark ? Color.FromArgb(10,33,34) : Color.White) : ink;
            var r=b.ClientRectangle;
            r.Inflate(-1,-1);
            Round(g,r,7,bg,primary ? bg : line);
            Draw(g,b.Text,r,15,fg,true,true);
            if(b.Focused && ShowFocusCues) { r.Inflate(-4,-4); ControlPaint.DrawFocusRectangle(g,r,fg,bg); }
        };
        Controls.Add(b);
    }
    protected void Round(Graphics g,Rectangle r,int radius, Color fill,Color border) {
        int d=U(radius*2);
        using(var path=new GraphicsPath())
        using(var brush=new SolidBrush(fill))
        using(var pen=new Pen(border,Math.Max(1,scale))) {
            path.AddArc(r.X,r.Y,d,d,180,90);
            path.AddArc(r.Right-d,r.Y,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            path.AddArc(r.X,r.Bottom-d,d,d,90,90);
            path.CloseFigure();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.FillPath(brush,path);
            g.DrawPath(pen,path);
        }
    }
    protected void Draw(Graphics g,string text,Rectangle bounds,int size,Color color,bool center,bool bold) {
        using(var font=new Font(bold ? "Segoe UI Semibold" : "Segoe UI",size*scale,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,text,font,bounds,color,TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
    }
}
}
