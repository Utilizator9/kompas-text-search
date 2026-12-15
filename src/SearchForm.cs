// Форма поиска — создаётся из ExternalRunCommand (команда 1).
// Одиночный выбор строки — подсветка объекта; двойной клик/Enter — переход с зумом.
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace KompasTextSearch
{
    public class SearchForm : Form
    {
        Engine engine;
        List<Hit> hits = new List<Hit>();
        int index = -1;

        ComboBox cbQuery;
        CheckBox cbCase, cbRegex;
        ComboBox cbKind, cbPreset;
        Label status;
        ListView results;

        //Presets нормоконтроля: (подпись, запрос, regex?, фильтр типа)
        static readonly string[][] PRESETS = new string[][] {
            new string[] { "(свой вариант)", "", "", "" },
            new string[] { "размеры с посадкой H7", @"\\b\\d+(\.\d+)?\s*H7\\b", "1", "размеры" },
            new string[] { "размеры с любой посадкой", @"[Ø⌀R]?\s*\d+(\.\d+)?\s*[A-Za-zА-Яа-яЁё]\d\\b", "1", "размеры" },
            new string[] { "допуски ±", @"\d\s*±\s*\d", "1", "размеры" },
            new string[] { "шероховатость Ra", "Ra", "0", "символы" },
            new string[] { "радиусы R", @"R\s*\d", "1", "размеры" },
        };

        public SearchForm(object kompas)
        {
            engine = new Engine(kompas);

            Text = "Поиск текста";
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            StartPosition = FormStartPosition.Manual;
            Location = new System.Drawing.Point(300, 60);
            ClientSize = new System.Drawing.Size(940, 320);
            MinimumSize = new System.Drawing.Size(640, 220);
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;
            // ESC закрывает окно, как в поиске КОМПАСа
            KeyDown += delegate(object s, KeyEventArgs e)
            { if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; } };

            var top = new Panel { Dock = DockStyle.Top, Height = 64 };
            var lbl = new Label { Text = "Найти:", AutoSize = true,
                                  Location = new System.Drawing.Point(6, 9) };
            cbQuery = new ComboBox { Location = new System.Drawing.Point(52, 6),
                                     Width = 320, DropDownStyle = ComboBoxStyle.DropDown };
            cbQuery.KeyDown += delegate(object s, KeyEventArgs e)
            { if (e.KeyCode == Keys.Enter) { DoSearch(); e.Handled = true; } };
            cbCase = new CheckBox { Text = "регистр",
                                    Location = new System.Drawing.Point(384, 8),
                                    AutoSize = true };
            cbRegex = new CheckBox { Text = "regex",
                                     Location = new System.Drawing.Point(456, 8),
                                     AutoSize = true };
            var bFind = MakeButton("Найти", 518, Go(delegate { DoSearch(); }));
            bFind.Width = 64;
            var bPrev = MakeButton("\u25c0", 588, Go(delegate { Step(-1); }));
            bPrev.Width = 34;
            var bNext = MakeButton("\u25b6", 626, Go(delegate { Step(1); }));
            bNext.Width = 34;
            var bClr  = MakeButton("\u2715", 664, Go(delegate { Clear(); }));
            bClr.Width = 34;

            var lblKind = new Label { Text = "Где:", AutoSize = true,
                                      Location = new System.Drawing.Point(6, 41) };
            cbKind = new ComboBox { Location = new System.Drawing.Point(44, 38),
                                    Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
            cbKind.Items.AddRange(new object[] { "все", "размеры", "тексты", "выноски",
                "символы", "таблицы", "штамп", "спецификация" });
            cbKind.SelectedIndex = 0;
            var lblPreset = new Label { Text = "Нормоконтроль:", AutoSize = true,
                                        Location = new System.Drawing.Point(180, 41) };
            cbPreset = new ComboBox { Location = new System.Drawing.Point(280, 38),
                                      Width = 250, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (string[] p in PRESETS) cbPreset.Items.Add(p[0]);
            cbPreset.SelectedIndex = 0;
            cbPreset.SelectedIndexChanged += delegate
            {
                int i = cbPreset.SelectedIndex;
                if (i <= 0) return;
                cbQuery.Text = PRESETS[i][1];
                cbRegex.Checked = PRESETS[i][2] == "1";
                int ki = cbKind.FindStringExact(PRESETS[i][3]);
                if (ki >= 0) cbKind.SelectedIndex = ki;
                DoSearch();
            };
            var bGo = MakeButton("\u21b5", 728, Go(delegate
            { if (index >= 0 && index < hits.Count) FocusHit(hits[index]); }));
            bGo.Location = new System.Drawing.Point(706, 4);
            bGo.Width = 88; bGo.Text = "Перейти";

            top.Controls.AddRange(new Control[] { lbl, cbQuery, cbCase, cbRegex,
                bFind, bPrev, bNext, bClr, lblKind, cbKind, lblPreset, cbPreset, bGo });

            results = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false,   // подсветка строки видна и когда фокус на КОМПАСе
                MultiSelect = false,
            };
            results.Columns.Add("Тип", 90);
            results.Columns.Add("Вид", 44);
            results.Columns.Add("Координаты", 100);
            results.Columns.Add("Что", 130);
            results.Columns.Add("Текст", 470);
            // одиночный выбор строки — только подсветка (выделение) объекта;
            // двойной клик (или Enter) — переход: вид + масштаб
            results.SelectedIndexChanged += delegate
            {
                if (results.SelectedIndices.Count == 0) return;
                index = results.SelectedIndices[0];
                if (index < hits.Count) Highlight(hits[index]);
            };
            results.MouseDoubleClick += delegate
            {
                if (index >= 0 && index < hits.Count) FocusHit(hits[index]);
            };

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.F3) { Step(e.Shift ? -1 : 1); e.Handled = true; }
                else if (e.KeyCode == Keys.Enter && results.Focused)
                {
                    if (index >= 0 && index < hits.Count) FocusHit(hits[index]);
                    e.Handled = true;
                }
            };

            status = new Label { Dock = DockStyle.Bottom, Height = 22,
                                 Text = "\u2014",
                                 TextAlign = System.Drawing.ContentAlignment.MiddleLeft };

            Controls.Add(results);
            Controls.Add(status);
            Controls.Add(top);
            AcceptButton = bFind;
        }

        static Button MakeButton(string text, int x, EventHandler click)
        {
            var b = new Button { Text = text, Location = new System.Drawing.Point(x, 4),
                                 Width = 42, Height = 26 };
            b.Click += click;
            return b;
        }

        static EventHandler Go(Action a)
        {
            return delegate { a(); };
        }

        // «приклеенное» поведение: при показе — фокус сразу в строку поиска,
        // текст запроса выделяется целиком (можно сразу печатать поверх)
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            FocusQuery();
        }
        public void FocusQuery()
        {
            Activate();
            cbQuery.Focus();
            int n = cbQuery.Text.Length;
            if (n > 0) { cbQuery.SelectionStart = 0; cbQuery.SelectionLength = n; }
        }

        public string RunTest(string q)
        {
            cbQuery.Text = q;
            DoSearch();
            string first = "";
            if (results.Items.Count > 0)
            {
                ListViewItem it = results.Items[0];
                string[] cells = new string[it.SubItems.Count];
                for (int i = 0; i < it.SubItems.Count; i++) cells[i] = it.SubItems[i].Text;
                first = " first=[" + string.Join(" | ", cells) + "]";
            }
            return "status=[" + status.Text + "] items=" + results.Items.Count + first;
        }

        void RememberQuery(string q)
        {
            for (int i = cbQuery.Items.Count - 1; i >= 0; i--)
                if (q.Equals(cbQuery.Items[i] as string)) cbQuery.Items.RemoveAt(i);
            cbQuery.Items.Insert(0, q);
            while (cbQuery.Items.Count > 15)
                cbQuery.Items.RemoveAt(cbQuery.Items.Count - 1);
        }

        void DoSearch()
        {
            string q = cbQuery.Text.Trim();
            if (q.Length == 0) return;
            RememberQuery(q);
            hits = engine.Search(q, cbRegex.Checked, cbCase.Checked,
                cbKind.SelectedItem == null ? "все" : (string)cbKind.SelectedItem);
            results.BeginUpdate();
            results.Items.Clear();
            foreach (Hit h in hits)
            {
                var it = new ListViewItem(h.kind);
                it.SubItems.Add("в." + h.view);
                it.SubItems.Add("(" + h.x.ToString("0.#") + "," + h.y.ToString("0.#") + ")");
                it.SubItems.Add(h.meta);
                it.SubItems.Add(Trim(h.text, 90));
                results.Items.Add(it);
            }
            results.EndUpdate();
            status.Text = "найдено: " + hits.Count +
                "  (клик — подсветка, двойной клик/Enter — перейти)";
            index = -1;
            if (hits.Count > 0) results.Items[0].Selected = true;
        }

        void Step(int delta)
        {
            if (hits.Count == 0) return;
            index = (index + delta) % hits.Count;
            if (index < 0) index += hits.Count;
            results.BeginUpdate();
            results.Items[index].Selected = true;
            results.Items[index].EnsureVisible();
            results.EndUpdate();
        }

        void Clear()
        {
            hits.Clear(); index = -1;
            results.Items.Clear();
            status.Text = "\u2014";
        }

        void Highlight(Hit h)
        {
            bool sel = engine.SelectHit(h);
            status.Text = (index + 1) + "/" + hits.Count + "  " +
                (h.kind == "штамп" ? "выделение недоступно"
                                   : "выделено=" + (sel ? "да" : "нет")) +
                "  (двойной клик / Enter — перейти)";
        }

        void FocusHit(Hit h)
        {
            Engine.FocusResult d = engine.Focus(h);
            status.Text = (index + 1) + "/" + hits.Count + "  " +
                "выделено=" + (d.selected ? "да" : "нет") +
                "  приближение=" + (d.zoomed ? "да" : "нет");
        }

        static string Trim(string s, int n)
        {
            s = s.Replace("\n", " ");
            return s.Length <= n ? s : s.Substring(0, n) + "...";
        }
    }
}
