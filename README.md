# YMH219-Chatbot

**Ad Soyad:** Muhammed Metin Kızıl  
**Öğrenci No:** 250541038  
**Ders:** Nesne Tabanlı Programlama (YMH 219) – Ek Uygulama Ödevi: LLM ile Sohbet Botu

Windows Forms (C# / .NET 8) ile yazılmış, bilgisayarda yerel çalışan bir büyük dil modeliyle
(**Ollama + gemma3:4b**) sohbet eden masaüstü uygulaması. Konuşma geçmişi tutulduğu için bot önceki
mesajların bağlamını korur.

## Model tercihi

**Yerel model (Ollama)** kullanılmıştır. İnternet ve API anahtarı gerekmez, tamamen ücretsizdir;
bu yüzden depoda gizli bilgi yoktur. Varsayılan model `gemma3:4b`; denemelerde `llama3.2` (3B) ile Türkçe yanıtlar çok bozuk çıktığı için
bu model seçildi. İsterseniz arayüzden yüklü başka bir model seçilebilir.

## Kullanılan teknolojiler

- C# / .NET 8, Windows Forms
- `HttpClient` ile POST isteği (`/api/chat`) ve akış (streaming) okuma
- `async/await`, `CancellationToken`
- `System.Text.Json` ile JSON gövde hazırlama ve çözümleme
- Ek NuGet paketi yoktur

## Kurulum ve çalıştırma

1. [Ollama](https://ollama.com/download)'yı kurun (Windows).
2. Modeli indirin (yaklaşık 3,3 GB):
   ```
   ollama pull gemma3:4b
   ```
3. Ollama arka planda çalışır durumda olmalı (kurulumdan sonra kendiliğinden başlar; kontrol: `ollama list`).
4. Projeyi çalıştırın:
   ```
   dotnet run
   ```
   ya da `YMH219-Chatbot.csproj` dosyasını Visual Studio'da açıp **F5** ile başlatın.

## Temel özellikler

- Mesaj yazıp **Enter** ile gönderme (Shift+Enter yeni satır); bot yanıtı yazıldıkça ekranda akar.
- **Konuşma geçmişi** her istekte modele gönderilir (son 40 mesaj), böylece bağlam korunur.
- Servise erişilemezse, model yüklü değilse ya da model hata verirse anlaşılır mesaj gösterilir; uygulama çökmez.
  Başarısız istekte yazılan mesaj geçmişten geri alınır, bağlam bozulmaz.
- **Durdur:** yanıt sürerken buton "Durdur"a döner, yanıtı yarıda keser.
- İsteğe bağlı geliştirmeler:
  - **Rol / sistem talimatı:** Genel asistan, Ders asistanı (NTP), Çevirmen
  - **Model seçimi:** Ollama'da yüklü modeller listelenir (↻ ile yenilenir)
  - **Geçmişi temizleme:** düğme ya da `/temizle` komutu
  - **Geçmişi dosyaya kaydetme/okuma:** her yanıttan sonra `%LocalAppData%\YMH219-Chatbot\sohbet.json`
    dosyasına yazılır, uygulama açılırken geri okunur

## Kod yapısı

| Dosya | Görev |
|---|---|
| `Models/Mesaj.cs` | Tek bir mesaj (rol + içerik); Ollama'nın JSON alan adlarıyla uyumlu |
| `Services/ChatServisi.cs` | Sohbet mantığı: geçmiş, istek gövdesi, akışlı yanıt okuma, hata yönetimi |
| `Services/SohbetDeposu.cs` | Geçmişi JSON dosyasına kaydeder/okur |
| `ChatForm.cs` | Arayüz; yalnızca `ChatServisi`'ni kullanır |

## Ekran görüntüleri

**Bağlamı koruyan sohbet** (bot, önceki mesajdan adı hatırlıyor):

![Sohbet](screenshots/sohbet.png)

**Rol seçimi** (Çevirmen rolü):

![Çevirmen rolü](screenshots/cevirmen-rolu.png)

## Bilinen sınırlamalar

- Ollama kurulu ve çalışır olmalı; model ilk kez yüklenirken ilk yanıt birkaç saniye gecikebilir.
- Yanıt kalitesi ve Türkçe başarısı küçük (4B) bir model olduğu için sınırlıdır.
- Bağlam için yalnızca son 40 mesaj modele gönderilir; çok uzun sohbetlerde eski mesajlar unutulur.
- Ollama adresi `http://localhost:11434` olarak sabittir (arayüzden değiştirilemez).
- Yanıt metni düz yazı olarak gösterilir; Markdown biçimlendirmesi (kalın, kod bloğu vb.) çözülmez.
