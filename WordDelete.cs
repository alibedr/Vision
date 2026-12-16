using System;
using System.Windows.Forms;

namespace Vision
{
    /// <summary>
    /// Ctrl+Backspace / Ctrl+Delete ile kelime silmenin kuralı (G64.5; arayüzden bağımsız, test edilebilir).
    /// Harf, rakam ve "_" kelimedir; boşluk ayrıdır; geri kalan her şey (/ \ . " : = - …) işarettir. Böylece
    /// <c>cd /ata0a/loglar/2026</c> satırında yol parça parça silinir (VS Code / Windows Gezgini adres çubuğu gibi).
    /// </summary>
    public static class WordEdit
    {
        private static bool IsWord(char c) { return char.IsLetterOrDigit(c) || c == '_'; }
        private static bool IsSpace(char c) { return char.IsWhiteSpace(c); }
        private static bool IsMark(char c) { return !IsWord(c) && !IsSpace(c); }

        /// <summary>
        /// Ctrl+Backspace: imlecin solunda silinecek kısmın başlangıcı. Önce boşluklar, sonra işaretler (ör. "/"), sonra
        /// kelimenin kendisi atlanır: "loglar/" tek seferde gider.
        /// </summary>
        public static int WordStartLeft(string text, int caret)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int i = Math.Max(0, Math.Min(caret, text.Length));
            while (i > 0 && IsSpace(text[i - 1])) i--;
            while (i > 0 && IsMark(text[i - 1])) i--;
            while (i > 0 && IsWord(text[i - 1])) i--;
            return i;
        }

        /// <summary>
        /// Ctrl+Delete: imlecin sağında silinecek kısmın sonu. Kelime (ya da işaret dizisi) ve ardından gelen boşluklar:
        /// "cd /ata0a" satırının başında önce "cd " gider.
        /// </summary>
        public static int WordEndRight(string text, int caret)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int i = Math.Max(0, Math.Min(caret, text.Length));
            if (i < text.Length && IsWord(text[i])) { while (i < text.Length && IsWord(text[i])) i++; }
            else if (i < text.Length && IsMark(text[i])) { while (i < text.Length && IsMark(text[i])) i++; }
            while (i < text.Length && IsSpace(text[i])) i++;
            return i;
        }

        /// <summary>
        /// Silinecek aralığı verir (başlangıç, uzunluk). Seçim varsa yalnız seçim silinir. Parola kutusunda kelime sınırı
        /// belli edilmez: imlecin solundaki / sağındaki her şey silinir (Windows'taki gibi).
        /// </summary>
        public static void Range(string text, int selStart, int selLength, bool left, bool password, out int start, out int length)
        {
            text = text ?? "";
            selStart = Math.Max(0, Math.Min(selStart, text.Length));
            if (selLength > 0)
            {
                start = selStart;
                length = Math.Min(selLength, text.Length - selStart);
                return;
            }
            if (left)
            {
                start = password ? 0 : WordStartLeft(text, selStart);
                length = selStart - start;
            }
            else
            {
                start = selStart;
                length = (password ? text.Length : WordEndRight(text, selStart)) - selStart;
            }
        }
    }

    /// <summary>
    /// Bütün metin kutularında (komut satırları, arama kutuları, pencerelerdeki alanlar) Ctrl+Backspace / Ctrl+Delete ile
    /// kelime silme (G64.5). Windows'un metin kutusu bunu kendisi yapmıyor, kutucuk gibi görünen bir karakter ekliyordu.
    /// Uygulamanın mesaj döngüsüne bir kez eklenir (Program.Main); açılan pencereler de kapsanır. Yalnız düz TextBox: terminal
    /// ekranları (RichTextBox) ve seri Ekran görünümü dışarıda kalır, oradaki tuşlar karta gider.
    /// </summary>
    internal sealed class WordDeleteFilter : IMessageFilter
    {
        private const int WM_KEYDOWN = 0x0100;
        private const int VK_BACK = 0x08;
        private const int VK_DELETE = 0x2E;

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WM_KEYDOWN) return false;
            int vk = (int)(m.WParam.ToInt64() & 0xFFFF);
            if (vk != VK_BACK && vk != VK_DELETE) return false;
            if (Control.ModifierKeys != Keys.Control) return false;   // yalnız Ctrl (Ctrl+Shift, Ctrl+Alt değil)
            var tb = Control.FromHandle(m.HWnd) as TextBox;
            if (tb == null || tb.ReadOnly || !tb.Enabled) return false;
            try
            {
                int start, length;
                bool password = tb.UseSystemPasswordChar || tb.PasswordChar != '\0';
                WordEdit.Range(tb.Text, tb.SelectionStart, tb.SelectionLength, vk == VK_BACK, password, out start, out length);
                if (length > 0)
                {
                    tb.Select(start, length);
                    tb.SelectedText = "";   // geri alınabilir (Ctrl+Z), TextChanged tetiklenir (otomatik tamamlama güncellenir)
                }
            }
            catch (Exception ex)
            {
                ErrorText.LogTechnical("kelime silme", ex);
            }
            return true;   // tuş metin kutusuna gitmez (kutucuk karakteri eklenmez)
        }
    }
}
