using System.Runtime.Versioning;
using Distaff.Scumm.Graphics;

namespace Distaff.Host.Browser;

/// <summary>
/// Presents the engine's frames on a canvas. The canvas keeps the frame's pixel size and the page
/// scales it with CSS, so the browser does the stretching and the game's pixels stay crisp; with
/// aspect ratio correction on, 320x200 and 640x400 frames are shown at 4:3, as a CRT did (the FM
/// Towns' 320x240 is 4:3 already).
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class CanvasGraphicsDriver : IGraphicsDriver
{
    private byte[] _rgba = [];
    private string _gameTitle = string.Empty;

    /// <summary>The page's own title, shown before the game's; null or empty shows the game's alone.</summary>
    public string? PageTitle { get; set; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public bool AspectRatioCorrection { get; set; } = true;

    public void SetMode(int width, int height)
    {
        Width = width;
        Height = height;
        _rgba = new byte[width * height * 4];
        Interop.SetMode(width, height, Corrected);
    }

    public void Present(RgbFrame frame)
    {
        if (frame.Width != Width || frame.Height != Height)
        {
            SetMode(frame.Width, frame.Height);
        }

        FrameConverter.Convert(frame.Pixels, _rgba);
        Interop.Blit(frame.Width, frame.Height, _rgba);
    }

    public void SetTitle(string title)
    {
        _gameTitle = title;
        Interop.SetTitle(DocumentTitle);
    }

    public void ShowStatus(string status) => Interop.SetTitle($"{DocumentTitle}  ({status})");

    public void ToggleFullscreen() => Interop.ToggleFullscreen();

    /// <summary>Switches the aspect ratio correction, as Ctrl+Alt+A does in ScummVM.</summary>
    public void ToggleAspectRatioCorrection()
    {
        AspectRatioCorrection = !AspectRatioCorrection;
        Interop.SetMode(Width, Height, Corrected);
        ShowStatus(AspectRatioCorrection ? "aspect ratio correction on" : "aspect ratio correction off");
    }

    /// <summary>Whether the frame is shown at 4:3: only a 16:10 frame, and only with the correction on.</summary>
    private bool Corrected => AspectRatioCorrection && Height * 8 == Width * 5;

    private string DocumentTitle => (string.IsNullOrEmpty(PageTitle), _gameTitle.Length == 0) switch
    {
        (true, _) => _gameTitle,
        (false, true) => PageTitle!,
        (false, false) => $"{PageTitle} - {_gameTitle}",
    };
}
