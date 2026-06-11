using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace WibSS.Services
{
    /// <summary>
    /// Ekran görüntüsünü catbox.moe'ya yükler ve kalıcı, paylaşılabilir
    /// bağlantıyı döndürür. Fotoğraf → link, bu kadar basit.
    /// </summary>
    public static class ShareService
    {
        private const string ApiUrl = "https://catbox.moe/user/api.php";

        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("WibSS/1.1");
            return c;
        }

        /// <param name="pngBytes">PNG verisi.</param>
        /// <returns>Paylaşılabilir https bağlantısı.</returns>
        public static async Task<string> UploadAsync(byte[] pngBytes)
        {
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent("fileupload"), "reqtype");

            var file = new ByteArrayContent(pngBytes);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(file, "fileToUpload", "WibSS.png");

            using var resp = await Http.PostAsync(ApiUrl, form).ConfigureAwait(false);
            var body = (await resp.Content.ReadAsStringAsync().ConfigureAwait(false)).Trim();

            if (!resp.IsSuccessStatusCode ||
                !body.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(body) ? resp.StatusCode.ToString() : body);
            }
            return body;
        }
    }
}
