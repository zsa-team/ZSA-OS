using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace ZsaOs.Shell.Infrastructure;

public sealed record DesktopCaptureResult(
    string DataUrl,
    int Width,
    int Height);

/// <summary>
/// Captures the primary desktop via Win32 GDI BitBlt and encodes it in memory as JPEG (quality 82%).
/// Guarantees deterministic GDI handle cleanup in finally blocks so zero handles leak.
/// </summary>
public static class ScreenCaptureHelper
{
    public static DesktopCaptureResult CapturePrimaryDesktopJpeg(int jpegQuality = 82)
    {
        int width = ShellWin32.GetSystemMetrics(ShellWin32.SM_CXSCREEN);
        int height = ShellWin32.GetSystemMetrics(ShellWin32.SM_CYSCREEN);
        if (width <= 0 || height <= 0)
        {
            width = Math.Max(1, (int)Math.Round(SystemParameters.PrimaryScreenWidth));
            height = Math.Max(1, (int)Math.Round(SystemParameters.PrimaryScreenHeight));
        }

        IntPtr screenDc = IntPtr.Zero;
        IntPtr memDc = IntPtr.Zero;
        IntPtr hBitmap = IntPtr.Zero;
        IntPtr oldObj = IntPtr.Zero;

        try
        {
            screenDc = ShellWin32.GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero)
            {
                return new DesktopCaptureResult(string.Empty, width, height);
            }

            memDc = ShellWin32.CreateCompatibleDC(screenDc);
            if (memDc == IntPtr.Zero)
            {
                return new DesktopCaptureResult(string.Empty, width, height);
            }

            hBitmap = ShellWin32.CreateCompatibleBitmap(screenDc, width, height);
            if (hBitmap == IntPtr.Zero)
            {
                return new DesktopCaptureResult(string.Empty, width, height);
            }

            oldObj = ShellWin32.SelectObject(memDc, hBitmap);
            if (!ShellWin32.BitBlt(memDc, 0, 0, width, height, screenDc, 0, 0, ShellWin32.SRCCOPY))
            {
                return new DesktopCaptureResult(string.Empty, width, height);
            }

            var bitmapSource = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            bitmapSource.Freeze();

            var encoder = new JpegBitmapEncoder
            {
                QualityLevel = Math.Clamp(jpegQuality, 40, 95)
            };
            encoder.Frames.Add(BitmapFrame.Create(bitmapSource));

            using var ms = new MemoryStream();
            encoder.Save(ms);
            string base64 = Convert.ToBase64String(ms.ToArray());
            return new DesktopCaptureResult($"data:image/jpeg;base64,{base64}", width, height);
        }
        catch (Exception ex)
        {
            ZsaLogger.LogWarn("ScreenCapture", "Nie udało się przechwycić zrzutu pulpitu GDI.", ex);
            return new DesktopCaptureResult(string.Empty, width, height);
        }
        finally
        {
            if (oldObj != IntPtr.Zero && memDc != IntPtr.Zero)
            {
                ShellWin32.SelectObject(memDc, oldObj);
            }
            if (hBitmap != IntPtr.Zero)
            {
                ShellWin32.DeleteObject(hBitmap);
            }
            if (memDc != IntPtr.Zero)
            {
                ShellWin32.DeleteDC(memDc);
            }
            if (screenDc != IntPtr.Zero)
            {
                ShellWin32.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }
}
