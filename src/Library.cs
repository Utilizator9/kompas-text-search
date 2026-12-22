// KompasTextSearch — прикладная библиотека (ActiveX) КОМПАС-3D v22.
// "Приложения -> Добавить приложение" (вкладка ActiveX / ProgID KompasTextSearch.Library).
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace KompasTextSearch
{
    [ComVisible(true)]
    [Guid("D7A39E51-4C2B-4F18-9B7E-2A6C50F41B83")]
    [ProgId("KompasTextSearch.Library")]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    public class Library : KompasLibrary.IKompasLibrary
    {
        static SearchForm form;
        static object kompas7;   // объект КОМПАСа из InitLibrary

        // ---------- контракт библиотеки КОМПАС (ActiveX/API5) ----------
        [return: MarshalAs(UnmanagedType.BStr)]
        public string GetLibraryName()
        {
            Log("GetLibraryName (attach)");
            return "Поиск текста";
        }

        // ---------- IKompasLibrary (API7; именно он даёт панель из XML-манифеста) ----------
        // Официальный образец: SDK/Samples/CSharp -> AutomatNew/Step2
        // (в образце ASKON индексное свойство интерфейса реализуется методом
        //  get_IsFunctionEnable — точь-в-точь так же делаем здесь)
        public int Version { get { return 1; } }
        public bool get_IsFunctionEnable(
                KompasLibrary.ksKompasLibraryFunctionEnum FunctionID)
        {
            return true;
        }
        public string LibraryName
            { [return: MarshalAs(UnmanagedType.BStr)] get { return "Поиск текста"; } }
        public string DisplayLibraryName
            { [return: MarshalAs(UnmanagedType.BStr)] get { return "Поиск текста"; } }
        public string LibraryHelpFile
            { [return: MarshalAs(UnmanagedType.BStr)] get { return ""; } }
        public int ProtectNumber { get { return 0; } }
        public bool IsOnApplication7 { get { return false; } }

        public bool InitLibrary(
                [In, MarshalAs(UnmanagedType.IDispatch)] object ApplicationInterface)
        {
            kompas7 = ApplicationInterface;
            Log("IKompasLibrary.InitLibrary");
            // Ctrl+Shift+F/Х открывает поиск; окно и хоткей живут на
            // отдельном UI-потоке с нормальной петлёй сообщений
            Ui.Post(delegate { HotkeyWnd.Install(); });
            return true;
        }

        bool KompasLibrary.IKompasLibrary.BeginUnloadLibrary()
        {
            Ui.Shutdown(delegate
            {
                HotkeyWnd.Remove();
                if (form != null && !form.IsDisposed) form.Close();
                form = null;
            });
            kompas7 = null;
            return true;
        }

        int KompasLibrary.IKompasLibrary.RunLibraryCommand(
                [In] int Command, [In] int DemoMode)
        {
            Log("IKompasLibrary.RunLibraryCommand cmd=" + Command);
            if (Command == 2) { ShowAbout(); return 1; }
            if (Command != 1 && Command != 3) return 0;
            object k = kompas7;
            if (k == null)
                try { k = Marshal.GetActiveObject("KOMPAS.Application.5"); }
                catch (Exception) { return 0; }
            // команда 1 — окно с общим списком находок (cmd 3 — совместимость, тоже окно)
            ShowForm(k);
            return 1;
        }

        // Вызов из нативной .rtw-библиотеки (RtwLibrary.cpp -> IDispatch).
        // kompas — API5 KompasObject, cmd: 1 = окно со списком
        // (cmd 3 раньше открывал панель свойств — теперь тоже окно).
        public void RunCommand(
                [In, MarshalAs(UnmanagedType.IDispatch)] object kompas,
                [In] int cmd)
        {
            Log("RunCommand (rtw) cmd=" + cmd);
            object k = kompas != null ? kompas : kompas7;
            if (k == null)
                try { k = Marshal.GetActiveObject("KOMPAS.Application.5"); }
                catch (Exception) { Log("RunCommand: no kompas object"); return; }
            ShowForm(k);
        }

        // Совместимость с rtw из v1.4 (один аргумент) — окно со списком.
        public void RunPanel([In, MarshalAs(UnmanagedType.IDispatch)] object kompas)
        {
            RunCommand(kompas, 1);
        }

        bool KompasLibrary.IKompasLibrary.FillLibraryMenu(
                KompasLibrary.IKompasLibraryMenu Menu)
        {
            Log("IKompasLibrary.FillLibraryMenu");
            if (Menu == null) return false;
            Menu.AddSubMenu("Поиск текста");
            Menu.AddMenuCommand(1, "Найти текст...");
            Menu.AddMenuCommand(2, "О приложении...");
            Menu.EndSubMenu();
            return true;
        }

        bool KompasLibrary.IKompasLibrary.GetLibraryCommandState(
                [In] int Command, out bool Enable, out int Checked)
        {
            Enable = true; Checked = 0;
            return true;
        }

        string KompasLibrary.IKompasLibrary.GetDisableReason([In] int Command)
        {
            return string.Empty;
        }

        bool KompasLibrary.IKompasLibrary.FillContextPanel(object ContextPanel)
        { return false; }
        bool KompasLibrary.IKompasLibrary.ContextPanelStyleComboChanged(
                string StyleComboID, int styleType, int newValue)
        { return false; }
        object KompasLibrary.IKompasLibrary.GetKompasConverter() { return null; }
        bool KompasLibrary.IKompasLibrary.CreateMacroFromSample(int MacroReference)
        { return false; }

        [return: MarshalAs(UnmanagedType.BStr)]
        public string ExternalMenuItem([In] short number,
                                       [In, Out] ref short itemType,
                                       [In, Out] ref short command)
        {
            itemType = 1;                                  // MENUITEM
            if (number == 1) { command = 1; return "Поиск текста..."; }
            if (number == 2) { command = -1; itemType = 3; return ""; } // ENDMENU
            Log("ExternalMenuItem number=" + number);
            return "";
        }

        public void ExternalRunCommand([In] short command, [In] short mode,
                [In, MarshalAs(UnmanagedType.IDispatch)] object kompas_)
        {
            if (command != 1) return;
            ShowForm(kompas_);
        }

        // ---------- панель инструментов библиотеки (SDK ActiveX) ----------
        // Диагностика: пишем все вызовы контракта в %TEMP%\kts_panel.log
        internal static void Log(string s)
        {
            try
            {
                string p = System.IO.Path.Combine(
                    System.IO.Path.GetTempPath(), "kts_panel.log");
                // лог не должен расти бесконечно: при >256 КБ обрезаем начало
                System.IO.FileInfo fi = new System.IO.FileInfo(p);
                if (fi.Exists && fi.Length > 262144)
                    System.IO.File.WriteAllText(p, "");
                System.IO.File.AppendAllText(p,
                    DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s + "\r\n");
            }
            catch (Exception) { }
        }

        // Идентификатор панели берется из ресурсов модуля (panel.res, ID=30000).
        public int ExternalGetToolBarId([In] short barType, [In] short index)
        {
            // barType: 1 = обычная инструментальная панель, 0 = компактная.
            int r = (barType == 1 && index == 0) ? 30000 : -1;
            Log("ExternalGetToolBarId barType=" + barType + " index=" + index +
                " -> " + r);
            return r;
        }

        [return: MarshalAs(UnmanagedType.Struct)]
        public object ExternalGetResourceModule()
        {
            // native-DLL с ресурсами панели (RCDATA состава + имя), лежит рядом со сборкой
            string res = null;
            try
            {
                string dir = System.IO.Path.GetDirectoryName(
                    System.Reflection.Assembly.GetExecutingAssembly().Location);
                res = System.IO.Path.Combine(dir, "KompasTextSearch.res.dll");
                if (!System.IO.File.Exists(res))
                    res = System.Reflection.Assembly.GetExecutingAssembly().Location;
            }
            catch (Exception) { }
            Log("ExternalGetResourceModule -> " + res);
            return res;
        }

        // значок кнопки команды: КОМПАС может вызвать одну из этих перегрузок
        public int ExternalGetImage([In] short command)
        {
            Log("ExternalGetImage(cmd) " + command);
            return MakeIcon(command);
        }
        public int ExternalGetImage([In] short command, [In] int enableDelete)
        {
            Log("ExternalGetImage(cmd,i) " + command + " del=" + enableDelete);
            return MakeIcon(command);
        }
        public int ExternalGetImage([In] short command, [In, Out] ref short enableDelete)
        {
            enableDelete = 1; // пусть КОМПАС сам освобождает созданный HBITMAP
            Log("ExternalGetImage(cmd,ref) " + command);
            return MakeIcon(command);
        }

        static int MakeIcon(short command)
        {
            try
            {
                var bmp = new System.Drawing.Bitmap(24, 24,
                    System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.Clear(System.Drawing.Color.Transparent);
                    using (var pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(0, 90, 160), 2f))
                    {
                        g.DrawEllipse(pen, 3, 3, 13, 13);
                        g.DrawLine(pen, 15, 15, 21, 21);
                    }
                }
                return (int)(long)bmp.GetHbitmap(System.Drawing.Color.Transparent);
            }
            catch (Exception) { return 0; }
        }

        // вызов из макроса/кнопки без параметров: цепляемся к работающему КОМПАСу
        public void OpenForm()
        {
            object kompas;
            try { kompas = Marshal.GetActiveObject("KOMPAS.Application.5"); }
            catch (Exception ex) { MessageBox.Show("Поиск текста: " + ex.Message); return; }
            ShowForm(kompas);
        }

        // Собственный UI-поток со штатной петлёй WinForms. КОМПАС вызывает
        // библиотеку с потока, который НЕ вытаскивает сообщения из очереди
        // (posted-сообщения и WM_TIMER до окна не доходят, хотя sent-работают),
        // поэтому окно живёт на отдельном STA-потоке с Application.Run().
        static class Ui
        {
            static Control pump;
            static readonly System.Threading.ManualResetEventSlim ready =
                new System.Threading.ManualResetEventSlim();

            public static void Ensure()
            {
                lock (typeof(Ui))
                {
                    if (pump != null && !pump.IsDisposed) return;
                    var th = new System.Threading.Thread(Run);
                    th.SetApartmentState(System.Threading.ApartmentState.STA);
                    th.IsBackground = true;
                    th.Name = "KTS-UI";
                    th.Start();
                    ready.Wait(5000);
                }
            }

            static void Run()
            {
                ready.Reset();
                pump = new Control();
                IntPtr h = pump.Handle;         // хендл на этом потоке
                ready.Set();                    // БЫЛО: не сигнализировалось —
                                                // Ensure() ждал все 5000 мс при
                                                // каждой первой загрузке плагина
                Application.Run();              // нормальный msg-pump
            }

            // выполнить делегат на UI-потоке (синхронно)
            public static void Post(Action a)
            {
                Ensure();
                Control c = pump;
                if (c != null && !c.IsDisposed && c.InvokeRequired) c.Invoke(a);
                else a();
            }

            public static void Shutdown(Action beforeQuit)
            {
                Control c = pump;
                if (c == null || c.IsDisposed) return;
                try
                {
                    Action quit = delegate
                    {
                        if (beforeQuit != null) beforeQuit();
                        Application.ExitThread();
                    };
                    c.Invoke(quit);
                }
                catch (Exception) { }
                pump = null;
            }
        }

        static void ShowForm(object kompas)
        {
            Ui.Post(delegate
            {
                if (form != null && !form.IsDisposed) { form.FocusQuery(); return; }
                try
                {
                    form = new SearchForm(kompas);
                    form.Show();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Поиск текста: " + ex.Message, "Ошибка");
                }
            });
        }

        static void ShowAbout()
        {
            MessageBox.Show(
                "Поиск текста — полнотекстовый поиск по объектам чертежа " +
                "и спецификации КОМПАС-3D v22.\r\n\r\n" +
                "Правообладатель: Солодилов А.Н. (Solodilov A.N.)\r\n" +
                "https://github.com/Utilizator9\r\n\r\n" +
                "Лицензия: PolyForm Noncommercial License 1.0.0.\r\n" +
                "Открытый код с запретом коммерческого использования.\r\n" +
                "https://polyformproject.org/licenses/noncommercial/1.0.0\r\n\r\n" +
                "Исходный код и сборки: https://github.com/Utilizator9/kompas-text-search",
                "О приложении", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ---------- самотест (вызывается тестом, без GUI) ----------
        [return: MarshalAs(UnmanagedType.BStr)]
        public string Selftest(
            [MarshalAs(UnmanagedType.BStr)] string query,
            [Optional, MarshalAs(UnmanagedType.BStr)] object kind,
            [Optional] object useRegex)
        {
            string k = (kind == null || kind is System.Reflection.Missing)
                ? "все" : Convert.ToString(kind);
            bool rx = useRegex != null && !(useRegex is System.Reflection.Missing)
                && Convert.ToBoolean(useRegex);
            object kompas;
            try { kompas = Marshal.GetActiveObject("KOMPAS.Application.5"); }
            catch (Exception ex) { return "no_running_kompas: " + ex.Message; }
            Engine eng;
            try { eng = new Engine(kompas); }
            catch (Exception ex) { return "engine_init_failed: " + ex.Message; }
            object doc = eng.ActiveDoc();
            StringBuilder sb = new StringBuilder();
            sb.Append("doc=").Append(doc == null ? "NONE" :
                Disp.LGet(doc, "Name")).Append(';');
            List<Hit> hits = eng.Search(query, rx, false, k);
            sb.Append("hits=").Append(hits.Count).Append(';');
            for (int i = 0; i < hits.Count && i < 12; i++)
            {
                Engine.FocusResult f = eng.Focus(hits[i]);
                sb.Append("[").Append(hits[i].kind).Append(" '").Append(hits[i].text)
                  .Append("' sel=").Append(f.selected).Append(" zoom=").Append(f.zoomed)
                  .Append(" view=").Append(f.viewSet).Append("] ");
            }
            return sb.ToString();
        }

        [return: MarshalAs(UnmanagedType.BStr)]
        public string TestUi([MarshalAs(UnmanagedType.BStr)] string query)
        {
            object kompas;
            try { kompas = Marshal.GetActiveObject("KOMPAS.Application.5"); }
            catch (Exception ex) { return "no_running_kompas: " + ex.Message; }
            try
            {
                SearchForm f = new SearchForm(kompas);
                string r = f.RunTest(query);
                f.Close();
                return r;
            }
            catch (Exception ex) { return "ui_test_failed: " + ex.Message; }
        }

        // Тест живого поиска (B1): TestLive меняет текст поля — TextChanged
        // запускает живой таймер, он сам ищет; TestStatus() — строка состояния.
        public string TestLive([MarshalAs(UnmanagedType.BStr)] string query)
        {
            string r = "no form";
            Ui.Post(delegate
            {
                if (form == null || form.IsDisposed) r = "no form";
                else { form.SetQuery(query); r = "query set"; }
            });
            return r;
        }

        public string TestStatus()
        {
            string r = "no form";
            Ui.Post(delegate
            {
                r = (form == null || form.IsDisposed) ? "no form" : form.GetStatus();
            });
            return r;
        }

        // проверка B7 без физической клавиатуры: постим WM_HOTKEY себе в
        // message-only окно — тот же путь, что и у реальной комбинации
        public string TestHotkey()
        {
            if (HotkeyWnd.hwnd == IntPtr.Zero) return "hotkey not installed";
            bool ok = PostMessageWMHotkey(HotkeyWnd.hwnd, 0x0312u,
                (UIntPtr)HotkeyWnd.hotkeySlot,
                (UIntPtr)((0x2u | 0x8u) | (HotkeyWnd.hotkeyVk << 16)));
            return "posted=" + ok;
        }

        [DllImport("user32.dll", EntryPoint = "PostMessageW")]
        static extern bool PostMessageWMHotkey(IntPtr h, uint msg, UIntPtr w, UIntPtr l);

        // ---------- диагностика ----------
        [return: MarshalAs(UnmanagedType.BStr)]
        public string Diagnose()
        {
            object kompas;
            try { kompas = Marshal.GetActiveObject("KOMPAS.Application.5"); }
            catch (Exception ex) { return "no_running_kompas: " + ex.Message; }
            Engine eng;
            try { eng = new Engine(kompas); }
            catch (Exception ex) { return "engine_init_failed: " + ex.Message; }
            object doc = eng.ActiveDoc();
            if (doc == null) return "no active doc";
            StringBuilder sb = new StringBuilder();
            sb.Append("doc=").Append(Disp.LGet(doc, "Name")).Append("; ");
            object vlm = Disp.Prop(doc, "IKompasDocument2D", "ViewsAndLayersManager");
            object views = Disp.Prop(vlm, "IViewsAndLayersManager", "Views");
            int vn = Disp.CountOf(views, "IViews");
            sb.Append("views=").Append(vn).Append("; ");
            for (int i = 0; i < vn; i++)
            {
                object v = Disp.ItemOf(views, "IViews", i);
                object cont = v;
                object texts = Disp.Prop(cont, "IDrawingContainer", "DrawingTexts");
                object sym = Disp.Qi(v, "ISymbols2DContainer");
                object ld = Disp.Prop(sym, "ISymbols2DContainer", "LineDimensions");
                sb.Append("v").Append(i).Append(": texts=")
                  .Append(Disp.CountOf(texts, "IDrawingTexts"))
                  .Append(" dims=").Append(Disp.CountOf(ld, "ILineDimensions")).Append("; ");
                int nld = Disp.CountOf(ld, "ILineDimensions");
                for (int j = 0; j < nld && j < 3; j++)
                {
                    object d = Disp.ItemOf(ld, "ILineDimensions", j);
                    object dt = Disp.Qi(d, "IDimensionText");
                    object nv = Disp.Prop(dt, "IDimensionText", "NominalValue");
                    sb.Append("dim").Append(j).Append("=").Append(nv).Append(" ");
                }
            }
            return sb.ToString();
        }

        // ---------- регистрация ----------
        [ComRegisterFunction]
        public static void RegisterKompasLib(Type t)
        {
            string rel = @"Software\Classes\CLSID\{" + t.GUID.ToString() + "}";
            foreach (var root in new[] {
                    Microsoft.Win32.Registry.LocalMachine,
                    Microsoft.Win32.Registry.CurrentUser })
            {
                try
                {
                    Microsoft.Win32.RegistryKey key = root.OpenSubKey(rel, true);
                    if (key == null) continue;
                    key.CreateSubKey("Kompas_Library");
                    Microsoft.Win32.RegistryKey ips =
                        key.OpenSubKey("InprocServer32", true);
                    if (ips != null)
                        ips.SetValue(null,
                            Environment.GetFolderPath(
                                Environment.SpecialFolder.System) + @"\mscoree.dll");
                    key.Close();
                    return;
                }
                catch (Exception) { }
            }
        }

        // ---------- глобальная горячая клавиша Ctrl+Shift+F (B7) ----------
        // Сообщение-only окно (HWND_MESSAGE) на потоке, где вызван InitLibrary
        // (главный поток КОМПАСа): WM_HOTKEY приходит в WndProc.
        class HotkeyWnd : NativeWindow
        {
            const int WM_HOTKEY = 0x0312;
            const int HOTKEY_ID = 0xF101;
            static HotkeyWnd inst;
            public static IntPtr hwnd;          // для диагностики (TestHotkey)
            public static int hotkeySlot = HOTKEY_ID;
            public static uint hotkeyVk;

            [DllImport("user32.dll")]
            static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
            [DllImport("user32.dll")]
            static extern bool UnregisterHotKey(IntPtr hWnd, int id);

            public static void Install()
            {
                if (inst != null) return;
                try
                {
                    var w = new HotkeyWnd();
                    var cp = new CreateParams();
                    cp.Parent = (IntPtr)(-3);            // HWND_MESSAGE
                    w.CreateHandle(cp);
                    // MOD_CONTROL(0x2)|MOD_SHIFT(0x8): сначала 'F', если занято — 'Х'
                    // (VK 'X' — физическая клавиша, не зависит от раскладки)
                    string got = null;
                    uint[] vk = { 0x46, 0x58 };  // F, X
                    string[] nm = { "Ctrl+Shift+F", "Ctrl+Shift+Х" };
                    for (int i = 0; i < vk.Length; i++)
                        if (RegisterHotKey(w.Handle, HOTKEY_ID + i, 0x2 | 0x8, vk[i]))
                        {
                            hotkeySlot = HOTKEY_ID + i;
                            hotkeyVk = vk[i];
                            got = nm[i];
                            break;
                        }
                    if (got == null)
                    {
                        Library.Log("hotkey: не зарегистрирована (занята?)");
                        w.DestroyHandle();
                        return;
                    }
                    inst = w;
                    hwnd = w.Handle;
                    Library.Log("hotkey ok: " + got);
                }
                catch (Exception ex) { Library.Log("hotkey: " + ex.Message); }
            }

            public static void Remove()
            {
                if (inst == null) return;
                try
                {
                    UnregisterHotKey(inst.Handle, hotkeySlot);
                    inst.DestroyHandle();
                }
                catch (Exception) { }
                inst = null;
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_HOTKEY)
                {
                    Library.Log("WM_HOTKEY #" + m.WParam.ToInt32());
                    object k = kompas7;
                    if (k == null)
                        try { k = Marshal.GetActiveObject("KOMPAS.Application.5"); }
                        catch (Exception) { return; }
                    ShowForm(k);
                    return;
                }
                base.WndProc(ref m);
            }
        }

        [ComUnregisterFunction]
        public static void UnregisterKompasLib(Type t)
        {
            string rel = @"Software\Classes\CLSID\{" + t.GUID.ToString() + "}";
            foreach (var root in new[] {
                    Microsoft.Win32.Registry.LocalMachine,
                    Microsoft.Win32.Registry.CurrentUser })
            {
                try
                {
                    Microsoft.Win32.RegistryKey key = root.OpenSubKey(rel, true);
                    if (key == null) continue;
                    key.DeleteSubKey("Kompas_Library", false);
                    key.Close();
                }
                catch (Exception) { }
            }
        }
    }
}
