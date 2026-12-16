# -*- coding: utf-8 -*-
# Диагностика подключения «Поиска текста» к КОМПАСу. Без внешних зависимостей
# (только stdlib: ctypes + winreg). Запуск: python check.py
# Вывод пишет на экран и в kts_check.log (рядом со скриптом).
import ctypes, ctypes.wintypes as wt
import os, sys, winreg

CLS = "{D7A39E51-4C2B-4F18-9B7E-2A6C50F41B83}"
PROGID = "KompasTextSearch.Library"
HERE = os.path.dirname(os.path.abspath(__file__))
log_lines = []

def out(s):
    print(s)
    log_lines.append(s)

def hresult_name(hr):
    known = {
        0x80040154: "REGDB_E_CLASSNOTREG — класс не зарегистрирован ( ProgID/CLSID не найден; проверьте register.py; 32/64-битность )",
        0x80070005: "E_ACCESSDENIED — права доступа к разделу реестра",
        0x80131040: "Fusion: сборка не найдена/неверный CodeBase ( имя dll должно быть ровно KompasTextSearch.dll, путь из реестра должен существовать )",
        0x800401E4: "REGDB_E_IIDNOTREG",
        0x80004005: "E_FAIL — dll найдена, но загрузка/инициализация не удалась ( не хватает зависимых dll: KompasLibrary.dll, Kompas6API5/KompasAPI7/Kompas6Constants/KAPITypes )",
        0xC0000135: "DLL_NOT_FOUND — не найден CRT/runtime",
    }
    return known.get(hr & 0xFFFFFFFF, "")

