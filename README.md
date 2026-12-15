# MinerSearch — Avalonia 11 / .NET 9 (Aurora UI + реальное ядро сканирования)

MinerSearch v1.5.0.0 — антимайнер для Windows (автор BlendLog, github.com/BlendLog/MinerSearch).
Этот репозиторий — новый интерфейс на **Avalonia UI 11.3.23 / .NET 9** (тёмная/светлая тема Aurora)
с **реальным ядром сканирования и лечения**, перенесённым из исходного WinForms-проекта
(`~/projects/MinerSearch`, .NET Framework 4.8, namespace `MSearch.*`).

> ⚠️ **Предупреждение о тестовом запуске.** Программа выполняет реальную проверку системы и по решению
> пользователя/анализаторов может удалять файлы, службы, задачи планировщика, правила брандмауэра и записи
> реестра, а также помещать файлы в карантин. Запускайте только на тестовой машине или виртуальной машине
> со снимком (snapshot). Приложение не является полноценной заменой антивирусу и предоставляется «как есть».

## Что реально, а что нет

### Подключено реальное ядро (папка `MinerSearch.Core/`)

Перенесён и собирается под `net9.0` исходный код ядра без WinForms-зависимостей:

- `Core/ScanWorkflow.cs` — полный цикл проверки: руткиты → процессы → остальные сканеры → сигнатуры →
  обзор неизвестных → очистка; события `StageChanged`, `ItemProgress`, `CountersChanged`, `Completed`,
  `IScanInteraction` (ревью/авто-подтверждение), `ScanRequest` (Quick/Full/Selective, этапы, глубина,
  выбранная папка, ScanOnly, RemoveEmptyTasks, Verbose, FullScan).
- **12 сканеров** (`Core/Scanners/`): `RootkitScanner`, `ProcessScanner`, `RegistryScanner`,
  `ServiceScanner`, `TaskScanner`, `FirewallScanner`, `HostsThreatScanner`, `UserProfileScanner`,
  `WmiScanner`, `SignatureScanner`, `FileSystemThreatScanner`, `ShellStartupScanner`.
- **Анализаторы** (`Core/ThreatAnalyzers/`): процессов, реестра, служб, задач (включая анализ
  PowerShell-скриптов), брандмауэра, hosts, WMI, профилей пользователей, оболочки, файловой системы,
  каталогов, сигнатур, руткитов.
- **Обработчики лечения** (`Core/ThreatHandlers/`): удаление/карантин файлов и каталогов, остановка
  процессов, отключение/удаление/карантин служб, задач, веток реестра, правил брандмауэра, подписок WMI,
  записей hosts, объектов автозапуска и профилей.
- **Менеджеры** (`Core/Managers/`): `ScanManager`, `ThreatManager` (агрегация решений), `CleanManager`
  (порядок очистки, фазы, учёт результатов), `PrivilegeManager`.
- **Инфраструктура** (`Infrastructure/`): `Logger`, `LocalizedLogger`, `QuarantineManager` (список,
  восстановление и удаление файлов/задач/служб/реестра), `TaskParser`, `WinTrust`, `UnlockObjectClass`,
  `LogAnonymizer`, `utils.cs`.
- **База признаков и утилиты**: `DBase/` (`MSData`, `Bfs`, `HashedString`), `Win32Wrapper/`
  (`Native`, `NativeFileOperations`), `NetLib/` (`Internet`, `LogSender`, `UpdateChecker`),
  ресурсы локализации из `Properties/Resources.resx` (используются русские строки, `ActiveLanguage=RU`).
- `Core/ScanResult.cs`, `Core/QuarantineItem.cs` — модели результата и элемента карантина.

### Адаптер ядра

`Services/MinerSearchCoreEngine.cs` реализует контракт `IEngine` поверх `ScanWorkflow`:

- `ProgressChanged` ← `StageChanged` + `ItemProgress` (12 этапов UI, текущий объект, проценты);
- `LogReceived` ← событие `Logger.LogLineWritten` (строки реального журнала ядра);
- `ResultDiscovered` / `Completed` ← `ThreatManager.DecisionDetected` и `ScanCompletedEventArgs`
  (`ScanResult` → `EngineResult` с типом, классом, действием, примечанием, SHA-256 файла, тяжестью);
- `ReviewRequested` / `SubmitReview` ← `IScanInteraction.ShowThreatReview` (поток скана приостанавливается
  до решения пользователя, затем решения передаются в `ThreatDecision.UserOverrideAction`);
- `Stop` — отмена `CancellationToken`, `ScanWorkflow` корректно завершает прерванный скан (`Cancel`);
- поддерживаются режимы Quick/Full/Selective, глубина 1–16, папка, ScanOnly, все диски, пустые задачи,
  подробный лог и авто-принятие решений;
- карантин в UI читается из реального `QuarantineManager.List()`, восстановление и удаление вызывают
  `RestoreFile/RestoreTask/RestoreService/RestoreRegistry` и `Delete`.

### Пустое начальное состояние

Демо-данные из старого прототипа удалены из сборки по умолчанию:

- при запуске на чистом месте счётчики **0 / 0 / 0 / 0**, кольцо здоровья **0 из 100** («Нет данных»),
  списки результатов и карантина пусты, журнал пуст;
- `Models/AppData.cs` содержит только метаданные 12 этапов и подписи действий обзора;
- `Services/SimulationEngine.cs` и демонстрационные результаты/карантин удалены.

