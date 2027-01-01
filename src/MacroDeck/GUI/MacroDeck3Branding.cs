namespace SuchByte.MacroDeck.GUI;

public static class MacroDeck3Branding
{
    public static Image? LoadLogo()
    {
        return LoadImage("MacroDeck3Icon.png");
    }

    public static Image? LoadPreview()
    {
        return LoadImage("MacroDeck3Preview.png");
    }

    public static Icon? CreateWindowIcon()
    {
        using var logo = LoadLogo();
        if (logo == null)
        {
            return null;
        }

        using var bitmap = new Bitmap(logo, 64, 64);
        return Icon.FromHandle(bitmap.GetHicon());
    }

    private static Image? LoadImage(string fileName)
    {
        // GDI+ needs the stream for the lifetime of the image, so the stream is left open.
        var stream = typeof(MacroDeck).Assembly
            .GetManifestResourceStream($"SuchByte.MacroDeck.Resources.{fileName}");
        return stream == null ? null : Image.FromStream(stream);
    }
}
