namespace MinerSearch.Avalonia.Models;

public sealed record StageDef(string Id, string Name, string Desc, string[] Items, DiscoveryDef[]? Discoveries = null);

public sealed record DiscoveryDef(string ResultId, int AtItem);

public sealed record ResultDef(
    string Id,
    int At,
    string Type,
    string Severity,
    string Stage,
    string Path,
    string ClassName,
    string Action,
    string Outcome,
    string Note,
    string Sha,
    bool Reboot,
    string[] Log,
    bool Unknown = false,
    string Recommended = "",
    string Reason = "");

public sealed record QuarantineDef(string Id, string Kind, string Title, string Path, string Size, string Date, string Threat);

public sealed record ReviewActionDef(string Value, string Label, string Toast, string Outcome);

public static class AppData
{
    public const string Version = "1.5.0.0";
    public const string DeviceId = "4F2A-9C71-8B3E-D605";
    public const string LogFile = "C:\\ProgramData\\MinerSearch\\Logs\\2024-05-15_09-42-11.log";

    public static readonly ReviewActionDef[] ReviewActions =
    {
        new("quarantine", "Карантин", "помещён в карантин", "neutralized"),
        new("delete", "Удалить", "удалён", "neutralized"),
        new("terminate", "Завершить процесс", "процесс завершён", "neutralized"),
        new("disable", "Отключить", "отключён", "neutralized"),
        new("skip", "Пропустить", "пропущен", "skipped"),
    };

    public static readonly StageDef[] Stages =
    {
        new("rootkits", "Руткиты", "Драйверы ядра, SSDT и скрытые объекты", new[]
        {
            "Проверка таблицы SSDT и перехватов ядра",
            "Драйвер: C:\\Windows\\System32\\drivers\\ntoskrnl.exe",
            "Драйвер: C:\\Windows\\System32\\drivers\\kprocesshacker.sys",
            "Проверка скрытых процессов: NtQuerySystemInformation",
            "Проверка мастер-загрузочной записи (MBR)",
            "Сканирование загруженных модулей ядра",
        }),
        new("processes", "Процессы", "Активные процессы и их исполняемые файлы", new[]
        {
            "C:\\Windows\\System32\\svchost.exe (PID 1044)",
            "C:\\Program Files\\Yandex\\Browser\\browser.exe (PID 4232)",
            "C:\\ProgramData\\RealtekHD\\audiodg.exe (PID 6180)",
            "C:\\Windows\\explorer.exe (PID 2876)",
            "C:\\Users\\Алексей\\AppData\\Local\\Temp\\WinUpdate.exe (PID 7412)",
            "C:\\Windows\\System32\\RuntimeBroker.exe (PID 3320)",
        }, new[] { new DiscoveryDef("r1", 2), new DiscoveryDef("u1", 4) }),
        new("registry", "Реестр", "Автозапуск, политики и расширения оболочки", new[]
        {
            "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run",
            "HKLM\\Software\\Microsoft\\Windows\\CurrentVersion\\Run",
            "HKLM\\Software\\Microsoft\\Windows NT\\CurrentVersion\\Winlogon",
            "HKCU\\Software\\Classes\\exefile\\shell\\open\\command",
            "HKLM\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Browser Helper Objects",
            "HKLM\\SYSTEM\\CurrentControlSet\\Control\\Session Manager\\KnownDLLs",
        }, new[] { new DiscoveryDef("r4", 0) }),
        new("services", "Службы", "Службы Windows и их исполняемые файлы", new[]
        {
            "wuauserv — Windows Update",
            "RtkAudioService — Realtek HD Audio Service",
            "Schedule — Task Scheduler",
            "Spooler — Print Spooler",
            "DeviceSyncSvc — Microsoft Device Sync",
            "WinDefend — Microsoft Defender Antivirus",
        }, new[] { new DiscoveryDef("r3", 1), new DiscoveryDef("u2", 4) }),
        new("tasks", "Планировщик заданий", "Задачи и сценарии, которые они запускают", new[]
        {
            "\\Microsoft\\Windows\\UpdateOrchestrator\\Schedule Scan",
            "\\MicrosoftEdgeUpdateTaskMachineCore",
            "\\Microsoft\\Windows\\Defrag\\ScheduledDefrag",
            "\\GoogleUpdateTaskMachineUA",
            "\\Microsoft\\Windows\\WindowsUpdate\\Scheduled Start",
            "\\Realtek\\RtkAudUService64",
        }, new[] { new DiscoveryDef("r2", 1) }),
        new("firewall", "Брандмауэр", "Правила входящих и исходящих подключений", new[]
        {
            "Правило: Microsoft Store (исходящее, TCP 443)",
            "Правило: System Update Helper (входящее, TCP 4444)",
            "Правило: Яндекс.Браузер (исходящее, TCP 443)",
            "Правило: Remote Desktop (входящее, TCP 3389)",
            "Правило: Realtek Audio (исходящее, UDP 5353)",
            "Правило: Удалённый помощник (отключено)",
        }, new[] { new DiscoveryDef("r5", 1) }),
        new("hosts", "Файл hosts", "Перенаправления доменов и блокировки", new[]
        {
            "C:\\Windows\\System32\\drivers\\etc\\hosts",
            "Разбор записей: 127.0.0.1 localhost",
            "Проверка перенаправлений антивирусных доменов",
            "Проверка редиректов сайтов обновлений",
            "Сверка с эталонным файлом Windows",
            "Анализ комментариев и скрытых пробелов",
        }, new[] { new DiscoveryDef("r6", 2) }),
        new("users", "Профили пользователей", "Содержимое профилей и папки автозагрузки", new[]
        {
            "C:\\Users\\Алексей\\AppData\\Roaming",
            "C:\\Users\\Алексей\\AppData\\Local",
            "C:\\Users\\Алексей\\Documents",
            "C:\\Users\\Алексей\\Downloads",
            "C:\\Users\\Алексей\\AppData\\Roaming\\Microsoft\\Windows\\Start Menu\\Programs\\Startup",
            "C:\\Users\\Public",
        }),
        new("wmi", "WMI", "Постоянные события и подписки WMI", new[]
        {
            "root\\clicimv2: Win32_ProcessStartTrace",
            "root\\subscription:__EventFilter",
            "root\\subscription:CommandLineEventConsumer",
            "root\\subscription:__FilterToConsumerBinding",
            "root\\default:MSI_Update",
            "Проверка пространств имён root\\SecurityCenter2",
        }, new[] { new DiscoveryDef("r7", 4) }),
        new("signatures", "Сигнатуры", "Проверка файлов по базам сигнатур", new[]
        {
            "C:\\Windows\\System32\\svchost.exe — подпись Microsoft Windows",
            "C:\\Program Files\\Yandex\\Browser\\browser.exe — подпись Yandex",
            "C:\\ProgramData\\RealtekHD\\RtkSvc.exe — подпись отсутствует",
            "C:\\Users\\Алексей\\AppData\\Local\\Temp\\node.exe — эвристика",
            "C:\\Windows\\System32\\rundll32.exe — подпись Microsoft Windows",
            "C:\\ProgramData\\GoogleUpdate\\GoogleUpdate.exe — подпись Google",
        }),
        new("fs", "Общесистемные каталоги", "ProgramData, Temp, Windows и системные папки", new[]
        {
            "C:\\ProgramData",
            "C:\\Windows\\Temp",
            "C:\\Windows\\System32",
            "C:\\Program Files",
            "C:\\Program Files (x86)",
            "C:\\Users\\Алексей\\AppData\\Local\\Temp",
        }),
        new("shell", "Каталоги автозапуска", "Ярлыки и записи в папках автозагрузки", new[]
        {
            "C:\\ProgramData\\Microsoft\\Windows\\Start Menu\\Programs\\StartUp",
            "Ярлык: C:\\ProgramData\\Microsoft\\Windows\\Start Menu\\Programs\\StartUp\\Realtek.lnk",
            "Ярлык: C:\\Users\\Алексей\\AppData\\Roaming\\Microsoft\\Windows\\Start Menu\\Programs\\Startup\\svchost.lnk",
            "Shell-расширения оболочки",
            "Проверка команд открытия файлов",
            "Проверка флагов автозапуска в реестре",
        }),
    };

