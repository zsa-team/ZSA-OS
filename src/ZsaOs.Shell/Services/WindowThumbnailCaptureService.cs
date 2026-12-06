using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ZsaOs.Shell.Services;

/// <summary>
/// Fast, leak-free Win32 window and desktop thumbnail capture service for WPF
/// with HALFTONE downsampling, blank-frame detection, and thread-safe LRU caching.
/// </summary>
public sealed class WindowThumbnailCaptureService
{
    public const int MaxCacheEntries = 48;

    private const uint PW_RENDERFULLCONTENT = 0x00000002;
    private const int HALFTONE = 4;
    private const int SRCCOPY = 0x00CC0020;
    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;

    private readonly object _cacheLock = new();
    private readonly Dictionary<IntPtr, LinkedListNode<CacheEntry>> _cacheMap = new();
    private readonly LinkedList<CacheEntry> _lruList = new();
    private ImageSource? _lastDesktopSnapshot;

    private readonly record struct CacheEntry(IntPtr Hwnd, ImageSource Thumbnail);

    public ImageSource? LastDesktopSnapshot
    {
        get
        {
            lock (_cacheLock)
            {
                return _lastDesktopSnapshot;
            }
        }
    }

    public int CachedCount
    {
        get
        {
            lock (_cacheLock)
            {
                return _cacheMap.Count;
            }
        }
    }

    /// <summary>
    /// Computes aspect-ratio-preserving target dimensions within (maxW, maxH) without upscaling.
    /// Returns (0, 0) for non-positive inputs.
    /// </summary>
    public static (int Width, int Height) ComputeScaledSize(int srcW, int srcH, int maxW, int maxH)
    {
        if (srcW <= 0 || srcH <= 0 || maxW <= 0 || maxH <= 0)
        {
            return (0, 0);
        }

        if (srcW <= maxW && srcH <= maxH)
        {
            return (srcW, srcH);
        }

        double scale = Math.Min((double)maxW / srcW, (double)maxH / srcH);
        int width = Math.Clamp((int)Math.Round(srcW * scale), 1, maxW);
        int height = Math.Clamp((int)Math.Round(srcH * scale), 1, maxH);
        return (width, height);
    }

