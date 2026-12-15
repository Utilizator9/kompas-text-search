# Поиск текста — встраиваемое приложение КОМПАС-3D v22

Прикладная библиотека (ActiveX/.NET). Ищет заданный текст (или regex) во **всех**
объектах чертежа и спецификации и наводит на находку: выделяет, переходит к виду,
приближает окно. Окно поиска живёт внутри процесса КОМПАСа.

## Что ищет (15.12)
| Тип находки | Откуда читается текст | Наведение |
|---|---|---|
| текст | `IText` в чертеже | выделение + зум |
| размеры (линейн./диаметр./радиал. и пр.) | `IDimension2D` → композиция `IDimensionText` | выделение + зум |
| **выноски** | `ILeader`: `TextOnShelf`/`TextUnderShelf`/`TextAfterShelf`/`TextOnBranch`/`TextUnderBranch` (otype 20) | выделение |
| **позиции** | `IPositionLeader`: `Positions`/`UnderPositionText` (otype 21) | выделение |
| **таблицы** | `IDrawingTables` + `AssociationTables` → `ITable.Cell` → `ITableCell.Text` → `IText.Str` | выделение |
| **стрелки вида** | `IViewPointer`: `Text`/`AdditionalText` (+ `TextX`/`TextY`) | выделение + зум |
| **обозначения участков** | `IRemoteElement`: `TextUp`/`TextDown`/`AdditionalText` (+ `Xc`/`Yc`) | выделение + зум |
| **линии разреза** | `ICutLine`: `Text`/`AdditionalText` (+ `X1`/`Y1`) | выделение + зум |
| проч. символы (шероховатость, базы, допуски) | `IText` из `ISymbols2DContainer` | выделение |
| штамп | `IStamp.Text(columnId)` + снятие полей `^(#…)…~` | зум к штампу |
| спецификация | `.spw` через `ISheetSpecifications` | — |

Важно: текст аннотации в КОМПАСе — это **объект `IText`/`ITextLine`**, а не строка.
Читать надо свойство `Str` (через memid-инвоук), иначе `Convert.ToString` даёт мусор
и поиск молча ничего не находит.

## Состав
- `Library.cs` — контракт библиотеки: `GetLibraryName` / `ExternalMenuItem` /
  `ExternalRunCommand` / `OpenForm`, панель (`ExternalGetToolBarId`,
  `ExternalGetResourceModule`, `ExternalGetImage`), диагностика (`Selftest`, `TestUi`).
- `Engine.cs` — движок поиска и наведения. Доступ к API7 идёт через
  `IDispatch::Invoke` по memid, т.к. именованная диспетчеризация члены API7 не
  резолвит (`DISP_E_UNKNOWNNAME`).
- `SearchForm.cs` — форма: поле, «регистр», «regex», «Где:», «Нормоконтроль:»,
  Найти/◀/▶, список попаданий, статус.
- `Disp.cs` — обёртка `IDispatch::Invoke` (VARIANT x64, `VariantClear`).
- `interop_memids.cs` / `gen_memids.py` — таблица GUID и memid из `kAPI7.tlb` (~51 интерфейс).
- `panel.rc` / `gen_res.py` / `KompasTextSearch.res.dll` — ресурсы панели инструментов.
- `register.py` — per-user регистрация COM (`HKCU\Software\Classes`, ветка `Kompas_Library`).
- `selftest.cs` — консольная проверка движка против запущенного КОМПАСа.

## Сборка
```bat
build\build.bat
```
Скрипт вызывает `rc.exe` → `KompasTextSearch.res.dll` (ресурсы панели), затем `csc`
(/win32res с panel.res) → `build\KompasTextSearch.dll`, затем консольный `selftest.exe`.
Пути к rc.exe/link.exe при необходимости поправь в начале скрипта (Windows Kits / VS BuildTools).
Имя сборки обязано совпадать с `/out` (`/out:KompasTextSearch.dll`): HKCU-регистрация
жёстко указывает `Assembly=KompasTextSearch`, иначе активация COM падает с `0x80131040`.
Сборку в `*.new.dll` (обход лока DLL живым КОМПАСом) не деплоить.

