<p align="center">
  <img src="docs/banner.svg" alt="MinerSearch — Aurora UI" width="100%">
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Avalonia-11.3.23-35E0C8?style=for-the-badge&labelColor=050712" alt="Avalonia 11.3.23">
  <img src="https://img.shields.io/badge/.NET-9.0-A78BFA?style=for-the-badge&labelColor=050712" alt=".NET 9">
  <img src="https://img.shields.io/badge/Windows-x64-45E6A8?style=for-the-badge&labelColor=050712" alt="Windows x64">
  <img src="https://img.shields.io/badge/version-1.5.0.0-FFC46B?style=for-the-badge&labelColor=050712" alt="version 1.5.0.0">
</p>

<p align="center"><b>MinerSearch</b> — инструмент поиска скрытых майнеров для Windows.<br>Это новая версия интерфейса: выбранный дизайн <b>Aurora</b>, перенесённый на <b>Avalonia UI 11 + .NET 9</b>.</p>

<p align="center">
  <img src="docs/screenshot-scan.png" alt="Главный экран" width="49%">
  <img src="docs/screenshot-results.png" alt="Результаты проверки" width="49%">
</p>

---

## ✨ Что внутри

| | |
|---|---|
| 🌌 **Aurora-эстетика** | Тёмная база `#050712` с бирюзово-фиолетовыми градиентными «блобами», стеклянные поверхности `rgba(255,255,255,.055)` и рамки `1px`, скругления 12–18 px |
| 💠 **Свой взгляд на прогресс** | Кольцевой индикатор здоровья системы, мини-кольца этапов, градиентная шкала `#35E0C8 → #7B8CFF → #A78BFA` |
| 🎨 **Две темы** | Тёмная по умолчанию, светлая — переключателем в «Настройках»; палитра вынесена в ресурсы |
| 🖥️ **Горизонтальная навигация** | Сканирование · Результаты · Карантин · Настройки · О программе |
| 🧭 **Живой скан** | Этапы, текущий объект, журнал, счётчики и кнопка «Остановить проверку» |
| 🛡️ **Ревью угроз** | Построчный выбор действия, «Применить ко всем», «Продолжить с рекомендуемыми», «Пропустить все» |
| 📦 **Один файл** | `MinerSearch.exe` ~44 МиБ, self-contained, Windows x64, без установки .NET |
| 🔒 **Без сети** | Шрифты системные, внешних запросов в рантайме нет |

---

## 🚀 Быстрый старт

1. Скачайте `MinerSearch.exe` из раздела **Releases**.
2. Запустите — установка не требуется.
3. Нажмите на карточку режима: **Быстрая**, **Полная** или **Выборочная** проверка.
4. Если найдены неизвестные объекты — примите решение на экране ревью, затем откройте **Результаты**.

> [!NOTE]
> Nano, `dotnet` на ПК не нужен: exe уже содержит всё необходимое.

---

## 🖼 Скриншоты

<table>
  <tr>
    <td width="50%"><img src="docs/screenshot-scan-run.png" alt="Живой скан"></td>
    <td width="50%"><img src="docs/screenshot-settings.png" alt="Настройки"></td>
  </tr>
  <tr>
    <td align="center">Живой скан: этапы, журнал, счётчики</td>
    <td align="center">Настройки: тема, язык, тумблеры</td>
  </tr>
</table>

---

## 🧩 Возможности

<details open>
<summary><b>Сканирование</b></summary>

- Кольцо здоровья системы и 4 метрики: **Найдено · Обезврежено · Подозрения · Пропущено**
- Три режима: **Быстрый**, **Полный** (все локальные диски), **Выборочный**
- В выборочном: 12 этапов — руткиты, процессы, реестр, службы, планировщик заданий, брандмауэр,
  hosts, профили пользователей, WMI, сигнатуры, общесистемные каталоги, каталоги автозапуска;
  глубина 1–16, выбор папки и чекбоксы «Только обнаружение», «Сканировать все локальные диски»,
  «Удалять задачи с отсутствующим файлом», «Подробный лог»
