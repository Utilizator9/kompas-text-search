// Стандартная панель свойств КОМПАСа (IApplication.CreatePropertyManager)
// для «Поиска текста». Паттерн — SDK Sample Step12 / kompas-spiral.
// Элементы: запрос, «регистр», фильтр «Где», статус, список находок.
// Клик по строке списка — подсветка объекта; двойной клик — переход+зум;
// кнопка «Ввод» (зелёная галочка) — выполнить поиск.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Kompas6API5;
using KompasAPI7;
using Kompas6Constants;

namespace KompasTextSearch
{
    public class PropPanel : ksPropertyManagerNotify
    {
        const int ID_QUERY = 1001, ID_CASE = 1002, ID_WHERE = 1003,
                  ID_STATUS = 1004, ID_RES = 1005;

        static PropPanel inst;
        public static bool Show(object kompas)
        {
            try
            {
                if (inst != null && inst.pm != null)
                {
                    inst.pm.Visible = true;
                    return true;
                }
                inst = new PropPanel();
                inst.Create(kompas);
                return true;
            }
            catch (Exception ex)
            {
                Library.Log("PropPanel failed: " + ex.Message);
                inst = null;
                return false;
            }
        }

        IPropertyManager pm;
        IPropertyControl cQuery, cCase, cWhere, cStatus, cRes;
        IPropertyList whereList, resList;
        int cookie;
        Engine engine;
        List<Hit> hits = new List<Hit>();

        // значения фильтра «Где» — ровно токены FilterKind в Engine
        static readonly string[] KINDS = new string[]
            { "", "тексты", "размеры", "выноски", "позиции", "таблицы",
              "символы", "штамп", "тех. требования", "таблица исполнений",
              "спецификация", "стрелки вида", "участки", "разрезы" };

        void Create(object kompas)
        {
            engine = new Engine(kompas);

            IApplication app = GetApp7(kompas);
            if (app == null) throw new Exception("нет IApplication");

            pm = app.CreatePropertyManager(true);
            pm.Layout = PropertyManagerLayout.pmAlignRight;
            pm.Caption = "Поиск текста";
            pm.SetGabaritRect(20, 120, 380, 760);
            pm.SpecToolbar = SpecPropertyToolBarEnum.pnEnterEscCreateSaveSearchHelp;

            PropertyTab tab = pm.PropertyTabs.Add("Поиск");
            IPropertyControls pc = tab.PropertyControls;

            cQuery = pc.Add(ControlTypeEnum.ksControlEditStr);
            cQuery.Id = ID_QUERY; cQuery.Name = "Найти";

            cCase = pc.Add(ControlTypeEnum.ksControlCheckBox);
            cCase.Id = ID_CASE; cCase.Name = "с учётом регистра"; cCase.Value = false;

            cWhere = pc.Add(ControlTypeEnum.ksControlListStr);
            cWhere.Id = ID_WHERE; cWhere.Name = "Где";
            whereList = cWhere as IPropertyList;
            whereList.ClearList();
            whereList.Add("везде");
            whereList.Add("тексты");
            whereList.Add("размеры");
            whereList.Add("выноски");
            whereList.Add("позиции");
            whereList.Add("таблицы");
            whereList.Add("символы");
            whereList.Add("штамп");
            whereList.Add("тех. требования");
            whereList.Add("таблица исполнений");
            whereList.Add("спецификация");
            whereList.Add("стрелки вида");
            whereList.Add("участки");
            whereList.Add("разрезы");
            whereList.SetCurrentByIndex(0);

            cStatus = pc.Add(ControlTypeEnum.ksControlPreviewText);
            cStatus.Id = ID_STATUS; cStatus.Name = "";
            cStatus.Value = "Введите запрос и нажмите Ввод";

            cRes = pc.Add(ControlTypeEnum.ksControlListStr);
            cRes.Id = ID_RES; cRes.Name = "Находки";
            resList = cRes as IPropertyList;
            resList.ClearList();

            IConnectionPointContainer cpc = pm as IConnectionPointContainer;
            if (cpc != null)
            {
                Guid gi = typeof(ksPropertyManagerNotify).GUID;
                IConnectionPoint cp;
                cpc.FindConnectionPoint(ref gi, out cp);
                if (cp != null) cp.Advise(this, out cookie);
            }

            pm.ShowTabs();
            pm.Visible = true;
            Library.Log("PropPanel created, cookie=" + cookie);
        }