## Регистрация (без прав администратора)
```
python tools\register.py build\KompasTextSearch.dll
```
RegAsm на этой машине реестр не пишет, HKLM закрыт — используется `HKCU\Software\Classes`;
КОМПАС v22 такую per-user регистрацию принимает (проверено на живой системе).

## Подключение в КОМПАСе (проверено)
1. Запустить КОМПАС-3D v22.
2. «Приложения» → «Добавить приложения...» → вкладка **ActiveX** (на RTW ProgID не резолвится).
3. В поле «Имя файла» указать `KompasTextSearch.Library` → «Открыть».
4. В «Приложения» появляется пункт «Поиск текста...»; повторный клик активирует окно.

## Своя панель инструментов (проверяется на 15.12)
Библиотека реализует ActiveX-контракт панелей из SDK:
- `ExternalGetToolBarId(barType, index)` — возвращает ID панели 30000 (обычная
  инструментальная панель);
- `ExternalGetResourceModule()` — указывает на `KompasTextSearch.res.dll` рядом со
  сборкой (в ней `RCDATA` состава панели `{команда 1, 0xFFFF}` и `STRINGTABLE` с именем);
- `ExternalGetImage(...)` — рисует значок кнопки (лупа).

После переподключения библиотеки панель включается через
**«Вид → Панели инструментов»** — там должна появиться «Поиск текста».
(Сторонние панели «Сварка-3D», «Пружины», «Развёртки» так и включаются — см.
`Libs/*/SPRING.xml`, `Unwrap.xml`: `application` + `toolBarSet` + `toolBar` +
`appCommand id=`; это и есть те самые ID команд.)

Запасной вариант, если панель не нужна: повесить на кнопку макрос, который
вызывает `OpenForm()` библиотеки (метод цепляется к работающему КОМПАСу сам).

## Проверка без GUI (из внешнего Python)
```
C:\Python314\python.exe test_lib.py "160" "Сталь" "Основание"
```
или
```python
lib = Dispatch("KompasTextSearch.Library")
lib.Selftest("Тест", "все", False)   # hits + sel/zoom/view по каждой находке
lib.TestUi("Тест")                   # прогон формы без показа окна
```
Все аргументы `Selftest` передавать явно (optional-аргументы приходят как
`System.Reflection.Missing`).

## Нормоконтроль (готовые regex)
В форме «Нормоконтроль:» — посадка `H7`, любая посадка, допуск `±`, `Ra`, радиус `R`.
«Где:» — фильтр по типу: все | размеры | тексты | выноски | символы | таблицы | штамп | спецификация.

## Как работает наводка (переработано)
Только документированные функции SDK v22, проверено на живом чертеже:
1. `ksOpenView(номер вида)` — переход к виду находки (при успехе возвращается
   Reference вида, не 1);
2. `ksGetObjGabaritRect` — габарит объекта (есть у ВСЕХ объектов чертежа),
   всегда в системе координат ЛИСТА;
3. `ksSheetToView` — пересчёт углов рамки в СК текущего вида (учитывает начало,
   масштаб и поворот вида); ручной фолбэк — `IView.X/Y/Scale`;
4. `ksZoom` — рамка зума в СК вида, отступ 30 % (минимум 8 мм).
Таблица: зум на найденную ЯЧЕЙКУ — габарит таблицы делится пропорционально
сетке строк/столбцов (размеров ячеек API не отдаёт; при неравных строках
рамки возможное смещение до половины ячейки).

## Известные ограничения
- Документы, открытые скрытым (`Documents.Open(path, False)`), окна не имеют — зум
  невозможен; переоткрыть с `True`.
- В v22 `DocumentFrames.Count == 0` — `IDocumentFrame` (Zoom/команды) из
  Automation недоступен, окно только через API5.
- Объекты штампа `SelectionManager` не выделяет (ограничение API) — только зум к
  области штампа.
- Центр штампа считается по `ILayoutSheet.GetPlaceInsideFrames(0)`
  (`x2-92.5, y2-27.5`), при недоступности — по формату листа (ГОСТ 185×55, поле 5 мм).
