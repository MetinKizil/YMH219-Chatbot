using Chatbot.Models;
using Chatbot.Services;

namespace Chatbot;

public sealed class ChatForm : Form
{
    private static readonly (string Ad, string Talimat)[] Roller =
    {
        ("Genel asistan", "Sen yardımsever bir asistansın. Kullanıcı başka bir dil kullanmadıkça Türkçe, kısa ve anlaşılır yanıt ver."),
        ("Ders asistanı (NTP)", "Sen Nesne Tabanlı Programlama dersinde C# öğreten bir ders asistanısın. Türkçe, sade ve örnekle açıkla; gerekirse kısa C# kodu ver."),
        ("Çevirmen", "Sen bir çevirmensin. Kullanıcı Türkçe yazarsa İngilizceye, İngilizce yazarsa Türkçeye çevir; yalnızca çeviriyi yaz."),
    };

    private readonly ChatServisi _servis = new();
    private readonly SohbetDeposu _depo = new();

    private readonly ComboBox _modelKutusu = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private readonly ComboBox _rolKutusu = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private readonly Button _yenileDugme = new() { Text = "↻", Width = 32, Height = 27 };
    private readonly Button _temizleDugme = new() { Text = "Geçmişi temizle", AutoSize = true };
    private readonly RichTextBox _sohbetKutusu = new()
    {
        ReadOnly = true, Dock = DockStyle.Fill, BackColor = Color.White,
        Font = new Font("Segoe UI", 10.5f), BorderStyle = BorderStyle.None, DetectUrls = false
    };
    private readonly TextBox _girisKutusu = new()
    {
        Multiline = true, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10.5f), AcceptsReturn = false
    };
    private readonly Button _gonderDugme = new() { Text = "Gönder", Dock = DockStyle.Fill };
    private readonly Label _durumEtiketi = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray, Text = "Hazır"
    };

    private CancellationTokenSource? _iptal;
    private bool Yaniyor => _iptal != null;

    public ChatForm()
    {
        Text = "Chatbot (Ollama)";
        ClientSize = new Size(760, 600);
        MinimumSize = new Size(560, 420);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);

        var ustSerit = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 8, 8, 0), WrapContents = false };
        ustSerit.Controls.Add(new Label { Text = "Model:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
        ustSerit.Controls.Add(_modelKutusu);
        ustSerit.Controls.Add(_yenileDugme);
        ustSerit.Controls.Add(new Label { Text = "Rol:", AutoSize = true, Margin = new Padding(12, 6, 4, 0) });
        ustSerit.Controls.Add(_rolKutusu);
        ustSerit.Controls.Add(_temizleDugme);
        _temizleDugme.Margin = new Padding(12, 2, 0, 0);

        var altPanel = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 108, Padding = new Padding(8), ColumnCount = 2, RowCount = 2 };
        altPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        altPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        altPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        altPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        altPanel.Controls.Add(_girisKutusu, 0, 0);
        altPanel.Controls.Add(_gonderDugme, 1, 0);
        altPanel.Controls.Add(_durumEtiketi, 0, 1);
        altPanel.SetColumnSpan(_durumEtiketi, 2);

        Controls.Add(_sohbetKutusu);
        Controls.Add(altPanel);
        Controls.Add(ustSerit);

        foreach (var (ad, _) in Roller) _rolKutusu.Items.Add(ad);
        _rolKutusu.SelectedIndex = 0;
        _servis.SistemTalimati = Roller[0].Talimat;

        _rolKutusu.SelectedIndexChanged += (_, _) =>
        {
            _servis.SistemTalimati = Roller[_rolKutusu.SelectedIndex].Talimat;
            Durum($"Rol: {Roller[_rolKutusu.SelectedIndex].Ad}");
        };
        _modelKutusu.SelectedIndexChanged += (_, _) =>
        {
            if (_modelKutusu.SelectedItem is string ad) _servis.Model = ad;
        };
        _yenileDugme.Click += async (_, _) => await ModelleriYukleAsync();
        _temizleDugme.Click += (_, _) => GecmisiTemizle();
        _gonderDugme.Click += async (_, _) => await GonderVeyaDurdurAsync();
        _girisKutusu.KeyDown += async (_, e) =>
        {
            // Enter gönderir, Shift+Enter yeni satır açar.
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                await GonderVeyaDurdurAsync();
            }
        };

        Load += async (_, _) =>
        {
            _servis.GecmisiYukle(_depo.Oku());
            GecmisiEkranaYaz();
            await ModelleriYukleAsync();
            _girisKutusu.Focus();
        };
        FormClosing += (_, _) =>
        {
            _iptal?.Cancel();
            Kaydet();
        };
    }

    private async Task ModelleriYukleAsync()
    {
        Durum("Modeller aranıyor...");
        try
        {
            List<string> modeller = await _servis.ModelleriListeleAsync();
            _modelKutusu.Items.Clear();
            foreach (string m in modeller) _modelKutusu.Items.Add(m);

            if (modeller.Count == 0)
            {
                Durum($"Yüklü model yok. Terminalde şunu çalıştırın: ollama pull {ChatServisi.VarsayilanModel}", true);
                return;
            }

            int sira = modeller.FindIndex(m => m.StartsWith(ChatServisi.VarsayilanModel, StringComparison.OrdinalIgnoreCase));
            _modelKutusu.SelectedIndex = sira >= 0 ? sira : 0;
            Durum($"{modeller.Count} model bulundu.");
        }
        catch (SohbetHatasi ex)
        {
            Durum(ex.Message, true);
        }
    }

    private async Task GonderVeyaDurdurAsync()
    {
        if (Yaniyor)
        {
            _iptal!.Cancel(); // yanıt sürerken buton "Durdur" işlevindedir
            return;
        }

        string metin = _girisKutusu.Text.Trim();
        if (metin.Length == 0) return;

        if (metin.Equals("/temizle", StringComparison.OrdinalIgnoreCase))
        {
            _girisKutusu.Clear();
            GecmisiTemizle();
            return;
        }

        _girisKutusu.Clear();
        Yaz("Sen", Color.FromArgb(0, 102, 204), metin);
        Yaz("Bot", Color.FromArgb(34, 139, 34), "");

        _iptal = new CancellationTokenSource();
        _gonderDugme.Text = "Durdur";
        _rolKutusu.Enabled = _modelKutusu.Enabled = _temizleDugme.Enabled = false;
        Durum($"{_servis.Model} yazıyor...");

        try
        {
            await _servis.GonderAsync(metin, parca => Ekle(parca), _iptal.Token);
            _sohbetKutusu.AppendText("\n\n");
            Kaydet();
            Durum("Hazır");
        }
        catch (OperationCanceledException)
        {
            _sohbetKutusu.AppendText("\n[durduruldu]\n\n");
            Durum("Yanıt durduruldu.");
        }
        catch (SohbetHatasi ex)
        {
            HataYaz(ex.Message);
            Durum(ex.Message, true);
        }
        finally
        {
            _iptal.Dispose();
            _iptal = null;
            _gonderDugme.Text = "Gönder";
            _rolKutusu.Enabled = _modelKutusu.Enabled = _temizleDugme.Enabled = true;
            _girisKutusu.Focus();
        }
    }

    private void GecmisiTemizle()
    {
        if (Yaniyor) return;
        _servis.GecmisiTemizle();
        _depo.Sil();
        _sohbetKutusu.Clear();
        Durum("Geçmiş temizlendi.");
    }

    private void Kaydet()
    {
        try { _depo.Kaydet(_servis.Gecmis); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Durum("Geçmiş dosyaya yazılamadı: " + ex.Message, true);
        }
    }

    private void GecmisiEkranaYaz()
    {
        foreach (Mesaj m in _servis.Gecmis)
        {
            if (m.Rol == Mesaj.Kullanici)
                Yaz("Sen", Color.FromArgb(0, 102, 204), m.Icerik + "\n\n");
            else
                Yaz("Bot", Color.FromArgb(34, 139, 34), m.Icerik + "\n\n");
        }
    }

    // Konuşmacı adını renkli-kalın, metni normal yazar.
    private void Yaz(string kim, Color renk, string metin)
    {
        _sohbetKutusu.SelectionStart = _sohbetKutusu.TextLength;
        _sohbetKutusu.SelectionFont = new Font(_sohbetKutusu.Font, FontStyle.Bold);
        _sohbetKutusu.SelectionColor = renk;
        _sohbetKutusu.AppendText(kim + ": ");
        _sohbetKutusu.SelectionFont = _sohbetKutusu.Font;
        _sohbetKutusu.SelectionColor = Color.Black;
        _sohbetKutusu.AppendText(metin);
        if (metin.Length > 0 && !metin.EndsWith('\n')) _sohbetKutusu.AppendText("\n\n");
        Kaydir();
    }

    private void Ekle(string parca)
    {
        _sohbetKutusu.SelectionStart = _sohbetKutusu.TextLength;
        _sohbetKutusu.SelectionColor = Color.Black;
        _sohbetKutusu.AppendText(parca);
        Kaydir();
    }

    private void HataYaz(string mesaj)
    {
        _sohbetKutusu.SelectionStart = _sohbetKutusu.TextLength;
        _sohbetKutusu.SelectionColor = Color.Firebrick;
        _sohbetKutusu.AppendText("[Hata] " + mesaj + "\n\n");
        Kaydir();
    }

    private void Kaydir()
    {
        _sohbetKutusu.SelectionStart = _sohbetKutusu.TextLength;
        _sohbetKutusu.ScrollToCaret();
    }

    private void Durum(string metin, bool hata = false)
    {
        _durumEtiketi.Text = metin;
        _durumEtiketi.ForeColor = hata ? Color.Firebrick : Color.DimGray;
    }
}
