// Движок поиска: IDispatch::Invoke по memid из kAPI7.tlb (Disp.*) + Qi по интерфейсам.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace KompasTextSearch
{
    public class Hit
    {
        public string text = "";
        public string kind = "";
        public int view = 0;
        public double x = 0, y = 0;
        public bool hasPos = false;
        public bool sheetCS = false; // x,y — в СК листа (ТТ, штамп): нужен
                                     // пересчёт ksSheetToView перед ksZoom
        public double rx = 40, ry = 40; // полуразмеры окна зума
        public string meta = "";
        public object obj = null;
        // для таблиц: координаты найденной ячейки (0-based) и размер сетки —
        // зумим на ячейку, а не на всю таблицу (рамка чертежа — большая таблица)
        public int trow = -1, tcol = -1, trs = 0, tcs = 0;
    }

    public class Engine
    {
        // необязательный лог-хук (для диагностики из плагина; selftest не задаёт)
        public static System.Action<string> LogHook;

        static readonly Regex FieldRe =
            new Regex(@"\^\(#\d+~[^)]*\)([^;~]*);([^~]*)~");

        public object kompas5;   // KompasObject (API5)
        public object app7;      // IApplication (API7)

        public Engine(object kompas)
        {
            kompas5 = kompas;
            app7 = Disp.LCall(kompas, "ksGetApplication7");
            if (app7 == null)
            {
                // объект уже IApplication (API7) — например из .rtw с
                // LibIsOnApplication7=TRUE; API5-фолбэки тогда недоступны
                app7 = kompas;
                kompas5 = null;
            }
            if (app7 == null) throw new Exception("no application interface");
        }

        public object ActiveDoc()
        {
            return Disp.Prop(app7, "IApplication", "ActiveDocument");
        }

        static string CleanFields(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return FieldRe.Replace(s, m =>
            {
                string val = m.Groups[2].Value;
                return string.IsNullOrEmpty(val) ? m.Groups[1].Value : val;
            });
        }

        static string StrOf(object it)
        {
            if (it == null) return null;
            object s = Disp.Prop(it, "IText", "Str");
            if (s == null) s = Disp.Prop(it, "ITextLine", "Str");
            return s == null ? null : Convert.ToString(s);
        }

        static int ToInt(object v, int dflt)
        {
            try { return Convert.ToInt32(v); } catch (Exception) { return dflt; }
        }

        static double ToDbl(object v)
        {
            try { return Convert.ToDouble(v); } catch (Exception) { return 0; }
        }

        static double[] FlattenPoint(object pos)
        {
            if (pos == null) return null;
            var nums = new List<double>();
            Walk(pos, 0, nums);
            if (nums.Count >= 3 && (nums[0] == 0.0 || nums[0] == 1.0))
                nums.RemoveAt(0);
            if (nums.Count >= 2) return new double[] { nums[0], nums[1] };
            return null;
        }

        static void Walk(object v, int depth, List<double> nums)
        {
            if (v == null || depth > 4 || nums.Count >= 6) return;
            if (v is double) { nums.Add((double)v); return; }
            Array arr = v as Array;
            if (arr != null) { foreach (object e in arr) Walk(e, depth + 1, nums); return; }
            try { nums.Add(Convert.ToDouble(v)); } catch (Exception) { }
        }

        // ------- чертёж -------
        string DimCaption(object d)
        {
            object dt = Disp.Qi(d, "IDimensionText");
            if (dt == null) return null;
            string pre = StrOf(Disp.Prop(dt, "IDimensionText", "Prefix")) ?? "";
            string suf = StrOf(Disp.Prop(dt, "IDimensionText", "Suffix")) ?? "";
            string und = StrOf(Disp.Prop(dt, "IDimensionText", "TextUnder")) ?? "";
            string nom = StrOf(Disp.Prop(dt, "IDimensionText", "NominalText")) ?? "";
            if (nom.Length == 0)
            {
                object v = Disp.Prop(dt, "IDimensionText", "NominalValue");
                if (v != null) { try { nom = Convert.ToDouble(v).ToString("G"); } catch (Exception) { } }
            }
            string s = CleanFields((pre + " " + nom + " " + suf + " " + und).Trim());
            object tol = Disp.Prop(dt, "IDimensionText", "Tolerance");
            string ts = tol == null ? "" : (StrOf(tol) ?? Convert.ToString(tol) ?? "");
            if (ts.Length > 0) s += " " + ts;
            return s.Length == 0 ? null : s;
        }

        double[] DimPoint(object d)
        {
            object d2 = Disp.Qi(d, "IDimension2D") ?? d;
            double[] p = FlattenPoint(Disp.Meth(d2, "IDimension2D", "GetTextPosition"));
            if (p == null) p = FlattenPoint(Disp.Meth(d2, "IDimension2D", "GetDimensionPoint"));
            return p;
        }

        void SearchTexts(object container, int vnum, Regex rx, List<Hit> hits)
        {
            object texts = Disp.Prop(container, "IDrawingContainer", "DrawingTexts");
            int n = Disp.CountOf(texts, "IDrawingTexts");
            for (int i = 0; i < n; i++)
            {
                object t = Disp.ItemOf(texts, "IDrawingTexts", i);
                if (t == null) continue;
                string s = StrOf(Disp.Qi(t, "IText"));
                if (string.IsNullOrEmpty(s)) continue;
                s = CleanFields(s);
                foreach (string line in s.Split('\n'))
                    if (rx.Match(line).Success)
                    {
                        Hit h = new Hit();
                        h.text = line.Trim(); h.kind = "текст"; h.view = vnum;
                        h.obj = t;
                        h.x = ToDbl(Disp.Prop(t, "IDrawingText", "X"));
                        h.y = ToDbl(Disp.Prop(t, "IDrawingText", "Y"));
                        h.hasPos = true;
                        hits.Add(h);
                        break;
                    }
            }
        }

        void SearchDims(object sym, string collName, string iface, int vnum, Regex rx, List<Hit> hits)
        {
            object coll = Disp.Prop(sym, "ISymbols2DContainer", collName);
            int n = Disp.CountOf(coll, iface);
            for (int i = 0; i < n; i++)
            {
                object d = Disp.ItemOf(coll, iface, i);
                if (d == null) continue;
                string s = DimCaption(d);
                if (s == null || !rx.Match(s).Success) continue;
                Hit h = new Hit();
                h.text = s.Trim(); h.kind = "размер:" + collName; h.view = vnum;
                h.obj = d;
                double[] p = DimPoint(d);
                if (p != null) { h.x = p[0]; h.y = p[1]; h.hasPos = true; }
                hits.Add(h);
            }
        }

        void SearchSymbols(object sym, int vnum, Regex rx, List<Hit> hits)
        {
            string[] colls = { "Roughs", "Bases", "Leaders", "RemoteElements",
                               "CutLines", "Tolerances", "ViewPointers",
                               "ConditionIntersects" };
            foreach (string nm in colls)
            {
                object coll = Disp.Prop(sym, "ISymbols2DContainer", nm);
                int n = Disp.CountOf(coll, "IDrawingObjects");
                for (int i = 0; i < n; i++)
                {
                    object o = Disp.ItemOf(coll, "IDrawingObjects", i);
                    if (o == null) continue;
                    string s = StrOf(Disp.Qi(o, "IText"));
                    if (!string.IsNullOrEmpty(s) && rx.Match(s).Success)
                    {
                        Hit h = new Hit();
                        h.text = s.Trim(); h.kind = "символ:" + nm; h.view = vnum; h.obj = o;
                        hits.Add(h);
                    }
                    if (nm != "Leaders")
                    {
                        string kind2 = null, iface2 = null;
                        string[] tp = null;
                        if (nm == "ViewPointers") { kind2 = "стрелка вида"; iface2 = "IViewPointer";
                            tp = new string[] { "Text", "AdditionalText" }; }
                        else if (nm == "RemoteElements") { kind2 = "участок"; iface2 = "IRemoteElement";
                            tp = new string[] { "TextUp", "TextDown", "AdditionalText" }; }
                        else if (nm == "CutLines") { kind2 = "разрез"; iface2 = "ICutLine";
                            tp = new string[] { "Text", "AdditionalText" }; }
                        if (kind2 == null) continue;
                        double cx = ToDbl(Disp.Prop(o, iface2,
                            iface2 == "IViewPointer" ? "TextX" :
                            iface2 == "IRemoteElement" ? "Xc" : "X1"));
                        double cy = ToDbl(Disp.Prop(o, iface2,
                            iface2 == "IViewPointer" ? "TextY" :
                            iface2 == "IRemoteElement" ? "Yc" : "Y1"));
                        bool okc = cx != 0 || cy != 0;
                        foreach (string p in tp)
                        {
                            string s2 = StrOf(Disp.Prop(o, iface2, p));
                            if (string.IsNullOrEmpty(s2) || !rx.Match(s2).Success) continue;
                            Hit h = new Hit();
                            h.text = s2.Trim(); h.kind = kind2; h.view = vnum; h.obj = o;
                            h.x = cx; h.y = cy; h.hasPos = okc; h.meta = p;
                            hits.Add(h);
                        }
                        continue;
                    }
                    // выноски: тексты на полке/ветвях (ILeader)
                    foreach (string p in new string[] { "TextOnShelf", "TextUnderShelf",
                        "TextAfterShelf", "TextOnBranch", "TextUnderBranch" })
                    {
                        s = StrOf(Disp.Prop(o, "ILeader", p));
                        if (string.IsNullOrEmpty(s) || !rx.Match(s).Success) continue;
                        Hit h = new Hit();
                        h.text = s.Trim(); h.kind = "выноска"; h.view = vnum; h.obj = o;
                        h.meta = p;
                        hits.Add(h);
                    }
                    // позиции (IPositionLeader): номер + текст под позицией
                    s = StrOf(Disp.Prop(o, "IPositionLeader", "Positions"));
                    if (!string.IsNullOrEmpty(s) && rx.Match(s).Success)
                    {
                        Hit h = new Hit();
                        h.text = s.Trim(); h.kind = "позиция"; h.view = vnum; h.obj = o;
                        hits.Add(h);
                    }
                    s = StrOf(Disp.Prop(o, "IPositionLeader", "UnderPositionText"));
                    if (!string.IsNullOrEmpty(s) && rx.Match(s).Success)
                    {
                        Hit h = new Hit();
                        h.text = s.Trim(); h.kind = "позиция"; h.view = vnum; h.obj = o;
                        h.meta = "под позицией";
                        hits.Add(h);
                    }
                }
            }
        }

        void SearchTables(object sym, int vnum, Regex rx, List<Hit> hits)
        {
            foreach (string cn in new string[] { "DrawingTables", "AssociationTables" })
            {
                object tables = Disp.Prop(sym, "ISymbols2DContainer", cn);
                int n = Disp.CountOf(tables, "IDrawingObjects");
                for (int i = 0; i < n; i++)
                {
                    object t = Disp.ItemOf(tables, "IDrawingObjects", i);
                    if (t == null) continue;
                    object grid = Disp.Qi(t, "ITable");
                    if (grid == null)
                    {
                        // таблица исполнений (ksEmbodimentsTable) и прочие
                        // ассоциативные таблицы: IAssociationTable.Report ->
                        // QI на IReportTable -> Text(r,c) (memid 5006)
                        SearchReportTable(t, vnum, rx, hits);
                        continue;
                    }
                    int nr = ToInt(Disp.Prop(grid, "ITable", "RowsCount"), 0);
                    int nc = ToInt(Disp.Prop(grid, "ITable", "ColumnsCount"), 0);
                    for (int r = 0; r < nr; r++)
                        for (int c = 0; c < nc; c++)
                        {
                            object cell = Disp.PropArg(grid, "ITable", "Cell", r, c);
                            string s = null;
                            if (cell is string) s = (string)cell;
                            else if (cell is double || cell is int) s = Convert.ToString(cell);
                            else if (cell != null)
                            {
                                object txt = Disp.Prop(cell, "ITableCell", "Text");
                                s = StrOf(Disp.Qi(txt, "IText")) ?? StrOf(txt);
                                if (s == null && txt != null &&
                                    txt.GetType().Name != "__ComObject")
                                    s = Convert.ToString(txt);
                            }
                            if (string.IsNullOrEmpty(s) || !rx.Match(s).Success) continue;
                            Hit h = new Hit();
                            h.text = s.Trim(); h.kind = "таблица"; h.view = vnum; h.obj = t;
                            h.meta = "ячейка " + (r + 1) + "x" + (c + 1);
                            h.trow = r; h.tcol = c; h.trs = nr; h.tcs = nc;
                            hits.Add(h);
                        }
                }
            }
        }

        // Ассоциативная таблица (таблица исполнений, связанная с моделью).
        // Cells are in IReport (aux IReportTable) — get them via QueryInterface
        // and Text(r,c) -> IText. The table object itself (IDrawingObject)
        // works for highlighting and bounding boxes.
        void SearchReportTable(object t, int vnum, Regex rx, List<Hit> hits)
        {
            object rep = Disp.Prop(t, "IAssociationTable", "Report");
            if (rep == null) return;
            object rt = Disp.Qi(rep, "IReportTable");
            if (rt == null) return;
            int nr = ToInt(Disp.Prop(rt, "IReportTable", "RowsCount"), 0);
            int nc = ToInt(Disp.Prop(rt, "IReportTable", "ColumnsCount"), 0);
            for (int r = 0; r < nr; r++)
                for (int c = 0; c < nc; c++)
                {
                    object txt = Disp.Qi(Disp.Meth(rt, "IReportTable", "Text", r, c), "IText");
                    string s = txt == null ? null : CleanFields(StrOf(txt));
                    if (string.IsNullOrEmpty(s) || !rx.Match(s).Success) continue;
                    Hit h = new Hit();
                    h.text = s.Trim(); h.kind = "таблица исполнений";
                    h.view = vnum; h.obj = t;
                    h.meta = "ячейка " + (r + 1) + "x" + (c + 1);
                    h.trow = r; h.tcol = c; h.trs = nr > 0 ? nr : 1; h.tcs = nc > 0 ? nc : 1;
                    hits.Add(h);
                }
        }

        public List<Hit> Search(string query, bool regex, bool caseSensitive)
        {
            return Search(query, regex, caseSensitive, "все");
        }

        // kindFilter: все | размеры | тексты | символы | таблицы | штамп | спецификация
        public List<Hit> Search(string query, bool regex, bool caseSensitive, string kindFilter)
        {
            Regex rx;
            try
            {
                rx = new Regex(regex ? query : Regex.Escape(query),
                    caseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase,
                    TimeSpan.FromSeconds(2));   // защита от зависания на «плохом» regex
            }
            catch (Exception) { return new List<Hit>(); }

            var hits = new List<Hit>();
            object doc = ActiveDoc();
            if (doc == null)
            {
                if (LogHook != null) LogHook("Search: ActiveDoc=null");
                return hits;
            }

            // спецификация?
            object spc = Disp.Qi(doc, "ISpecificationDocument");
            object descs = spc == null ? null :
                Disp.Prop(spc, "ISpecificationDocument", "SpecificationDescriptions");
            if (descs != null && Disp.CountOf(descs, "ISpecificationDescriptions") > 0)
            {
                SearchSpec(descs, rx, hits);
                FilterKind(hits, kindFilter);
                return hits;
            }

            object vlm = Disp.Prop(doc, "IKompasDocument2D", "ViewsAndLayersManager");
            object views = Disp.Prop(vlm, "IViewsAndLayersManager", "Views");
            int vn = Disp.CountOf(views, "IViews");
            for (int i = 0; i < vn; i++)
            {
                object v = Disp.ItemOf(views, "IViews", i);
                if (v == null) continue;
                int vnum = ToInt(Disp.Prop(v, "IView", "Number"), i + 1);
                SearchTexts(v, vnum, rx, hits);
                object sym = Disp.Qi(v, "ISymbols2DContainer");
                if (sym != null)
                {
                    SearchDims(sym, "LineDimensions", "ILineDimensions", vnum, rx, hits);
                    SearchDims(sym, "ArcDimensions", "IArcDimensions", vnum, rx, hits);
                    SearchDims(sym, "AngleDimensions", "IAngleDimensions", vnum, rx, hits);
                    SearchDims(sym, "DiametralDimensions", "IDiametralDimensions", vnum, rx, hits);
                    SearchDims(sym, "RadialDimensions", "IRadialDimensions", vnum, rx, hits);
                    SearchDims(sym, "BreakLineDimensions", "IBreakLineDimensions", vnum, rx, hits);
                    SearchDims(sym, "BreakRadialDimensions", "IBreakRadialDimensions", vnum, rx, hits);
                    // HeightDimensions: интерфейс API7, в API5-чертеже коллекция
                    // доступна как общий IDrawingObjects
                    SearchDims(sym, "HeightDimensions", "IDrawingObjects", vnum, rx, hits);
                    SearchSymbols(sym, vnum, rx, hits);
                    SearchTables(sym, vnum, rx, hits);
                }
            }

            // штамп
            object sheets = Disp.Prop(doc, "IKompasDocument", "LayoutSheets");
            int ns = Disp.CountOf(sheets, "ILayoutSheets");
            for (int si = 0; sheets != null && si < ns; si++)
            {
                object sheet = Disp.ItemOf(sheets, "ILayoutSheets", si);
                object stamp = Disp.Prop(sheet, "ILayoutSheet", "Stamp");
                if (stamp == null) continue;
                // штамп — под рабочей областью рамки справа (ГОСТ, 185 мм шириной).
                // GetPlaceInsideFrames(0) => [x1,y1,x2,y2]: x2=правый край рамки,
                // y2=нижний край рабочей области (=верх штампа).
                double sx = 0, sy = 0, fx2 = 0, fy2 = 0;
                bool have = false;
                // GetPlaceInsideFrames(Left,Top,Right,Bottom) — 4 входа-выхода
                // VT_R8|VT_BYREF (tlb: 16389), БЕЗ номера листа.
                double[] outs;
                int gpif = Disp.Memid("ILayoutSheet", "GetPlaceInsideFrames");
                if (gpif != int.MinValue &&
                    Disp.InvokeOut(sheet, gpif, null, 4, out outs) &&
                    outs.Length >= 4)
                {
                    // (x1,y1,x2,y2) рабочей области листа: правый край и
                    // НИЖНИЙ край (= верх штампа)
                    fx2 = Math.Max(outs[0], outs[2]);
                    fy2 = Math.Min(outs[1], outs[3]);
                    sx = fx2 - 92.5;
                    sy = fy2 - 27.5;
                    have = true;
                }
                else
                {
                    // ГОСТ штамп 185x55 в правом нижнем углу формата с полями 5 мм:
                    // центр = (W-5-92.5, 5+27.5)
                    object fmt = Disp.Prop(sheet, "ILayoutSheet", "Format");
                    double fw = ToDbl(Disp.Prop(fmt, "ISheetFormat", "FormatWidth"));
                    sx = fw - 97.5; sy = 32.5; have = fw > 0;
                }
                var seen = new HashSet<int>();
                int cid = ToInt(Disp.Meth(stamp, "IStamp", "GetNextColumnId", 0), 0);
                int guard = 0;
                while (cid != 0 && !seen.Contains(cid) && guard < 300)
                {
                    guard++; seen.Add(cid);
                    object it = Disp.Qi(Disp.Meth(stamp, "IStamp", "Text", cid), "IText");
                    string s = CleanFields(StrOf(it));
                    if (!string.IsNullOrEmpty(s) && rx.Match(s).Success)
                    {
                        Hit h = new Hit();
                        h.text = s.Trim(); h.kind = "штамп";
                        h.meta = "колонка " + cid; h.obj = it;
                        h.view = -1;   // не переключаем вид: координаты СК листа
                        h.x = sx; h.rx = 100;
                        // дополнительные поля основной надписи (id >= 100)
                        // располагаются НАД основным блоком 185x55 — там же по X,
                        // но выше fy2; целься с запасом вверх
                        if (cid >= 100) { h.y = fy2 + 40; h.ry = 60; }
                        else { h.y = sy; h.ry = 30; }
                        h.hasPos = have; h.sheetCS = have;
                        hits.Add(h);
                    }
                    cid = ToInt(Disp.Meth(stamp, "IStamp", "GetNextColumnId", cid), 0);
                }
            }

            // технические требования чертежа (ГОСТ 2.316 «Настоящий чертеж…»)
            SearchTechnicalDemand(doc, rx, hits);

            hits.Sort(delegate(Hit a, Hit b)
            {
                if (a.view != b.view) return a.view.CompareTo(b.view);
                int c = a.y.CompareTo(b.y);
                return c != 0 ? c : a.x.CompareTo(b.x);
            });
            FilterKind(hits, kindFilter);
            return hits;
        }

        // Технические требования чертежа: IDrawingDocument.TechnicalDemand ->
        // ITechnicalDemand.Text (IText, memid 2007 = Str) построчно;
        // координаты блока — ITechnicalDemand.BlocksGabarits (плоский массив
        // x1,y1,x2,y2 на каждый блок).
        void SearchTechnicalDemand(object doc, Regex rx, List<Hit> hits)
        {
            object dd = Disp.Qi(doc, "IDrawingDocument");
            if (dd == null) return;
            object td = Disp.Prop(dd, "IDrawingDocument", "TechnicalDemand");
            if (td == null) return;
            object created = Disp.Prop(td, "ITechnicalDemand", "IsCreated");
            try { if (created != null && !Convert.ToBoolean(created)) return; }
            catch (Exception) { }
            string s = StrOf(Disp.Prop(td, "ITechnicalDemand", "Text"));
            if (string.IsNullOrEmpty(s)) return;
            s = CleanFields(s);

            List<double> g = new List<double>();
            Walk(Disp.Prop(td, "ITechnicalDemand", "BlocksGabarits"), 0, g);
            int nBlocks = g.Count / 4;

            string[] lines = s.Split('\n');
            for (int li = 0; li < lines.Length; li++)
            {
                string line = lines[li].Trim();
                if (line.Length == 0 || !rx.Match(line).Success) continue;
                Hit h = new Hit();
                h.text = line; h.kind = "тех. требования"; h.view = -1;
                h.meta = "строка " + (li + 1);
                if (nBlocks > 0)
                {
                    int bi = 0;
                    List<double> starts = new List<double>();
                    if (nBlocks > 1)
                    {
                        Walk(Disp.Prop(td, "ITechnicalDemand",
                            "BlocksStartLineNumbers"), 0, starts);
                        for (int b = 0; b < nBlocks; b++)
                            if (starts.Count > b && li + 1 >= (int)starts[b]) bi = b;
                    }
                    double bx1 = g[bi * 4], by1 = g[bi * 4 + 1];
                    double bx2 = g[bi * 4 + 2], by2 = g[bi * 4 + 3];
                    // целимся в СТРОКУ, а не в блок целиком: строки ТТ идут
                    // сверху вниз от верхней границы габарита блока
                    int first = starts.Count > bi ? (int)starts[bi] : 0;
                    int last = starts.Count > bi + 1 ? (int)starts[bi + 1]
                                                     : lines.Length;
                    int inBlk = Math.Max(1, last - first);
                    double top = Math.Max(by1, by2), bot = Math.Min(by1, by2);
                    // габарит блока обычно больше текста: считаем строки идущими
                    // сверху вниз с разумным шагом (не больше 12.5 мм)
                    double pitch = Math.Min((top - bot) / inBlk, 12.5);
                    h.x = (bx1 + bx2) / 2;
                    h.y = top - (li - first + 0.5) * pitch;
                    h.rx = Math.Max(30, Math.Abs(bx2 - bx1) / 2);
                    h.ry = Math.Max(10, Math.Min(25, pitch * 2));
                    h.hasPos = true; h.sheetCS = true;
                    h.meta += ", блок " + (bi + 1) + " из " + nBlocks;
                }
                hits.Add(h);
            }
        }

        static void FilterKind(List<Hit> hits, string kindFilter)
        {
            if (string.IsNullOrEmpty(kindFilter) || kindFilter == "все") return;
            List<Hit> keep = new List<Hit>();
            foreach (Hit h in hits)
            {
                bool ok =
                    kindFilter == "размеры"      ? h.kind.StartsWith("размер:") :
                    kindFilter == "тексты"       ? (h.kind == "текст" || h.kind == "выноска" ||
                                                    h.kind == "позиция") :
                    kindFilter == "выноски"      ? (h.kind == "выноска" || h.kind == "позиция") :
                    kindFilter == "позиции"      ? h.kind == "позиция" :
                    kindFilter == "стрелки вида" ? h.kind == "стрелка вида" :
                    kindFilter == "участки"      ? h.kind == "участок" :
                    kindFilter == "разрезы"      ? h.kind == "разрез" :
                    kindFilter == "символы"      ? (h.kind.StartsWith("символ:") ||
                                                    h.kind == "стрелка вида" ||
                                                    h.kind == "участок" || h.kind == "разрез") :
                    kindFilter == "таблицы"      ? (h.kind == "таблица" ||
                                                    h.kind == "таблица исполнений") :
                    // «остальное» — всё, что не тексты/размеры/таблицы
                    kindFilter == "остальное"    ? !(h.kind == "текст" ||
                                                    h.kind == "выноска" ||
                                                    h.kind == "позиция" ||
                                                    h.kind.StartsWith("размер:") ||
                                                    h.kind == "таблица" ||
                                                    h.kind == "таблица исполнений") :
                    kindFilter == "таблица исполнений" ? h.kind == "таблица исполнений" :
                    kindFilter == "штамп"        ? h.kind == "штамп" :
                    kindFilter == "тех. требования" ? h.kind == "тех. требования" :
                    kindFilter == "спецификация" ? h.kind == "спецификация" : true;
                if (ok) keep.Add(h);
            }
            hits.Clear(); hits.AddRange(keep);
        }

        void SearchSpec(object descs, Regex rx, List<Hit> hits)
        {
            int nd = Disp.CountOf(descs, "ISpecificationDescriptions");
            for (int di = 0; di < nd; di++)
            {
                object desc = Disp.ItemOf(descs, "ISpecificationDescriptions", di);
                object objs = Disp.Prop(desc, "ISpecificationDescription", "BaseObjects");
                int no = Disp.CountOf(objs, "ISpecificationBaseObjects");
                for (int oi = 0; oi < no; oi++)
                {
                    object o = Disp.ItemOf(objs, "ISpecificationBaseObjects", oi);
                    object cols = Disp.Prop(o, "ISpecificationBaseObject", "Columns");
                    int nc = Disp.CountOf(cols, "ISpecificationColumns");
                    for (int ci = 0; ci < nc; ci++)
                    {
                        object col = Disp.ItemOf(cols, "ISpecificationColumns", ci);
                        object items = Disp.Prop(col, "ISpecificationColumn", "ColumnItems");
                        int ni = Disp.CountOf(items, "ISpecificationColumnItems");
                        for (int ii = 0; ii < ni; ii++)
                        {
                            object item = Disp.ItemOf(items, "ISpecificationColumnItems", ii);
                            object val = Disp.Prop(item, "ISpecificationColumnItem", "Value");
                            if (val == null) continue;
                            string s = Convert.ToString(val);
                            if (s.Length == 0 || !rx.Match(s).Success) continue;
                            Hit h = new Hit();
                            h.text = s.Trim(); h.kind = "спецификация"; h.obj = o;
                            h.meta = "строка " + (oi + 1) + ", колонка " +
                                     ToInt(Disp.Prop(col, "ISpecificationColumn", "Number"), ci);
                            hits.Add(h);
                        }
                    }
                }
            }
        }

        // ------- фокус -------
        // Цепочка по документации SDK v22 (проверена на живом чертеже):
        //  1) ksOpenView(номер) — «сделать текущим существующий вид»;
        //  2) ksGetObjGabaritRect — габарит объекта, всегда в СК ЛИСТА;
        //  3) ksSheetToView — «пересчитать точку из СК листа в СК ТЕКУЩЕГО
        //     вида» (учитывает начало, масштаб и поворот вида);
        //  4) ksZoom — рамка зума задаётся в СК вида.
        public struct FocusResult { public bool selected; public bool zoomed; public bool viewSet; }

        // Выделение (подсветка) объекта находки в КОМПАСе — без зума.
        // Вид тоже переключаем (ksOpenView), иначе подсветка чужого вида
        // не видна на экране; масштаб при этом не меняется.
        public bool SelectHit(Hit hit)
        {
            if (hit.obj == null || hit.kind == "штамп" || hit.kind == "спецификация")
                return false;
            object doc = ActiveDoc();
            if (doc == null) return false;
            object d2 = Disp.LCall(kompas5, "ActiveDocument2D");
            if (d2 != null && hit.view >= 0)
                Disp.LCall(d2, "ksOpenView", hit.view);
            object sm = Disp.Prop(doc, "IKompasDocument2D1", "SelectionManager");
            if (sm == null) return false;
            Disp.Meth(sm, "ISelectionManager", "UnselectAll");
            object r = Disp.Meth(sm, "ISelectionManager", "Select", hit.obj);
            try { return Convert.ToInt32(r) != 0; } catch (Exception) { return false; }
        }

        public FocusResult Focus(Hit hit)
        {
            FocusResult d = new FocusResult();
            object doc = ActiveDoc();
            if (doc == null) return d;
            object d2 = Disp.LCall(kompas5, "ActiveDocument2D");

            d.selected = SelectHit(hit);
            if (hit.kind == "спецификация") return d;

            // 1) текущий вид = вид находки. SDK обещает 1 при успехе, но
            // на деле КОМПАС возвращает Reference вида (например 1073741835);
            // 0/NULL — неудача.
            if (hit.view >= 0 && d2 != null)
            {
                object op = Disp.LCall(d2, "ksOpenView", hit.view);
                try { d.viewSet = op != null && Convert.ToInt32(op) != 0; } catch (Exception) { }
            }

            double x1, y1, x2, y2;
            if (GabRect(hit.obj, out x1, out y1, out x2, out y2))
            {
                // Таблица: рамка чертежа — большая таблица на весь лист.
                // Ищем НЕ её целиком, а найденную ячейку: делим габарит
                // пропорционально сетке trs x tcs (размеров ячеек API не
                // отдаёт; строка 0 — верхняя, y на листе вверх).
                if (hit.trow >= 0 && hit.trs > 0 && hit.tcs > 0)
                {
                    double cw = (x2 - x1) / hit.tcs;
                    double ch = (y2 - y1) / hit.trs;
                    double cx1 = x1 + hit.tcol * cw;
                    double cy2 = y2 - hit.trow * ch;
                    x1 = cx1; x2 = cx1 + cw; y2 = cy2; y1 = cy2 - ch;
                }
                // 2 СК листа -> СК текущего вида (3). Если ksOpenView не
                // подтвердил переход, SheetToView конвертирует в СК чужого
                // вида — тогда только ручной пересчёт через IView.X/Y/Scale.
                double vx1, vy1, vx2, vy2;
                if (d.viewSet &&
                    SheetToView(d2, x1, y1, out vx1, out vy1) &&
                    SheetToView(d2, x2, y2, out vx2, out vy2))
                { }
                else
                {
                    double vox = 0, voy = 0, vscale = 0;
                    ViewOriginScale(doc, hit.view, out vox, out voy, out vscale);
                    if (vscale > 0 && Math.Abs(vscale - 1.0) > 1e-9)
                    {
                        vx1 = (x1 - vox) / vscale; vy1 = (y1 - voy) / vscale;
                        vx2 = (x2 - vox) / vscale; vy2 = (y2 - voy) / vscale;
                    }
                    else
                    {
                        vx1 = x1 - vox; vy1 = y1 - voy;
                        vx2 = x2 - vox; vy2 = y2 - voy;
                    }
                }
                double mx = Math.Max(8.0, (vx2 - vx1) * 0.30);
                double my = Math.Max(8.0, (vy2 - vy1) * 0.30);
                vx1 -= mx; vy1 -= my; vx2 += mx; vy2 += my;
                if (d2 != null)
                {
                    object kz = Disp.LCall(d2, "ksZoom", vx1, vy1, vx2, vy2);
                    try { d.zoomed = Convert.ToInt32(kz) == 1; } catch (Exception) { }
                }
                return d;
            }
            if (!hit.hasPos) return d;   // нет ни габаритов, ни координат
            // Координаты из свойств символов (штамп, стрелки вида, участки,
            // разрезы) или СК листа (ТТ, доп. поля штампа).
            x1 = hit.x - hit.rx; y1 = hit.y - hit.ry;
            x2 = hit.x + hit.rx; y2 = hit.y + hit.ry;
            if (hit.sheetCS && d2 != null)
            {
                // СК листа -> СК ТЕКУЩЕГО вида (ksSheetToView, memid 0x59);
                // без этого зум на ТТ/штамп уезжает в другое место
                double ax, ay, bx, by;
                if (SheetToView(d2, x1, y1, out ax, out ay) &&
                    SheetToView(d2, x2, y2, out bx, out by))
                { x1 = ax; y1 = ay; x2 = bx; y2 = by; }
            }
            if (d2 != null)
            {
                object kz = Disp.LCall(d2, "ksZoom", x1, y1, x2, y2);
                try { d.zoomed = Convert.ToInt32(kz) == 1; } catch (Exception) { }
            }
            return d;
        }

        // ksDocument2D::ksSheetToView(x, y, outX, outY), memid 0x59 (kAPI5.tlb).
        // СК листа -> СК ТЕКУЩЕГО вида; перед вызовом вид должен быть
        // сделан текущим через ksOpenView.
        bool SheetToView(object d2, double x, double y, out double vx, out double vy)
        {
            vx = vy = 0;
            double[] outs;
            if (!Disp.InvokeOut(d2, 0x59, new object[] { x, y }, 2, out outs))
                return false;
            vx = outs[0]; vy = outs[1];
            return true;
        }

        void ViewOriginScale(object doc, int viewNum,
            out double vox, out double voy, out double vscale)
        {
            vox = voy = vscale = 0;
            object vlm = Disp.Prop(doc, "IKompasDocument2D", "ViewsAndLayersManager");
            object views = Disp.Prop(vlm, "IViewsAndLayersManager", "Views");
            int vn = Disp.CountOf(views, "IViews");
            for (int i = 0; i < vn; i++)
            {
                object v = Disp.ItemOf(views, "IViews", i);
                if (ToInt(Disp.Prop(v, "IView", "Number"), i + 1) != viewNum) continue;
                Disp.PSet(v, "IView", "Current", true);
                vox = ToDbl(Disp.Prop(v, "IView", "X"));
                voy = ToDbl(Disp.Prop(v, "IView", "Y"));
                vscale = ToDbl(Disp.Prop(v, "IView", "Scale"));
                break;
            }
        }

        // Габаритный прямоугольник объекта в координатах листа.
        // SDK: ksDocument2D::ksGetObjGabaritRect(идентификатор объекта,
        // ksRectParam); идентификатор — IDrawingObject.Reference,
        // ksRectParam — KompasObject::GetParamStruct(15 = ko_RectParam),
        // точки прямоугольника — GetpBot()/GetpTop() (x,y).
        bool GabRect(object obj, out double x1, out double y1,
            out double x2, out double y2)
        {
            x1 = y1 = x2 = y2 = 0;
            if (obj == null) return false;
            int refNum;
            object rf = Disp.Prop(obj, "IDrawingObject", "Reference");
            try { refNum = Convert.ToInt32(rf); }
            catch (Exception) { return false; }
            object d2 = Disp.LCall(kompas5, "ActiveDocument2D");
            if (d2 == null) return false;
            object rp = Disp.LCall(kompas5, "GetParamStruct", (short)15);
            if (rp == null) return false;
            object r = Disp.LCall(d2, "ksGetObjGabaritRect", refNum, rp);
            try { if (Convert.ToInt32(r) != 1) return false; }
            catch (Exception) { return false; }
            object bot = Disp.LCall(rp, "GetpBot");
            object top = Disp.LCall(rp, "GetpTop");
            if (bot == null || top == null) return false;
            double bx = ToDbl(Disp.LGet(bot, "x")), by = ToDbl(Disp.LGet(bot, "y"));
            double tx = ToDbl(Disp.LGet(top, "x")), ty = ToDbl(Disp.LGet(top, "y"));
            if (tx <= bx && ty <= by) return false;
            x1 = bx; y1 = by; x2 = tx; y2 = ty;
            return true;
        }
    }
}
