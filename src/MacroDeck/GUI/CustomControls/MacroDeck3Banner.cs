using SuchByte.MacroDeck.Language;

namespace SuchByte.MacroDeck.GUI.CustomControls;

public class MacroDeck3Banner : Panel
{
    private readonly Label _lblText;
    private readonly ButtonPrimary _btnUpgrade;

    public event EventHandler? UpgradeRequested;

    public MacroDeck3Banner()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(52, 48, 110);
        Size = new Size(1140, 44);

        var logo = new PictureBox
        {
            Image = MacroDeck3Branding.LoadLogo(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Location = new Point(10, 6),
            Size = new Size(32, 32)
        };

        _lblText = new Label
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoEllipsis = true,
            Font = new Font("Tahoma", 9.75F, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(52, 0),
            Size = new Size(868, 44),
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };

        _btnUpgrade = new ButtonPrimary
        {
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            HoverColor = Colors.AccentColorLight,
            Location = new Point(930, 7),
            Size = new Size(200, 30)
        };
        _btnUpgrade.Click += (_, _) => UpgradeRequested?.Invoke(this, EventArgs.Empty);

        Controls.AddRange([logo, _lblText, _btnUpgrade]);
        UpdateTranslation();
    }

    public void UpdateTranslation()
    {
        _lblText.Text = LanguageManager.Strings.UpgradeBanner;
        _btnUpgrade.Text = LanguageManager.Strings.UpgradeNow;
    }
}
