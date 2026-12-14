# -*- coding: utf-8 -*-
"""Генератор C# ComImport-интерфейсов из kAPI7.tlb (аналог tlbimp, только seeds).

Правила:
 - тип-указатель на любой UDT -> object (нужный интерфейс достаем Qi-ом);
 - скалярные типы маппятся точно;
 - порядок объявлений == порядок funcdesc в TYPEATTR == слоты vtable;
 - базовые интерфейсы (first impltype) наследуются, если тоже в срезе.
"""
import sys, io
import comtypes, comtypes.typeinfo
from comtypes.typeinfo import ITypeInfo
from ctypes import oleaut32, WINFUNCTYPE, POINTER, byref
import ctypes

TLB = r"C:\Program Files\ASCON\KOMPAS-3D v22\Bin\kAPI7.tlb"
tl = comtypes.typeinfo.LoadTypeLibEx(TLB)

# VT-константы
VT_EMPTY, VT_NULL, VT_I2, VT_I4, VT_R4, VT_R8, VT_CY, VT_DATE = 0,1,2,3,4,5,6,7
VT_BSTR, VT_DISPATCH, VT_ERROR, VT_BOOL, VT_VARIANT, VT_UNKNOWN, VT_DECIMAL = 8,9,10,11,12,13,14
VT_I1, VT_UI1, VT_UI2, VT_UI4, VT_I8, VT_UI8, VT_INT, VT_UINT = 16,17,18,19,20,21,22,23
VT_VOID, VT_HRESULT, VT_PTR, VT_SAFEARRAY, VT_CARRAY, VT_USERDEFINED = 24,25,26,27,28,29
VT_LPSTR, VT_LPWSTR = 30,31
TKIND_ENUM, TKIND_RECORD, TKIND_MODULE, TKIND_INTERFACE, TKIND_DISPATCH, TKIND_COCLASS = 1,2,3,4,5,8

FTYPEFLAG_FDUAL = 0x80
PARAMFLAG_FIN, PARAMFLAG_FOUT, PARAMFLAG_FRETVAL = 1, 2, 32

SCALAR = {
    VT_I2: "short", VT_UI2: "ushort", VT_I4: "int", VT_UI4: "uint",
    VT_I8: "long", VT_UI8: "ulong", VT_I1: "sbyte", VT_UI1: "byte",
    VT_INT: "int", VT_UINT: "uint",
    VT_R4: "float", VT_R8: "double",
    VT_BSTR: "string", VT_BOOL: "short", VT_HRESULT: "int", VT_ERROR: "int",
}
MARSHAL = {VT_BSTR: "UnmanagedType.BStr", VT_BOOL: "UnmanagedType.VariantBool",
           VT_VARIANT: "UnmanagedType.Struct",
           VT_DISPATCH: "UnmanagedType.IDispatch", VT_UNKNOWN: "UnmanagedType.IUnknown"}

# seed-интерфейсы (остальные типы как object, Qi-ом дотянем)
SEEDS = [
 "IApplication","IKompasDocument","IKompasDocument2D","IKompasDocument2D1",
 "IViewsAndLayersManager","IDrawingViews","IDrawingView","IView",
 "IDrawingContainer","IDrawingTexts","IDrawingText","IText","ITextLine",
 "ISymbols2DContainer","IDrawingDimensions","IDrawingDimension","IDimension2D",
 "IDimensionText","ITolerance",
 "IDrawingTables","IDrawingTable","ITable","ITableRange","ITableCell",
 "ILineDimension","IArcDimension","IAngleDimension","IDiametralDimension",
 "IRadialDimensions","IRadialDimension","IAngleDimensions","IDiametralDimensions",
 "IArcDimensions","IBreakLineDimensions","IBreakRadialDimensions",
 "IDrawingRoughs","IDrawingBases","IDrawingLeaders","IDrawingRemoteElements",
 "IDrawingCutLines","IDrawingTolerances",
 "ISelectionManager","IDrawingObjects",
 "IStamp","IStampColumn","IStampColumns","ILayoutSheets","ILayoutSheet",
 "ISpecificationDocument","ISpecificationDescriptions","ISpecificationDescription",
 "ISpecificationBaseObjects","ISpecificationBaseObject","ISpecificationColumns",
 "ISpecificationColumn","ISpecificationColumnItems","ISpecificationColumnItem",
 "IDrawingObject","IKompasDocument3D",
]

# индекс имен -> ITypeInfo
by_name = {}
for i in range(tl.GetTypeInfoCount()):
    try:
        nm = tl.GetDocumentation(i)[0]
        if nm and nm not in by_name:
            by_name[nm] = tl.GetTypeInfo(i)
    except Exception:
        pass

def td_kind(ti, td):
    """возвращает (vt, base_td or udt_typeinfo_name)"""
    vt = td.vt & 0xFFF
    if vt == VT_USERDEFINED:
        hresult = td.vt >> 12
        ref_ti, hreftype = ti.GetRefTypeInfo(td.vt >> 12)
        name = None
        try:
            for j in range(tl.GetTypeInfoCount()):
                try:
                    if tl.GetTypeInfo(j).__eq__(ref_ti):
                        name = tl.GetDocumentation(j)[0]; break
                except Exception:
                    pass
        except Exception:
            pass
        # надежнее: через GetDocumentation ref_ti
        if name is None:
            try:
                import ctypes as _c
                buf = _c.create_unicode_buffer(256)
                ref_ti.GetDocumentation(-4 if False else -1, buf, None, 0, None)
                name = buf.value
            except Exception:
                name = None
        return ("UDT", name)
    if vt == VT_PTR:
        sub_td = comtypes.typeinfo.TYPEDESC()
        # td.lpElemDesc
        return ("PTR", td.lpElemDesc)
    if vt == VT_SAFEARRAY:
        return ("SAFEARRAY", td.lpElemDesc)
    if vt == VT_CARRAY:
        return ("CARRAY", td.lpElemDesc)
    return ("VT", vt)

