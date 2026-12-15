# -*- coding: utf-8 -*-
# Добавляет наше приложение в UI_AppPaths.config (реестр загружаемых
# приложений КОМПАС v22, файл в %APPDATA%\ASCON\KOMPAS-3D\22).
# ЗАПУСКАТЬ ПРИ ЗАКРЫТОМ КОМПАСЕ, иначе КОМПАС перезапишет файл при выходе.
# id должен совпадать с <application id="..."> в KompasTextSearch.xml.
import os, sys
sys.stdout.reconfigure(encoding="utf-8")

APP_ID = "APP_KompasTextSearch"
DLL = r"C:\Users\Utilizator\kompas-3d-ai-bridge\apps\text_search\library\KompasTextSearch.dll"

cfg = os.path.join(os.environ["APPDATA"], "ASCON", "KOMPAS-3D", "22", "UI_AppPaths.config")
print("cfg:", cfg)
if not os.path.exists(cfg):
    sys.exit("НЕТ ФАЙЛА: нет профиля v22 / КОМПАС не запускался ни разу")

raw = open(cfg, "rb").read()
if raw[:2] == b"\xff\xfe":
    s, enc = raw[2:].decode("utf-16-le"), "utf-16"
else:
    s, enc = raw.decode("utf-8"), "utf-8"

if APP_ID in s:
    print("уже зарегистрировано — выходим")
    sys.exit(0)
if not os.path.exists(DLL):
    sys.exit("нет DLL: " + DLL)

entry = '  <App id="%s" path="%s" />\r\n' % (APP_ID, DLL)
i = s.rfind("</XmlRoot>")
if i < 0:
    sys.exit("не найден </XmlRoot> — не трогать руками")
s2 = s[:i] + entry + s[i:]
bak = cfg + ".bak"
if not os.path.exists(bak):
    open(bak, "wb").write(raw)
open(cfg, "wb").write((b"\xff\xfe" if enc == "utf-16" else b"") +
                      s2.encode("utf-16-le" if enc == "utf-16" else "utf-8"))
print("ДОБАВЛЕНО:", entry.strip())
print("бэкап:", bak)
