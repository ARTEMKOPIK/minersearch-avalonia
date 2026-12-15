<p align="center">
  <img src="docs/banner.svg" alt="MinerSearch — Aurora UI" width="100%" />
</p>

<h1 align="center">MinerSearch</h1>

<p align="center">
  <b>Антимайнер для Windows с современным интерфейсом Aurora на Avalonia 11 и реальным ядром сканирования.</b><br/>
  Поиск и обезвреживание скрытых майнеров, руткитов, вредоносных служб, задач планировщика, правил брандмауэра,
  записей реестра и автозапуска.
</p>

<p align="center">
  <a href="https://github.com/ARTEMKOPIK/minersearch-avalonia"><img alt="GitHub" src="https://img.shields.io/badge/GitHub-ARTEMKOPIK%2Fminersearch--avalonia-181717?logo=github&logoColor=white"></a>
  <img alt="Avalonia" src="https://img.shields.io/badge/Avalonia-11.3.23-35E0C8">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-9.0-7B8CFF">
  <img alt="Windows" src="https://img.shields.io/badge/Windows-x64%20%7C%20arm64-0078D4?logo=windows&logoColor=white">
  <img alt="Version" src="https://img.shields.io/badge/version-1.5.0.0-A78BFA">
</p>

---

## О проекте

**MinerSearch** — вспомогательная утилита для поиска и удаления скрытых майнеров и подозрительных объектов в Windows.
Проект состоит из двух частей:

- **Aurora UI** — новый интерфейс на Avalonia UI 11 / .NET 9 с тёмной и светлой темами, кольцевым индикатором
  здоровья системы, мини-кольцами этапов, стеклянными карточками и живым журналом сканирования.
