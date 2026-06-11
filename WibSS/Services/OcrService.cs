using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace WibSS.Services
{
    /// <summary>
    /// Görselden yazı çıkarma. Windows'un yerleşik OCR motorunu kullanır —
    /// ek kurulum gerektirmez, kullanıcının Windows dillerini tanır.
    /// </summary>
    public static class OcrService
    {
        public static async Task<string> RecognizeAsync(byte[] pngBytes)
        {
            var engine = OcrEngine.TryCreateFromUserProfileLanguages();
            if (engine == null)
            {
                foreach (var lang in OcrEngine.AvailableRecognizerLanguages)
                {
                    engine = OcrEngine.TryCreateFromLanguage(lang);
                    if (engine != null) break;
                }
            }
            if (engine == null)
                throw new InvalidOperationException("OCR language pack not found");

            using var ms = new MemoryStream(pngBytes);
            var decoder = await BitmapDecoder.CreateAsync(ms.AsRandomAccessStream());

            // OCR motorunun boyut sınırını aşan görselleri orantılı küçült
            uint max = OcrEngine.MaxImageDimension;
            double scale = Math.Min(1.0, Math.Min(
                (double)max / decoder.PixelWidth,
                (double)max / decoder.PixelHeight));

            var transform = new BitmapTransform();
            if (scale < 1.0)
            {
                transform.ScaledWidth = (uint)Math.Max(1, decoder.PixelWidth * scale);
                transform.ScaledHeight = (uint)Math.Max(1, decoder.PixelHeight * scale);
            }

            using var bitmap = await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
                transform, ExifOrientationMode.IgnoreExifOrientation,
                ColorManagementMode.DoNotColorManage);

            var result = await engine.RecognizeAsync(bitmap);
            return string.Join(Environment.NewLine,
                result.Lines.Select(l => l.Text)).Trim();
        }
    }
}
