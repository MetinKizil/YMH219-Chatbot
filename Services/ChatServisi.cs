using System.Net;
using System.Text;
using System.Text.Json;
using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>Kullanıcıya doğrudan gösterilebilecek mesaj taşıyan sohbet hatası.</summary>
public class SohbetHatasi : Exception
{
    public SohbetHatasi(string mesaj, Exception? neden = null) : base(mesaj, neden) { }
}

/// <summary>
/// Yerel Ollama sunucusu ile sohbet eder: konuşma geçmişini tutar, her istekte
/// geçmişi modele gönderir ve yanıtı parça parça (akış olarak) iletir.
/// </summary>
public sealed class ChatServisi : IDisposable
{
    public const string VarsayilanAdres = "http://localhost:11434/";
    public const string VarsayilanModel = "gemma3:4b";
    public const int BaglamMesajSiniri = 40; // modele en fazla son 40 mesaj gönderilir

    private readonly HttpClient _istemci;
    private readonly List<Mesaj> _gecmis = new();

    public string Model { get; set; } = VarsayilanModel;
    public string SistemTalimati { get; set; } = "";
    public IReadOnlyList<Mesaj> Gecmis => _gecmis;

    public ChatServisi(string adres = VarsayilanAdres)
    {
        // Zaman aşımı yok: ilk istekte model belleğe yüklenirken bekleme uzayabilir, iptal kullanıcıdadır.
        _istemci = new HttpClient { BaseAddress = new Uri(adres), Timeout = Timeout.InfiniteTimeSpan };
    }

    public void GecmisiTemizle() => _gecmis.Clear();

    public void GecmisiYukle(IEnumerable<Mesaj> mesajlar)
    {
        _gecmis.Clear();
        _gecmis.AddRange(mesajlar.Where(m => m.Rol is Mesaj.Kullanici or Mesaj.Asistan));
    }

    /// <summary>Sunucuda yüklü modellerin adlarını döndürür.</summary>
    public async Task<List<string>> ModelleriListeleAsync(CancellationToken iptal = default)
    {
        try
        {
            using HttpResponseMessage yanit = await _istemci.GetAsync("api/tags", iptal);
            yanit.EnsureSuccessStatusCode();
            using JsonDocument belge = JsonDocument.Parse(await yanit.Content.ReadAsStringAsync(iptal));
            return belge.RootElement.GetProperty("models").EnumerateArray()
                .Select(m => m.GetProperty("name").GetString() ?? "")
                .Where(ad => ad.Length > 0)
                .ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException)
        {
            throw new SohbetHatasi(BaglantiMesaji(), ex);
        }
    }

    /// <summary>
    /// Kullanıcı mesajını geçmişe ekler, modele gönderir ve yanıtı <paramref name="parca"/>
    /// ile akıtır. Başarısız olursa kullanıcı mesajı geçmişten geri alınır.
    /// </summary>
    public async Task<string> GonderAsync(string metin, Action<string>? parca = null, CancellationToken iptal = default)
    {
        metin = metin.Trim();
        if (metin.Length == 0)
            throw new SohbetHatasi("Bir mesaj yazın.");
        if (string.IsNullOrWhiteSpace(Model))
            throw new SohbetHatasi("Bir model seçin.");

        _gecmis.Add(new Mesaj(Mesaj.Kullanici, metin));
        try
        {
            string yanit = await YanitiAlAsync(parca, iptal);
            _gecmis.Add(new Mesaj(Mesaj.Asistan, yanit));
            return yanit;
        }
        catch
        {
            _gecmis.RemoveAt(_gecmis.Count - 1);
            throw;
        }
    }

    private async Task<string> YanitiAlAsync(Action<string>? parca, CancellationToken iptal)
    {
        string govde = IstekGovdesiOlustur();
        using var istek = new HttpRequestMessage(HttpMethod.Post, "api/chat")
        {
            Content = new StringContent(govde, Encoding.UTF8, "application/json")
        };

        try
        {
            using HttpResponseMessage yanit = await _istemci.SendAsync(istek, HttpCompletionOption.ResponseHeadersRead, iptal);
            if (yanit.StatusCode == HttpStatusCode.NotFound)
                throw new SohbetHatasi($"'{Model}' modeli bulunamadı. Terminalde şunu çalıştırın: ollama pull {Model}");
            if (!yanit.IsSuccessStatusCode)
                throw new SohbetHatasi($"Sunucu hata döndürdü (HTTP {(int)yanit.StatusCode}).");

            // Yanıt, satır satır JSON (NDJSON) olarak akar.
            var tam = new StringBuilder();
            using var okuyucu = new StreamReader(await yanit.Content.ReadAsStreamAsync(iptal), Encoding.UTF8);
            string? satir;
            while ((satir = await okuyucu.ReadLineAsync(iptal)) != null)
            {
                if (satir.Length == 0) continue;
                string? parcaMetni = SatiriCozumle(satir, out bool bitti);
                if (!string.IsNullOrEmpty(parcaMetni))
                {
                    tam.Append(parcaMetni);
                    parca?.Invoke(parcaMetni);
                }
                if (bitti) break;
            }

            string sonuc = tam.ToString().Trim();
            if (sonuc.Length == 0)
                throw new SohbetHatasi("Model boş yanıt döndürdü.");
            return sonuc;
        }
        catch (HttpRequestException ex)
        {
            throw new SohbetHatasi(BaglantiMesaji(), ex);
        }
        catch (IOException ex)
        {
            throw new SohbetHatasi("Sunucuyla bağlantı yanıt sırasında koptu.", ex);
        }
    }

    private string IstekGovdesiOlustur()
    {
        var mesajlar = new List<Mesaj>();
        if (!string.IsNullOrWhiteSpace(SistemTalimati))
            mesajlar.Add(new Mesaj(Mesaj.Sistem, SistemTalimati));
        mesajlar.AddRange(_gecmis.Skip(Math.Max(0, _gecmis.Count - BaglamMesajSiniri)));

        return JsonSerializer.Serialize(new { model = Model, messages = mesajlar, stream = true });
    }

    // Satır örneği: {"message":{"role":"assistant","content":"Mer"},"done":false}
    public static string? SatiriCozumle(string satir, out bool bitti)
    {
        bitti = false;
        try
        {
            using JsonDocument belge = JsonDocument.Parse(satir);
            JsonElement kok = belge.RootElement;

            if (kok.TryGetProperty("error", out JsonElement hata))
                throw new SohbetHatasi("Model hatası: " + hata.GetString());

            bitti = kok.TryGetProperty("done", out JsonElement d) && d.ValueKind == JsonValueKind.True;
            return kok.TryGetProperty("message", out JsonElement m) && m.TryGetProperty("content", out JsonElement c)
                ? c.GetString()
                : null;
        }
        catch (JsonException ex)
        {
            throw new SohbetHatasi("Sunucunun yanıtı anlaşılamadı.", ex);
        }
    }

    private string BaglantiMesaji() =>
        $"Ollama'ya ulaşılamadı ({_istemci.BaseAddress}). Ollama'nın kurulu ve çalışıyor olduğundan emin olun.";

    public void Dispose() => _istemci.Dispose();
}
