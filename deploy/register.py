# Per-user COM registration of KompasTextSearch.dll + Kompas_Library section.
import winreg

GUID = "{D7A39E51-4C2B-4F18-9B7E-2A6C50F41B83}"
PROGID = "KompasTextSearch.Library"
DLL = r"C:\Users\Utilizator\kompas-3d-ai-bridge\apps\text_search\library\KompasTextSearch.dll"
ASM = "KompasTextSearch, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null"
CLASS = "KompasTextSearch.Library"

ROOT = winreg.HKEY_CURRENT_USER
BASE = r"Software\Classes"

def mk(path):
    return winreg.CreateKey(ROOT, BASE + "\\" + path)

k = mk(PROGID)
winreg.SetValueEx(k, None, 0, winreg.REG_SZ, "KompasTextSearch.Library")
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

# verify
a = winreg.OpenKey(ROOT, BASE + "\\CLSID\\" + GUID)
winreg.OpenKey(a, "Kompas_Library")
b = winreg.OpenKey(a, "InprocServer32")
print("CodeBase =", winreg.QueryValueEx(b, "CodeBase")[0])
print("HKCU registration OK")
