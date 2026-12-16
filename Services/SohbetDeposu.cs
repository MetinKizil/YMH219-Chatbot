using System.Text.Json;
using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>Sohbet geçmişini JSON dosyasına yazar ve geri okur.</summary>
public sealed class SohbetDeposu
{
    private static readonly JsonSerializerOptions Secenekler = new() { WriteIndented = true };

    public string DosyaYolu { get; }

    public SohbetDeposu(string? dosyaYolu = null)
    {
        DosyaYolu = dosyaYolu ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YMH219-Chatbot", "sohbet.json");
    }

    public void Kaydet(IEnumerable<Mesaj> mesajlar)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DosyaYolu)!);
        File.WriteAllText(DosyaYolu, JsonSerializer.Serialize(mesajlar, Secenekler));
    }

    /// <summary>Dosya yoksa ya da bozuksa boş liste döndürür; uygulama açılışta çökmez.</summary>
    public List<Mesaj> Oku()
    {
        try
        {
            if (!File.Exists(DosyaYolu)) return new List<Mesaj>();
            return JsonSerializer.Deserialize<List<Mesaj>>(File.ReadAllText(DosyaYolu)) ?? new List<Mesaj>();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new List<Mesaj>();
        }
    }

    public void Sil()
    {
        try { File.Delete(DosyaYolu); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
