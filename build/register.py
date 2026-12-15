# Per-user COM-регистрация KompasTextSearch.dll (+ секция Kompas_Library).
# Без прав администратора: HKCU\Software\Classes. КОМПАС v22 это принимает.
#
#   python register.py [путь к KompasTextSearch.dll]
# По умолчанию: ..\build\KompasTextSearch.dll относительно этого файла.
import os
import sys
import winreg

GUID = "{D7A39E51-4C2B-4F18-9B7E-2A6C50F41B83}"
PROGID = "KompasTextSearch.Library"
ASM = "KompasTextSearch, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null"
CLASS = "KompasTextSearch.Library"

DLL = sys.argv[1] if len(sys.argv) > 1 else os.path.join(
    os.path.dirname(os.path.abspath(__file__)), r"C:\Program Files\ASCON\KOMPAS-3D v22\Libs\TextSearch", "KompasTextSearch.dll")
DLL = os.path.abspath(DLL)
if not os.path.exists(DLL):
    sys.exit("DLL не найден: " + DLL)
# Имя сборки должно быть KompasTextSearch — проверка по имени файла.
if os.path.basename(DLL) != "KompasTextSearch.dll":
    sys.exit("Файл должен называться KompasTextSearch.dll (имя сборки = /out)")

ROOTK = winreg.HKEY_CURRENT_USER
BASE = r"Software\Classes"

def mk(path):
    return winreg.CreateKey(ROOTK, BASE + "\\" + path)

k = mk(PROGID)
winreg.SetValueEx(k, None, 0, winreg.REG_SZ, PROGID)
winreg.CloseKey(k)
winreg.SetValueEx(mk(PROGID + "\\CLSID"), None, 0, winreg.REG_SZ, GUID)

c = mk("CLSID\\" + GUID)
winreg.SetValueEx(c, None, 0, winreg.REG_SZ, PROGID)
ips = winreg.CreateKey(c, "InprocServer32")
winreg.SetValueEx(ips, None, 0, winreg.REG_SZ, "mscoree.dll")
winreg.SetValueEx(ips, "ThreadingModel", 0, winreg.REG_SZ, "Both")
winreg.SetValueEx(ips, "Class", 0, winreg.REG_SZ, CLASS)
winreg.SetValueEx(ips, "Assembly", 0, winreg.REG_SZ, ASM)
winreg.SetValueEx(ips, "RuntimeVersion", 0, winreg.REG_SZ, "v4.0.30319")
winreg.SetValueEx(ips, "CodeBase", 0, winreg.REG_SZ, "file:///" + DLL.replace("\\", "/"))
v = winreg.CreateKey(ips, "0.0.0.0")
winreg.SetValueEx(v, "Class", 0, winreg.REG_SZ, CLASS)
winreg.SetValueEx(v, "Assembly", 0, winreg.REG_SZ, ASM)
winreg.SetValueEx(v, "RuntimeVersion", 0, winreg.REG_SZ, "v4.0.30319")
winreg.SetValueEx(v, "CodeBase", 0, winreg.REG_SZ, "file:///" + DLL.replace("\\", "/"))
winreg.CloseKey(v); winreg.CloseKey(ips)
winreg.SetValueEx(mk("CLSID\\" + GUID + "\\ProgId"), None, 0, winreg.REG_SZ, PROGID)
winreg.CreateKey(c, "Implemented Categories\\{62C8FE65-4EBB-45E7-B440-6E39B2CDBF29}")
winreg.CreateKey(c, "Kompas_Library")   # <-- сигнал «я приложение КОМПАСа»
winreg.CloseKey(c)

a = winreg.OpenKey(ROOTK, BASE + "\\CLSID\\" + GUID)
winreg.OpenKey(a, "Kompas_Library")
b = winreg.OpenKey(a, "InprocServer32")
print("CodeBase =", winreg.QueryValueEx(b, "CodeBase")[0])
print("HKCU registration OK")