### Что вырезано или адаптировано при переносе

- Убраны WinForms-зависимости: `MessageBox`/`DialogDispatcher`/`System.Windows.Forms` в
  `ProcessScanner`, `PrivilegeManager`, `utils.cs` заменены записью в журнал (модальные окна не блокируют
  поток скана); `Program.cs`, `EnvironmentChecker.cs` и WinForms-UI исходника не переносились.
- COM-ссылка `NetFwTypeLib` заменена поздним связыванием (`dynamic`) и минимальными перечислениями
  `NET_FW_ACTION_`/`NET_FW_RULE_DIRECTION_` — сборка не требует COM interop и работает без tlbimp.
- ACL-API (`File.GetAccessControl/SetAccessControl`) переведены на `FileInfo`-расширения .NET 9.
- `ScanWorkflow`: авто-принятие неизвестных больше не читается/не пишется в реестр — значение приходит из
  настроек UI через `IScanInteraction.ConfirmAutoAcceptUnknown()`; `CleanManager.GetDescription` открыт
  для адаптера.
- `Logger` дополнен событием `LogLineWritten`; `QuarantineManager` сделан публичным, в `QuarantineItem`
  добавлена дата помещения.
- Добавлен `app.manifest` с `requireAdministrator`: exe запрашивает права администратора при запуске.

### Ограничения и что не проверено

- Реальное сканирование, лечение, службы, реестр, WMI, задачи, брандмауэр и P/Invoke работают только на
  **Windows**. Сборка `net9.0` собирается и запускается на Linux для проверки UI, но на Linux эти API
  недоступны: скан завершается без находок, подготовка окружения пишет предупреждение в журнал.
- Windows-exe в этом окружении **не запускался** (Linux-контейнер без Windows/Wine). Проверены компиляция,
  публикация PE32+ x64, запуск Linux-сборки под Xvfb и пустое стартовое состояние.
- Не переносились консольный режим (`Program.cs`), загрузка обновлений/отправка логов (`netlib` присутствует
  в сборке, но UI не вызывает), WinForms-диалоги и настройки через реестр (тема/язык/тумблеры живут в UI).
- Восстановление/удаление реальных объектов карантина зависит от прав администратора и структуры записей
  реестра Windows; на Linux список карантина пуст.
- Антивирус может расценивать упаковку single-file exe как подозрительную (как и оригинальный продукт).

## Структура репозитория

```
MinerSearch.Avalonia.csproj      — Avalonia-приложение (net9.0, Avalonia 11.3.23)
Program.cs, App.axaml(.cs)       — вход, тема Fluent, ресурсы Aurora (Dark/Light)
MinerSearch.Core/                — перенесённое реальное ядро (net9.0, отдельный проект)
  Core/ (ScanWorkflow, Scanners, ThreatAnalyzers, ThreatHandlers, ThreatObjects, ThreatDecisions, Managers)
  Infrastructure/ (Logger, LocalizedLogger, QuarantineManager, TaskParser, WinTrust, utils, ...)
  DBase/, Win32Wrapper/, NetLib/, Properties/
Services/IEngine.cs              — контракт движка (события, ревью, Stop)
Services/EngineModels.cs         — EngineResult, EngineReviewItem, EngineQuarantineItem
Services/MinerSearchCoreEngine.cs— адаптер реального ядра
Controls/                        — RingControl, GradientProgress
ViewModels/                      — MainViewModel, ItemViewModels, Palette, RelayCommand
Views/                           — MainWindow, ScanView, ResultsView, ReviewView, QuarantineView,
                                   SettingsView, AboutView (модалки и тосты в MainWindow)
Styles/AuroraStyles.axaml        — стили Aurora UI
docs/, .github/                  — материалы репозитория
```

## Сборка и публикация

Требуется .NET SDK 9. На Linux-контейнере NuGet может требовать прокси-окружение; пакеты также
кэшируются в `~/.nuget/packages`.

```sh
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1

# Сборка (0 ошибок, 0 предупреждений)
dotnet build -c Release -p:NuGetAudit=false

# Публикация self-contained single-file exe для Windows x64
dotnet publish -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=false \
  -p:NuGetAudit=false
```

Результат: `bin/Release/net9.0/win-x64/publish/MinerSearch.exe` (Windows x64, self-contained,
single-file, with native libraries extraction). Для сборки без single-file уберите
`PublishSingleFile`/`IncludeNativeLibrariesForSelfExtract`.

Запуск Linux-сборки для проверки UI (нужен X11/Xvfb):

```sh
dotnet run -c Debug
# или: xvfb-run -a dotnet bin/Debug/net9.0/MinerSearch.dll
```

## Проверка

- `dotnet build -c Release`: exit code 0, 0 ошибок, 0 предупреждений (ядро + UI).
- `dotnet publish -c Release -r win-x64 --self-contained true ...`: получен `MinerSearch.exe`,
  `file` → `PE32+ executable for MS Windows 6.00 (GUI), x86-64`.
- Linux-сборка запускалась под `Xvfb :99` (1440×900), проверены скриншотами: стартовый экран с пустым
  состоянием (0 счётчиков, кольцо 0, пустые результаты/карантин/журнал), запуск быстрой проверки через
  реальный `ScanWorkflow` (на Linux без находок, с записью предупреждения о недоступности Windows API).
- На реальной Windows проверка не выполнялась — см. ограничения выше.