- Живой прогресс: этап, объект, журнал и кнопка **Остановить проверку**

</details>

<details open>
<summary><b>Ревью неизвестных угроз</b></summary>

- Карточки объектов и действие по каждой строке: **Карантин · Удалить · Завершить процесс · Отключить · Пропустить**
- **Применить ко всем**, **Продолжить с рекомендуемыми**, **Пропустить все**
- Навигация заблокирована, пока решение не принято

</details>

<details open>
<summary><b>Результаты и карантин</b></summary>

- Сводка, метрики, фильтры *Все / Угрозы / Подозрительные / Пропущенные*
- Таблица: *Тип · Объект + SHA-256 · Класс · Действие · Примечание*, цвета тяжести
- Баннер «Требуется перезагрузка» с подтверждением
- Карантин: чекбоксы, выбор всех, восстановление, удаление с подтверждением, пустое состояние

</details>

<details open>
<summary><b>Настройки и «О программе»</b></summary>

- Тема (тёмная/светлая), язык RU/EN, тумблеры статистики и авто-принятия решений, EULA
- Версия 1.5.0.0, Device ID с копированием, ссылки на Telegram и GitHub, дисклеймер
- Модалки журнала, EULA и подтверждений; закрываются по **Escape**

</details>

---

## 🏗 Архитектура

```mermaid
flowchart LR
    subgraph UI["Avalonia UI 11"]
        MW[MainWindow] --> V[Views: Scan · Results · Review · Quarantine · Settings · About]
        V --> VM[ViewModels / MainViewModel]
    end
    VM --> IE{{IEngine}}
    IE --> SIM[SimulationEngine<br/>текущая реализация]
    IE -. адаптер .-> CORE[ScanWorkflow<br/>Core/ из WinForms-версии]

    classDef accent fill:#0d2f33,stroke:#35E0C8,stroke-width:1.5px,color:#eef0ff;
    class IE,SIM,CORE accent;
```

```
MinerSearch.Avalonia.csproj
Program.cs, App.axaml(.cs)     — вход, тема Fluent, ресурсы Aurora (Dark/Light)
Controls/                      — RingControl, GradientProgress
Models/AppData.cs              — этапы, результаты, карантин, действия ревью
Services/IEngine.cs            — контракт движка
Services/SimulationEngine.cs   — симулятор скана (текущая реализация)
ViewModels/                    — MainViewModel, ItemViewModels, Palette, RelayCommand
Views/                         — MainWindow + 6 экранов; модалки и тосты в MainWindow
Styles/AuroraStyles.axaml      — стили кнопок, стеклянных карточек, полей, типографики
docs/                          — баннер и скриншоты
```

### Что реально, а что пока симуляция

> [!IMPORTANT]
> Реальное ядро `Core/` из WinForms-версии (.NET Framework 4.8, P/Invoke, реестр, WMI) **не переносилось**.
> Сейчас работает `SimulationEngine`: он воспроизводит 12 этапов, находки, SHA-256, журнал и тайминги
> прототипа, не обращаясь к диску, реестру и сети. UI готов к подмене движка.

Контракт `IEngine`: `ProgressChanged`, `LogReceived`, `ResultDiscovered`, `CountersChanged`, `Completed`.

| Событие ядра `ScanWorkflow` | Событие `IEngine` |
|---|---|
| `StageChanged` (`ScanStageEventArgs`) | `ProgressChanged` |
| `ProgressChanged` (`ScanProgressEventArgs`) | `ProgressChanged` |
| `CountersChanged` (`ScanCountersEventArgs`) | `CountersChanged` |
| строки лога | `LogReceived` |
| результат сканирования | `ResultDiscovered` |
| `Completed` (`ScanCompletedEventArgs`) | `Completed` |

