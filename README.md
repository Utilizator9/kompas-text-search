# Поиск текста — приложение для КОМПАС-3D

Ищет текст по чертежам (.cdw) и спецификациям (.spw).

## Установка

Быстрая установка (рекомендуется):

       python install.py            # самая свежая обнаруженная версия КОМПАСа
       python install.py 23         # конкретная версия (v23)
       python install.py --all      # все установленные версии

   Скрипт сам находит установленные КОМПАС-3D (реестр/Program Files), копирует
   полный комплект в `Libs\KompasTextSearch`, регистрирует компонент и проверяет
   активацию COM, показывая точный HRESULT при отказе.
   Приложение ставится ТОЛЬКО в `<КОМПАС>\Libs\KompasTextSearch`. Если прав на
   запись нет, скрипт готовит комплект в `deploy\KompasTextSearch` и печатает
   команду для ручного копирования — перенесите каталог в `Libs` сами
   (например из архива релиза: внутри уже готовый каталог `KompasTextSearch\`)
   и повторите установку.
   (отчёт по реестру, зависимостям и активации; лог `kts_check.log`).

Установка вручную:

1. Собрать (или взять готовое — см. ниже): `KompasTextSearch.dll`,
   `KompasTextSearch.res.dll`, `KompasTextSearch.rtw`, `KompasTextSearch.xml`,
   `KompasLibrary.dll` и четыре interop-сборки КОМПАС-API (`Kompas6API5.dll`,
   `KompasAPI7.dll`, `Kompas6Constants.dll`, `KAPITypes.dll`). Interop-сборки
   генерируются `build.bat` (утилита TlbImp) из TLB в `<КОМПАС>\SDK\lib`;
   в репозитории они не лежат.

2. Скопировать их в штатное место приложений КОМПАСа (для вашей версии):

       \Libs\KompasTextSearch\

3. Зарегистрировать компонент в реестре своего пользователя (права администратора
   не нужны):

       python build\register.py

   Без аргумента скрипт сам находит `Libs\KompasTextSearch\KompasTextSearch.dll`
   в самой свежей установленной версии КОМПАСа (v22, v23, ...); можно указать
   путь к dll явным аргументом.

4. В `%APPDATA%\ASCON\KOMPAS-3D\<версия>\KOMPAS.kit.config` (UTF-16 LE) в секцию
   приложений добавить строку загрузки .rtw-обёртки (как у штатных приложений):

       <Application libType="lbt_rtw_ocx" path="C:\Program Files\ASCON\KOMPAS-3D vNN\Libs\KompasTextSearch\KompasTextSearch.rtw" id="KompasTextSearch.rtw" libName="Поиск текста" displayName="Поиск текста" autostart="true"/>

   Перезапустить КОМПАС. Проверка: в `%TEMP%\kts_panel.log` появится строка
   `rtw: LibInterfaceNotifyEntry`.

## Сборка

```bat
build\build.bat
```

Скрипт собирает ресурсы панели (`rc.exe` → `KompasTextSearch.res.dll`), затем саму
библиотеку `csc`-ем в `build\KompasTextSearch.dll` и консольную проверку
`selftest.exe`. Перед сборкой скрипт генерирует interop-сборки из TLB
установленного КОМПАС-SDK (`<КОМПАС>\SDK\lib`, путь — в начале скрипта);
нужен TlbImp.exe из Windows SDK. Пути к `rc.exe`/`link.exe` поправьте там же,
если у вас другая версия Windows SDK.

Сборка .rtw-обёртки: `build\build_rtw.bat` (cl.exe из VS BuildTools, x64).

## Версии

- v1.4 — нативная .rtw-обёртка, установка без привязки к v22
- v1.5 — поиск по техническим требованиям, общий список находок
- v1.6 — таблица исполнений, строки ТТ и доп. графы штампа
- v1.7 — одно окно поиска вместо панели свойств
- v1.8 — стрелки вида, размеры высоты, условия сечения; живой поиск,
  сегментный фильтр, хоткей; interop генерируется tlbimp из TLB
  установленного SDK (чужих бинаров в репозитории нет); версия видна
  в свойствах файла (FileVersion = тег релиза)
- v1.9 — исправлена медленная первая загрузка: UI-поток не сигнализировал
  событие готовности и InitLibrary ждал 5 секунд (теперь ~20 мс);
  установка только в Libs (без AppData), в релизном архиве каталог
  `KompasTextSearch\` для переноса в Libs одним копированием

## Лицензия

PolyForm **Noncommercial** 1.0.0 (см. `LICENSE`).
Правообладатель: Солодилов А.Н. — https://github.com/Utilizator9 .
