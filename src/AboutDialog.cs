using System.Drawing;
using System.Windows.Forms;

namespace ThumbKey {
internal sealed class AboutDialog : ThemedDialog {
    const string Description = "Maps the M720 thumb button to your chosen keyboard shortcut.";
    internal AboutDialog(int theme) : base(theme) {
        Text = "About ThumbKey";
        AccessibleDescription = "ThumbKey " + Application.ProductVersion + ". " + Description;
        Configure(save,"Close",DialogResult.OK);
        AcceptButton = CancelButton = save;
        LayoutDialog();
    }
    protected override void LayoutDialog() {
        ClientSize = new Size(U(424),U(216));
        save.Bounds = Box(294,152,106,40);
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        var g = e.Graphics;
        g.DrawIcon(Icon,Box(20,19,56,56));
        Draw(g,"ThumbKey",Box(88,16,312,34),24,ink,false,true);
        Draw(g,"Version " + Application.ProductVersion,Box(88,50,312,23),15,muted,false,false);
        using(var font = new Font("Segoe UI",16*scale,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,Description,font,Box(24,90,376,52),ink,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
    }
}
}
