using Distaff.Scumm.Graphics;
using Distaff.Scumm.Input;

namespace Distaff.Host.Browser.Tests;

/// <summary>The parts of the browser host that do not need a browser: key translation, frame conversion, tick timing and the save store.</summary>
public sealed class BrowserHostTests
{
    [Theory]
    [InlineData("a", "KeyA", Key.A, 'a')]
    [InlineData("A", "KeyA", Key.A, 'A')]
    [InlineData("!", "Digit1", Key.D1, '!')]
    [InlineData("1", "Numpad1", Key.Keypad1, '1')]
    [InlineData(" ", "Space", Key.Space, ' ')]
    [InlineData("Enter", "Enter", Key.Return, '\r')]
    [InlineData("Enter", "NumpadEnter", Key.Return, '\r')]
    [InlineData("Escape", "Escape", Key.Escape, '\u001b')]
    [InlineData("Backspace", "Backspace", Key.Backspace, '\b')]
    [InlineData("Tab", "Tab", Key.Tab, '\t')]
    [InlineData("ArrowUp", "ArrowUp", Key.Up, '\0')]
    [InlineData("F5", "F5", Key.F5, '\0')]
    [InlineData("F12", "F12", Key.F12, '\0')]
    [InlineData("Shift", "ShiftLeft", Key.LeftShift, '\0')]
    [InlineData("Control", "ControlRight", Key.RightCtrl, '\0')]
    [InlineData("é", "KeyE", Key.E, '\0')]
    [InlineData("?", "Slash", Key.Slash, '?')]
    [InlineData("Dead", "Quote", Key.None, '\0')]
    public void TranslatesBrowserKeys(string key, string code, Key expectedKey, char expectedAscii)
    {
        var (translated, ascii) = KeyTranslator.Translate(key, code);
        Assert.Equal(expectedKey, translated);
        Assert.Equal(expectedAscii, ascii);
    }

    [Fact]
    public void TranslatesModifierFlags()
    {
        var flags = KeyTranslator.Flags.Ctrl | KeyTranslator.Flags.Shift | KeyTranslator.Flags.CapsLock | KeyTranslator.Flags.Repeat;
        Assert.Equal(KeyModifiers.Ctrl | KeyModifiers.Shift | KeyModifiers.CapsLock, KeyTranslator.ToModifiers(flags));
    }

    [Fact]
    public void ConvertsFramesToOpaqueRgba()
    {
        var frame = new RgbFrame(3, 1);
        frame[0, 0] = new Rgb(1, 2, 3);
        frame[1, 0] = new Rgb(255, 128, 0);

        var rgba = new byte[3 * 4];
        FrameConverter.Convert(frame.Pixels, rgba);

        Assert.Equal(new byte[] { 1, 2, 3, 255, 255, 128, 0, 255, 0, 0, 0, 255 }, rgba);
    }

    /// <summary>The wheel turns a step up or down where the mouse is, as ScummVM's EVENT_WHEELUP and EVENT_WHEELDOWN; the buttons go down and up.</summary>
    [Fact]
    public void QueuesTheMouseAndItsWheel()
    {
#pragma warning disable CA1416 // the drivers are the browser's, but these calls reach no JavaScript
        var input = new BrowserInputDriver(new CanvasGraphicsDriver(), new WebAudioDriver());
        input.OnMouse(0, 10, 20);
        input.OnMouse(1, 11, 21);
        input.OnMouse(6, 12, 22);
        input.OnMouse(7, 13, 23);
        input.OnMouse(8, 14, 24);
        var events = new List<InputEvent>();
        while (input.TryRead(out var e))
        {
            events.Add(e);
        }

        Assert.Equal(
            [InputEvent.MouseMove(10, 20), InputEvent.MouseDown(MouseButton.Left, 11, 21), InputEvent.MouseUp(MouseButton.Right, 12, 22), InputEvent.MouseWheel(1, 13, 23), InputEvent.MouseWheel(-1, 14, 24)],
            events);
        Assert.Equal(new MouseState(12, 22, true, false, false), input.GetMouseState());
#pragma warning restore CA1416
    }

    [Fact]
    public void TicksOnceAFrameAtTheDisplayRate()
    {
        var scheduler = new TickScheduler();
        var frame = TimeSpan.FromMilliseconds(1000.0 / 60);
        var tick = TimeSpan.FromMilliseconds(1000.0 / 60);

        // frames that come a fraction early still tick
        var now = TimeSpan.Zero;
        int ticks = 0;
        for (int i = 0; i < 60; i++)
        {
            if (scheduler.IsDue(now))
            {
                ticks++;
                scheduler.After(now, tick);
            }

            now += frame - TimeSpan.FromMilliseconds(0.3);
        }

        // 60 frames of 16.37 ms are 982 ms of game time: one tick may still be pending
        Assert.InRange(ticks, 59, 60);
    }

