// Форма поиска — создаётся из ExternalRunCommand (команда 1).
// Одиночный выбор строки — подсветка объекта; двойной клик/Enter — переход с зумом.
// Режим «панели справа»: форма прижимается к правому краю окна КОМПАСа
// (TopMost, без кнопки в таскбаре) и следует за окном при перемещении/ресайзе.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KompasTextSearch
{
    public class SearchForm : Form
    {
        Engine engine;
        List<Hit> hits = new List<Hit>();
        int index = -1;

        ComboBox cbQuery;
        CheckBox cbCase;
        RadioButton[] segBtns;          // сегментный фильтр «Где»
        string segKind = "";            // токен движка для выбранного сегмента
        System.Threading.Timer liveDebounce;  // живой поиск (B1): дебаунс 300 мс
        bool searching = false;
        // WM_APP+1: сигнал «пора искать» от debounce-таймера окну формы
        const int WM_APP_SEARCH = 0x8041;
        [DllImport("user32.dll")]
        static extern bool PostMessageW(IntPtr h, uint msg, IntPtr w, IntPtr l);
        Button bFind;
        Label status;
        ListView results;
        static System.Drawing.Rectangle? lastBounds; // куда ставили в прошлый раз

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int left, top, right, bottom; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);

        public SearchForm(object kompas)
        {
            engine = new Engine(kompas);
            Engine.LogHook = new System.Action<string>(Library.Log);

            Text = "Поиск текста";
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            StartPosition = FormStartPosition.Manual;
            Location = new System.Drawing.Point(300, 60);
            ClientSize = new System.Drawing.Size(800, 260);
            MinimumSize = new System.Drawing.Size(560, 180);
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;
            // ESC закрывает окно, как в поиске КОМПАСа
            KeyDown += delegate(object s, KeyEventArgs e)
            { if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; } };

            var top = new Panel { Dock = DockStyle.Top, Height = 64 };

            // Верхний ряд: запрос + кнопка «Найти» (заякорены, тянутся за шириной)
            var lbl = new Label { Text = "Найти:", AutoSize = true,
                                  Location = new System.Drawing.Point(6, 9) };
            cbQuery = new ComboBox { Location = new System.Drawing.Point(52, 6),
                                     Width = 660, DropDownStyle = ComboBoxStyle.DropDown };
            cbQuery.KeyDown += delegate(object s, KeyEventArgs e)
            { if (e.KeyCode == Keys.Enter) { KickSearch(); e.Handled = true; } };
            bFind = MakeButton("Найти", 728, Go(delegate { KickSearch(); }));
            bFind.Width = 64;

            // Второй ряд: сегментный фильтр «Где» (B4) + регистр
            var lblKind = new Label { Text = "Где:", AutoSize = true,
                                      Location = new System.Drawing.Point(6, 41) };
            string[] segNames = { "все", "тексты", "размеры", "таблицы", "остальное" };
            string[] segTok = { "", "тексты", "размеры", "таблицы", "остальное" };
            int[] segW = { 48, 68, 76, 76, 88 };
            var segPanel = new Panel { Location = new System.Drawing.Point(52, 36),
                                       Height = 28 };
            segBtns = new RadioButton[segNames.Length];
            int x = 0;
            for (int i = 0; i < segNames.Length; i++)
            {
                var rb = new RadioButton
                {
                    Text = segNames[i], Appearance = Appearance.Button,
                    AutoSize = false, Width = segW[i], Height = 26,
                    Location = new System.Drawing.Point(x, 0),
                    TextAlign = System.Drawing.ContentAlignment.MiddleCenter,
                    Tag = segTok[i],
                };
                if (i == 0) rb.Checked = true;
                string tok = segTok[i];
                rb.CheckedChanged += delegate(object s, EventArgs e)
                {
                    var r = (RadioButton)s;
                    if (!r.Checked) return;
                    segKind = (string)r.Tag;
                    KickSearch();
                };
                segPanel.Controls.Add(rb);
                segBtns[i] = rb;
                x += segW[i] - 1;
            }
            segPanel.Width = x;
            cbCase = new CheckBox { Text = "регистр",
                                    Location = new System.Drawing.Point(x + 64, 41),
                                    AutoSize = true };

            top.Controls.AddRange(new Control[] { lbl, cbQuery, bFind,
                lblKind, segPanel, cbCase });

            // живой поиск (B1): дебаунс 300 мс. Штатный WinForms-таймер не
            // подходит: msg-цикл КОМПАСа не диспетчит WM_TIMER. Используем
            // System.Threading.Timer + PostMessage собственного сообщения форме.
            cbQuery.TextChanged += delegate
            {
                if (liveDebounce != null) liveDebounce.Dispose();
                liveDebounce = new System.Threading.Timer(
                    delegate
                    {
                        try
                        {
                            if (!IsDisposed && IsHandleCreated)
                                PostMessageW(Handle, WM_APP_SEARCH, IntPtr.Zero, IntPtr.Zero);
                        }
                        catch (Exception) { }
                    }, null, 300, System.Threading.Timeout.Infinite);
            };
            cbCase.CheckedChanged += delegate { KickSearch(); };

            results = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false,   // подсветка строки видна и когда фокус на КОМПАСе
                MultiSelect = false,
            };
            results.Columns.Add("Тип", 84);
            results.Columns.Add("Вид", 40);
            results.Columns.Add("Координаты", 92);
            results.Columns.Add("Что", 120);
            results.Columns.Add("Текст", 400);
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

            // «панель справа»: прижимаемся к правому краю окна КОМПАСа ОДИН РАЗ —
            // ПОСЛЕ создания элементов, чтобы якоря пересчитали ширину поля.
            // Никаких таймеров: пользователь может двигать/ресайзить окно как
            // угодно — оно не прыгает.
            if (lastBounds.HasValue)
                Bounds = lastBounds.Value;
            else
                DockRight();
            LayoutTopRow();
        }

        // верхний ряд подгоняется под фактическую ширину окна (якоря в этом
        // контейнере ведут себя непредсказуемо — считаем сами)
        void LayoutTopRow()
        {
            try
            {
                int w = ClientSize.Width;
                if (w < 300) return;
                bFind.Left = w - bFind.Width - 10;
                cbQuery.Width = bFind.Left - cbQuery.Left - 8;
                if (cbQuery.Width < 120) cbQuery.Width = 120;
            }
            catch (Exception) { }
        }

        // инициировать поиск вне контекста sent-сообщений: напрямую из
        // обработчиков кликов COM к КОМПАСу может вернуть null, а через
        // posted-сообщение (WndProc) — всегда работает
        void KickSearch()
        {
            if (IsHandleCreated) PostMessageW(Handle, WM_APP_SEARCH, IntPtr.Zero, IntPtr.Zero);
            else DoSearch();
        }

        // сигнал от debounce-таймера живого поиска: искать на потоке окна
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_APP_SEARCH)
            {
                try { DoSearch(); }
                catch (Exception ex) { Library.Log("DoSearch ex: " + ex); }
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            LayoutTopRow();
        }

        // Прижим к правому краю окна КОМПАСа: превращаем окно в боковую панель
        void DockRight()
        {
            try
            {
                var procs = System.Diagnostics.Process.GetProcessesByName("KOMPAS");
                foreach (var p in procs)
                {
                    IntPtr h = p.MainWindowHandle;
                    if (h == IntPtr.Zero) continue;
                    RECT r;
                    if (!GetWindowRect(h, out r)) continue;
                    int w = Math.Min(Width, 640);
                    if (w < 560) w = 560;
                    int hh = Math.Max(MinimumSize.Height, r.bottom - r.top - 120);
                    Size = new System.Drawing.Size(w, hh);
                    Location = new System.Drawing.Point(r.right - w - 8, r.top + 90);
                    return;
                }
            }
            catch (Exception) { }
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

        // сохраняем позицию/размер: следующее открытие — туда же, без прыжков
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            lastBounds = Bounds;
            // debounce-таймер живого поиска не должен переживать закрытие
            if (liveDebounce != null) { liveDebounce.Dispose(); liveDebounce = null; }
            base.OnFormClosing(e);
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

        // для теста живого поиска: SetQuery — программная смена текста
        // (TextChanged → живой таймер), затем TestStatus() читает строку состояния
        public void SetQuery(string q) { cbQuery.Text = q; }
        public string GetStatus() { return status.Text; }

        public string RunTest(string q)
        {
            cbQuery.Text = q;
            lastKey = null;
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

        string lastKey = null;   // от противного: не искать дважды одно и то же
        void DoSearch()
        {
            if (searching) return;
            string q = cbQuery.Text.Trim();
            string flt = segKind.Length == 0 ? "все" : segKind;
            string key = q + "\n" + (cbCase.Checked ? "1" : "0") + "\n" + flt;
            if (q.Length == 0) { Clear(); lastKey = null; return; }
            if (key == lastKey) return;
            searching = true;
            try
            {
                RememberQuery(q);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                hits = engine.Search(q, false, cbCase.Checked, flt);
                sw.Stop();
                lastKey = key;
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
                status.Text = hits.Count + " находок \u00b7 " + sw.ElapsedMilliseconds +
                    " мс \u00b7 фильтр \u00ab" + flt + "\u00bb \u00b7 двойной клик — перейти";
                index = -1;
                if (hits.Count > 0) results.Items[0].Selected = true;
            }
            finally { searching = false; }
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
