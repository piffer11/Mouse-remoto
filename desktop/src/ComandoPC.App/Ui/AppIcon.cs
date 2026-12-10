using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;

namespace ComandoPC.App.Ui;

/// <summary>Ícone do app desenhado em código (quadrado arredondado azul com um cursor), sem arquivos de imagem.</summary>
public static class AppIcon
{
    public enum Variant { Normal, Connected, Stopped }

    public static Drawing.Icon Create(Variant variant = Variant.Normal, int size = 32)
    {
        using var bitmap = new Drawing.Bitmap(size, size);
        using (var g = Drawing.Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias;
            var background = variant == Variant.Stopped ? Drawing.Color.FromArgb(0x6B, 0x72, 0x80) : Drawing.Color.FromArgb(0x25, 0x63, 0xEB);
            using (var brush = new Drawing.SolidBrush(background))
            using (var path = RoundedRect(new Drawing.RectangleF(1, 1, size - 2, size - 2), size * 0.24f))
                g.FillPath(brush, path);

            // Cursor estilizado
            var s = size / 32f;
            Drawing.PointF[] cursor =
            [
                new(10 * s, 6 * s), new(10 * s, 24 * s), new(14.5f * s, 19.5f * s),
                new(18 * s, 26 * s), new(21 * s, 24.5f * s), new(17.5f * s, 18.5f * s), new(23 * s, 18 * s),
            ];
            using (var white = new Drawing.SolidBrush(Drawing.Color.White))
                g.FillPolygon(white, cursor);

            if (variant == Variant.Connected)
            {
                using var green = new Drawing.SolidBrush(Drawing.Color.FromArgb(0x22, 0xC5, 0x5E));
                using var ring = new Drawing.Pen(Drawing.Color.White, 1.5f * s);
                var d = 11 * s;
                g.FillEllipse(green, size - d - 0.5f, size - d - 0.5f, d, d);
                g.DrawEllipse(ring, size - d - 0.5f, size - d - 0.5f, d, d);
            }
        }

        var handle = bitmap.GetHicon();
        try { return (Drawing.Icon)Drawing.Icon.FromHandle(handle).Clone(); }
        finally { DestroyIcon(handle); }
    }

    public static ImageSource CreateImageSource(int size = 64)
    {
        using var icon = Create(Variant.Normal, size);
        var source = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        source.Freeze();
        return source;
    }

    private static Drawing2D.GraphicsPath RoundedRect(Drawing.RectangleF r, float radius)
    {
        var path = new Drawing2D.GraphicsPath();
        var d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
