using System.Text.Json.Serialization;

namespace Chatbot.Models;

/// <summary>Konuşmadaki tek bir mesaj. Alan adları Ollama'nın /api/chat biçimiyle aynıdır.</summary>
public sealed class Mesaj
{
    public const string Kullanici = "user";
    public const string Asistan = "assistant";
    public const string Sistem = "system";

    [JsonPropertyName("role")]
    public string Rol { get; set; } = Kullanici;

    [JsonPropertyName("content")]
    public string Icerik { get; set; } = "";

    public Mesaj() { }

    public Mesaj(string rol, string icerik)
    {
        Rol = rol;
        Icerik = icerik;
    }
}
