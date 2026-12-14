using KompasTextSearch;
using System;
using System.Runtime.InteropServices;
class P
{
    static void Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        object k = Marshal.GetActiveObject("KOMPAS.Application.5");
        Engine e = new Engine(k);
        object doc = e.ActiveDoc();
        string q = a.Length > 0 ? a[0] : "";
        string kind = a.Length > 1 ? a[1] : "все";
        bool rx = a.Length > 2 && a[2] == "1";
        var hits = e.Search(q, rx, false, kind);
        Console.WriteLine("doc=" + Disp.LGet(doc, "Name") + " hits=" + hits.Count);
        foreach (Hit h in hits)
        {
            Engine.FocusResult f = e.Focus(h);
            Console.WriteLine("[" + h.kind + " '" + h.text + "' v" + h.view +
                " x=" + h.x.ToString("F1") + " y=" + h.y.ToString("F1") +
                (string.IsNullOrEmpty(h.meta) ? "" : " " + h.meta) +
                " sel=" + f.selected + " zoom=" + f.zoomed + " view=" + f.viewSet + "]");
        }
    }
}
