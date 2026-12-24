using Raylib_cs;

// Three cards, one for each of the original games, and an inverted pentagram (Assets/icon.svg, and icon-small.svg up to 32 pixels). The
// executable's icon on Windows is Assets/icon.ico.
static partial class Game
{
    /// <summary>The window's icon, in the sizes a desktop asks for. Some do not show one (Wayland takes it from the installed application).</summary>
    static unsafe void SetWindowIcon()
    {
        var images = new List<Image>();
        try
        {
            foreach (int size in new[] { 256, 48, 32, 16 })
            {
                using var stream = typeof(Game).Assembly.GetManifestResourceStream($"icon-{size}.png");
                if (stream is null) continue;
                var bytes = new byte[stream.Length];
                stream.ReadExactly(bytes);
                var image = Raylib.LoadImageFromMemory(".png", bytes);
                if (!Raylib.IsImageValid(image)) continue;
                Raylib.ImageFormat(ref image, PixelFormat.UncompressedR8G8B8A8); // the only one GLFW takes
                images.Add(image);
            }
            var all = images.ToArray();
            if (all.Length > 0) fixed (Image* first = all) Raylib.SetWindowIcons(first, all.Length);
        }
        finally { foreach (var image in images) Raylib.UnloadImage(image); }
    }
}
