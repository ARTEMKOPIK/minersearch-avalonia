using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace MinerSearch.Avalonia.Services;

public static class UpdatePaths
{
    public static string UpdatesDirectory
    {
        get
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(local)) local = Path.GetTempPath();
            return Path.Combine(local, "MinerSearch", "updates");
        }
    }

    public static string PendingMarkerPath => Path.Combine(UpdatesDirectory, "pending.json");
    public static string ErrorLogPath => Path.Combine(UpdatesDirectory, "update-error.log");

    /// <summary>
    /// Путь к текущему single-file exe. Возвращает null при запуске через `dotnet MinerSearch.dll`
    /// (в dev-режиме нельзя подменять dotnet и устанавливать обновление).
    /// </summary>
    public static string? ResolveCurrentExecutable()
    {
        try
        {
            string? processPath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(processPath)) return null;
            string fileName = Path.GetFileNameWithoutExtension(processPath);
            if (string.Equals(fileName, "dotnet", StringComparison.OrdinalIgnoreCase)) return null;
            if (processPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) return null;
            if (!File.Exists(processPath)) return null;
            return Path.GetFullPath(processPath);
        }
        catch
        {
            return null;
        }
    }
}

public sealed class PendingUpdate
{
    public string Version { get; set; } = "";
    public string TargetPath { get; set; } = "";
    public string DownloadedFile { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public int Attempts { get; set; }
    public string CreatedUtc { get; set; } = "";
}

/// <summary>
/// Установка обновления: ожидание завершения старого процесса, атомарная замена exe
/// (с резервной копией .old), перезапуск и отложенное применение через pending.json.
/// </summary>
public static class UpdateInstaller
{
    private const int MaxPendingAttempts = 3;

    public static bool IsApplyUpdateInvocation(string[] args)
        => args != null && args.Any(a => string.Equals(a, "--apply-update", StringComparison.OrdinalIgnoreCase));

    /// <summary>Получить сообщение последней ошибки установщика (для диагностики).</summary>
    public static string ReadLastError()
    {
        try
        {
            if (!File.Exists(UpdatePaths.ErrorLogPath)) return "";
            string[] lines = File.ReadAllLines(UpdatePaths.ErrorLogPath);
            return lines.Length > 0 ? lines[^1] : "";
        }
        catch { return ""; }
    }

    public static UpdateInstallResult LaunchApplyUpdate(string downloadedFile, string expectedSha, string version)
    {
        try
        {
            string? targetExe = UpdatePaths.ResolveCurrentExecutable();
            if (string.IsNullOrWhiteSpace(targetExe))
                return new UpdateInstallResult
                {
                    Success = false,
                    Message = "Установка обновлений доступна только для Windows exe-сборки (приложение запущено не как MinerSearch.exe)",
                };

            string? sha = UpdateManifestParser.NormalizeSha256(expectedSha);
            if (sha == null || string.IsNullOrWhiteSpace(downloadedFile) || !File.Exists(downloadedFile))
                return new UpdateInstallResult { Success = false, Message = "Файл обновления не найден или не указан SHA-256" };

            string actual = UpdateService.ComputeFileSha256(downloadedFile);
            if (!string.Equals(actual, sha, StringComparison.OrdinalIgnoreCase))
                return new UpdateInstallResult { Success = false, Message = "SHA-256 скачанного файла не совпадает с ожидаемым" };

            // Маркер отложенного обновления: если установщик не сможет заменить файл сейчас,
            // он будет применён при следующем запуске приложения.
            var pending = new PendingUpdate
            {
                Version = version ?? "",
                TargetPath = targetExe,
                DownloadedFile = downloadedFile,
                Sha256 = sha,
                Attempts = 1,
                CreatedUtc = DateTimeOffset.UtcNow.ToString("o"),
            };
            bool pendingSaved = TrySavePending(pending);

            string targetDir = Path.GetDirectoryName(targetExe) ?? "";
            if (!string.IsNullOrEmpty(targetDir) && !CanWriteToDirectory(targetDir))
            {
                return new UpdateInstallResult
                {
                    Success = false,
                    PendingSaved = pendingSaved,
                    Message = "Нет прав на запись в папку программы — обновление сохранено и будет применено при следующем запуске (запустите от администратора)",
                };
            }

            string? helperExe = PrepareHelperCopy(out string helperError);
            if (helperExe == null)
                return new UpdateInstallResult { Success = false, PendingSaved = pendingSaved, Message = "Не удалось подготовить установщик обновления: " + helperError };

            var psi = new ProcessStartInfo
            {
                FileName = helperExe,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = targetDir,
            };
            psi.ArgumentList.Add("--apply-update");
            psi.ArgumentList.Add(Environment.ProcessId.ToString());
            psi.ArgumentList.Add(downloadedFile);
            psi.ArgumentList.Add(targetExe);
            psi.ArgumentList.Add("--sha256");
            psi.ArgumentList.Add(sha);
            psi.ArgumentList.Add("--pending");
            psi.ArgumentList.Add(UpdatePaths.PendingMarkerPath);
            psi.ArgumentList.Add("--relaunch");
            Process.Start(psi);
            return new UpdateInstallResult { Success = true, PendingSaved = pendingSaved, Message = "Установщик обновления запущен" };
        }
        catch (Exception ex)
        {
            LogError("LaunchApplyUpdate: " + ex);
            return new UpdateInstallResult { Success = false, Message = "Не удалось запустить установщик: " + ex.Message };
        }
    }

