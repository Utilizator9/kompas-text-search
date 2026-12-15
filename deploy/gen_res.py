#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Генератор panel.res — Win32-ресурсы панелей прикладной библиотеки КОМПАС.

По SDK (Справка > Создание прикладных библиотек > ActiveX > ExternalGetToolBarId):
панель описывается ресурсами модуля библиотеки:
  RCDATA с ID панели  = список WORD (ID команд библиотеки..., 0xFFFF)
  STRINGTABLE с ID панели = отображаемое имя панели
Компилятор ресурсов (rc.exe) не требуется — .res пишется напрямую (формат RESF).
Потом: csc ... /win32res:panel.res
"""
import struct

BAR_ID = 30000          # ID панели; его возвращает ExternalGetToolBarId
CMD_ID = 1              # ID команды библиотеки (ExternalRunCommand command==1)
BAR_TITLE = "Поиск текста"

def entry(type_field, name_field, data):
    hdr = type_field + name_field
    pad = (-len(hdr)) % 4
    hdr += b"\x00" * pad
    out = struct.pack("<II", len(data), len(hdr)) + hdr + data
    out += b"\x00" * ((-len(data)) % 4)
    return out

def ordinal(v):
    return struct.pack("<HH", 0xFFFF, v)

def res_string_block(str_id, text):
    # RT_STRING: имя = номер блока (str_id >> 4) + 1; внутри — [WORD len][UTF-16]
    block = (str_id >> 4) + 1
    data = struct.pack("<H", len(text)) + text.encode("utf-16-le")
    return entry(ordinal(6), ordinal(block), data)

def main():
    rcdata = struct.pack("<HH", CMD_ID, 0xFFFF)
    body = entry(ordinal(10), ordinal(BAR_ID), rcdata)   # RT_RCDATA = 10
    body += res_string_block(BAR_ID, BAR_TITLE)
    res = struct.pack("<8I", 0x00000020, 0xFFFFFFFF, 0xFFFFFFFF, 0, 0, 0x20, 0, 0)
    res += body
    res += struct.pack("<II", 0, 0xFFFFFFFF)             # конец
    with open("panel.res", "wb") as f:
        f.write(res)
    print("panel.res:", len(res), "bytes; BAR_ID =", BAR_ID)

if __name__ == "__main__":
    main()