    /// <summary>
    /// Captures a live downsampled WPF thumbnail for a Win32 window handle.
    /// Returns cached thumbnail if window is minimized, blank, or capture fails.
    /// </summary>
    public ImageSource? CaptureWindowThumbnail(IntPtr hwnd, int maxWidth = 320, int maxHeight = 200)
    {
        if (hwnd == IntPtr.Zero || maxWidth <= 0 || maxHeight <= 0)
        {
            return null;
        }

        if (!IsWindow(hwnd))
        {
            RemoveFromCache(hwnd);
            return null;
        }

        if (IsIconic(hwnd))
        {
            return TryGetCached(hwnd);
        }

        if (!GetWindowRect(hwnd, out RECT rect))
        {
            return TryGetCached(hwnd);
        }

        int srcW = rect.Right - rect.Left;
        int srcH = rect.Bottom - rect.Top;
        if (srcW <= 0 || srcH <= 0)
        {
            return TryGetCached(hwnd);
        }

        var (targetW, targetH) = ComputeScaledSize(srcW, srcH, maxWidth, maxHeight);
        if (targetW <= 0 || targetH <= 0)
        {
            return TryGetCached(hwnd);
        }

        IntPtr screenDc = IntPtr.Zero;
        IntPtr srcDc = IntPtr.Zero;
        IntPtr srcBmp = IntPtr.Zero;
        IntPtr oldSrcObj = IntPtr.Zero;
        IntPtr dstDc = IntPtr.Zero;
        IntPtr dstBmp = IntPtr.Zero;
        IntPtr oldDstObj = IntPtr.Zero;

        try
        {
            screenDc = GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero)
            {
                return TryGetCached(hwnd);
            }

            srcDc = CreateCompatibleDC(screenDc);
            if (srcDc == IntPtr.Zero)
            {
                return TryGetCached(hwnd);
            }

            srcBmp = CreateCompatibleBitmap(screenDc, srcW, srcH);
            if (srcBmp == IntPtr.Zero)
            {
                return TryGetCached(hwnd);
            }

            oldSrcObj = SelectObject(srcDc, srcBmp);

            bool printed = PrintWindow(hwnd, srcDc, PW_RENDERFULLCONTENT);
            if (!printed)
            {
                printed = PrintWindow(hwnd, srcDc, 0);
            }

            if (!printed)
            {
                return TryGetCached(hwnd);
            }

            dstDc = CreateCompatibleDC(screenDc);
            if (dstDc == IntPtr.Zero)
            {
                return TryGetCached(hwnd);
            }

            dstBmp = CreateCompatibleBitmap(screenDc, targetW, targetH);
            if (dstBmp == IntPtr.Zero)
            {
                return TryGetCached(hwnd);
            }

            oldDstObj = SelectObject(dstDc, dstBmp);
            SetStretchBltMode(dstDc, HALFTONE);
            SetBrushOrgEx(dstDc, 0, 0, IntPtr.Zero);

            bool stretched = StretchBlt(
                dstDc, 0, 0, targetW, targetH,
                srcDc, 0, 0, srcW, srcH,
                SRCCOPY);

            // Deselect before handing HBITMAP to WPF
            SelectObject(dstDc, oldDstObj);
            oldDstObj = IntPtr.Zero;

            if (!stretched)
            {
                return TryGetCached(hwnd);
            }

            BitmapSource bmp = Imaging.CreateBitmapSourceFromHBitmap(
                dstBmp,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());

            if (IsUniformBlackOrBlank(bmp))
            {
                return TryGetCached(hwnd);
            }

            bmp.Freeze();
            CacheThumbnail(hwnd, bmp);
            return bmp;
        }
        catch
        {
            return TryGetCached(hwnd);
        }
        finally
        {
            if (oldDstObj != IntPtr.Zero && dstDc != IntPtr.Zero)
            {
                SelectObject(dstDc, oldDstObj);
            }
            if (dstBmp != IntPtr.Zero)
            {
                DeleteObject(dstBmp);
            }
            if (dstDc != IntPtr.Zero)
            {
                DeleteDC(dstDc);
            }
            if (oldSrcObj != IntPtr.Zero && srcDc != IntPtr.Zero)
            {
                SelectObject(srcDc, oldSrcObj);
            }
            if (srcBmp != IntPtr.Zero)
            {
                DeleteObject(srcBmp);
            }
            if (srcDc != IntPtr.Zero)
            {
                DeleteDC(srcDc);
            }
            if (screenDc != IntPtr.Zero)
            {
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }

    /// <summary>
    /// Captures a clean downsampled snapshot of the primary screen.
    /// Always invoke BEFORE displaying switcher/task-view overlays.
    /// </summary>
    public ImageSource? CaptureDesktopSnapshot(int maxWidth = 320, int maxHeight = 180)
    {
        if (maxWidth <= 0 || maxHeight <= 0)
        {
            return LastDesktopSnapshot;
        }

        int srcW = GetSystemMetrics(SM_CXSCREEN);
        int srcH = GetSystemMetrics(SM_CYSCREEN);
        var (targetW, targetH) = ComputeScaledSize(srcW, srcH, maxWidth, maxHeight);
        if (targetW <= 0 || targetH <= 0)
        {
            return LastDesktopSnapshot;
        }

        IntPtr screenDc = IntPtr.Zero;
        IntPtr dstDc = IntPtr.Zero;
        IntPtr dstBmp = IntPtr.Zero;
        IntPtr oldDstObj = IntPtr.Zero;

        try
        {
            screenDc = GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero)
            {
                return LastDesktopSnapshot;
            }

            dstDc = CreateCompatibleDC(screenDc);
            if (dstDc == IntPtr.Zero)
            {
                return LastDesktopSnapshot;
            }

            dstBmp = CreateCompatibleBitmap(screenDc, targetW, targetH);
            if (dstBmp == IntPtr.Zero)
            {
                return LastDesktopSnapshot;
            }

            oldDstObj = SelectObject(dstDc, dstBmp);
            SetStretchBltMode(dstDc, HALFTONE);
            SetBrushOrgEx(dstDc, 0, 0, IntPtr.Zero);

            bool stretched = StretchBlt(
                dstDc, 0, 0, targetW, targetH,
                screenDc, 0, 0, srcW, srcH,
                SRCCOPY);

            SelectObject(dstDc, oldDstObj);
            oldDstObj = IntPtr.Zero;

            if (!stretched)
            {
                return LastDesktopSnapshot;
            }

            BitmapSource bmp = Imaging.CreateBitmapSourceFromHBitmap(
                dstBmp,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());

            if (IsUniformBlackOrBlank(bmp))
            {
                return LastDesktopSnapshot;
            }

            bmp.Freeze();
            lock (_cacheLock)
            {
                _lastDesktopSnapshot = bmp;
            }
            return bmp;
        }
        catch
        {
            return LastDesktopSnapshot;
        }
        finally
        {
            if (oldDstObj != IntPtr.Zero && dstDc != IntPtr.Zero)
            {
                SelectObject(dstDc, oldDstObj);
            }
            if (dstBmp != IntPtr.Zero)
            {
                DeleteObject(dstBmp);
            }
            if (dstDc != IntPtr.Zero)
            {
                DeleteDC(dstDc);
            }
            if (screenDc != IntPtr.Zero)
            {
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }

    public void CacheThumbnail(IntPtr hwnd, ImageSource thumbnail)
    {
        if (hwnd == IntPtr.Zero || thumbnail is null)
        {
            return;
        }

        if (thumbnail is Freezable freezable && !freezable.IsFrozen && freezable.CanFreeze)
        {
            freezable.Freeze();
        }

        lock (_cacheLock)
        {
            if (_cacheMap.TryGetValue(hwnd, out var existing))
            {
                _lruList.Remove(existing);
                existing.Value = new CacheEntry(hwnd, thumbnail);
                _lruList.AddFirst(existing);
                return;
            }

            var node = new LinkedListNode<CacheEntry>(new CacheEntry(hwnd, thumbnail));
            _lruList.AddFirst(node);
            _cacheMap[hwnd] = node;

            while (_cacheMap.Count > MaxCacheEntries && _lruList.Last is not null)
            {
                var evicted = _lruList.Last;
                _lruList.RemoveLast();
                _cacheMap.Remove(evicted.Value.Hwnd);
            }
        }
    }

    public ImageSource? TryGetCached(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return null;
        }

        lock (_cacheLock)
        {
            if (!_cacheMap.TryGetValue(hwnd, out var node))
            {
                return null;
            }

            if (!ReferenceEquals(_lruList.First, node))
            {
                _lruList.Remove(node);
                _lruList.AddFirst(node);
            }

            return node.Value.Thumbnail;
        }
    }

    public bool RemoveFromCache(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return false;
        }

        lock (_cacheLock)
        {
            if (!_cacheMap.TryGetValue(hwnd, out var node))
            {
                return false;
            }

            _lruList.Remove(node);
            _cacheMap.Remove(hwnd);
            return true;
        }
    }