        static IApplication GetApp7(object kompas)
        {
            IApplication app = kompas as IApplication;
            if (app == null && kompas != null)
                try
                {
                    KompasObject k5 = (KompasObject)kompas;
                    app = k5.ksGetApplication7() as IApplication;
                }
                catch (Exception) { }
            return app;
        }

        // ---------- поиск ----------
        void DoSearch()
        {
            try
            {
                string q = Convert.ToString(cQuery.Value);
                if (string.IsNullOrEmpty(q)) return;
                bool cs = false;
                try { cs = Convert.ToBoolean(cCase.Value); } catch (Exception) { }
                int w = 0;
                try { w = Convert.ToInt32(cWhere.Value); } catch (Exception) { }
                string kind = (w >= 0 && w < KINDS.Length) ? KINDS[w] : "";

                hits = engine.Search(q, false, cs, kind);
                resList.ClearList();
                for (int i = 0; i < hits.Count && i < 500; i++)
                    resList.Add(hits[i].text + "  [" + hits[i].kind + "]");
                cStatus.Value = "Найдено: " + hits.Count +
                                (hits.Count > 500 ? " (показаны первые 500)" : "");
                Library.Log("PropPanel search q=" + q + " hits=" + hits.Count);
            }
            catch (Exception ex)
            {
                Library.Log("PropPanel search failed: " + ex.Message);
                try { cStatus.Value = "Ошибка: " + ex.Message; } catch (Exception) { }
            }
        }

        void Navigate(int idx, bool zoom)
        {
            if (idx < 0 || idx >= hits.Count) return;
            try
            {
                if (zoom) engine.Focus(hits[idx]);
                else engine.SelectHit(hits[idx]);
            }
            catch (Exception ex) { Library.Log("nav failed: " + ex.Message); }
        }

        // ---------- события панели (ksPropertyManagerNotify) ----------
        public bool ButtonClick(int ButtonID)
        {
            if (ButtonID == (int)SpecPropertyButtonEnum.pbEnter) DoSearch();
            return true;
        }

        public bool ChangeControlValue(IPropertyControl Control)
        {
            // Enter в поле запроса тоже ищет
            if (Control != null && Control.Id == ID_QUERY) DoSearch();
            return true;
        }

        public bool SelectItem(IPropertyControl Control, int Index, bool Select)
        {
            if (Control != null && Control.Id == ID_RES && Select)
                Navigate(Index, false);
            return true;
        }

        public bool DoubleClickItem(IPropertyControl Control, int Index)
        {
            if (Control != null && Control.Id == ID_RES)
                Navigate(Index, true);
            return true;
        }

        public bool EndEditItem(IPropertyControl Control, int Index) { return true; }
        public bool ControlCommand(IPropertyControl Control, int ButtonID) { return true; }
        public bool ButtonUpdate(int ButtonID, ref int Check, ref bool Enable) { return true; }
        public bool ProcessActivate() { return true; }
        public bool ProcessDeactivate() { return true; }
        public bool CommandHelp(int Id) { return true; }
        public bool CheckItem(IPropertyControl Control, int Index, bool Check) { return true; }
        public bool ChangeActiveTab(int TabIndex) { return true; }
        public bool EditFocus(IPropertyControl Control, bool Set) { return true; }
        public bool UserMenuCommand(IPropertyControl Control, int MenuID) { return true; }
        public bool LayoutChanged() { return true; }
        public bool GetContextMenuType(int LX, int LY, ref int ContextMenuType) { return true; }
        public bool FillContextPanel(IProcessContextPanel ContextPanel) { return false; }
        public bool FillContextIconMenu(IProcessContextIconMenu ContextMenu) { return false; }
        public bool ChangeTabExpanded(int TabIndex) { return true; }
    }
}
