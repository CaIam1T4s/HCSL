using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using HCSL.UI.Shared.Controls;
using SkiaSharp;

internal static class ModalBlurRasterTests
{
    internal static void Run()
    {
        var original = Sample(extend: false);
        var extended = Sample(extend: true);
        if (original.Edge >= original.Center - 10 || original.Corner >= original.Edge - 10)
            throw new Exception("The unpadded control did not reproduce transparent blur edges.");
        if (Math.Abs(extended.Center - extended.Edge) > 2 || Math.Abs(extended.Center - extended.Corner) > 2)
            throw new Exception($"Padded blur still falls off at the edges: {extended}.");
        Console.WriteLine($"PASS gui.modal-blur.edge-extension-preserves-layout-and-opacity {original} -> {extended}");
    }

    private static (int Center, int Edge, int Corner) Sample(bool extend)
    {
        var plate = new Border { Background = Brushes.White };
        var viewport = new Grid { Background = Brushes.Black, ClipToBounds = true, Width = 240, Height = 160 };
        if (extend) viewport.Children.Add(new EdgeExtendedBlur { Child = plate, Radius = 24 });
        else { plate.Effect = new BlurEffect { Radius = 24 }; viewport.Children.Add(plate); }
        var window = new Window { Width = 240, Height = 160, Content = viewport };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            viewport.Measure(new Size(240, 160));
            viewport.Arrange(new Rect(0, 0, 240, 160));
            if (plate.Bounds.Size != viewport.Bounds.Size) throw new Exception("Blur padding changed layout size.");
            using var frame = new RenderTargetBitmap(new PixelSize(240, 160), new Vector(96, 96));
            using var bytes = new MemoryStream();
            frame.Render(viewport);
#pragma warning disable CS0618 // This test uses the existing cross-platform bitmap stream format.
            frame.Save(bytes);
#pragma warning restore CS0618
            bytes.Position = 0;
            using var pixels = SKBitmap.Decode(bytes) ?? throw new Exception("Could not decode the blur raster.");
            return (pixels.GetPixel(120, 80).Red, pixels.GetPixel(2, 80).Red, pixels.GetPixel(2, 2).Red);
        }
        finally { window.Close(); }
    }
}