    public void ClearCache()
    {
        lock (_cacheLock)
        {
            _cacheMap.Clear();
            _lruList.Clear();
        }
    }

    /// <summary>
    /// Fast grid-sampling check to detect completely uniform pitch-black/blank GDI captures
    /// (common when hardware-accelerated/protected surfaces refuse PrintWindow).
    /// </summary>
    private static bool IsUniformBlackOrBlank(BitmapSource bitmap)
    {
        int w = bitmap.PixelWidth;
        int h = bitmap.PixelHeight;
        if (w <= 0 || h <= 0)
        {
            return true;
        }

        int bpp = (bitmap.Format.BitsPerPixel + 7) / 8;
        if (bpp < 3)
        {
            return false;
        }

        try
        {
            byte[] pixel = new byte[bpp];
            const int cols = 8;
            const int rows = 6;

            for (int r = 0; r < rows; r++)
            {
                int y = Math.Clamp((int)((r + 0.5) * h / rows), 0, h - 1);
                for (int c = 0; c < cols; c++)
                {
                    int x = Math.Clamp((int)((c + 0.5) * w / cols), 0, w - 1);
                    bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, bpp, 0);

                    // Bgr32/Bgra32/Rgb24: first 3 bytes are color channels
                    if (pixel[0] > 2 || pixel[1] > 2 || pixel[2] > 2)
                    {
                        return false;
                    }
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hDC, int nWidth, int nHeight);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hgdiobj);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    private static extern int SetStretchBltMode(IntPtr hdc, int mode);

    [DllImport("gdi32.dll")]
    private static extern bool SetBrushOrgEx(IntPtr hdc, int x, int y, IntPtr lppt);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool StretchBlt(
        IntPtr hdcDest,
        int xDest,
        int yDest,
        int wDest,
        int hDest,
        IntPtr hdcSrc,
        int xSrc,
        int ySrc,
        int wSrc,
        int hSrc,
        int rop);
}