    public static readonly ResultDef[] Results =
    {
        new("r1", 2, "Вредоносный", "critical", "processes",
            "C:\\ProgramData\\RealtekHD\\audiodg.exe", "Майнер XMRig", "Удалён", "neutralized",
            "Процесс остановлен, файл в карантине; удаление при перезагрузке",
            "9f2c1b7e4a6d0f38c5e2a91b7d3f6c8e0a4b5d7f9c1e3a5b7d9f1c3e5a7b9d1f", true,
            new[]
            {
                "[!!!] Обнаружен майнер XMRig: C:\\ProgramData\\RealtekHD\\audiodg.exe",
                "[+] Процесс остановлен (PID 6180)",
                "[+] Файл помещён в карантин, удаление запланировано при перезагрузке",
            }),
        new("r2", 1, "Заражённый", "high", "tasks",
            "\\MicrosoftEdgeUpdateTaskMachineCore", "Задача планировщика", "Отключена", "neutralized",
            "Задача отключена, исполняемый файл удалён",
            "3b7e9d1a5c2f8e4b6d0a9c3f1e7b5d2a8c4f6e0b9d1a3c5e7f9b2d4a6c8e0f1b", false,
            new[]
            {
                "[!!!] Задача запускает подозрительный бинарник: C:\\ProgramData\\EdgeUpdate\\edgeupdate.exe",
                "[+] Задача \\MicrosoftEdgeUpdateTaskMachineCore отключена",
            }),
        new("r3", 1, "Заражённый", "high", "services",
            "Служба RtkAudioService → C:\\ProgramData\\RealtekHD\\RtkSvc.exe", "Служба Windows", "Удалена", "neutralized",
            "Служба остановлена, запись удалена из реестра",
            "c41f7a2e9b5d3c8f0a6e1d4b7c9f2a5e8d0b3c6f9a1e4d7b2c5f8a0e3d6b9c1f", false,
            new[]
            {
                "[!!!] Служба RtkAudioService запущена из нестандартного каталога",
                "[+] Служба остановлена и удалена",
            }),
        new("r4", 0, "Заражённый", "high", "registry",
            "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run → «Realtek HD Audio»", "Ключ реестра", "Удалена", "neutralized",
            "Автозапуск удалён", "", false,
            new[]
            {
                "[!!!] Автозапуск указывает на C:\\ProgramData\\RealtekHD\\audiodg.exe",
                "[+] Ключ автозапуска «Realtek HD Audio» удалён",
            }),
        new("r5", 1, "Заражённый", "high", "firewall",
            "Правило брандмауэра «System Update Helper» (TCP 4444)", "Правило брандмауэра", "Удалено", "neutralized",
            "Входящее правило удалено", "", false,
            new[]
            {
                "[!!] Разрешающее правило для входящих подключений на порт 4444",
                "[+] Правило «System Update Helper» удалено",
            }),
        new("r6", 2, "Подозрительный", "medium", "hosts",
            "C:\\Windows\\System32\\drivers\\etc\\hosts", "Файл hosts", "Очищен", "suspicious",
            "Удалено 6 подменённых записей",
            "7e5c3a1f9d2b8e6a4c0f2d9b7e5a3c1f8d6b4e2a9c7f5d3b1e8a6c4f2d0b9e7a", false,
            new[]
            {
                "[!!] В hosts найдены перенаправления доменов обновлений (6 записей)",
                "[+] Файл hosts восстановлен до эталонного состояния",
            }),
        new("r7", 4, "Подозрительный", "medium", "wmi",
            "root\\subscription:__EventFilter «MSI_Update»", "Подписка WMI", "Удалена", "suspicious",
            "Постоянная подписка удалена", "", false,
            new[]
            {
                "[!!] Постоянная подписка WMI запускает сценарий из Temp",
                "[+] Подписка WMI «MSI_Update» удалена",
            }),
        new("u1", 4, "Неизвестный", "unknown", "processes",
            "C:\\Users\\Алексей\\AppData\\Local\\Temp\\WinUpdate.exe", "Неизвестный объект", "", "unknown",
            "Нет цифровой подписи, запущен из папки Temp",
            "a1b2c3d4e5f60718293a4b5c6d7e8f90123456789abcdef0a1b2c3d4e5f60718", false,
            new[]
            {
                "[!] Неизвестный процесс: C:\\Users\\Алексей\\AppData\\Local\\Temp\\WinUpdate.exe — требуется решение",
            },
            Unknown: true,
            Recommended: "quarantine",
            Reason: "Файл запущен из %TEMP%, имитирует обновление Windows и не имеет цифровой подписи."),
        new("u2", 4, "Неизвестный", "unknown", "services",
            "C:\\ProgramData\\Microsoft\\DeviceSync\\syncsvc.exe", "Неизвестная служба", "", "unknown",
            "Подписан Microsoft, но путь вне системного каталога",
            "5d41402abc4b2a76b9719d911017c592e3b0c44298fc1c149afbf4c8996fb924", false,
            new[]
            {
                "[!] Неизвестная служба: DeviceSyncSvc → C:\\ProgramData\\Microsoft\\DeviceSync\\syncsvc.exe",
            },
            Unknown: true,
            Recommended: "skip",
            Reason: "Цифровая подпись Microsoft действительна, но служба установлена вне системного каталога."),
    };

