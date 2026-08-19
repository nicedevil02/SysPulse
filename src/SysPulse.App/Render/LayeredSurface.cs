using System.Runtime.InteropServices;
using SysPulse.App.Native;

namespace SysPulse.App.Render;

/// <summary>
/// High-performance shared Win32 layered rendering engine utilizing top-down 32-bit DIB sections
/// and UpdateLayeredWindow with alpha premultiplication.
/// </summary>
public sealed class LayeredSurface : IDisposable
{
    private readonly nint _hwnd;
    private nint _hdcScreen;
    private nint _hdcMem;
    private nint _hBitmap;
    private nint _oldBitmap;
    private unsafe uint* _pBits;
    private int _width;
    private int _height;

    public nint HdcMem => _hdcMem;
    public int Width => _width;
    public int Height => _height;
    public unsafe uint* PixelBuffer => _pBits;

    public LayeredSurface(nint hwnd)
    {
        _hwnd = hwnd;
        _hdcScreen = Win32.GetDC(0);
        _hdcMem = Win32Gdi.CreateCompatibleDC(_hdcScreen);
    }

    public unsafe void EnsureSize(int width, int height)
    {
        if (_width == width && _height == height && _hBitmap != 0)
        {
            return;
        }

        CleanupBuffer();

        _width = Math.Max(1, width);
        _height = Math.Max(1, height);

        var bmi = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = _width,
                biHeight = -_height, // top-down DIB
                biPlanes = 1,
                biBitCount = 32,
                biCompression = BITMAPINFOHEADER.BI_RGB
            }
        };

        _hBitmap = Win32Gdi.CreateDIBSection(_hdcScreen, in bmi, Win32Gdi.DIB_RGB_COLORS, out nint ppvBits, 0, 0);
        _pBits = (uint*)ppvBits;
        _oldBitmap = Win32Gdi.SelectObject(_hdcMem, _hBitmap);
    }

    public unsafe void Clear(uint bgraColor = 0)
    {
        if (_pBits == null) return;
        int totalPixels = _width * _height;

        if (bgraColor == 0)
        {
            NativeMemory.Clear(_pBits, (nuint)(totalPixels * sizeof(uint)));
        }
        else
        {
            for (int i = 0; i < totalPixels; i++)
            {
                _pBits[i] = bgraColor;
            }
        }
    }

    /// <summary>
    /// Performs in-place alpha premultiplication and updates the layered window surface.
    /// </summary>
    public unsafe void Present(int screenX, int screenY)
    {
        if (_pBits == null || _hwnd == 0) return;

        int totalPixels = _width * _height;

        // Final premultiply pass: RGB * A / 255
        for (int i = 0; i < totalPixels; i++)
        {
            uint pixel = _pBits[i];
            uint a = (pixel >> 24) & 0xFF;

            if (a == 0)
            {
                _pBits[i] = 0;
            }
            else if (a < 255)
            {
                uint b = (pixel & 0xFF);
                uint g = ((pixel >> 8) & 0xFF);
                uint r = ((pixel >> 16) & 0xFF);

                b = (b * a + 127) / 255;
                g = (g * a + 127) / 255;
                r = (r * a + 127) / 255;

                _pBits[i] = b | (g << 8) | (r << 16) | (a << 24);
            }
        }

        var ptDst = new POINT(screenX, screenY);
        var size = new SIZE(_width, _height);
        var ptSrc = new POINT(0, 0);

        var blend = new BLENDFUNCTION
        {
            BlendOp = BLENDFUNCTION.AC_SRC_OVER,
            BlendFlags = 0,
            SourceConstantAlpha = 255,
            AlphaFormat = BLENDFUNCTION.AC_SRC_ALPHA
        };

        Win32Gdi.UpdateLayeredWindow(
            _hwnd,
            _hdcScreen,
            in ptDst,
            in size,
            _hdcMem,
            in ptSrc,
            0,
            in blend,
            Win32Gdi.ULW_ALPHA);
    }

    private void CleanupBuffer()
    {
        if (_oldBitmap != 0)
        {
            Win32Gdi.SelectObject(_hdcMem, _oldBitmap);
            _oldBitmap = 0;
        }

        if (_hBitmap != 0)
        {
            Win32Gdi.DeleteObject(_hBitmap);
            _hBitmap = 0;
        }

        unsafe
        {
            _pBits = null;
        }
    }

    public void Dispose()
    {
        CleanupBuffer();

        if (_hdcMem != 0)
        {
            Win32Gdi.DeleteDC(_hdcMem);
            _hdcMem = 0;
        }

        if (_hdcScreen != 0)
        {
            Win32.ReleaseDC(0, _hdcScreen);
            _hdcScreen = 0;
        }
    }
}