def main():
    out("check.py: python %s, %d-bit" % (sys.version.split()[0],
        64 if sys.maxsize > 2**32 else 32))

    # 1) установленные КОМПАСы
    roots = []
    for hive, path in ((winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\ASCON\KOMPAS-3D"),
                       (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\WOW6432Node\ASCON\KOMPAS-3D")):
        try:
            k = winreg.OpenKey(hive, path)
            for i in range(64):
                try:
                    sub = winreg.EnumKey(k, i)
                except OSError:
                    break
                try:
                    sk = winreg.OpenKey(k, sub)
                    try:
                        p, _ = winreg.QueryValueEx(sk, "Path")
                    except OSError:
                        p = "?"
                    roots.append((sub, p))
                    sk.Close()
                except OSError:
                    pass
            k.Close()
        except OSError:
            pass
    for sub, p in roots:
        out("КОМПАС: версия %s, путь %s (существование: %s)" %
            (sub, p, os.path.isdir(p)))
    if not roots:
        out("КОМПАС в реестре не найден (HKLM SOFTWARE\\ASCON\\KOMPAS-3D пуст)")

    # 2) регистрация COM
    for hive, hn in ((winreg.HKEY_CURRENT_USER, "HKCU"),
                     (winreg.HKEY_LOCAL_MACHINE, "HKLM")):
        base = r"Software\Classes\CLSID\%s" % CLS
        try:
            k = winreg.OpenKey(hive, base + r"\InprocServer32")
            srv, _ = winreg.QueryValueEx(k, "")
            try:
                cb, _ = winreg.QueryValueEx(k, "CodeBase")
            except OSError:
                cb = None
            k.Close()
            try:
                winreg.OpenKey(hive, base + r"\Kompas_Library").Close()
                kl = "есть"
            except OSError:
                kl = "НЕТ (!)"
            out("COM %s: InprocServer32=%s CodeBase=%s Kompas_Library=%s" %
                (hn, srv, cb, kl))
            if cb:
                fp = cb.replace("file:///", "").replace("/", "\\")
                out("   файл по CodeBase существует: %s (%s)" % (os.path.isfile(fp), fp))
        except OSError:
            out("COM %s: CLSID не зарегистрирован" % hn)
    try:
        k = winreg.OpenKey(winreg.HKEY_CLASSES_ROOT, PROGID)
        val, _ = winreg.QueryValueEx(k, "")
        k.Close()
        out("ProgID %s -> %s" % (PROGID, val))
    except OSError:
        out("ProgID %s НЕ найден (!)" % PROGID)

    # 3) попытка создать объект (как это делает КОМПАС)
    class GUID(ctypes.Structure):
        _fields_ = [("a", wt.DWORD), ("b", wt.WORD), ("c", wt.WORD),
                    ("d", wt.BYTE * 8)]
    def mkguid(s):
        s = s.strip("{}").replace("-", "")
        g = GUID()
        g.a = int(s[0:8], 16); g.b = int(s[8:12], 16); g.c = int(s[12:16], 16)
        for i in range(8):
            g.d[i] = int(s[16 + i * 2:18 + i * 2], 16)
        return g
    ole = ctypes.oledll
    try:
        ole32 = ctypes.WinDLL("ole32")
        hr = ole32.CoInitialize(None)
        clsid = mkguid(CLS)
        IID_IUnknown = mkguid("{00000000-0000-0000-C000-000000000046}")
        unk = wt.LPVOID()
        h = ole32.CoCreateInstance(ctypes.byref(clsid), None, 23,  # CLSCTX_ALL
                                   ctypes.byref(IID_IUnknown), ctypes.byref(unk))
        h &= 0xFFFFFFFF
        if h == 0:
            out("CoCreateInstance: OK — COM-активация работает.")
            if unk:
                ole32.CoTaskMemFree  # release не критичен для диагностики
        else:
            out("CoCreateInstance: FAILED HRESULT=0x%08X %s" % (h, hresult_name(h)))
        ole32.CoUninitialize()
    except Exception as e:
        out("CoCreateInstance: ошибка запуска проверки: %r" % e)

    # 4) зависимые dll рядом
    dll = os.path.join(HERE, "KompasTextSearch.dll")
    if os.path.isfile(dll):
        for dep in ("KompasTextSearch.res.dll", "KompasLibrary.dll",
                    "Kompas6API5.dll", "KompasAPI7.dll",
                    "Kompas6Constants.dll", "KAPITypes.dll"):
            p = os.path.join(HERE, dep)
            out("рядом с dll: %s -> %s" % (dep, "есть" if os.path.isfile(p) else "НЕТ (!)"))

    # 5) список подключаемых приложений КОМПАСа (тип Path)
    appdata = os.environ.get("APPDATA", "")
    base = os.path.join(appdata, "ASCON", "KOMPAS-3D")
    if os.path.isdir(base):
        import re as _re
        for nn in sorted(os.listdir(base)):
            cfg = os.path.join(base, nn, "UI_AppPaths.config")
            if not os.path.isfile(cfg):
                continue
            txt = open(cfg, "rb").read().decode("utf-8-sig", errors="replace")
            for m in _re.finditer(r'<App\s+id="([^"]*)"[^>]*?path="([^"]*)"', txt):
                aid, ap = m.group(1), m.group(2).replace("&amp;", "&")
                if "TextSearch" not in aid and "TextSearch" not in ap:
                    continue
                okf = os.path.isfile(ap)
                ext = os.path.splitext(ap)[1].lower()
                out("UI_AppPaths[v%s]: id=%s файл=%s тип=%s %s"
                    % (nn, aid,
                       "ЕСТЬ" if okf else "НЕТ (!)", ext,
                       "" if okf else "<- путь не существует: вот откуда "
                       "«ошибка подключения»"))
                if okf and ext == ".dll":
                    out("   (.dll подключена как Path — для надёжнее "
                        "используйте KompasTextSearch.rtw)")

if __name__ == "__main__":
    main()
    with open(os.path.join(HERE, "kts_check.log"), "w", encoding="utf-8") as f:
        f.write("\n".join(log_lines))
    print("\nСохранено: %s" % os.path.join(HERE, "kts_check.log"))
