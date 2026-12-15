import win32com.client, sys
lib = win32com.client.Dispatch("KompasTextSearch.Library")
print("GetLibraryName:", lib.GetLibraryName())
# контракт меню: item 1 -> caption/command
try:
    r = lib.ExternalMenuItem(1, 0, 0)
    print("ExternalMenuItem(1):", r)
except Exception as e:
    print("ExternalMenuItem err:", e)
for q in sys.argv[1:]:
    print("Selftest", repr(q), "->", lib.Selftest(q))
