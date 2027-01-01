using SuchByte.MacroDeck.Language;

namespace SuchByte.MacroDeck.GUI.CustomControls.ExtensionsView;

public class StoreClosedView : UserControl
{
    public StoreClosedView()
    {
        var strings = LanguageManager.Strings;

        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(45, 45, 45);
        ForeColor = Color.White;
        Size = new Size(1137, 560);
        Dock = DockStyle.Fill;

        var logo = new PictureBox
        {
            Image = MacroDeck3Branding.LoadLogo(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(340, 0),
            Size = new Size(120, 120)
        };

        var title = new Label
        {
            Text = strings.StoreClosedTitle,
            Font = new Font("Tahoma", 20F, FontStyle.Bold),
            Location = new Point(0, 140),
            Size = new Size(800, 44),
            TextAlign = ContentAlignment.MiddleCenter,
            UseMnemonic = false
        };

        var text = new Label
        {
            Text = strings.StoreClosedText,
            Font = new Font("Tahoma", 12F),
            ForeColor = Color.Gainsboro,
            Location = new Point(40, 194),
            Size = new Size(720, 110),
            TextAlign = ContentAlignment.TopCenter,
            UseMnemonic = false
        };

        var btnUpgrade = new ButtonPrimary
        {
            Text = strings.UpgradeNow,
            Font = new Font("Tahoma", 12F),
            HoverColor = Colors.AccentColorLight,
            Location = new Point(240, 320),
            Size = new Size(320, 48)
        };
        btnUpgrade.Click += (_, _) => MacroDeck.MainWindow?.ShowMacroDeck3Upgrade();

        var content = new Panel
        {
            Anchor = AnchorStyles.None,
            Size = new Size(800, 380)
        };
        content.Controls.AddRange([logo, title, text, btnUpgrade]);

        var center = new TableLayoutPanel { ColumnCount = 1, RowCount = 1, Dock = DockStyle.Fill };
        center.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        center.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        center.Controls.Add(content, 0, 0);

        Controls.Add(center);
        ResumeLayout(true);
    }
}