    [Fact]
    public void SkipsFramesOnAFastDisplay()
    {
        var scheduler = new TickScheduler();
        var frame = TimeSpan.FromMilliseconds(1000.0 / 144);
        var tick = TimeSpan.FromMilliseconds(1000.0 / 60);

        var now = TimeSpan.Zero;
        int ticks = 0;
        for (int i = 0; i < 144; i++)
        {
            if (scheduler.IsDue(now))
            {
                ticks++;
                scheduler.After(now, tick);
            }

            now += frame;
        }

        Assert.InRange(ticks, 59, 61);
        Assert.Equal(scheduler.MaxElapsed, scheduler.ClampElapsed(TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void StartsOverAfterALongStall()
    {
        var scheduler = new TickScheduler();
        var tick = TimeSpan.FromMilliseconds(1000.0 / 60);
        scheduler.After(TimeSpan.Zero, tick);

        // the tab was in the background for a second: one tick now, the next a tick later, not sixty at once
        var later = TimeSpan.FromSeconds(1);
        Assert.True(scheduler.IsDue(later));
        scheduler.After(later, tick);
        Assert.False(scheduler.IsDue(later + TimeSpan.FromMilliseconds(8)));
        Assert.True(scheduler.IsDue(later + tick));
    }

    [Fact]
    public void StoresSavesInLocalStorage()
    {
        var storage = new MemoryBrowserStorage();
        var store = new LocalStorageSaveStore(storage);
        byte[] payload = [.. "Loom: a save"u8];

        using (var w = store.OpenWrite("loom-ega.s01"))
        {
            w.Write(payload);
        }

        using (var w = store.OpenWrite("loom-ega.s02"))
        using (var gzip = new System.IO.Compression.GZipStream(w, System.IO.Compression.CompressionMode.Compress))
        {
            gzip.Write(payload);
        }

        Assert.Equal(["loom-ega.s01", "loom-ega.s02"], store.List("loom-ega."));
        Assert.Empty(store.List("loom-vga."));
        Assert.Null(store.OpenRead("loom-ega.s03"));

        foreach (var name in new[] { "loom-ega.s01", "loom-ega.s02" })
        {
            using var r = store.OpenRead(name)!;
            var buffer = new byte[payload.Length];
            r.ReadExactly(buffer);
            Assert.Equal(payload, buffer);
        }

        Assert.True(store.Delete("loom-ega.s01"));
        Assert.False(store.Delete("loom-ega.s01"));
        Assert.Equal(["loom-ega.s02"], store.List("loom-ega"));
        Assert.All(storage.Keys(string.Empty), k => Assert.StartsWith("distaff:save:", k));
    }

    [Fact]
    public void KeptGamesAreStoredAsCamelCaseJsonKeyedById()
    {
        var detected = new Scumm.Hosting.DetectedGame("scumm", "loom", "Loom", "FM-TOWNS", "en", "fmtowns");
        var kept = LibraryGame.For(detected, "Loom (FM Towns, ogg)", 94, 45_000_000, new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));

        Assert.Equal("scumm:loom:Loom (FM Towns, ogg)", kept.Id);
        Assert.Equal("FM-TOWNS, fmtowns", kept.Variant);

        // the JavaScript side keys the IndexedDB store on "id"
        string json = kept.ToJson();
        Assert.Contains("\"id\":", json);
        Assert.Contains("\"lastPlayed\":null", json);

        var played = kept with { LastPlayed = kept.Added.AddHours(1) };
        var back = Assert.Single(LibraryGame.ListFromJson("[" + played.ToJson() + "]"));
        Assert.Equal(played, back);
    }

    [Fact]
    public void AKeptGamePicksTheReleaseThatWasPlayed()
    {
        var dos = new Scumm.Hosting.DetectedGame("scumm", "loom", "Loom", "EGA", "en", "dos");
        var towns = new Scumm.Hosting.DetectedGame("scumm", "loom", "Loom", "FM-TOWNS", "en", "fmtowns");
        var kept = LibraryGame.For(dos, "loom", 10, 400_000, DateTimeOffset.UnixEpoch) with { Variant = towns.Variant };

        Assert.Same(towns, kept.Choose([dos, towns]));
        Assert.Same(dos, (kept with { Variant = "gone" }).Choose([dos, towns]));
        Assert.Same(dos, (kept with { GameId = "other" }).Choose([dos, towns]));
        Assert.Null(kept.Choose([]));
    }
}