После адаптера `MinerSearchCoreEngine : IEngine` достаточно заменить `new SimulationEngine()`
в `MainViewModel.cs` — Views и ViewModels не меняются.

---

## 🎨 Палитра Aurora

<table>
  <tr>
    <th align="left">Токен</th>
    <th align="left">Тёмная тема</th>
    <th align="left">Светлая тема</th>
    <th align="left">Где используется</th>
  </tr>
  <tr><td><b>Background</b></td><td><code>#050712</code></td><td><code>#EEF1FB</code></td><td>Базовый фон</td></tr>
  <tr><td><b>Surface</b></td><td><code>rgba(255,255,255,.055)</code></td><td><code>rgba(255,255,255,.72)</code></td><td>Стеклянные карточки</td></tr>
  <tr><td><b>Text</b></td><td><code>#EEF0FF</code></td><td><code>#14172B</code></td><td>Основной текст</td></tr>
  <tr><td><b>Muted</b></td><td><code>#A3ABCF</code></td><td><code>#545B7E</code></td><td>Подписи</td></tr>
  <tr><td><b>Accent</b></td><td><code>#35E0C8</code></td><td><code>#0D9488</code></td><td>Кнопки, кольца, ссылки</td></tr>
  <tr><td><b>Accent-2</b></td><td><code>#A78BFA</code></td><td><code>#7C3AED</code></td><td>Градиенты, акценты</td></tr>
  <tr><td><b>OK</b></td><td><code>#45E6A8</code></td><td><code>#0E8A5F</code></td><td>Обезврежено</td></tr>
  <tr><td><b>Warn</b></td><td><code>#FFC46B</code></td><td><code>#A35B00</code></td><td>Подозрения, перезагрузка</td></tr>
  <tr><td><b>Danger</b></td><td><code>#FF6B81</code></td><td><code>#D92D4B</code></td><td>Угрозы, удаление</td></tr>
</table>

**Типографика:** Segoe UI (интерфейс), Consolas (пути, SHA-256, журнал). «Aurora-свечение» фона — три радиальных градиента: бирюза `#2DE2C8`, фиолет `#8B5CF6`, синий `#38BDF8`.

---

## 🔧 Сборка

Нужен **.NET SDK 9**. Кросс-публикация под Windows с Linux не требует Windows workload.

```sh
# обычная сборка
dotnet build -c Release

# self-contained single-file exe для Windows x64
dotnet publish -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true
```

Результат: `bin/Release/net9.0/win-x64/publish/MinerSearch.exe`.

Запуск для отладки (нужен X11/Xvfb): `dotnet run -c Debug`.

---

## ✅ Проверено

- `dotnet build -c Release` — **0 ошибок, 0 предупреждений**
- `dotnet publish -r win-x64 --self-contained` — один файл `MinerSearch.exe`, PE32+ GUI x86-64
- Приложение запускалось под Xvfb 1440×900: проверены главный экран, обе темы, выборочный режим,
  живой скан и остановка, ревью, результаты с фильтрами, карантин, настройки, «О программе»,
  модалки журнала и EULA (Escape)
- Внешний интернет в рантайме не используется

> [!WARNING]
> Сам exe под Windows в этой сборке не запускался — интерфейс проверен на том же коде,
> собранном под Linux. Это оговаривается честно.

---

## ℹ️ Об исходной версии

MinerSearch — антимайнер для Windows, автор **BlendLog**.
Исходный репозиторий: [BlendLog/MinerSearch](https://github.com/BlendLog/MinerSearch).
WinForms-версия (.NET Framework 4.8) не изменялась; это её новый интерфейс.
Лицензия исходного автора сохраняется — см. [LICENSE.MD](https://github.com/BlendLog/MinerSearch/blob/master/LICENSE.MD).

<p align="center"><sub>Сделано с Aurora ✦ Avalonia 11 · .NET 9</sub></p>
