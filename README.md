# Поиск текста — приложение для КОМПАС-3D v22

Ищет текст по чертежам (.cdw) и спецификациям (.spw).

## Установка

Быстрая установка (рекомендуется):

       python install.py            # самая свежая обнаруженная версия КОМПАСа
       python install.py 23         # конкретная версия (v23)
       python install.py --all      # все установленные версии

   Скрипт сам находит установленные КОМПАС-3D (реестр/Program Files), копирует
   полный комплект в `Libs\TextSearch`, регистрирует компонент и ПРОВЕРЯЕТ
   активацию COM, показывая точный HRESULT при отказе. Без прав администратора
   кладёт файлы в `%LOCALAPPDATA%\KompasTextSearch` и подсказывает, как
   подключить вручную. Диагностика одной командой: `python build\check.py`
   (отчёт по реестру, зависимостям и активации; лог `kts_check.log`).

Установка вручную:

1. Собрать (или взять готовое — см. ниже): `KompasTextSearch.dll`,
   `KompasTextSearch.res.dll`, `KompasTextSearch.xml`, `KompasLibrary.dll`
   и четыре interop-dll из `src\lib\`: `Kompas6API5.dll`, `KompasAPI7.dll`,
   `Kompas6Constants.dll`, `KAPITypes.dll`.
2. Скопировать их в штатное место приложений КОМПАСа (для вашей версии):

       C:\Program Files\ASCON\KOMPAS-3D v22\Libs\TextSearch\
       C:\Program Files\ASCON\KOMPAS-3D v23\Libs\TextSearch\

   Все перечисленные dll обязаны лежать рядом с основной dll.
3. Зарегистрировать компонент в реестре своего пользователя (права администратора
   не нужны):

       python build\register.py

   Без аргумента скрипт сам находит `Libs\TextSearch\KompasTextSearch.dll`
   в самой свежей установленной версии КОМПАСа (v22, v23, ...); можно указать
   путь к dll явным аргументом.

4. В КОМПАСе: **Приложения → Добавить приложение… → «КОМПАС-Приложения (*.dll)»**
   и указать `...\Libs\TextSearch\KompasTextSearch.dll`. Перезапустить КОМПАС.

## Сборка

```bat
build\build.bat
```

Скрипт собирает ресурсы панели (`rc.exe` → `KompasTextSearch.res.dll`), затем саму
библиотеку `csc`-ем в `build\KompasTextSearch.dll` и консольную проверку
`selftest.exe`. Пути к `rc.exe`/`link.exe` поправьте в начале скрипта, если у вас
другая версия Windows SDK.

Сборка .rtw-обёртки: `build\build_rtw.bat` (cl.exe из VS BuildTools, x64).

Два неочевидных момента:
- имя сборки должно быть `KompasTextSearch` (не `…new`, не `…v2`) — иначе
  COM-активация падает с `0x80131040`;
- `KompasLibrary.dll` нужен не только при сборке (`/r:`), но и рядом с dll при
  запуске.

## Лицензия

PolyForm **Noncommercial** 1.0.0 (см. `LICENSE`).
Правообладатель: Солодилов А.Н. — https://github.com/Utilizator9 .