    public static readonly QuarantineDef[] QuarantineInitial =
    {
        new("q1", "Файл", "audiodg.exe", "C:\\ProgramData\\RealtekHD\\audiodg.exe", "4,2 МБ", "15.05.2024 09:42", "Майнер XMRig"),
        new("q2", "Задача", "\\MicrosoftEdgeUpdateTaskMachineCore", "C:\\Windows\\System32\\Tasks\\MicrosoftEdgeUpdateTaskMachineCore", "—", "15.05.2024 09:42", "Заражённый объект"),
        new("q3", "Служба", "RtkAudioService", "C:\\ProgramData\\RealtekHD\\RtkSvc.exe", "1,1 МБ", "15.05.2024 09:42", "Заражённый объект"),
        new("q4", "Реестр", "Realtek HD Audio", "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run", "—", "15.05.2024 09:42", "Автозапуск"),
        new("q5", "Файл", "RtkSvc.exe", "C:\\ProgramData\\RealtekHD\\RtkSvc.exe", "1,1 МБ", "15.05.2024 09:42", "Заражённый объект"),
        new("q6", "Файл", "WinUpdate.exe", "C:\\Users\\Алексей\\AppData\\Local\\Temp\\WinUpdate.exe", "1,8 МБ", "15.05.2024 09:43", "Неизвестный объект"),
    };

    public static StageDef? FindStage(string id) => Stages.FirstOrDefault(s => s.Id == id);
    public static ResultDef? FindResult(string id) => Results.FirstOrDefault(r => r.Id == id);
}