- **MinerSearch.Core** — реальное ядро проверки и лечения, перенесённое из оригинального WinForms-проекта
  [BlendLog/MinerSearch](https://github.com/BlendLog/MinerSearch) (v1.5.0.0, .NET Framework 4.8) и адаптированное
  под .NET 9 без WinForms-зависимостей.

> ⚠️ **Важно перед запуском.** Программа выполняет **реальную** проверку системы и по решению пользователя или
> анализаторов может удалять файлы, службы, задачи планировщика, правила брандмауэра и записи реестра, а также
> помещать файлы в карантин и запрашивать перезагрузку. Запускайте только на тестовой машине или виртуальной
> машине со снимком (snapshot). Приложение не заменяет антивирус и предоставляется «как есть».

## Скриншоты

<p align="center">
  <img src="docs/screenshot-scan.png" alt="Главный экран — сканирование" width="49%" />
  <img src="docs/screenshot-selective.png" alt="Выборочная проверка" width="49%" />
</p>
<p align="center">
  <img src="docs/screenshot-results.png" alt="Результаты проверки" width="49%" />
  <img src="docs/screenshot-quarantine.png" alt="Карантин" width="49%" />
</p>
<p align="center">
  <img src="docs/screenshot-settings.png" alt="Настройки — тёмная тема" width="49%" />
  <img src="docs/screenshot-settings-light.png" alt="Настройки — светлая тема" width="49%" />
</p>
<p align="center">
  <img src="docs/screenshot-about.png" alt="О программе" width="70%" />
</p>

## Возможности

### Сканирование

- Три режима: **Быстрая** проверка, **Полная** (все локальные диски, глубина 16) и **Выборочная** с выбором этапов.
- 12 этапов проверки: руткиты, процессы, реестр, службы, планировщик заданий, брандмауэр, hosts, профили
  пользователей, WMI, сигнатуры, общесистемные каталоги, каталоги автозапуска.
- В выборочном режиме: глубина поиска 1–16, отдельная папка, «только обнаружение», «все локальные диски»,
  удаление задач с отсутствующим файлом, подробный лог.
- Живой прогресс: текущий этап и объект, кольцо прогресса, градиентная шкала, счётчики
  **Найдено / Обезврежено / Подозрения / Пропущено**, поток журнала в реальном времени.
- Кнопка **«Остановить проверку»**: отмена через `CancellationToken`, корректное завершение уже приостановленных
  процессов и сохранение частичных результатов.

### Обзор неизвестных угроз

- Поток скана приостанавливается на этапе ревью; навигация по приложению блокируется до принятия решения.
- Для каждого объекта доступны действия: **Карантин / Удалить / Завершить процесс / Отключить / Пропустить**.
- Массовые действия: «Применить ко всем», «Продолжить с рекомендуемыми», «Пропустить все».
- Показываются причина решения, класс объекта, рекомендация анализатора и SHA-256 файла.

### Результаты

- Сводка и метрики по статусам, фильтры: Все / Угрозы / Подозрительные / Пропущенные.
- Таблица: Тип, Объект (+ SHA-256), Класс, Действие, Примечание; цвета тяжести.
- Баннер **«Требуется перезагрузка»** с подтверждением и реальной перезагрузкой Windows (`shutdown /r /t 0`)
  по кнопке.
- Пустые состояния для чистой системы, остановленной проверки и ошибки сканирования.

### Карантин

- Загрузка реального карантина из `QuarantineManager` (файлы, задачи, службы, записи реестра).
- Восстановление в исходное расположение с защитой от перезаписи существующих файлов
  (подбор свободного имени при коллизии), удаление с подтверждением.
- Пустое состояние на чистой машине.

### Настройки и «О программе»

- Тёмная и светлая темы Aurora (по умолчанию тёмная), переключатель в настройках.
- Язык интерфейса RU/EN (EN — заглушка с уведомлением, интерфейс на русском).
- Тумблеры «Отправлять статистику» и «Автоматически принимать решения для неизвестных объектов»; EULA.
- Версия 1.5.0.0, Device ID с копированием, ссылки на Telegram и GitHub.

## Установка и запуск

### Скачать готовый exe

1. Откройте раздел **Releases** репозитория: <https://github.com/ARTEMKOPIK/minersearch-avalonia/releases>
   (или соберите самостоятельно — см. раздел «Сборка»).
2. Скачайте `MinerSearch.exe` (Windows x64) из **Assets**.
3. Запустите файл. Установка и .NET не требуются: это self-contained single-file сборка.

> exe не подписан: при первом запуске Windows SmartScreen может показать предупреждение.
> Приложение запрашивает права администратора (манифест `requireAdministrator`) — без них проверка служб, реестра,
> задач и лечение системы невозможны.

### Требования

- Windows 10/11 x64 (или Windows ARM64 для сборки `win-arm64`), права администратора.
- Для сборки из исходников: **.NET SDK 9.0** (проверялось на 9.0.321), **Node.js не требуется**.
- Для сборки под Windows дополнительной нагрузки (workload) не нужно; на Linux кросс-публикация `-r win-x64`
  работает без установки workload.

### Быстрый старт

1. Запустите `MinerSearch.exe` и подтвердите запрос UAC.
2. На главном экране выберите **Быстрая**, **Полная** или **Выборочная** проверка.
3. При появлении неизвестных объектов примите решение по каждому (или примените рекомендуемые действия).
4. Изучите результаты; при необходимости помеченные объекты можно восстановить или удалить в «Карантине».
5. Если появился баннер «Требуется перезагрузка» — подтвердите перезагрузку для удаления заблокированных файлов.

## Архитектура

```
┌──────────────────────────────────────────────────────────────────────────┐
│                         Avalonia 11 UI (Aurora)                          │
│  Views/*.axaml  ⇄  ViewModels/MainViewModel  ⇄  ItemViewModels / Palette │
│  RingControl, GradientProgress, Styles/AuroraStyles.axaml, App.axaml     │
└───────────────────────────────────┬──────────────────────────────────────┘
                                    │ IEngine
                    ┌───────────────▼────────────────┐
                    │ Services/MinerSearchCoreEngine │
                    │ адаптер событий и ревью        │
                    └───────────────┬────────────────┘
                                    │ MSearch.Core
┌───────────────────────────────────▼──────────────────────────────────────┐
│                       MinerSearch.Core (net9.0)                          │
│  ScanWorkflow → ScanManager → 12 Scanners                                │
│       │              │                                                   │
│       ▼              ▼                                                   │
│  ThreatManager → ThreatAnalyzers → ThreatDecision                       │
│       │                                                                  │
│       ▼                                                                  │
│  CleanManager → ThreatHandlers (удаление, карантин, службы, задачи, ...)  │
│       │                                                                  │
│       ├── QuarantineManager (список / восстановление / удаление)          │
│       ├── Logger / LocalizedLogger / WinTrust / TaskParser / utils        │
│       └── DBase (сигнатуры MSData) · Win32Wrapper (P/Invoke) · NetLib     │
└──────────────────────────────────────────────────────────────────────────┘
```

### Поток данных

- `MainViewModel` вызывает `IEngine.StartAsync(ScanRequest, token)`, где `ScanRequest` содержит режим, включённые
  этапы, глубину, папку, флаги `ScanOnly` / `AllDrives` / `RemoveEmptyTasks` / `VerboseLog` / авто-принятие решений.
- `MinerSearchCoreEngine` создаёт `ScanWorkflow` и транслирует его события в `IEngine`:
  - `StageChanged` + `ItemProgress` → `ProgressChanged` (12 этапов UI, текущий объект, проценты);
  - `Logger.LogLineWritten` → `LogReceived`;
  - `CountersChanged` → `CountersChanged`;
  - `ThreatManager.DecisionDetected` → `ResultDiscovered`;
  - `ScanCompletedEventArgs` → `Completed` (с `ScanResult[]` и ошибкой, если скан не удался).
- На этапе ревью `ScanWorkflow` вызывает `IScanInteraction.ShowThreatReview`: адаптер поднимает
  `ReviewRequested`, приостанавливает фоновый поток и ждёт `SubmitReview(...)` из UI; выбранные действия
  записываются в `ThreatDecision.UserOverrideAction`, после чего `CleanManager` применяет лечение.
- Карантин в UI работает через `QuarantineManager.List/Restore*/Delete`; после каждого скана список обновляется.

### Структура репозитория

```
MinerSearch.Avalonia.csproj       Avalonia-приложение (net9.0, Avalonia 11.3.23)
Program.cs, App.axaml(.cs)        вход, тема Fluent, ресурсы Aurora (Dark/Light)
app.manifest                      requireAdministrator + PerMonitorV2 DPI
MinerSearch.ico                   иконка приложения и окна
MinerSearch.Core/                 перенесённое ядро (отдельный проект net9.0)
  Core/                           ScanWorkflow, Scanners, ThreatAnalyzers, ThreatHandlers,
                                  ThreatObjects, ThreatDecisions, Managers, ScanOptions
  Infrastructure/                 Logger, LocalizedLogger, QuarantineManager, TaskParser,
                                  WinTrust, UnlockObjectClass, utils
  DBase/, Win32Wrapper/, NetLib/  база признаков, P/Invoke, сетевые утилиты
  Properties/Resources.resx       русские строки локализации ядра
Services/                         IEngine, EngineModels, MinerSearchCoreEngine
Controls/                         RingControl, GradientProgress
ViewModels/                       MainViewModel, ItemViewModels, Palette, RelayCommand
Views/                            MainWindow, ScanView, ResultsView, ReviewView,
                                  QuarantineView, SettingsView, AboutView
Styles/AuroraStyles.axaml         стили Aurora UI
docs/                             banner.svg и актуальные скриншоты
.github/workflows/release.yml     CI: сборка win-x64/win-arm64 и GitHub Release
LICENSE.MD                        лицензия и отказ от ответственности
```

## Статус проекта: что реально, что проверено, а что нет

### Реально работает

- Подключено **реальное ядро**: `ScanWorkflow`, 12 сканеров, все анализаторы, обработчики лечения, `CleanManager`,
  `QuarantineManager`, `Logger`, `WinTrust`, `TaskParser`, `MSData`-сигнатуры, P/Invoke-обёртки Windows.
- Реальные результаты сканирования → таблица результатов, счётчики, журнал, ревью неизвестных, карантин.
- Реальные действия лечения: удаление и карантин файлов/каталогов, завершение процессов, отключение/удаление/
  карантин служб, задач планировщика, правил брандмауэра, подписок WMI, записей реестра, hosts и автозапуска.
- Остановка скана, авто-принятие решений, пустые начальные состояния (0/0/0/0, кольцо 0/100, пустые списки).
- Тёмная и светлая темы Aurora, DPI-манифест, иконка приложения.

### Проверено в этом репозитории

- `dotnet build -c Release`: **0 ошибок, 0 предупреждений** (ядро + UI).
- `dotnet publish -c Release -r win-x64 --self-contained true ...`: получен PE32+ x64 `MinerSearch.exe`.
- Linux-сборка запускалась под Xvfb (1440×900): стартовый экран с пустым состоянием, разделы «Результаты»,
  «Карантин», «Настройки», «О программе», выборочная проверка; проверено состояние ошибки сканирования
  (на Linux Windows-API недоступны — `user32.dll`, поэтому реальный скан честно завершается экраном ошибки,
  а не ложным «система чиста»).
- Скриншоты в `docs/` сняты с текущей сборки.

### Не проверено / ограничения

- **Windows-exe в этом окружении не запускался** (контейнер Linux без Windows/Wine). Предыдущая сборка
  проверялась пользователем на Windows, но текущая пересобранная версия на Windows не тестировалась.
  Проверка реального сканирования, лечения, служб, реестра, WMI, задач, брандмауэра и карантина на Windows —
  на стороне пользователя/тестировщика.
- На Linux большинство Windows-API (реестр, службы, WMI, брандмауэр, P/Invoke `user32/advapi32`) недоступны —
  Linux-сборка предназначена только для проверки UI; запуск скана там ожидаемо завершается ошибкой Windows API.
- Не переносились консольный/CLI-режим (`Program.cs`, `EnvironmentChecker.cs`), WinForms-диалоги, экраны
  WinForms и авто-обновление/отправка логов из `netlib` (библиотека присутствует, UI её не вызывает).
- Настройки темы/языка/тумблеров живут в текущей сессии UI и не сохраняются в реестр/конфиг; язык EN — заглушка.
- Восстановление/удаление объектов карантина требует прав администратора и реальной структуры записей
  QuarantineManager в реестре Windows.
- Самообновление и проверка новых версий из UI не реализованы.
- Антивирус может реагировать на упакованный single-file exe и на действия по лечению системы.

## Дизайн Aurora

- **Тёмная база:** `#070B14` с бирюзово-фиолетовыми радиальными «блобами» на фоне.
- **Акценты:** бирюза `#35E0C8`, фиолет `#A78BFA`, успех `#45E6A8`, предупреждение `#FFC46B`,
  опасность `#FF6B81`; светлая тема — `#EEF1FB` / `#0D9488` / `#7C3AED`.
- **Поверхности:** полупрозрачные стеклянные карточки (`#0FFFFFFF` / `#17FFFFFF`), рамка 1 px, скругления 12–18 px.
- **Типографика:** системный `Segoe UI`, моноширинный `Consolas` для путей, SHA-256 и журнала.
- **Компоненты:** `RingControl` (кольцевые индикаторы здоровья и этапов), `GradientProgress` (градиентная шкала),
  верхняя горизонтальная навигация, карточки режимов, модальные окна журнала/EULA/подтверждений, тосты.
- Темы переключаются в «Настройках»; для Fluent-контролов (чекбоксы, тумблеры, слайдеры) переопределены
  акцентные ресурсы под бирюзовую палитру.

## Сборка и разработка

```sh
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1

# 1. Обычная сборка (ядро + UI)
dotnet build -c Release -p:NuGetAudit=false

# 2. Публикация Windows x64 (self-contained, single-file)
dotnet publish MinerSearch.Avalonia.csproj -c Release -r win-x64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=false \
  -p:NuGetAudit=false

# Результат: bin/Release/net9.0/win-x64/publish/MinerSearch.exe
# ARM64: замените win-x64 на win-arm64
```

Для сборки без single-file уберите `PublishSingleFile`/`IncludeNativeLibrariesForSelfExtract`.

Запуск Linux-сборки для проверки UI (нужен X11 или Xvfb):

```sh
dotnet run -c Debug
# или
xvfb-run -a dotnet bin/Release/net9.0/MinerSearch.dll
```

### CI / релизы

`.github/workflows/release.yml` на каждый push в `main` (или по `workflow_dispatch`):

1. Определяет версию из `version.txt` (сейчас `1.5.0`), при существующем теге инкрементирует patch и формирует тег `vX.Y.Z`.
2. Собирает single-file exe под `win-x64` и `win-arm64` на `windows-latest`.
3. Публикует GitHub Release с `MinerSearch.exe`, `MinerSearch-win-x64.exe`, `MinerSearch-win-arm64.exe`
   и `SHA256SUMS.txt`.

## Лицензия

Проект распространяется на условиях оригинального MinerSearch — см. [LICENSE.MD](LICENSE.MD).
Кратко: ПО создано для поиска и удаления майнеров, предоставляется «как есть» без гарантий; автор не несёт
ответственности за возможный ущерб; приложение не заменяет антивирус. Используйте на свой страх и риск.

## Ссылки

- Репозиторий: <https://github.com/ARTEMKOPIK/minersearch-avalonia>
- Оригинальный MinerSearch: <https://github.com/BlendLog/MinerSearch>
- Telegram-канал разработчика: <https://t.me/MinerSearch_blog>
- Avalonia UI: <https://avaloniaui.net/>
