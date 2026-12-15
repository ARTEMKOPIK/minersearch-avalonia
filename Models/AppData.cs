using MinerSearch.Avalonia.Services;

namespace MinerSearch.Avalonia.Models;

/// <summary>
/// Метаданные этапов UI и справочник действий обзора неизвестных объектов.
/// Демонстрационных результатов и карантина здесь нет: данные приходят из ядра сканирования.
/// </summary>
public sealed record StageInfo(string Id, string Name, string Desc);

public sealed record ReviewActionDef(string Value, string Label);

public static class AppData
{
    public static string Version => AppInfo.Version;
    public const string DeviceId = "4F2A-9C71-8B3E-D605";

    public static readonly ReviewActionDef[] ReviewActions =
    {
        new("quarantine", "Карантин"),
        new("delete", "Удалить"),
        new("terminate", "Завершить процесс"),
        new("disable", "Отключить"),
        new("skip", "Пропустить"),
    };

    /// <summary>Порядок и подписи 12 этапов в интерфейсе Aurora.</summary>
    public static readonly StageInfo[] Stages =
    {
        new("rootkits", "Руткиты", "Драйверы ядра, SSDT и скрытые объекты"),
        new("processes", "Процессы", "Активные процессы и их исполняемые файлы"),
        new("registry", "Реестр", "Автозапуск, политики и расширения оболочки"),
        new("services", "Службы", "Службы Windows и их исполняемые файлы"),
        new("tasks", "Планировщик заданий", "Задачи и сценарии, которые они запускают"),
        new("firewall", "Брандмауэр", "Правила входящих и исходящих подключений"),
        new("hosts", "Файл hosts", "Перенаправления доменов и блокировки"),
        new("users", "Профили пользователей", "Содержимое профилей и папки автозагрузки"),
        new("wmi", "WMI", "Постоянные события и подписки WMI"),
        new("signatures", "Сигнатуры", "Проверка файлов по базам сигнатур"),
        new("fs", "Общесистемные каталоги", "ProgramData, Temp, Windows и системные папки"),
        new("shell", "Каталоги автозапуска", "Ярлыки и записи в папках автозагрузки"),
    };
}
