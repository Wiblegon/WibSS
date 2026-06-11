using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SharpGen.Runtime;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace WibSS.Services
{
    public sealed class CaptureResult : IDisposable
    {
        public Bitmap Bitmap { get; }
        /// <summary>Sanal ekranın (tüm monitörlerin) piksel cinsinden sınırları.</summary>
        public Rectangle VirtualBounds { get; }

        public CaptureResult(Bitmap bitmap, Rectangle bounds)
        {
            Bitmap = bitmap;
            VirtualBounds = bounds;
        }

        public void Dispose() => Bitmap.Dispose();
    }

    /// <summary>
    /// Ekranı yakalar. Her monitör için önce DXGI Desktop Duplication dener
    /// (tam ekran oyunları da yakalayabilen yöntem); monitör başına başarısız
    /// olursa o monitör GDI ile doldurulur. DXGI tümden kullanılamazsa
    /// (örn. kilit ekranı) tamamen GDI'ya düşülür.
    ///
    /// Önemli: Bazı sürücüler ekran güncellenmediğinde "başarılı" ama BOŞ (siyah)
    /// kare döndürür. Bu yüzden karenin gerçekten görüntü içerdiği doğrulanır
    /// (LastPresentTime + piksel örneklemesi), içermiyorsa GDI kullanılır.
    /// </summary>
    public static class CaptureService
    {
        public static CaptureResult Capture()
        {
            var vb = SystemInformation.VirtualScreen;
            Bitmap bmp;
            try
            {
                bmp = CaptureDxgi(vb);
            }
            catch
            {
                bmp = new Bitmap(vb.Width, vb.Height, PixelFormat.Format32bppArgb);
                FillRegionGdi(bmp, vb, vb);
            }

            if (SettingsService.Current.ModCaptureCursor)
                DrawCursor(bmp, vb);

            return new CaptureResult(bmp, vb);
        }

        // ---------- Fare imleci ----------

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct CURSORINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hCursor;
            public POINT ptScreenPos;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ICONINFO
        {
            public bool fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }

        private const int CURSOR_SHOWING = 0x0001;
        private const int DI_NORMAL = 0x0003;

        [DllImport("user32.dll")]
        private static extern bool GetCursorInfo(ref CURSORINFO pci);

        [DllImport("user32.dll")]
        private static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);

        [DllImport("user32.dll")]
        private static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr hIcon,
            int cxWidth, int cyHeight, int istepIfAniCur, IntPtr hbrFlickerFreeDraw, int diFlags);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        /// <summary>Fare imlecini, ekrandaki konumuna denk gelecek şekilde görüntüye çizer.</summary>
        private static void DrawCursor(Bitmap bmp, Rectangle vb)
        {
            try
            {
                var ci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
                if (!GetCursorInfo(ref ci) || ci.flags != CURSOR_SHOWING) return;

                int hotX = 0, hotY = 0;
                if (GetIconInfo(ci.hCursor, out var ii))
                {
                    hotX = ii.xHotspot;
                    hotY = ii.yHotspot;
                    if (ii.hbmMask != IntPtr.Zero) DeleteObject(ii.hbmMask);
                    if (ii.hbmColor != IntPtr.Zero) DeleteObject(ii.hbmColor);
                }

                using var g = Graphics.FromImage(bmp);
                IntPtr hdc = g.GetHdc();
                try
                {
                    DrawIconEx(hdc,
                        ci.ptScreenPos.X - hotX - vb.Left,
                        ci.ptScreenPos.Y - hotY - vb.Top,
                        ci.hCursor, 0, 0, 0, IntPtr.Zero, DI_NORMAL);
                }
                finally
                {
                    g.ReleaseHdc(hdc);
                }
            }
            catch { /* imleç çizilemezse görüntü imleçsiz kalır */ }
        }

        // ---------- GDI ----------

        /// <summary>Sanal ekranın belirli bir bölgesini GDI ile composite'e kopyalar.</summary>
        private static void FillRegionGdi(Bitmap composite, Rectangle region, Rectangle vb)
        {
            using var g = Graphics.FromImage(composite);
            g.CopyFromScreen(region.Left, region.Top,
                region.Left - vb.Left, region.Top - vb.Top, region.Size,
                CopyPixelOperation.SourceCopy | CopyPixelOperation.CaptureBlt);
        }

        // ---------- DXGI Desktop Duplication ----------

        private static Bitmap CaptureDxgi(Rectangle vb)
        {
            var composite = new Bitmap(vb.Width, vb.Height, PixelFormat.Format32bppArgb);
            bool anyOutput = false;

            try
            {
                using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();

                for (uint a = 0; factory.EnumAdapters1(a, out IDXGIAdapter1 adapter).Success; a++)
                {
                    using (adapter)
                    {
                        for (uint o = 0; adapter.EnumOutputs(o, out IDXGIOutput output).Success; o++)
                        {
                            using (output)
                            {
                                anyOutput = true;
                                var dc = output.Description.DesktopCoordinates;
                                var outRect = new Rectangle(dc.Left, dc.Top,
                                    dc.Right - dc.Left, dc.Bottom - dc.Top);
                                try
                                {
                                    CaptureOutput(adapter, output, vb, composite);
                                }
                                catch
                                {
                                    // Bu monitör DXGI veremedi: bölgesini GDI ile doldur
                                    FillRegionGdi(composite, outRect, vb);
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                composite.Dispose();
                throw;
            }

            if (!anyOutput)
            {
                composite.Dispose();
                throw new InvalidOperationException("DXGI çıkışı bulunamadı.");
            }
            return composite;
        }

        private static void CaptureOutput(IDXGIAdapter1 adapter, IDXGIOutput output,
            Rectangle vb, Bitmap composite)
        {
            var desc = output.Description;
            if (desc.Rotation != ModeRotation.Identity && desc.Rotation != ModeRotation.Unspecified)
                throw new NotSupportedException("Döndürülmüş ekran desteklenmiyor.");

            var result = D3D11.D3D11CreateDevice(adapter, DriverType.Unknown,
                DeviceCreationFlags.BgraSupport, null, out ID3D11Device? device);
            if (result.Failure || device == null)
                throw new InvalidOperationException("D3D11 aygıtı oluşturulamadı.");

            using (device)
            using (var context = device.ImmediateContext)
            using (var output1 = output.QueryInterface<IDXGIOutput1>())
            using (var duplication = output1.DuplicateOutput(device))
            {
                const int maxAttempts = 3;
                for (int attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    var acquire = duplication.AcquireNextFrame(100,
                        out OutduplFrameInfo info, out IDXGIResource? resource);

                    if (acquire == Vortice.DXGI.ResultCode.WaitTimeout || resource == null)
                    {
                        if (acquire.Failure && acquire != Vortice.DXGI.ResultCode.WaitTimeout)
                            throw new InvalidOperationException("Kare alınamadı: " + acquire);
                        if (attempt == maxAttempts)
                            throw new InvalidOperationException("Masaüstü karesi gelmedi.");
                        continue;
                    }

                    try
                    {
                        if (TryReadFrame(device, context, resource, info, vb, desc, composite))
                            return;
                        // Boş kare geldi: bırak ve yeni kare bekle
                    }
                    finally
                    {
                        resource.Dispose();
                        duplication.ReleaseFrame();
                    }
                }
                throw new InvalidOperationException("DXGI geçerli bir görüntü vermedi.");
            }
        }

        /// <summary>Kareyi okur; gerçekten görüntü içeriyorsa composite'e işler ve true döner.</summary>
        private static bool TryReadFrame(ID3D11Device device, ID3D11DeviceContext context,
            IDXGIResource resource, OutduplFrameInfo info, Rectangle vb,
            OutputDescription desc, Bitmap composite)
        {
            using var tex = resource.QueryInterface<ID3D11Texture2D>();
            var texDesc = tex.Description;

            var stagingDesc = new Texture2DDescription
            {
                Width = texDesc.Width,
                Height = texDesc.Height,
                MipLevels = 1,
                ArraySize = 1,
                Format = texDesc.Format,
                SampleDescription = new SampleDescription(1, 0),
                Usage = ResourceUsage.Staging,
                BindFlags = BindFlags.None,
                CPUAccessFlags = CpuAccessFlags.Read,
                MiscFlags = ResourceOptionFlags.None
            };

            using var staging = device.CreateTexture2D(stagingDesc);
            context.CopyResource(staging, tex);

            var mapped = context.Map(staging, 0, MapMode.Read);
            try
            {
                int w = (int)texDesc.Width;
                int h = (int)texDesc.Height;

                // Sunulmuş bir kare değilse içerik şüphelidir: piksellerden doğrula
                bool trusted = info.LastPresentTime != 0;
                if (!trusted && !HasNonBlackPixel(mapped.DataPointer, (int)mapped.RowPitch, w, h))
                    return false;

                using var outBmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
                var data = outBmp.LockBits(new Rectangle(0, 0, w, h),
                    ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                try
                {
                    int rowBytes = w * 4;
                    var buffer = new byte[rowBytes];
                    for (int y = 0; y < h; y++)
                    {
                        IntPtr src = IntPtr.Add(mapped.DataPointer, y * (int)mapped.RowPitch);
                        IntPtr dst = IntPtr.Add(data.Scan0, y * data.Stride);
                        Marshal.Copy(src, buffer, 0, rowBytes);
                        Marshal.Copy(buffer, 0, dst, rowBytes);
                    }
                }
                finally
                {
                    outBmp.UnlockBits(data);
                }

                using var g = Graphics.FromImage(composite);
                g.DrawImage(outBmp,
                    desc.DesktopCoordinates.Left - vb.Left,
                    desc.DesktopCoordinates.Top - vb.Top);
                return true;
            }
            finally
            {
                context.Unmap(staging, 0);
            }
        }

        /// <summary>Görüntüde siyah olmayan en az bir piksel var mı? (seyrek örnekleme)</summary>
        private static bool HasNonBlackPixel(IntPtr data, int rowPitch, int w, int h)
        {
            int stepX = Math.Max(1, w / 48);
            int stepY = Math.Max(1, h / 48);
            for (int y = 0; y < h; y += stepY)
            {
                IntPtr row = IntPtr.Add(data, y * rowPitch);
                for (int x = 0; x < w; x += stepX)
                {
                    int v = Marshal.ReadInt32(row, x * 4);
                    if ((v & 0xFF) > 16 || ((v >> 8) & 0xFF) > 16 || ((v >> 16) & 0xFF) > 16)
                        return true;
                }
            }
            return false;
        }
    }
}
