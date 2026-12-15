# -*- coding: utf-8 -*-
# KompasTextSearch.xml — манифест «КОМПАС-Приложения» (по образцу Libs/SPRING,
# Libs/Unwrap, Libs/DimChain). UTF-16 LE + BOM, как у всех заводских манифестов.
import os, sys, uuid
sys.stdout.reconfigure(encoding="utf-8")
lib = r"C:\Users\Utilizator\kompas-3d-ai-bridge\apps\text_search\library"

xml = '''<?xml version="1.0" encoding="utf-16"?>
<application id="APP_KompasTextSearch" libName="\u041f\u043e\u0438\u0441\u043a \u0442\u0435\u043a\u0441\u0442\u0430" title="\u041f\u043e\u0438\u0441\u043a \u0442\u0435\u043a\u0441\u0442\u0430" showInMenu="true" autostart="true">

<toolBarSet id="KTS_toolBarSet" title="\u041f\u043e\u0438\u0441\u043a \u0442\u0435\u043a\u0441\u0442\u0430">
    <toolBar id="KTS_main" title="\u041f\u043e\u0438\u0441\u043a \u0442\u0435\u043a\u0441\u0442\u0430" columnsCount="1">
        <appCommand id="1" title="\u041f\u043e\u0438\u0441\u043a \u0442\u0435\u043a\u0441\u0442\u0430"/>
    </toolBar>
</toolBarSet>

<toolBarTray id="cdw_main">
    <toolBarSet id="KTS_toolBarSet"/>
</toolBarTray>

<toolBarTray id="frw_main">
    <toolBarSet id="KTS_toolBarSet"/>
</toolBarTray>

</application>
'''
path = os.path.join(lib, "KompasTextSearch.xml")
with open(path, "wb") as f:
    f.write(b"\xff\xfe" + xml.encode("utf-16-le"))
print("written:", path, os.path.getsize(path))