def csharp_type(ti, td, out=False):
    kind, info = td_kind(ti, td)
    if kind == "VT":
        if info in SCALAR:
            return SCALAR[info], MARSHAL.get(info)
        if info == VT_VARIANT:
            return "object", "UnmanagedType.Struct"
        if info in (VT_UNKNOWN, VT_DISPATCH):
            return "object", None
        if info == VT_VOID:
            return "void", None
        return "IntPtr", None
    if kind == "UDT":
        # enum -> int
        tinfo = by_name.get(info)
        if tinfo is not None:
            try:
                ta = tinfo.GetTypeAttr()
                if ta.tkind == TKIND_ENUM:
                    return "int", None
            except Exception:
                pass
        return "object", None
    # PTR / SAFEARRAY / CARRAY -> IntPtr
    return "IntPtr", None

def base_iface(ti, ta):
    if ta.cImplTypes == 0:
        return None
    h = ta.GetImplTypeFlags(0)
    ref_ti, _ = ta and ti.GetImplTypeFlags or None, None
    try:
        ref, _ = ti.GetRefTypeOfImplType(0)
        ref_ti2 = tl.GetTypeInfo(0)  # placeholder
        ref_ti2 = ref
        name = None
        # resolve
        ref_ti2 = ti.GetRefTypeInfo(ref)[0]
        import ctypes as _c
        buf = _c.create_unicode_buffer(256)
        ref_ti2.GetDocumentation(-1, buf, None, 0, None)
        name = buf.value
    except Exception:
        return None
    return name

def is_dual(ti, ta):
    try:
        return bool(ta.wTypeFlags & FTYPEFLAG_FDUAL)
    except Exception:
        return False

out = io.StringIO()
out.write("// СГЕНЕРИРОВАНО gen_interop.py из kAPI7.tlb — не править вручную.\n")
out.write("using System;using System.Runtime.InteropServices;\n")
out.write("namespace KompasTextSearch.Interop {\n")

generated = []
skipped = []
for seed in SEEDS:
    ti = by_name.get(seed)
    if ti is None:
        skipped.append(seed + " (нет в tlb)")
        continue
    try:
        ta = ti.GetTypeAttr()
    except Exception as e:
        skipped.append(seed + " ta err")
        continue
    dual = is_dual(ti, ta)
    base = base_iface(ti, ta)
    iface_it = "InterfaceIsDual" if dual else "InterfaceIsIUnknown"
    out.write("\n[ComImport, Guid(\"%s\"), InterfaceType(ComInterfaceType.%s)]\n" % (ta.guid, iface_it))
    out.write("public interface %s%s {\n" % (seed, (" : " + base) if base in SEEDS else ""))
    slots = 0
    for fi in range(ta.cFuncs):
        fd = ti.GetFuncDesc(fi)
        names = ti.GetNames(fd.memid)
        name = names[0] if names else "_m%d" % fd.memid
        invkind = fd.eInvKind  # 1=method,2=property,3=propget,4=propput
        nparams = fd.cParams
        # param flags
        pflags = []
        try:
            for pi in range(nparams):
                pflags.append(fd.GetParamFlags(pi))
        except Exception:
            pflags = [PARAMFLAG_FIN]*nparams
        # собрать аргументы
        args = []
        ret_td = None
        ret_name = None
        for pi in range(nparams):
            td = fd.GetParam(pi)
            cs, mz = csharp_type(ti, td)
            fl = pflags[pi]
            if fl & PARAMFLAG_FRETVAL:
                ret_td, ret_name, ret_mz = td, ("get_" + name if name.startswith("get_") else name), mz
                continue
            if fl & PARAMFLAG_FOUT and not (fl & PARAMFLAG_FIN):
                args.append("out %s %s" % (cs, "p%d" % pi))
            elif fl & PARAMFLAG_FOUT:
                args.append("ref %s %s" % (cs, "p%d" % pi))
            else:
                args.append("%s %s" % (cs, "p%d" % pi))
        if ret_td is None:
            cs, mz = csharp_type(ti, fd.lpElemDesc.GetRestype() if hasattr(fd.lpElemDesc,'GetRestype') else None) if False else ("void", None)
            cs, mz = ("void", None)
        else:
            cs, cs_mz = csharp_type(ti, ret_td)
            mz = cs_mz
        safe = name.replace(".", "_")
        line = "    "
        if mz and cs != "void":
            line += "[return: MarshalAs(UnmanagedType.%s)] " % mz.replace("UnmanagedType.","")
        line += "%s %s(%s);" % (cs, safe, ", ".join(args))
        out.write(line + "\n")
        slots += 1
    out.write("}\n")
    generated.append("%s: %d слотов, dual=%s, base=%s" % (seed, slots, dual, base))

out.write("}\n")
open(r"C:\Users\Utilizator\kompas-3d-ai-bridge\apps\text_search\library\InteropKompas.cs",
     "w", encoding="utf-8").write(out.getvalue())
print("generated:", len(generated))
for g in generated: print(" ", g)
print("skipped:", skipped)
