using System.Net;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MinerSearch.Avalonia.Services;

/// <summary>
/// Проверка обновлений в GitHub Releases (включая приватный репозиторий по токену),
/// загрузка ассета с проверкой SHA-256 и разбор version.json / SHA256SUMS.txt.
/// </summary>
public sealed class UpdateService
{
    public const string Repository = "ARTEMKOPIK/minersearch-avalonia";
    private readonly string _releasesLatestUrl;
    private readonly HttpClient _http;

    public UpdateService(HttpClient? httpClient = null, string? apiBaseUrl = null)
    {
        string baseUrl = apiBaseUrl ?? Environment.GetEnvironmentVariable("MINERSEARCH_UPDATE_API_BASE") ?? "";
        if (string.IsNullOrWhiteSpace(baseUrl))
            baseUrl = "https://api.github.com/repos/" + Repository;
        _releasesLatestUrl = baseUrl.TrimEnd('/') + "/releases/latest";
        if (httpClient != null)
        {
            _http = httpClient;
        }
        else
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            };
            _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        }
        if (_http.DefaultRequestHeaders.UserAgent.Count == 0)
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("MinerSearch-Updater/" + AppInfo.Version);
    }

    /// <summary>Проверяет последний стабильный релиз. Никогда не бросает исключение наружу.</summary>
    public async Task<UpdateCheckResult> CheckForUpdatesAsync(string currentVersion, string? token = null, CancellationToken ct = default)
    {
        var checkedAt = DateTimeOffset.UtcNow;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _releasesLatestUrl);
            ApplyGitHubHeaders(request, token, "application/vnd.github+json");
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return Failure(DescribeHttpError(response, token), checkedAt);
            }

            string json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return Failure("Некорректный ответ GitHub Releases", checkedAt);
            if (root.TryGetProperty("draft", out var draftEl) && draftEl.ValueKind == JsonValueKind.True)
                return Failure("Последний релиз — черновик, обновление не предложено", checkedAt);
            if (root.TryGetProperty("prerelease", out var preEl) && preEl.ValueKind == JsonValueKind.True)
                return Failure("Последний релиз — предрелиз; канал обновлений: стабильный", checkedAt);

            string tag = UpdateManifestParser.GetString(root, "tag_name");
            string releaseVersion = UpdateManifestParser.NormalizeTag(tag);
            string htmlUrl = UpdateManifestParser.GetString(root, "html_url");
            string body = UpdateManifestParser.GetString(root, "body");
            DateTimeOffset? publishedAt = null;
            string pubText = UpdateManifestParser.GetString(root, "published_at");
            if (DateTimeOffset.TryParse(pubText, out var pub)) publishedAt = pub;

            var assets = new Dictionary<string, AssetInfo>(StringComparer.OrdinalIgnoreCase);
            if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in assetsEl.EnumerateArray())
                {
                    string name = UpdateManifestParser.GetString(a, "name");
                    if (string.IsNullOrEmpty(name)) continue;
                    long assetSize = 0;
                    if (a.TryGetProperty("size", out var sizeEl) && sizeEl.ValueKind == JsonValueKind.Number) sizeEl.TryGetInt64(out assetSize);
                    assets[name] = new AssetInfo
                    {
                        Name = name,
                        ApiUrl = UpdateManifestParser.GetString(a, "url"),
                        BrowserUrl = UpdateManifestParser.GetString(a, "browser_download_url"),
                        Size = assetSize,
                        Digest = UpdateManifestParser.GetString(a, "digest"),
                    };
                }
            }

            // 1. Пытаемся взять version.json — приоритетный источник версии/хеша.
            UpdateManifest? manifest = null;
            if (assets.TryGetValue("version.json", out var manifestAsset))
            {
                string? manifestText = await DownloadAssetTextAsync(manifestAsset, token, 256 * 1024, ct).ConfigureAwait(false);
                manifest = UpdateManifestParser.ParseVersionJson(manifestText);
            }
            if (manifest != null && !string.IsNullOrEmpty(manifest.Version))
            {
                releaseVersion = manifest.Version;
                if (!string.IsNullOrEmpty(manifest.Tag)) tag = manifest.Tag;
            }
            if (string.IsNullOrWhiteSpace(releaseVersion))
                return Failure("В релизе не указана версия (тег отсутствует)", checkedAt);

            // 2. Выбираем ассет под архитектуру.
            string[] candidates = RuntimeInformation.ProcessArchitecture == Architecture.Arm64
                ? new[] { "MinerSearch-win-arm64.exe", "MinerSearch.exe", "MinerSearch-win-x64.exe" }
                : new[] { "MinerSearch.exe", "MinerSearch-win-x64.exe" };
            AssetInfo? selected = null;
            foreach (string candidate in candidates)
            {
                if (assets.TryGetValue(candidate, out selected)) break;
                selected = null;
            }
            if (selected == null)
                return Failure("В релизе не найден исполняемый файл обновления (MinerSearch.exe)", checkedAt);

            // 3. Контрольная сумма SHA-256: version.json → SHA256SUMS.txt → asset.sha256 → digest.
            string? sha = null;
            if (manifest != null && !string.IsNullOrEmpty(manifest.Sha256) &&
                (string.Equals(manifest.Asset, selected.Name, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(selected.Name, "MinerSearch.exe", StringComparison.OrdinalIgnoreCase)))
            {
                sha = UpdateManifestParser.NormalizeSha256(manifest.Sha256);
            }
            if (sha == null && assets.TryGetValue("SHA256SUMS.txt", out var sumsAsset))
            {
                string? sums = await DownloadAssetTextAsync(sumsAsset, token, 128 * 1024, ct).ConfigureAwait(false);
                sha = UpdateManifestParser.ParseSha256Sums(sums, selected.Name, "MinerSearch.exe", "MinerSearch-win-x64.exe", "MinerSearch-win-arm64.exe");
            }
            if (sha == null && assets.TryGetValue(selected.Name + ".sha256", out var shaAsset))
            {
                string? shaText = await DownloadAssetTextAsync(shaAsset, token, 16 * 1024, ct).ConfigureAwait(false);
                sha = UpdateManifestParser.NormalizeSha256(shaText);
            }
            if (sha == null) sha = UpdateManifestParser.NormalizeSha256(selected.Digest);
            if (sha == null)
                return Failure("В релизе отсутствует SHA-256 для проверки обновления — установка отменена", checkedAt);

            long size = manifest != null && manifest.Size > 0 && string.Equals(manifest.Asset, selected.Name, StringComparison.OrdinalIgnoreCase)
                ? manifest.Size
                : selected.Size;

            // «Что нового»: notes из version.json, иначе body из GitHub release API.
            string notes = manifest != null ? manifest.Notes : "";
            if (string.IsNullOrWhiteSpace(notes)) notes = body ?? "";

            var info = new UpdateInfo
            {
                Version = releaseVersion,
                Tag = tag,
                AssetName = selected.Name,
                AssetApiUrl = selected.ApiUrl,
                BrowserDownloadUrl = selected.BrowserUrl,
                Sha256 = sha,
                Size = size,
                ReleaseNotes = notes,
                Notes = notes,
                HtmlUrl = htmlUrl ?? "",
                PublishedAt = publishedAt,
            };

            bool hasUpdate = SemanticVersion.IsNewer(releaseVersion, currentVersion);
            return new UpdateCheckResult
            {
                Success = true,
                HasUpdate = hasUpdate,
                Info = hasUpdate ? info : null,
                LatestVersion = releaseVersion,
                CheckedAt = checkedAt,
                StatusMessage = hasUpdate
                    ? $"Доступно обновление v{releaseVersion}"
                    : $"Установлена последняя версия (v{currentVersion})",
            };
        }
        catch (OperationCanceledException)
        {
            return Failure(ct.IsCancellationRequested ? "Проверка обновлений отменена" : "Превышено время ожидания проверки обновлений", checkedAt);
        }
        catch (HttpRequestException ex)
        {
            return Failure("Нет связи с GitHub Releases: " + ShortMessage(ex.Message), checkedAt);
        }
        catch (JsonException)
        {
            return Failure("Некорректный ответ GitHub Releases", checkedAt);
        }
        catch (Exception ex)
        {
            return Failure("Ошибка проверки обновлений: " + ShortMessage(ex.Message), checkedAt);
        }
    }

    /// <summary>Скачивает ассет обновления, считая SHA-256 потока. При ошибке/отмене временный файл удаляется.</summary>
    public async Task<UpdateDownloadResult> DownloadUpdateAsync(UpdateInfo info, string? token = null, IProgress<UpdateDownloadProgress>? progress = null, CancellationToken ct = default)
    {
        string expected = UpdateManifestParser.NormalizeSha256(info.Sha256) ?? "";
        if (expected.Length == 0)
            return new UpdateDownloadResult { Error = "Не указан ожидаемый SHA-256" };

        string tempPath = "";
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MinerSearch", "updates");
            if (string.IsNullOrWhiteSpace(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)))
                dir = Path.Combine(Path.GetTempPath(), "MinerSearch", "updates");
            Directory.CreateDirectory(dir);
            string safeVersion = string.Join("_", info.Version.Split(Path.GetInvalidFileNameChars()));
            string destPath = Path.Combine(dir, $"MinerSearch-{safeVersion}.exe");
            tempPath = destPath + ".part";
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }

            using var response = await SendAssetRequestAsync(info, token, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return new UpdateDownloadResult { Error = DescribeHttpError(response, token), Canceled = false };
            }

            long total = response.Content.Headers.ContentLength ?? info.Size;
            using var upstream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var file = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024, useAsync: true);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[64 * 1024];
            long received = 0;
            int read;
            while ((read = await upstream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false)) > 0)
            {
                await file.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                hash.AppendData(buffer, 0, read);
                received += read;
                double percent = total > 0 ? Math.Min(100.0, received * 100.0 / total) : 0;
                progress?.Report(new UpdateDownloadProgress { BytesReceived = received, TotalBytes = total, Percent = percent });
            }
            await file.FlushAsync(ct).ConfigureAwait(false);
            file.Close();

            string actual = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                TryDelete(tempPath);
                return new UpdateDownloadResult
                {
                    Error = "SHA-256 скачанного файла не совпадает с ожидаемым — установка отменена",
                    Sha256 = actual,
                    Canceled = false,
                };
            }
            File.Move(tempPath, destPath, true);
            tempPath = "";
            progress?.Report(new UpdateDownloadProgress { BytesReceived = received, TotalBytes = total, Percent = 100 });
            return new UpdateDownloadResult { Success = true, FilePath = destPath, Sha256 = actual };
        }
        catch (OperationCanceledException)
        {
            TryDelete(tempPath);
            return new UpdateDownloadResult { Error = "Загрузка отменена", Canceled = true };
        }
        catch (HttpRequestException ex)
        {
            TryDelete(tempPath);
            return new UpdateDownloadResult { Error = "Ошибка загрузки: " + ShortMessage(ex.Message) };
        }
        catch (Exception ex)
        {
            TryDelete(tempPath);
            return new UpdateDownloadResult { Error = "Ошибка загрузки: " + ShortMessage(ex.Message) };
        }
    }

    private async Task<HttpResponseMessage> SendAssetRequestAsync(UpdateInfo info, string? token, HttpCompletionOption option, CancellationToken ct)
    {
        // Для публичного репозитория сначала используем browser_download_url (не расходует лимит API),
        // резерв — asset.url из GitHub API (Accept: application/octet-stream).
        var urls = new List<(string Url, bool Api)>();
        if (!string.IsNullOrWhiteSpace(info.BrowserDownloadUrl)) urls.Add((info.BrowserDownloadUrl, false));
        if (!string.IsNullOrWhiteSpace(info.AssetApiUrl) && !string.Equals(info.AssetApiUrl, info.BrowserDownloadUrl, StringComparison.OrdinalIgnoreCase))
            urls.Add((info.AssetApiUrl, true));
        if (urls.Count == 0) throw new HttpRequestException("Не указан URL ассета обновления");

        HttpResponseMessage? last = null;
        foreach (var (url, isApi) in urls)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            ApplyGitHubHeaders(request, token, isApi ? "application/octet-stream" : "*/*");
            var response = await _http.SendAsync(request, option, ct).ConfigureAwait(false);
            if (response.IsSuccessStatusCode) return response;
            last?.Dispose();
            last = response;
        }
        return last!;
    }

    private async Task<string?> DownloadAssetTextAsync(AssetInfo asset, string? token, int maxBytes, CancellationToken ct)
    {
        var urls = new List<(string Url, bool Api)>();
        if (!string.IsNullOrWhiteSpace(asset.BrowserUrl)) urls.Add((asset.BrowserUrl, false));
        if (!string.IsNullOrWhiteSpace(asset.ApiUrl) && !string.Equals(asset.ApiUrl, asset.BrowserUrl, StringComparison.OrdinalIgnoreCase))
            urls.Add((asset.ApiUrl, true));
        foreach (var (url, isApi) in urls)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                ApplyGitHubHeaders(request, token, isApi ? "application/octet-stream" : "*/*");
                using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode) continue;
                using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                using var ms = new MemoryStream();
                byte[] buf = new byte[16 * 1024];
                int read;
                while ((read = await stream.ReadAsync(buf.AsMemory(0, buf.Length), ct).ConfigureAwait(false)) > 0)
                {
                    ms.Write(buf, 0, read);
                    if (ms.Length > maxBytes) return null;
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
            catch (OperationCanceledException) { throw; }
            catch { }
        }
        return null;
    }

    private static void ApplyGitHubHeaders(HttpRequestMessage request, string? token, string accept)
    {
        request.Headers.TryAddWithoutValidation("Accept", accept);
        request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");
        if (string.IsNullOrWhiteSpace(token)) return;
        // Токен отправляем только доверенным хостам GitHub (не на произвольный URL).
        string host = request.RequestUri?.Host ?? "";
        bool trusted = host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase) ||
                       host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ||
                       host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase) ||
                       host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase);
        if (trusted)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
    }

    private static UpdateCheckResult Failure(string message, DateTimeOffset checkedAt) => new()
    {
        Success = false,
        HasUpdate = false,
        StatusMessage = message,
        CheckedAt = checkedAt,
    };

    private static string DescribeHttpError(HttpResponseMessage response, string? token)
    {
        bool hasToken = !string.IsNullOrWhiteSpace(token);
        int code = (int)response.StatusCode;
        const string rateLimitMessage = "Лимит запросов GitHub, повторите позже или укажите токен в настройках";
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return "Токен GitHub отклонён (401 Unauthorized) — проверьте токен в настройках или очистите его";
        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            bool rateLimited = (response.Headers.TryGetValues("X-RateLimit-Remaining", out var values) &&
                                string.Equals(values.FirstOrDefault(), "0", StringComparison.Ordinal)) ||
                               response.Headers.Contains("Retry-After");
            if (rateLimited) return rateLimitMessage;
            return hasToken
                ? "Доступ к GitHub API ограничен (403 Forbidden). Если это лимит запросов — повторите позже или проверьте токен"
                : "Доступ к GitHub API ограничен (403 Forbidden): возможно, превышен лимит запросов — повторите позже или укажите токен в настройках";
        }
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            return rateLimitMessage;
        if (response.StatusCode == HttpStatusCode.NotFound)
            return hasToken
                ? "Релиз не найден (404) — проверьте, что релиз опубликован и токен имеет доступ к репозиторию"
                : "Релиз не найден (404) — возможно, релизы ещё не опубликованы в репозитории";
        return $"GitHub вернул ошибку {code} ({response.ReasonPhrase})";
    }

    private static string ShortMessage(string? message)
    {
        string text = (message ?? "").Split('\n', '\r')[0].Trim();
        return text.Length > 180 ? text[..180] + "…" : text;
    }

    public static string ComputeFileSha256(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static void TryDelete(string path)
    {
        try { if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path); } catch { }
    }

    private sealed class AssetInfo
    {
        public string Name { get; set; } = "";
        public string ApiUrl { get; set; } = "";
        public string BrowserUrl { get; set; } = "";
        public long Size { get; set; }
        public string Digest { get; set; } = "";
    }

}
