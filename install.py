# -*- coding: utf-8 -*-
# Установка «Поиска текста» для КОМПАС-3D v22/v23.
#   python install.py            — самая свежая обнаруженная версия КОМПАСа
#   python install.py 23         — конкретная версия (v23)
#   python install.py --all      — все обнаруженные версии
# Делает: копирует dll+xml в <КОМПАС>\Libs\TextSearch, регистрирует COM в HKCU,
# запускает самопроверку активации (как check.py) и пишет kts_install.log.
# Для копирования в Program Files нужны права администратора.
import ctypes, ctypes.wintypes as wt
import glob, os, re, shutil, subprocess, sys, winreg

CLS = "{D7A39E51-4C2B-4F18-9B7E-2A6C50F41B83}"
HERE = os.path.dirname(os.path.abspath(__file__))
DLL_NAME = "KompasTextSearch.dll"
log_lines = []

def out(s):
    print(s)
    log_lines.append(s)

def find_kompas():
    """[(версия_числом, путь установки)] по реестру HKLM."""
    found = {}
    for path in (r"SOFTWARE\ASCON\KOMPAS-3D",
                 r"SOFTWARE\WOW6432Node\ASCON\KOMPAS-3D"):
        try:
            k = winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, path)
        except OSError:
            continue
        for i in range(64):
            try:
                sub = winreg.EnumKey(k, i)
            except OSError:
                break
            if not sub.isdigit():
                continue
            try:
                sk = winreg.OpenKey(k, sub)
                p, _ = winreg.QueryValueEx(sk, "Path")
                if os.path.isdir(p):
                    found[int(sub)] = p.rstrip("\\")
                sk.Close()
            except OSError:
                pass
        k.Close()
    # запасной вариант: каталоги Program Files\ASCON\KOMPAS-3D vNN
    root = os.path.join(os.environ.get("ProgramFiles", r"C:\Program Files"), "ASCON")
    for d in glob.glob(os.path.join(root, "KOMPAS-3D v*")):
        m = re.search(r"v(\d+)$", d)
        if m and int(m.group(1)) not in found:
            found[int(m.group(1))] = d
    return sorted(found.items())

def src_files():
    # Комплект сборки ищем рядом со скриптом: в корне, build\ или src\.
    cands = {"main": [], "res": [], "xml": [], "extra": [], "rtw": []}
    dirs = [HERE, os.path.join(HERE, "build"), os.path.join(HERE, "src"),
            os.path.join(HERE, "KompasTextSearch"),
            os.path.join(HERE, "deploy", "KompasTextSearch")]
    for d in dirs:
        for pat, key in ((DLL_NAME, "main"),
                         ("KompasTextSearch.res.dll", "res"),
                         ("KompasTextSearch.xml", "xml"),
                         ("KompasTextSearch.rtw", "rtw")):
            p = os.path.join(d, pat)
            if os.path.isfile(p):
                cands[key].append(p)
    for d in dirs:
        ex = os.path.join(d, "KompasLibrary.dll")
        if os.path.isfile(ex):
            cands["extra"].append(ex)
        for libname in ("lib", "interop"):
            libd = os.path.join(d, libname)
            if os.path.isdir(libd):
                cands["extra"] += glob.glob(os.path.join(libd, "*.dll"))
    for key, need in (("main", True), ("res", True), ("xml", True)):
        if not cands[key]:
            raise SystemExit("Не найден файл %s (распакуйте архив целиком)"
                             % {"main": DLL_NAME, "res": "res.dll", "xml": "xml"}[key])
    return (cands["main"][0], cands["res"][0], cands["xml"][0],
            sorted(set(cands["extra"])),
            cands["rtw"][0] if cands["rtw"] else None)

def install_one(ver, kpath, main, res, xml, extra, rtw):
    files = (main, res, xml) + tuple(extra) + ((rtw,) if rtw else ())
    dst = os.path.join(kpath, "Libs", "KompasTextSearch")
    try:
        os.makedirs(dst, exist_ok=True)
        for p in files:
            shutil.copy2(p, os.path.join(dst, os.path.basename(p)))
        out("v%d: файлы скопированы в %s" % (ver, dst))
        return dst
    except PermissionError:
        # AppData-фолбэков НЕТ: приложение живёт только в <КОМПАС>\Libs.
        # Готовим комплект рядом со скриптом — пользователь копирует сам.
        stage = os.path.join(HERE, "deploy", "KompasTextSearch")
        os.makedirs(stage, exist_ok=True)
        for p in files:
            shutil.copy2(p, os.path.join(stage, os.path.basename(p)))
        out("v%d: НЕТ ДОСТУПА к %s (нужны права администратора)." % (ver, dst))
        out("     Комплект подготовлен здесь: %s" % stage)
        out("     Скопируйте каталог «KompasTextSearch» в %s и повторите: "
            "python install.py %d" % (os.path.join(kpath, "Libs"), ver))
        return None

def activate_check():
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
    ole32 = ctypes.WinDLL("ole32")
    ole32.CoInitialize(None)
    clsid = mkguid(CLS)
    iid = mkguid("{00000000-0000-0000-C000-000000000046}")
    unk = wt.LPVOID()
    h = ole32.CoCreateInstance(ctypes.byref(clsid), None, 23,
                               ctypes.byref(iid), ctypes.byref(unk)) & 0xFFFFFFFF
    ole32.CoUninitialize()
    return h

