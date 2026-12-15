# -*- coding: utf-8 -*-
# KompasTextSearch.xml — манифест «КОМПАС-Приложения».
# Структура — по официальным образцам АСКОН:
#   SDK/Samples/CSharp.zip -> AutomatNew/Step2.xml (C#-приложение с IKompasLibrary)
#   Libs/IOSO/IOSO-K.xml, Libs/Welding3D/Welding3D.xml
# Ключевые детали: appCommand объявляется ВЕРХНИМ уровнем <application>,
# меню — отдельным <menu> с <appItem>, UTF-16 LE + BOM.
import os, sys
sys.stdout.reconfigure(encoding="utf-8")
lib = r"C:\Users\Utilizator\kompas-3d-ai-bridge\apps\text_search\library"

N = "\u041f\u043e\u0438\u0441\u043a \u0442\u0435\u043a\u0441\u0442\u0430"  # Поиск текста

xml = ('<?xml version="1.0" encoding="utf-16"?>\r\n'
'<application id="APP_KompasTextSearch" libName="' + N + '" title="' + N + '" '
'icon="E001" autostart="true" showInMenu="true" '
'iconFont="#Ascon Icons SDK Base">\r\n'
'\r\n'
'<!-- Команды приложения (верхний уровень, как в Step2.xml) -->\r\n'
'<appCommand id="1" title="' + N + '" appIcon="E002"/>\r\n'
'\r\n'
'<!-- Меню приложения -->\r\n'
'<menu id="APP_KompasTextSearch">\r\n'
'    <appItem id="1" />\r\n'
'</menu>\r\n'
'\r\n'
'<!-- Набор панелей инструментов приложения -->\r\n'
'<toolBarSet id="KTS_toolBarSet" title="' + N + '" appIcon="E001">\r\n'
'    <toolBar id="KTS_main" title="' + N + '" columnsCount="1">\r\n'
'        <appCommand id="1" />\r\n'
'    </toolBar>\r\n'
'</toolBarSet>\r\n'
'\r\n'
'<toolBarTray id="cdw_main">\r\n'
'    <toolBarSet id="KTS_toolBarSet"/>\r\n'
'</toolBarTray>\r\n'
'<toolBarTray id="frw_main">\r\n'
'    <toolBarSet id="KTS_toolBarSet"/>\r\n'
'</toolBarTray>\r\n'
'</application>\r\n')

path = os.path.join(lib, "KompasTextSearch.xml")
with open(path, "wb") as f:
    f.write(b"\xff\xfe" + xml.encode("utf-16-le"))
print("written:", path, os.path.getsize(path))
