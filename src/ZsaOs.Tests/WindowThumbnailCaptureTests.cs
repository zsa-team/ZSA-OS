using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using ZsaOs.Shell.Services;

namespace ZsaOs.Tests;

public sealed class WindowThumbnailCaptureTests
{
    private static BitmapSource CreateDummyBitmap(byte blue = 0xC7, byte green = 0x48, byte red = 0x26)
    {
        byte[] pixels = { blue, green, red, 0xFF };
        var bmp = BitmapSource.Create(
            pixelWidth: 1,
            pixelHeight: 1,
            dpiX: 96,
            dpiY: 96,
            pixelFormat: PixelFormats.Bgr32,
            palette: null,
            pixels: pixels,
            stride: 4);
        bmp.Freeze();
        return bmp;
    }

    [Fact]
    public void ComputeScaledSize_Landscape_PreservesAspectRatioWithinBounds()
    {
        var (w, h) = WindowThumbnailCaptureService.ComputeScaledSize(1920, 1080, 320, 200);
        Assert.Equal(320, w);
        Assert.Equal(180, h);
    }

    [Fact]
    public void ComputeScaledSize_Portrait_PreservesAspectRatioWithinBounds()
    {
        var (w, h) = WindowThumbnailCaptureService.ComputeScaledSize(600, 1200, 320, 200);
        Assert.Equal(100, w);
        Assert.Equal(200, h);
    }

    [Fact]
    public void ComputeScaledSize_SmallerThanMax_DoesNotUpscale()
    {
        var (w, h) = WindowThumbnailCaptureService.ComputeScaledSize(200, 120, 320, 200);
        Assert.Equal(200, w);
        Assert.Equal(120, h);
    }

    [Fact]
    public void ComputeScaledSize_ExactBounds_ReturnsExactDimensions()
    {
        var (w, h) = WindowThumbnailCaptureService.ComputeScaledSize(320, 200, 320, 200);
        Assert.Equal(320, w);
        Assert.Equal(200, h);
    }

    [Theory]
    [InlineData(0, 100, 320, 200)]
    [InlineData(100, 0, 320, 200)]
    [InlineData(-100, 200, 320, 200)]
    [InlineData(100, -200, 320, 200)]
    [InlineData(1920, 1080, 0, 200)]
    [InlineData(1920, 1080, 320, 0)]
    [InlineData(1920, 1080, -320, 200)]
    [InlineData(1920, 1080, 320, -200)]
    public void ComputeScaledSize_ZeroOrNegative_ReturnsZeroSize(int srcW, int srcH, int maxW, int maxH)
    {
        var (w, h) = WindowThumbnailCaptureService.ComputeScaledSize(srcW, srcH, maxW, maxH);
        Assert.Equal(0, w);
        Assert.Equal(0, h);
    }

    [Fact]
    public void CaptureWindowThumbnail_ZeroHandle_ReturnsNullSafely()
    {
        var service = new WindowThumbnailCaptureService();
        ImageSource? result = service.CaptureWindowThumbnail(IntPtr.Zero);
        Assert.Null(result);
    }

    [Fact]
    public void CacheOperations_StoreLookupRemoveClear_WorkAsExpected()
    {
        var service = new WindowThumbnailCaptureService();
        var hwnd1 = new IntPtr(0x1001);
        var hwnd2 = new IntPtr(0x1002);
        var bmp1 = CreateDummyBitmap(0x10, 0x20, 0x30);
        var bmp2 = CreateDummyBitmap(0x40, 0x50, 0x60);

        Assert.Null(service.TryGetCached(hwnd1));
        Assert.Null(service.TryGetCached(IntPtr.Zero));
        Assert.False(service.RemoveFromCache(hwnd1));

        service.CacheThumbnail(hwnd1, bmp1);
        service.CacheThumbnail(hwnd2, bmp2);

        Assert.Equal(2, service.CachedCount);
        Assert.Same(bmp1, service.TryGetCached(hwnd1));
        Assert.Same(bmp2, service.TryGetCached(hwnd2));

        Assert.True(service.RemoveFromCache(hwnd1));
        Assert.Null(service.TryGetCached(hwnd1));
        Assert.Same(bmp2, service.TryGetCached(hwnd2));
        Assert.Equal(1, service.CachedCount);

        service.ClearCache();
        Assert.Equal(0, service.CachedCount);
        Assert.Null(service.TryGetCached(hwnd2));
    }

    [Fact]
    public void CacheOperations_LruEviction_CapsAtMaxCacheEntries()
    {
        var service = new WindowThumbnailCaptureService();

        // Fill cache to capacity (1..48)
        for (int i = 1; i <= WindowThumbnailCaptureService.MaxCacheEntries; i++)
        {
            service.CacheThumbnail(new IntPtr(i), CreateDummyBitmap((byte)i));
        }

        Assert.Equal(WindowThumbnailCaptureService.MaxCacheEntries, service.CachedCount);

        // Touch handle 1 so handle 2 becomes the least-recently-used entry
        Assert.NotNull(service.TryGetCached(new IntPtr(1)));

        // Insert handle 49 -> handle 2 should be evicted, handle 1 retained
        service.CacheThumbnail(new IntPtr(WindowThumbnailCaptureService.MaxCacheEntries + 1), CreateDummyBitmap(0xFF));

        Assert.Equal(WindowThumbnailCaptureService.MaxCacheEntries, service.CachedCount);
        Assert.NotNull(service.TryGetCached(new IntPtr(1)));
        Assert.Null(service.TryGetCached(new IntPtr(2)));
        Assert.NotNull(service.TryGetCached(new IntPtr(WindowThumbnailCaptureService.MaxCacheEntries + 1)));
    }
}