def kompas_running():
    try:
        r = subprocess.run(["tasklist", "/FI", "IMAGENAME eq KOMPAS.exe"],
                           capture_output=True)
        return b"KOMPAS.exe" in r.stdout.upper()
    except OSError:
        return False

def ensure_app_path(ver, app_id, path):
    # КОМПАС хранит подключённые приложения в UI_AppPaths.config (тип Path).
    # Если там запись со старой/несуществующей dll (например путь с другой
    # машины или от v22) — КОМПАС даёт «ошибку подключения». Исправляем путь.
    cfg = os.path.join(os.environ.get("APPDATA", ""), "ASCON", "KOMPAS-3D",
                       str(ver), "UI_AppPaths.config")
    if not os.path.isfile(cfg):
        out("v%d: нет %s — запись не добавлялась (подключите вручную)" % (ver, cfg))
        return
    data = open(cfg, "rb").read()
    bom = data.startswith(b"\xef\xbb\xbf")
    txt = data.decode("utf-8-sig", errors="replace")
    esc = path.replace("&", "&amp;")
    pat = re.compile(r'<App\s+id="%s"[^>]*/>' % re.escape(app_id))
    if pat.search(txt):
        old = pat.search(txt).group(0)
        m = re.search(r'path="([^"]*)"', old)
        if m and m.group(1) == esc:
            out("v%d: запись %s в UI_AppPaths.config корректная" % (ver, app_id))
            return
        new = '<App id="%s" path="%s" />' % (app_id, esc)
        txt = pat.sub(lambda _m: new, txt, count=1)
        out("v%d: запись %s в UI_AppPaths.config ИСПРАВЛЕНА: %s -> %s"
            % (ver, app_id, m.group(1) if m else "?", path))
    else:
        add = '    <App id="%s" path="%s" />\r\n' % (app_id, esc)
        for close in ("</XmlRoot>", "</xmlroot>"):
            if close in txt:
                txt = txt.replace(close, add + close, 1)
                break
        else:
            out("v%d: формат %s не распознан — добавьте запись вручную" % (ver, cfg))
            return
        out("v%d: в UI_AppPaths.config добавлена запись %s -> %s" % (ver, app_id, path))
    if kompas_running():
        out("v%d: ВНИМАНИЕ: КОМПАС запущен — при закрытии он может "
            "перезаписать UI_AppPaths.config; проверьте запись после "
            "перезапуска" % ver)
    enc = "utf-8-sig" if bom else "utf-8"
    try:
        shutil.copy2(cfg, cfg + ".kts.bak")
    except OSError:
        pass
    with open(cfg, "wb") as f:
        f.write(txt.encode(enc))

def main():
    args = [a for a in sys.argv[1:]]
    want_all = "--all" in args
    args = [a for a in args if a != "--all"]
    want = [int(a) for a in args]

    kps = find_kompas()
    if not kps:
        out("КОМПАС-3D не обнаружен (ни реестр, ни Program Files).")
        return 1
    out("Обнаружены КОМПАС: " + ", ".join("v%d (%s)" % (v, p) for v, p in kps))
    if want:
        kps = [(v, p) for v, p in kps if v in want]
    elif not want_all:
        kps = kps[-1:]  # самая свежая

    main_, res_, xml_, extra_, rtw_ = src_files()
    out("Комплект: %s%s + %d зависимых dll"
        % (os.path.basename(main_),
           " + " + os.path.basename(rtw_) if rtw_ else "", len(extra_) + 1))

    ok = False
    for ver, kp in kps:
        dst = install_one(ver, kp, main_, res_, xml_, extra_, rtw_)
        if not dst:
            continue
        dll = os.path.join(dst, DLL_NAME)
        if rtw_:
            # «Простая» библиотека подключается путём; кривой/старый путь в
            # UI_AppPaths.config — типичная «ошибка подключения» на новой машине
            ensure_app_path(ver, "APP_KompasTextSearch",
                            os.path.join(dst, "KompasTextSearch.rtw"))
        # регистрация — этим же комплектом
        reg_py = None
        for cand in (os.path.join(HERE, "register.py"),
                     os.path.join(HERE, "build", "register.py")):
            if os.path.isfile(cand):
                reg_py = cand
                break
        if reg_py:
            import subprocess
            r = subprocess.run([sys.executable, reg_py, dll],
                               capture_output=True, text=True)
            out(r.stdout.strip())
            if r.returncode:
                out("регистрация FAILED: " + (r.stderr or r.stdout).strip())
        h = activate_check()
        if h == 0:
            out("v%d: активация COM — OK. Перезапустите КОМПАС: кнопка "
                "«Поиск текста» появится на ленте/в меню Приложения." % ver)
            ok = True
        else:
            out("v%d: активация FAILED HRESULT=0x%08X — пришлите kts_install.log "
                "и kts_check.log (запустите check.py из папки %s)"
                % (ver, h, os.path.join(kp, "Libs", "TextSearch")))
    return 0 if ok else 2

if __name__ == "__main__":
    rc = main()
    with open(os.path.join(HERE, "kts_install.log"), "w", encoding="utf-8") as f:
        f.write("\n".join(log_lines))
    print("\nЛог: %s" % os.path.join(HERE, "kts_install.log"))
    sys.exit(rc)