    /// <summary>Вызывается из Program.Main перед инициализацией Avalonia.</summary>
    public static bool TryApplyPendingOnStartup()
    {
        try
        {
            string markerPath = UpdatePaths.PendingMarkerPath;
            if (!File.Exists(markerPath)) return false;
            var pending = TryLoadPending(markerPath);
            if (pending == null) { TryDelete(markerPath); return false; }

            string? currentExe = UpdatePaths.ResolveCurrentExecutable();
            if (string.IsNullOrWhiteSpace(currentExe) ||
                !string.Equals(Path.GetFullPath(currentExe), Path.GetFullPath(pending.TargetPath), StringComparison.OrdinalIgnoreCase))
                return false;

            if (pending.Attempts >= MaxPendingAttempts)
            {
                LogError($"Отложенное обновление v{pending.Version} не применено после {pending.Attempts} попыток");
                TryDelete(markerPath);
                return false;
            }
            if (string.IsNullOrWhiteSpace(pending.Sha256) || !File.Exists(pending.DownloadedFile) ||
                !string.Equals(UpdateService.ComputeFileSha256(pending.DownloadedFile), pending.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                LogError("Отложенное обновление повреждено (файл или SHA-256 не совпадает)");
                TryDelete(markerPath);
                return false;
            }

            pending.Attempts++;
            TrySavePending(pending);
            string? helperExe = PrepareHelperCopy(out _);
            if (helperExe == null) return false;

            var psi = new ProcessStartInfo
            {
                FileName = helperExe,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(currentExe) ?? "",
            };
            psi.ArgumentList.Add("--apply-update");
            psi.ArgumentList.Add(Environment.ProcessId.ToString());
            psi.ArgumentList.Add(pending.DownloadedFile);
            psi.ArgumentList.Add(currentExe);
            psi.ArgumentList.Add("--sha256");
            psi.ArgumentList.Add(pending.Sha256);
            psi.ArgumentList.Add("--pending");
            psi.ArgumentList.Add(markerPath);
            psi.ArgumentList.Add("--relaunch");
            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            LogError("TryApplyPendingOnStartup: " + ex.Message);
            return false;
        }
    }

    /// <summary>Точка входа helper-режима `--apply-update ...`. Возвращает код выхода.</summary>
    public static int RunApplyUpdate(string[] args)
    {
        try
        {
            int idx = Array.IndexOf(args, "--apply-update");
            if (idx < 0 || idx + 3 >= args.Length)
            {
                LogError("--apply-update: недостаточно аргументов");
                return 1;
            }
            if (!int.TryParse(args[idx + 1], out int pid)) pid = -1;
            string newFile = args[idx + 2];
            string targetFile = args[idx + 3];
            string? sha = GetOption(args, "--sha256");
            string? pendingPath = GetOption(args, "--pending");
            bool relaunch = args.Any(a => string.Equals(a, "--relaunch", StringComparison.OrdinalIgnoreCase));

            string? normalizedSha = sha != null ? UpdateManifestParser.NormalizeSha256(sha) : null;
            if (sha != null && normalizedSha == null)
            {
                LogError("--apply-update: некорректный SHA-256");
                return 2;
            }
            if (!string.IsNullOrEmpty(normalizedSha))
            {
                if (!File.Exists(newFile)) { LogError("--apply-update: файл обновления не найден: " + newFile); return 2; }
                string actual = UpdateService.ComputeFileSha256(newFile);
                if (!string.Equals(actual, normalizedSha, StringComparison.OrdinalIgnoreCase))
                {
                    LogError("--apply-update: SHA-256 файла обновления не совпадает");
                    return 2;
                }
            }

            if (pid > 0 && pid != Environment.ProcessId)
            {
                try
                {
                    using var oldProc = Process.GetProcessById(pid);
                    if (!oldProc.WaitForExit(30000))
                    {
                        LogError("--apply-update: старый процесс не завершился за 30 секунд");
                        return 3;
                    }
                }
                catch (ArgumentException) { /* процесс уже завершён */ }
            }

            if (!TryApplyUpdateFiles(newFile, targetFile, normalizedSha, out string error))
            {
                LogError("--apply-update: " + error);
                return 4;
            }

            if (!string.IsNullOrEmpty(pendingPath)) TryDelete(pendingPath);

            if (relaunch)
            {
                try
                {
                    var start = new ProcessStartInfo
                    {
                        FileName = targetFile,
                        Arguments = "--updated",
                        WorkingDirectory = Path.GetDirectoryName(targetFile) ?? "",
                        UseShellExecute = false,
                    };
                    Process.Start(start);
                }
                catch (Exception ex)
                {
                    LogError("--apply-update: не удалось перезапустить приложение: " + ex.Message);
                    return 5;
                }
            }
            return 0;
        }
        catch (Exception ex)
        {
            LogError("--apply-update: " + ex);
            return 1;
        }
    }

    /// <summary>
    /// Атомарно заменяет целевой файл новым: копирует во временный файл рядом с целью,
    /// делает резервную копию .old и проверяет SHA-256 результата. При ошибке старая версия остаётся.
    /// </summary>
    public static bool TryApplyUpdateFiles(string newFile, string targetFile, string? expectedSha, out string error)
    {
        error = "";
        string staged = targetFile + ".new";
        string backup = targetFile + ".old";
        try
        {
            if (string.IsNullOrWhiteSpace(newFile) || !File.Exists(newFile)) { error = "файл обновления не найден"; return false; }
            if (string.IsNullOrWhiteSpace(targetFile)) { error = "не указан целевой файл"; return false; }
            string? normalizedSha = expectedSha != null ? UpdateManifestParser.NormalizeSha256(expectedSha) : null;
            if (expectedSha != null && normalizedSha == null) { error = "некорректный SHA-256"; return false; }
            if (normalizedSha != null && !string.Equals(UpdateService.ComputeFileSha256(newFile), normalizedSha, StringComparison.OrdinalIgnoreCase))
            {
                error = "SHA-256 нового файла не совпадает";
                return false;
            }

            string dir = Path.GetDirectoryName(targetFile) ?? "";
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            TryDelete(staged);
            TryDelete(backup);
            File.Copy(newFile, staged, true);

            bool hadTarget = File.Exists(targetFile);
            if (hadTarget)
            {
                try
                {
                    File.Replace(staged, targetFile, backup, ignoreMetadataErrors: true);
                }
                catch
                {
                    // Fallback для файловых систем, где File.Replace недоступен.
                    if (File.Exists(backup)) File.Delete(backup);
                    File.Move(targetFile, backup);
                    try
                    {
                        File.Move(staged, targetFile);
                    }
                    catch
                    {
                        if (!File.Exists(targetFile) && File.Exists(backup)) File.Move(backup, targetFile);
                        throw;
                    }
                }
            }
            else
            {
                File.Move(staged, targetFile);
            }

            if (normalizedSha != null)
            {
                string actual = UpdateService.ComputeFileSha256(targetFile);
                if (!string.Equals(actual, normalizedSha, StringComparison.OrdinalIgnoreCase))
                {
                    // Откат: возвращаем резервную копию.
                    if (hadTarget && File.Exists(backup))
                    {
                        TryDelete(targetFile);
                        try { File.Move(backup, targetFile); } catch { }
                    }
                    error = "SHA-256 заменённого файла не совпадает — выполнен откат";
                    return false;
                }
            }

            TryDelete(staged);
            TryDelete(backup);
            return true;
        }
        catch (Exception ex)
        {
            TryDelete(staged);
            error = "не удалось заменить файл: " + ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Копирует текущий exe в папку обновлений и запускает helper оттуда: на Windows нельзя
    /// заменить exe, пока из него запущен сам helper. Копия удаляется при следующем старте.
    /// </summary>
    private static string? PrepareHelperCopy(out string error)
    {
        error = "";
        try
        {
            string? source = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(source) || !File.Exists(source))
            {
                error = "не найден исполняемый файл приложения";
                return null;
            }
            Directory.CreateDirectory(UpdatePaths.UpdatesDirectory);
            string helperPath = Path.Combine(UpdatePaths.UpdatesDirectory, "MinerSearch-updater.exe");
            if (File.Exists(helperPath))
            {
                try { File.Delete(helperPath); }
                catch
                {
                    helperPath = Path.Combine(UpdatePaths.UpdatesDirectory, "MinerSearch-updater-" + Guid.NewGuid().ToString("N") + ".exe");
                }
            }
            File.Copy(source, helperPath, true);
            return helperPath;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            LogError("PrepareHelperCopy: " + ex);
            return null;
        }
    }

    /// <summary>Удаляет оставшиеся копии helper-а (вызывается при обычном старте приложения).</summary>
    public static void TryCleanupHelperFiles()
    {
        try
        {
            if (!Directory.Exists(UpdatePaths.UpdatesDirectory)) return;
            foreach (string file in Directory.GetFiles(UpdatePaths.UpdatesDirectory, "MinerSearch-updater*.exe"))
            {
                try { File.Delete(file); } catch { }
            }
        }
        catch { }
    }

    private static string? GetOption(string[] args, string name)
    {
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static bool CanWriteToDirectory(string directory)
    {
        try
        {
            string probe = Path.Combine(directory, ".minersearch-write-test-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(probe, "test");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TrySavePending(PendingUpdate pending)
    {
        try
        {
            Directory.CreateDirectory(UpdatePaths.UpdatesDirectory);
            string json = JsonSerializer.Serialize(pending, new JsonSerializerOptions { WriteIndented = true });
            string path = UpdatePaths.PendingMarkerPath;
            string temp = path + ".tmp";
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            File.Move(temp, path, true);
            return true;
        }
        catch { return false; }
    }

    private static PendingUpdate? TryLoadPending(string path)
    {
        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            return JsonSerializer.Deserialize<PendingUpdate>(json);
        }
        catch { return null; }
    }

    public static void LogError(string message)
    {
        try
        {
            Directory.CreateDirectory(UpdatePaths.UpdatesDirectory);
            File.AppendAllText(UpdatePaths.ErrorLogPath,
                $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}", new UTF8Encoding(false));
        }
        catch { }
    }

    private static void TryDelete(string path)
    {
        try { if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path); } catch { }
    }
}
