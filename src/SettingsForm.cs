// Countdown v1.0
// © 2026 Ekardis. Tüm hakları saklıdır.
// Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Countdown
{
    // Tus kombinasyonu yakalayan kutu: tiklayip tusa basin, Delete/Backspace ile temizleyin
    class HotkeyBox : TextBox
    {
        public HotkeyBox()
        {
            ReadOnly = true;
            BackColor = SystemColors.Window;
            ShortcutsEnabled = false;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Tab && (keyData & Keys.Modifiers) == Keys.None) return base.ProcessCmdKey(ref msg, keyData);
            if (key == Keys.Escape || key == Keys.Enter) return base.ProcessCmdKey(ref msg, keyData);
            if (key == Keys.Back || key == Keys.Delete)
            {
                Text = "";
                return true;
            }
            if (!Hotkeys.IsModifierOnly(keyData))
            {
                Text = Hotkeys.Format(keyData);
                return true;
            }
            return true;
        }
    }

    class SettingsForm : Form
    {
        const int COL_LABEL = 0, COL_DUR = 1, COL_HK = 2, COL_LCOLOR = 3, COL_LBOLD = 4, COL_DCOLOR = 5, COL_DBOLD = 6;

        static readonly Color DefaultText = Color.FromArgb(235, 235, 235);
        static readonly Color PreviewBack = Color.FromArgb(18, 18, 20);

        readonly DataGridView grid;
        readonly NumericUpDown numBgOp, numLabelOp, numDigitOp, numScale, numBtn, numCols, numWarn, numRed, numBlink, numFontSize;
        readonly CheckBox chkSound, chkDays, chkHours, chkLock, chkClick;
        readonly ComboBox cmbFont, cmbDigitFont, cmbWarnSound, cmbFinishSound;
        readonly PreviewPanel preview;
        readonly HotkeyBox hkReset, hkToggle;
        readonly int[] customColors;
        Font boldFont, previewFont;
        DigitFace previewFace;

        // Sayac yazi tipi secenegi ("" = dijital 7 segment)
        class FontChoice
        {
            public readonly string Name, Display;
            public FontChoice(string name, string display) { Name = name; Display = display; }
            public override string ToString() { return Display; }
        }

        class PreviewPanel : Panel
        {
            public PreviewPanel()
            {
                DoubleBuffered = true;
                SetStyle(ControlStyles.ResizeRedraw, true);
            }
        }

        public SettingsForm(AppConfig cfg)
        {
            Text = AppInfo.Title + " - Ayarlar";
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            TopMost = true;
            ClientSize = new Size(720, 580);

            customColors = new int[]
            {
                ToBgr(Color.FromArgb(255, 60, 60)), ToBgr(Color.FromArgb(255, 176, 40)), ToBgr(Color.FromArgb(255, 230, 60)),
                ToBgr(Color.FromArgb(70, 220, 110)), ToBgr(Color.FromArgb(0, 220, 255)), ToBgr(Color.FromArgb(80, 140, 255)),
                ToBgr(Color.FromArgb(200, 90, 255)), ToBgr(Color.FromArgb(255, 110, 200)), ToBgr(Color.White),
            };

            TabControl tabs = new TabControl();
            tabs.Location = new Point(10, 10);
            tabs.Size = new Size(700, 520);
            Controls.Add(tabs);

            TabPage tTimers = NewTab(tabs, "Sayaçlar");
            TabPage tLook = NewTab(tabs, "Görünüm");
            TabPage tSound = NewTab(tabs, "Ses");
            TabPage tGeneral = NewTab(tabs, "Genel");

            // ================= Sayaclar =================
            grid = new DataGridView();
            grid.Location = new Point(10, 10);
            grid.Size = new Size(670, 380);
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.MultiSelect = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.BackgroundColor = SystemColors.Window;
            grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;

            AddTextCol("Etiket", 30, false);
            AddTextCol("Süre (dk:sn)", 14, false);
            AddTextCol("Kısayol", 15, true);
            AddTextCol("Etiket rengi", 13, true);
            AddCheckCol("Etiket kalın", 9);
            AddTextCol("Saat rengi", 13, true);
            AddCheckCol("Saat kalın", 9);
            grid.Columns[COL_HK].DefaultCellStyle.BackColor = Color.FromArgb(245, 247, 255);
            foreach (DataGridViewColumn c in grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            foreach (TimerDef t in cfg.Timers)
            {
                int r = grid.Rows.Add(t.Label, AppConfig.FormatDuration(t.Seconds), t.Hotkey,
                                      t.LabelColor, t.LabelBold, t.DigitColor, t.DigitBold);
                grid.Rows[r].Tag = t; // asil nesne: calisma durumu korunur, sadece Tamam'da degistirilir
            }
            grid.KeyDown += Grid_KeyDown;
            grid.CellClick += Grid_CellClick;
            grid.CellFormatting += Grid_CellFormatting;
            grid.CurrentCellDirtyStateChanged += delegate
            {
                if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell)
                    grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            tTimers.Controls.Add(grid);

            Button bAdd = MakeButton(tTimers, "Ekle", 10, 398, 80);
            bAdd.Click += delegate
            {
                int r = grid.Rows.Add("YENİ", "05:00", "", "", true, "", false);
                grid.CurrentCell = grid.Rows[r].Cells[COL_LABEL];
                grid.BeginEdit(true);
            };
            Button bDel = MakeButton(tTimers, "Sil", 96, 398, 80);
            bDel.Click += delegate
            {
                if (grid.CurrentCell != null) grid.Rows.RemoveAt(grid.CurrentCell.RowIndex);
            };
            Button bUp = MakeButton(tTimers, "▲ Yukarı", 182, 398, 90);
            bUp.Click += delegate { MoveRow(-1); };
            Button bDown = MakeButton(tTimers, "▼ Aşağı", 278, 398, 90);
            bDown.Click += delegate { MoveRow(1); };

            Label help = AddLabel(tTimers, "Süre: 11:00 = 11 dk, 1:30:00 = 1 sa 30 dk.\n" +
                "Kısayol: hücreyi seçip tuş kombinasyonuna basın (örn. Shift+F1), silmek için Delete.\n" +
                "Renk: hücreye tıklayıp renk seçin, varsayılana dönmek için hücreyi seçip Delete'e basın.", 10, 434, 670);
            help.Size = new Size(670, 52);
            help.ForeColor = Color.DimGray;

            // ================= Gorunum =================
            // Sol sutun: boyut ve uyarilar
            int x = 16, y = 16, lw = 210, cw = 80, row = 32;
            numScale = AddNum(tLook, "Pencere boyutu (%)", x, y, lw, cw, 50, 300, cfg.Scale); y += row;
            numBtn = AddNum(tLook, "Başlat/Sıfırla düğme boyutu (%)", x, y, lw, cw, 50, 300, cfg.ButtonScale); y += row;
            numCols = AddNum(tLook, "Sütun sayısı", x, y, lw, cw, 1, 10, cfg.Columns); y += row;
            numRed = AddNum(tLook, "Kırmızı olsun (son sn, 0 = kapalı)", x, y, lw, cw, 0, 3600, cfg.RedSeconds); y += row;
            numBlink = AddNum(tLook, "Yanıp sönsün (son sn, 0 = kapalı)", x, y, lw, cw, 0, 3600, cfg.BlinkSeconds); y += row + 4;
            chkDays = AddCheck(tLook, "GÜN alanını göster", x, y, cfg.ShowDays); y += 24;
            chkHours = AddCheck(tLook, "SAAT alanını göster", x, y, cfg.ShowHours);
            chkDays.Size = chkHours.Size = new Size(300, 22);

            // Sag sutun: saydamlik
            int x2 = 360;
            y = 16;
            GroupBox gOp = new GroupBox();
            gOp.Text = "Görünürlük (100 = tam görünür, düşürdükçe saydamlaşır)";
            gOp.Location = new Point(x2, y);
            gOp.Size = new Size(320, 168);
            tLook.Controls.Add(gOp);
            numBgOp = AddNum(gOp, "Arka plan (%)", 14, 28, 180, cw, 0, 100, cfg.BgOpacity);
            numLabelOp = AddNum(gOp, "Etiket yazıları (%)", 14, 60, 180, cw, 10, 100, cfg.LabelOpacity);
            numDigitOp = AddNum(gOp, "Sayaç rakamları (%)", 14, 92, 180, cw, 10, 100, cfg.DigitOpacity);
            Label opHelp = AddLabel(gOp, "Arka plan 0 yapılırsa sadece yazılar ve rakamlar görünür.", 14, 126, 300);
            opHelp.Size = new Size(300, 34);
            opHelp.ForeColor = Color.DimGray;

            // Yazi tipleri (tam genislik)
            y = 216;
            AddLabel(tLook, "Etiket yazı tipi", x, y + 4, 130);
            cmbFont = new ComboBox();
            cmbFont.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbFont.Location = new Point(x + 130, y);
            cmbFont.Size = new Size(240, 24);
            cmbFont.MaxDropDownItems = 20;
            using (InstalledFontCollection fonts = new InstalledFontCollection())
            {
                foreach (FontFamily ff in fonts.Families)
                {
                    if (ff.IsStyleAvailable(FontStyle.Regular)) cmbFont.Items.Add(ff.Name);
                }
            }
            if (!cmbFont.Items.Contains(cfg.LabelFont)) cmbFont.Items.Insert(0, cfg.LabelFont);
            cmbFont.SelectedItem = cfg.LabelFont;
            tLook.Controls.Add(cmbFont);
            numFontSize = AddNum(tLook, "Boyut", x + 390, y, 50, 60, 6, 48, cfg.LabelFontSize);
            y += row + 2;

            AddLabel(tLook, "Sayaç yazı tipi", x, y + 4, 130);
            cmbDigitFont = new ComboBox();
            cmbDigitFont.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbDigitFont.Location = new Point(x + 130, y);
            cmbDigitFont.Size = new Size(240, 24);
            cmbDigitFont.MaxDropDownItems = 24;
            FontChoice selDigit = new FontChoice("", "Dijital (7 segment)");
            cmbDigitFont.Items.Add(selDigit);
            List<string> otherFonts;
            List<string> recFonts = DigitFace.InstalledRecommended(out otherFonts);
            foreach (string f in recFonts)
            {
                FontChoice fc = new FontChoice(f, "★ " + f);
                cmbDigitFont.Items.Add(fc);
                if (string.Equals(f, cfg.DigitFont, StringComparison.OrdinalIgnoreCase)) selDigit = fc;
            }
            foreach (string f in otherFonts)
            {
                FontChoice fc = new FontChoice(f, f);
                cmbDigitFont.Items.Add(fc);
                if (string.Equals(f, cfg.DigitFont, StringComparison.OrdinalIgnoreCase)) selDigit = fc;
            }
            cmbDigitFont.SelectedItem = selDigit;
            tLook.Controls.Add(cmbDigitFont);
            y += row;
            AddLabel(tLook, "★ = sayaç için en çok tercih edilenler. Kalınlık: Sayaçlar sekmesindeki \"Etiket kalın\" / \"Saat kalın\".",
                x, y, 660).ForeColor = Color.DimGray;
            y += 26;

            preview = new PreviewPanel();
            preview.Location = new Point(x, y);
            preview.Size = new Size(664, 488 - y);
            preview.BackColor = Color.FromArgb(70, 90, 80); // oyun ekranini andiran zemin: saydamlik gorulsun
            preview.Paint += PaintPreview;
            tLook.Controls.Add(preview);

            EventHandler upd = delegate { UpdatePreview(); };
            cmbFont.SelectedIndexChanged += upd;
            numFontSize.ValueChanged += upd;
            cmbDigitFont.SelectedIndexChanged += upd;
            EventHandler inv = delegate { preview.Invalidate(); };
            numBgOp.ValueChanged += inv;
            numLabelOp.ValueChanged += inv;
            numDigitOp.ValueChanged += inv;
            UpdatePreview();

            // ================= Ses =================
            x = 16; y = 16; lw = 200; cw = 120;
            chkSound = AddCheck(tSound, "Sesli uyarı açık", x, y, cfg.Sound); y += 36;
            numWarn = AddNum(tSound, "Uyarı sesi (son sn, 0 = kapalı)", x, y, lw, cw, 0, 3600, cfg.WarnSeconds); y += row + 8;

            AddLabel(tSound, "Uyarı sesi", x, y + 4, lw);
            cmbWarnSound = MakeSoundCombo(tSound, x + lw, y, cfg.WarnSound);
            Button bPlayWarn = MakeButton(tSound, "▶ Dinle", x + lw + 290, y - 2, 80);
            bPlayWarn.Click += delegate { Sounds.Play(SelectedSound(cmbWarnSound)); };
            y += row + 4;

            AddLabel(tSound, "Bitiş sesi", x, y + 4, lw);
            cmbFinishSound = MakeSoundCombo(tSound, x + lw, y, cfg.FinishSound);
            Button bPlayFinish = MakeButton(tSound, "▶ Dinle", x + lw + 290, y - 2, 80);
            bPlayFinish.Click += delegate { Sounds.Play(SelectedSound(cmbFinishSound)); };
            y += row + 4;

            Button bFile = MakeButton(tSound, "Kendi .wav dosyamı seç...", x + lw, y, 200);
            bFile.Click += delegate
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Filter = "WAV ses dosyası (*.wav)|*.wav";
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    string key = "file:" + d.FileName;
                    Sounds.Item it = FindOrAdd(cmbFinishSound, key);
                    FindOrAdd(cmbWarnSound, key);
                    cmbFinishSound.SelectedItem = it;
                }
            };
            y += row + 16;

            AddLabel(tSound, "Programın kendi sesleri her bilgisayarda çalışır. \"Windows:\" ile başlayanlar Windows'un hazır " +
                             "sesleridir (Alarm01…10, Ring01…10 vb.).", x, y, 640).Size = new Size(640, 40);

            // ================= Genel =================
            x = 16; y = 16; lw = 200;
            chkClick = AddCheck(tGeneral, "Sayacın üstüne tıklayınca başlat", x, y, cfg.ClickToStart); y += 26;
            chkLock = AddCheck(tGeneral, "Konumu kilitle (sürüklenmesin)", x, y, cfg.Locked); y += 40;

            AddLabel(tGeneral, "Tümünü sıfırla kısayolu", x, y + 3, lw);
            hkReset = new HotkeyBox();
            hkReset.Location = new Point(x + lw, y);
            hkReset.Size = new Size(cw, 23);
            hkReset.Text = cfg.ResetAllHotkey;
            tGeneral.Controls.Add(hkReset);
            y += row;

            AddLabel(tGeneral, "Göster/Gizle kısayolu", x, y + 3, lw);
            hkToggle = new HotkeyBox();
            hkToggle.Location = new Point(x + lw, y);
            hkToggle.Size = new Size(cw, 23);
            hkToggle.Text = cfg.ToggleHotkey;
            tGeneral.Controls.Add(hkToggle);
            y += row;
            Label hkNote = AddLabel(tGeneral, "Bir kısayolu başka program (Discord, NVIDIA, klavye yazılımı vb.) kullanıyorsa Countdown onu " +
                "klavye dinleyerek yine yakalar. Oyun yönetici olarak çalışıyorsa kısayolların oyun içinde çalışması için " +
                "Countdown'u da yönetici olarak açın (sağ tık → Yönetici olarak yeniden başlat).", x, y, 640);
            hkNote.Size = new Size(640, 48);
            hkNote.ForeColor = Color.DimGray;
            y += 56;

            GroupBox gLic = new GroupBox();
            gLic.Text = "Lisans";
            gLic.Location = new Point(x, y);
            gLic.Size = new Size(640, 110);
            tGeneral.Controls.Add(gLic);
            string deadline = cfg.LicenseDeadlineTicks > 0
                ? new DateTime(cfg.LicenseDeadlineTicks, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm")
                : "Süresiz";
            Label lLic = new Label();
            lLic.Location = new Point(14, 24);
            lLic.Size = new Size(610, 78);
            lLic.Text = "Lisans sahibi:  " + (cfg.LicenseOwner.Length > 0 ? cfg.LicenseOwner : "-") + "\n" +
                        "Lisans kodu:    " + MaskCode(cfg.LicenseCode) + "\n" +
                        "Geçerlilik:       " + deadline + " tarihine kadar\n" +
                        "Lisansı değiştirmek için: sağ tık → Lisans çıkışı.";
            gLic.Controls.Add(lLic);
            y += 124;

            GroupBox gAbout = new GroupBox();
            gAbout.Text = "Hakkında";
            gAbout.Location = new Point(x, y);
            gAbout.Size = new Size(640, 96);
            tGeneral.Controls.Add(gAbout);
            Label lAbout = new Label();
            lAbout.Location = new Point(14, 22);
            lAbout.Size = new Size(610, 66);
            lAbout.Text = AppInfo.Title + "\n" + AppInfo.Copyright + "\n" +
                          "İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.";
            gAbout.Controls.Add(lAbout);

            // ================= Alt dugmeler =================
            Button bOk = MakeButton(this, "Tamam", 520, 540, 90);
            bOk.Click += OnOk;
            Button bCancel = MakeButton(this, "İptal", 618, 540, 90);
            bCancel.DialogResult = DialogResult.Cancel;
            AcceptButton = bOk;
            CancelButton = bCancel;
        }

        static string MaskCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return "-";
            if (code.Length <= 4) return code;
            return new string('•', code.Length - 4) + code.Substring(code.Length - 4);
        }

        static TabPage NewTab(TabControl tabs, string text)
        {
            TabPage p = new TabPage(text);
            p.UseVisualStyleBackColor = true;
            tabs.TabPages.Add(p);
            return p;
        }

        string SelectedDigitFont()
        {
            FontChoice fc = cmbDigitFont.SelectedItem as FontChoice;
            return fc != null ? fc.Name : "";
        }

        void UpdatePreview()
        {
            string fam = cmbFont.SelectedItem as string ?? "Segoe UI";
            Font old = previewFont;
            try { previewFont = new Font(fam, (float)numFontSize.Value * 1.5f, FontStyle.Bold, GraphicsUnit.Pixel); }
            catch
            {
                try { previewFont = new Font(fam, (float)numFontSize.Value * 1.5f, FontStyle.Regular, GraphicsUnit.Pixel); }
                catch { previewFont = new Font("Segoe UI", (float)numFontSize.Value * 1.5f, FontStyle.Bold, GraphicsUnit.Pixel); }
            }
            if (old != null) old.Dispose();

            if (previewFace != null) previewFace.Dispose();
            previewFace = DigitFace.Create(SelectedDigitFont(), false);
            preview.Invalidate();
        }

        static Color Fade(Color c, decimal percent)
        {
            return Color.FromArgb((int)(c.A * percent / 100m), c);
        }

        // Ornek sayac: secilen saydamlik ve yazi tipleriyle, renkli zemin uzerinde
        void PaintPreview(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Rectangle r = preview.ClientRectangle;

            // Zemin deseni: arkadaki oyunu temsil eder
            using (Brush stripe = new SolidBrush(Color.FromArgb(95, 120, 105)))
            {
                for (int i = -r.Height; i < r.Width; i += 28)
                    g.FillPolygon(stripe, new Point[] { new Point(i, r.Bottom), new Point(i + 14, r.Bottom), new Point(i + 14 + r.Height, 0), new Point(i + r.Height, 0) });
            }

            float boxW = 260f, boxH = r.Height - 16f;
            RectangleF box = new RectangleF((r.Width - boxW) / 2f, 8f, boxW, boxH);
            using (Brush bg = new SolidBrush(Fade(PreviewBack, numBgOp.Value)))
                g.FillRectangle(bg, box);

            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                using (Brush lb = new SolidBrush(Fade(DefaultText, numLabelOp.Value)))
                    g.DrawString("SAĞ KÖŞE", previewFont, lb, new RectangleF(box.Left, box.Top + 2, box.Width, previewFont.Height + 6), sf);
            }

            float top = box.Top + previewFont.Height + 10;
            float dh = Math.Max(20f, box.Bottom - top - 8);
            float dw = dh * 17f / 28f;
            float gap = dw * 0.18f, colonW = dw * 0.55f;
            float total = dw * 4 + gap * 2 + colonW;
            float xx = box.Left + (box.Width - total) / 2f;
            int[] digits = { 0, 9, 5, 8 };
            using (Brush on = new SolidBrush(Fade(DefaultText, numDigitOp.Value)))
            using (Brush off = new SolidBrush(Color.FromArgb((int)(22 * numDigitOp.Value / 100m), 255, 255, 255)))
            {
                float sc = previewFace != null ? previewFace.ScaleFor(dw, dh) : 0f;
                float th = dh * 3.6f / 28f;
                for (int i = 0; i < 4; i++)
                {
                    if (previewFace != null) previewFace.Draw(g, on, digits[i], xx, top, dw, dh, sc);
                    else SevenSeg.DrawDigit(g, on, off, xx, top, dw, dh, th, digits[i]);
                    xx += dw;
                    if (i == 1)
                    {
                        if (previewFace != null) previewFace.Draw(g, on, 10, xx, top, colonW, dh, sc);
                        else SevenSeg.DrawColon(g, on, xx, top, colonW, dh, th);
                        xx += colonW;
                    }
                    else if (i != 3) xx += gap;
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (previewFace != null) previewFace.Dispose();
                if (previewFont != null) previewFont.Dispose();
                if (boldFont != null) boldFont.Dispose();
            }
            base.Dispose(disposing);
        }

        ComboBox MakeSoundCombo(Control parent, int x, int y, string selected)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.Location = new Point(x, y);
            c.Size = new Size(280, 24);
            c.MaxDropDownItems = 20;
            foreach (Sounds.Item it in Sounds.GetItems()) c.Items.Add(it);
            Sounds.Item sel = FindOrAdd(c, string.IsNullOrEmpty(selected) ? Sounds.None : selected);
            c.SelectedItem = sel;
            parent.Controls.Add(c);
            return c;
        }

        static Sounds.Item FindOrAdd(ComboBox c, string key)
        {
            foreach (object o in c.Items)
            {
                Sounds.Item it = o as Sounds.Item;
                if (it != null && string.Equals(it.Key, key, StringComparison.OrdinalIgnoreCase)) return it;
            }
            Sounds.Item n = new Sounds.Item(key, Sounds.DisplayName(key));
            c.Items.Add(n);
            return n;
        }

        static string SelectedSound(ComboBox c)
        {
            Sounds.Item it = c.SelectedItem as Sounds.Item;
            return it != null ? it.Key : Sounds.None;
        }

        static int ToBgr(Color c)
        {
            return c.R | (c.G << 8) | (c.B << 16);
        }

        void AddTextCol(string header, float weight, bool readOnly)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.HeaderText = header;
            c.FillWeight = weight;
            c.ReadOnly = readOnly;
            grid.Columns.Add(c);
        }

        void AddCheckCol(string header, float weight)
        {
            DataGridViewCheckBoxColumn c = new DataGridViewCheckBoxColumn();
            c.HeaderText = header;
            c.FillWeight = weight;
            grid.Columns.Add(c);
        }

        static Button MakeButton(Control parent, string text, int x, int y, int w)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, 28);
            parent.Controls.Add(b);
            return b;
        }

        static Label AddLabel(Control parent, string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Size = new Size(w, 20);
            parent.Controls.Add(l);
            return l;
        }

        static NumericUpDown AddNum(Control parent, string text, int x, int y, int lw, int cw, int min, int max, int val)
        {
            AddLabel(parent, text, x, y + 3, lw);
            NumericUpDown n = new NumericUpDown();
            n.Location = new Point(x + lw, y);
            n.Size = new Size(cw, 23);
            n.Minimum = min;
            n.Maximum = max;
            n.Value = Math.Max(min, Math.Min(max, val));
            parent.Controls.Add(n);
            return n;
        }

        static CheckBox AddCheck(Control parent, string text, int x, int y, bool val)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.Location = new Point(x, y);
            c.Size = new Size(400, 22);
            c.Checked = val;
            parent.Controls.Add(c);
            return c;
        }

        static bool IsColorCol(int c)
        {
            return c == COL_LCOLOR || c == COL_DCOLOR;
        }

        void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || !IsColorCol(e.ColumnIndex)) return;
            string hex = e.Value == null ? "" : e.Value.ToString();
            e.CellStyle.BackColor = Color.FromArgb(40, 40, 44);
            if (hex.Length == 0)
            {
                e.Value = "Varsayılan";
                e.CellStyle.ForeColor = DefaultText;
            }
            else
            {
                // Onizleme: koyu zemin uzerinde secilen renk
                e.CellStyle.ForeColor = AppConfig.ParseColor(hex, DefaultText);
                if (boldFont == null) boldFont = new Font(grid.Font, FontStyle.Bold);
                e.CellStyle.Font = boldFont;
            }
            e.CellStyle.SelectionBackColor = Color.FromArgb(70, 70, 90);
            e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
            e.FormattingApplied = true;
        }

        void Grid_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || !IsColorCol(e.ColumnIndex)) return;
            DataGridViewCell cell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            using (ColorDialog d = new ColorDialog())
            {
                d.FullOpen = true;
                d.AnyColor = true;
                d.CustomColors = customColors;
                d.Color = AppConfig.ParseColor(cell.Value as string, DefaultText);
                if (d.ShowDialog(this) == DialogResult.OK)
                    cell.Value = AppConfig.ColorToHex(d.Color);
            }
        }

        void Grid_KeyDown(object sender, KeyEventArgs e)
        {
            DataGridViewCell cell = grid.CurrentCell;
            if (cell == null) return;
            Keys key = e.KeyCode;
            bool noMods = e.Modifiers == Keys.None;

            if (IsColorCol(cell.ColumnIndex))
            {
                if (key == Keys.Delete || key == Keys.Back)
                {
                    cell.Value = "";
                    e.Handled = true;
                }
                else if (noMods && (key == Keys.Space || key == Keys.Enter))
                {
                    Grid_CellClick(grid, new DataGridViewCellEventArgs(cell.ColumnIndex, cell.RowIndex));
                    e.Handled = true;
                }
                return;
            }

            if (cell.ColumnIndex != COL_HK) return;
            // Gezinme tuslari normal calissin
            if (noMods && (key == Keys.Tab || key == Keys.Enter || key == Keys.Escape ||
                           key == Keys.Up || key == Keys.Down || key == Keys.Left || key == Keys.Right))
                return;
            if (key == Keys.Back || key == Keys.Delete)
                cell.Value = "";
            else if (!Hotkeys.IsModifierOnly(e.KeyData))
                cell.Value = Hotkeys.Format(e.KeyData);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        void MoveRow(int dir)
        {
            if (grid.CurrentCell == null) return;
            grid.EndEdit();
            int i = grid.CurrentCell.RowIndex, col = grid.CurrentCell.ColumnIndex;
            int j = i + dir;
            if (j < 0 || j >= grid.Rows.Count) return;
            DataGridViewRow r = grid.Rows[i];
            grid.Rows.RemoveAt(i);
            grid.Rows.Insert(j, r);
            grid.CurrentCell = grid.Rows[j].Cells[col];
        }

        static string CellText(DataGridViewRow r, int c)
        {
            object v = r.Cells[c].Value;
            return v == null ? "" : v.ToString().Trim();
        }

        static bool CellBool(DataGridViewRow r, int c)
        {
            object v = r.Cells[c].Value;
            return v is bool && (bool)v;
        }

        void OnOk(object sender, EventArgs e)
        {
            grid.EndEdit();
            Dictionary<string, string> used = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (DataGridViewRow r in grid.Rows)
            {
                int sec;
                if (!AppConfig.TryParseDuration(CellText(r, COL_DUR), out sec))
                {
                    grid.CurrentCell = r.Cells[COL_DUR];
                    MessageBox.Show(this, "Geçersiz süre: \"" + CellText(r, COL_DUR) + "\"\n\nÖrnek: 11:00 (11 dk) veya 1:30:00 (1 sa 30 dk).",
                        "Countdown", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!CheckDup(used, Hotkeys.Normalize(CellText(r, COL_HK)), CellText(r, COL_LABEL))) return;
            }
            if (!CheckDup(used, Hotkeys.Normalize(hkReset.Text), "Tümünü sıfırla")) return;
            if (!CheckDup(used, Hotkeys.Normalize(hkToggle.Text), "Göster/Gizle")) return;

            DialogResult = DialogResult.OK;
        }

        bool CheckDup(Dictionary<string, string> used, string hk, string owner)
        {
            if (hk.Length == 0) return true;
            string prev;
            if (used.TryGetValue(hk, out prev))
            {
                MessageBox.Show(this, hk + " kısayolu iki kez kullanılmış:\n\"" + prev + "\" ve \"" + owner + "\"",
                    "Countdown", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            used[hk] = owner;
            return true;
        }

        public void ApplyTo(AppConfig cfg)
        {
            List<TimerDef> list = new List<TimerDef>();
            foreach (DataGridViewRow r in grid.Rows)
            {
                int sec;
                AppConfig.TryParseDuration(CellText(r, COL_DUR), out sec);
                TimerDef t = r.Tag as TimerDef;
                if (t == null) t = new TimerDef();
                if (t.Seconds != sec)
                {
                    // Sure degistiyse sayac sifirlanir
                    t.St = TState.Idle;
                    t.Warned = false;
                }
                t.Label = CellText(r, COL_LABEL);
                t.Seconds = sec;
                t.Hotkey = Hotkeys.Normalize(CellText(r, COL_HK));
                t.LabelColor = CellText(r, COL_LCOLOR);
                t.LabelBold = CellBool(r, COL_LBOLD);
                t.DigitColor = CellText(r, COL_DCOLOR);
                t.DigitBold = CellBool(r, COL_DBOLD);
                list.Add(t);
            }
            cfg.Timers = list;
            cfg.BgOpacity = (int)numBgOp.Value;
            cfg.LabelOpacity = (int)numLabelOp.Value;
            cfg.DigitOpacity = (int)numDigitOp.Value;
            cfg.DigitFont = SelectedDigitFont();
            cfg.Scale = (int)numScale.Value;
            cfg.ButtonScale = (int)numBtn.Value;
            cfg.Columns = (int)numCols.Value;
            cfg.RedSeconds = (int)numRed.Value;
            cfg.BlinkSeconds = (int)numBlink.Value;
            cfg.ShowDays = chkDays.Checked;
            cfg.ShowHours = chkHours.Checked;
            cfg.LabelFont = cmbFont.SelectedItem as string ?? "Segoe UI";
            cfg.LabelFontSize = (int)numFontSize.Value;
            cfg.Sound = chkSound.Checked;
            cfg.WarnSeconds = (int)numWarn.Value;
            cfg.WarnSound = SelectedSound(cmbWarnSound);
            cfg.FinishSound = SelectedSound(cmbFinishSound);
            cfg.ClickToStart = chkClick.Checked;
            cfg.Locked = chkLock.Checked;
            cfg.ResetAllHotkey = Hotkeys.Normalize(hkReset.Text);
            cfg.ToggleHotkey = Hotkeys.Normalize(hkToggle.Text);
        }
    }
}
