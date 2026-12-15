# -*- coding: utf-8 -*-
"""Генерирует interop_memids.cs: GUID'ы интерфейсов и name->memid из kAPI7.tlb."""
import comtypes, comtypes.typeinfo

TLB = r"C:\Program Files\ASCON\KOMPAS-3D v22\Bin\kAPI7.tlb"
tl = comtypes.typeinfo.LoadTypeLibEx(TLB)

SEEDS = [
 "IApplication","IKompasDocument","IKompasDocument2D","IKompasDocument2D1",
 "IViewsAndLayersManager","IViews","IView1","IView",
 "IDrawingContainer","IDrawingTexts","IDrawingText","IText","ITextLine",
 "ISymbols2DContainer","ILineDimensions","IArcDimensions","IAngleDimensions",
 "IDiametralDimensions","IRadialDimensions","IBreakLineDimensions","IBreakRadialDimensions",
 "ILineDimension","IDimension2D","IDimensionText","ITolerance","ITolerances",
 "IDrawingTables","IDrawingTable","ITable","ITableRange","ITableCell",
 "ISelectionManager","IDrawingObjects","IDrawingObject",
 "ILayoutSheets","ILayoutSheet","IStamp",
 "ISpecificationDocument","ISpecificationDescriptions","ISpecificationDescription",
 "ISpecificationBaseObjects","ISpecificationBaseObject","ISpecificationColumns",
 "ISpecificationColumn","ISpecificationColumnItems","ISpecificationColumnItem","IDocumentFrames","IDocumentFrame",
 "IDrawingDocument","IModelDocument",
 "ILeader","IPositionLeader","ISheetFormat",
 "IViewPointer","IRemoteElement","ICutLine",
]

by = {}
for i in range(tl.GetTypeInfoCount()):
    try:
        nm = tl.GetDocumentation(i)[0]
        if nm and nm not in by:
            by[nm] = tl.GetTypeInfo(i)
    except Exception:
        pass

lines = []
lines.append("// СГЕНЕРИРОВАНО gen_memids.py из kAPI7.tlb — не править вручную.")
lines.append("using System;using System.Collections.Generic;")
lines.append("namespace KompasTextSearch { static class Tlb {")
lines.append("  public static readonly Dictionary<string,Guid> Iid = new Dictionary<string,Guid>{")
missing = []
for s in SEEDS:
    ti = by.get(s)
    if ti is None:
        missing.append(s); continue
    ta = ti.GetTypeAttr()
    lines.append('    {"%s", new Guid("%s")},' % (s, ta.guid))
lines.append("  };")
lines.append("  public static readonly Dictionary<string,Dictionary<string,int>> Mem = new Dictionary<string,Dictionary<string,int>>{")
for s in SEEDS:
    ti = by.get(s)
    if ti is None: continue
    ta = ti.GetTypeAttr()
    ents = []
    seen = set()
    for fi in range(ta.cFuncs):
        fd = ti.GetFuncDesc(fi)
        try:
            names = ti.GetNames(fd.memid)
        except Exception:
            continue
        nm = names[0]
        if not nm or nm in seen: continue
        seen.add(nm)
        mid = fd.memid & 0xFFFFFFFF
        if mid >= 0x80000000: mid -= 0x100000000
        ents.append('{"%s",%d}' % (nm, mid))
    lines.append('    {"%s", new Dictionary<string,int>{%s}},' % (s, ",".join(ents)))
lines.append("  };")
lines.append("}}")
open(r"C:\Users\Utilizator\kompas-3d-ai-bridge\apps\text_search\library\interop_memids.cs",
     "w", encoding="utf-8").write("\n".join(lines))
print("interfaces:", len(SEEDS) - len(missing), "missing:", missing)
