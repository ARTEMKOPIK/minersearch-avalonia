using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using MinerSearch.Avalonia.Services;
using Xunit;

namespace MinerSearch.Tests;

public class SemanticVersionTests
{
    [Theory]
    [InlineData("v1.5.1", "1.5.0.0", true)]
    [InlineData("1.5.2", "v1.5.1", true)]
    [InlineData("1.5.10", "1.5.2", true)]
    [InlineData("1.5.0", "1.5.0.0", false)]
    [InlineData("1.5.0.0", "1.5.0", false)]
    [InlineData("v1.4.9", "1.5.0", false)]
    [InlineData("1.5.0-beta.1", "1.5.0", false)]
    [InlineData("1.5.0", "1.5.0-beta.1", true)]
    [InlineData("1.5.0+abc123", "1.5.0", false)]
    public void ComparesVersions(string candidate, string current, bool expectedNewer)
        => Assert.Equal(expectedNewer, SemanticVersion.IsNewer(candidate, current));

    [Fact]
    public void ParsesThreeAndFourComponents()
    {
        Assert.True(SemanticVersion.TryParse("v1.5.2", out var v));
        Assert.Equal((1, 5, 2, 0), (v.Major, v.Minor, v.Patch, v.Build));
        Assert.True(SemanticVersion.TryParse("1.5.0.7", out var v2));
        Assert.Equal((1, 5, 0, 7), (v2.Major, v2.Minor, v2.Patch, v2.Build));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1.x.0")]
    [InlineData("1.2.3.4.5")]
    public void RejectsInvalid(string input) => Assert.False(SemanticVersion.TryParse(input, out _));
}

public class UpdateManifestParserTests
{
    [Fact]
    public void ParsesVersionJson()
    {
        string json = """{"version":"1.5.2","tag":"v1.5.2","asset":"MinerSearch.exe","sha256":"ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789","size":12345,"published_at":"2026-01-02T03:04:05Z","notes":"- Первое изменение\n- Второе изменение"}""";
        var m = UpdateManifestParser.ParseVersionJson(json);
        Assert.NotNull(m);
        Assert.Equal("1.5.2", m!.Version);
        Assert.Contains("Первое изменение", m.Notes);
        Assert.Contains("Второе изменение", m.Notes);
        Assert.Equal("v1.5.2", m.Tag);
        Assert.Equal("MinerSearch.exe", m.Asset);
        Assert.Equal("abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789", m.Sha256);
        Assert.Equal(12345, m.Size);
    }

    [Fact]
    public void FallsBackToTagWhenVersionMissing()
    {
        var m = UpdateManifestParser.ParseVersionJson("""{"tag":"v1.5.3"}""");
        Assert.NotNull(m);
        Assert.Equal("1.5.3", m!.Version);
        Assert.Equal("v1.5.3", m.Tag);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{broken")]
    [InlineData("[]")]
    public void ReturnsNullOnBadVersionJson(string json) => Assert.Null(UpdateManifestParser.ParseVersionJson(json));

    [Fact]
    public void ParsesSha256Sums()
    {
        string h1 = new string('a', 64);
        string h2 = new string('b', 64);
        string text = $"{h2}  MinerSearch-win-arm64.exe\n{h1} *MinerSearch.exe\n{s2("c", 64)}  version.json\n";
        Assert.Equal(h1, UpdateManifestParser.ParseSha256Sums(text, "MinerSearch.exe"));
        Assert.Equal(h2, UpdateManifestParser.ParseSha256Sums(text, "MinerSearch-win-arm64.exe"));
        Assert.Equal(h1, UpdateManifestParser.ParseSha256Sums(text, "missing.exe", "MinerSearch.exe"));
        Assert.Null(UpdateManifestParser.ParseSha256Sums(text, "missing.exe"));
        static string s2(string c, int n) => string.Concat(Enumerable.Repeat(c, n));
    }

    [Fact]
    public void NotesParserBuildsBulletList()
    {
        string notes = "### Что нового\n- Первое изменение\n* Второе изменение\n\nОбычная строка\n```\n- код не показывать\n```\n**Жирный** текст";
        var lines = UpdateNotesParser.Parse(notes);
        Assert.Equal(4, lines.Count);
        Assert.True(lines[0].IsBullet);
        Assert.Equal("- Первое изменение", lines[0].DisplayText.Replace("•", "-"));
        Assert.True(lines[1].IsBullet);
        Assert.Equal("• Второе изменение", lines[1].DisplayText);
        Assert.False(lines[2].IsBullet);
        Assert.Equal("Обычная строка", lines[2].Text);
        Assert.False(lines[3].IsBullet);
        Assert.Equal("Жирный текст", lines[3].Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n  ")]
    public void NotesParserReturnsEmptyForBlank(string? notes) => Assert.Empty(UpdateNotesParser.Parse(notes));

    [Fact]
    public void NormalizesShaAndTag()
    {
        string h = new string('d', 64);
        Assert.Equal(h, UpdateManifestParser.NormalizeSha256("sha256:" + h.ToUpperInvariant()));
        Assert.Equal(h, UpdateManifestParser.NormalizeSha256(h + "  MinerSearch.exe"));
        Assert.Null(UpdateManifestParser.NormalizeSha256("not-a-hash"));
        Assert.Equal("1.5.2", UpdateManifestParser.NormalizeTag("v1.5.2+abc"));
    }
}

public class UpdateServiceTests
{
    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public List<HttpRequestMessage> Requests { get; } = new();
        public List<AuthenticationHeaderValue?> AuthHeaders { get; } = new();
        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            AuthHeaders.Add(request.Headers.Authorization);
            return Task.FromResult(_responder(request));
        }
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK)
        => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task FindsUpdateFromVersionJsonAndSums()
    {
        string sha = new string('a', 64);
        string releaseJson = $$"""
        {
          "tag_name": "v1.5.2",
          "html_url": "https://github.com/ARTEMKOPIK/minersearch-avalonia/releases/tag/v1.5.2",
          "body": "notes",
          "published_at": "2026-01-02T03:04:05Z",
          "draft": false,
          "prerelease": false,
          "assets": [
            {"name":"version.json","url":"https://api.github.com/assets/v","browser_download_url":"https://github.com/x/v","size":120},
            {"name":"SHA256SUMS.txt","url":"https://api.github.com/assets/s","browser_download_url":"https://github.com/x/s","size":100},
            {"name":"MinerSearch.exe","url":"https://api.github.com/assets/e","browser_download_url":"https://github.com/x/e","size":555,"digest":"sha256:{{sha}}"}
          ]
        }
        """;
        var handler = new FakeHandler(req =>
        {
            string url = req.RequestUri!.ToString();
            if (url.EndsWith("/releases/latest")) return Json(releaseJson);
            if (url.EndsWith("/assets/v")) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($$"""{"version":"1.5.2","tag":"v1.5.2","asset":"MinerSearch.exe","sha256":"{{sha}}","size":555,"notes":"- Что нового из version.json"}""") };
            if (url.EndsWith("/assets/s")) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"{sha}  MinerSearch.exe\n") };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var service = new UpdateService(new HttpClient(handler));
        var result = await service.CheckForUpdatesAsync("1.5.0.0", "tok_123");
        Assert.True(result.Success, result.StatusMessage);
        Assert.True(result.HasUpdate);
        Assert.NotNull(result.Info);
        Assert.Equal("1.5.2", result.Info!.Version);
        Assert.Equal("MinerSearch.exe", result.Info.AssetName);
        Assert.Equal(sha, result.Info.Sha256);
        Assert.Equal("https://api.github.com/assets/e", result.Info.AssetApiUrl);
        Assert.Contains("Что нового из version.json", result.Info.Notes);
        Assert.Equal(result.Info.Notes, result.Info.ReleaseNotes);
        Assert.Equal("tok_123", handler.AuthHeaders[0]?.Parameter);
        Assert.Equal("Bearer", handler.AuthHeaders[0]?.Scheme);
    }

    [Fact]
    public async Task FallsBackToSumsWithoutVersionJson()
    {
        string sha = new string('b', 64);
        string releaseJson = $$"""
        {
          "tag_name": "v1.5.3", "draft": false, "prerelease": false, "body": "## Что нового\n- Из body релиза",
          "assets": [
            {"name":"SHA256SUMS.txt","url":"https://api.github.com/assets/s","size":80},
            {"name":"MinerSearch-win-x64.exe","url":"https://api.github.com/assets/e","size":42,"digest":"sha256:{{sha}}"}
          ]
        }
        """;
        var handler = new FakeHandler(req =>
        {
            string url = req.RequestUri!.ToString();
            if (url.EndsWith("/releases/latest")) return Json(releaseJson);
            if (url.EndsWith("/assets/s")) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"{sha}  MinerSearch-win-x64.exe\n") };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var service = new UpdateService(new HttpClient(handler));
        var result = await service.CheckForUpdatesAsync("1.5.2", null);
        Assert.True(result.Success, result.StatusMessage);
        Assert.True(result.HasUpdate);
        Assert.Equal("1.5.3", result.Info!.Version);
        Assert.Equal(sha, result.Info.Sha256);
        Assert.Equal("MinerSearch-win-x64.exe", result.Info.AssetName);
        Assert.Contains("Из body релиза", result.Info.Notes);
        Assert.Null(handler.AuthHeaders[0]);
    }

    [Fact]
    public async Task ReportsNoUpdateWhenSameVersion()
    {
        string releaseJson = """{"tag_name":"v1.5.0","draft":false,"prerelease":false,"assets":[{"name":"version.json","url":"https://api.github.com/v","size":10},{"name":"SHA256SUMS.txt","url":"https://api.github.com/s","size":10},{"name":"MinerSearch.exe","url":"https://api.github.com/e","size":10}]}""";
        var handler = new FakeHandler(req =>
        {
            string url = req.RequestUri!.ToString();
            if (url.EndsWith("/releases/latest")) return Json(releaseJson);
            if (url.EndsWith("/v")) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"version":"1.5.0","tag":"v1.5.0"}""") };
            if (url.EndsWith("/s")) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string('a', 64) + "  MinerSearch.exe\n") };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string('a', 64)) };
        });
        var service = new UpdateService(new HttpClient(handler));
        var result = await service.CheckForUpdatesAsync("1.5.0.0", null);
        Assert.True(result.Success, result.StatusMessage);
        Assert.False(result.HasUpdate);
        Assert.Null(result.Info);
        Assert.Contains("последняя версия", result.StatusMessage);
    }

    [Fact]
    public async Task AnonymousRequestDoesNotSendAuthorizationAndHandles404()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var service = new UpdateService(new HttpClient(handler));
        var result = await service.CheckForUpdatesAsync("1.5.0", null);
        Assert.False(result.Success);
        Assert.Contains("404", result.StatusMessage);
        Assert.DoesNotContain("приватн", result.StatusMessage.ToLowerInvariant());
        Assert.All(handler.AuthHeaders, h => Assert.Null(h));
    }

    [Fact]
    public async Task AnonymousUpdateCheckAndAssetFetchHaveNoAuthHeader()
    {
        string sha = new string('c', 64);
        string releaseJson = $$"""
        {
          "tag_name": "v1.5.2", "draft": false, "prerelease": false, "body": "",
          "assets": [
            {"name":"version.json","url":"https://api.github.com/assets/v","size":100},
            {"name":"SHA256SUMS.txt","url":"https://api.github.com/assets/s","size":80},
            {"name":"MinerSearch.exe","url":"https://api.github.com/assets/e","size":42}
          ]
        }
        """;
        var handler = new FakeHandler(req =>
        {
            string url = req.RequestUri!.ToString();
            if (url.EndsWith("/releases/latest")) return Json(releaseJson);
            if (url.EndsWith("/assets/v")) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($$"""{"version":"1.5.2","tag":"v1.5.2","asset":"MinerSearch.exe","sha256":"{{sha}}","size":42}""") };
            if (url.EndsWith("/assets/s")) return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"{sha}  MinerSearch.exe\n") };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var service = new UpdateService(new HttpClient(handler));
        var result = await service.CheckForUpdatesAsync("1.5.0", "");
        Assert.True(result.Success, result.StatusMessage);
        Assert.NotNull(result.Info);
        Assert.NotEmpty(handler.AuthHeaders);
        Assert.All(handler.AuthHeaders, h => Assert.Null(h));
    }

    [Fact]
    public async Task RateLimit403GivesReadableMessageWithTokenHint()
    {
        var handler = new FakeHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Forbidden);
            response.Headers.TryAddWithoutValidation("X-RateLimit-Remaining", "0");
            return response;
        });
        var service = new UpdateService(new HttpClient(handler));
        var result = await service.CheckForUpdatesAsync("1.5.0", null);
        Assert.False(result.Success);
        Assert.Contains("Лимит запросов GitHub", result.StatusMessage);
        Assert.Contains("токен", result.StatusMessage.ToLowerInvariant());
    }

    [Fact]
    public async Task RateLimit429GivesReadableMessage()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        var service = new UpdateService(new HttpClient(handler));
        var result = await service.CheckForUpdatesAsync("1.5.0", null);
        Assert.False(result.Success);
        Assert.Contains("Лимит запросов GitHub", result.StatusMessage);
    }

    [Fact]
    public async Task UnauthorizedTokenGivesReadableMessage()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        var service = new UpdateService(new HttpClient(handler));
        var result = await service.CheckForUpdatesAsync("1.5.0", "bad");
        Assert.False(result.Success);
        Assert.Contains("401", result.StatusMessage);
    }

    [Fact]
    public async Task NetworkErrorDoesNotThrow()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("no network"));
        var service = new UpdateService(new HttpClient(handler));
        var result = await service.CheckForUpdatesAsync("1.5.0", null);
        Assert.False(result.Success);
        Assert.Contains("Нет связи", result.StatusMessage);
    }

    [Fact]
    public async Task DownloadVerifiesSha256AndRejectsMismatch()
    {
        byte[] payload = Encoding.UTF8.GetBytes("new MinerSearch executable bytes");
        string goodSha = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        var handler = new FakeHandler(req =>
        {
            if (req.RequestUri!.ToString().EndsWith("/assets/e"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var service = new UpdateService(new HttpClient(handler));
        var info = new UpdateInfo
        {
            Version = "9.9.9-unit-test-good",
            AssetName = "MinerSearch.exe",
            AssetApiUrl = "https://api.github.com/assets/e",
            Sha256 = goodSha,
            Size = payload.Length,
        };
        var ok = await service.DownloadUpdateAsync(info, null);
        Assert.True(ok.Success, ok.Error);
        Assert.True(File.Exists(ok.FilePath));
        Assert.Equal(payload, await File.ReadAllBytesAsync(ok.FilePath));
        try { File.Delete(ok.FilePath); } catch { }

        info.Version = "9.9.9-unit-test-bad";
        info.Sha256 = new string('0', 64);
        var bad = await service.DownloadUpdateAsync(info, null);
        Assert.False(bad.Success);
        Assert.Contains("SHA-256", bad.Error);
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(ok.FilePath)!, "MinerSearch-9.9.9-unit-test-bad.exe")));
    }
}

public class UpdateInstallerTests
{
    [Fact]
    public void ReplacesTargetAtomicallyAndKeepsOldOnBadHash()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ms-installer-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string target = Path.Combine(dir, "MinerSearch.exe");
            string newFile = Path.Combine(dir, "download.exe");
            File.WriteAllText(target, "old-version");
            File.WriteAllText(newFile, "new-version");
            string goodSha = UpdateService.ComputeFileSha256(newFile);

            // Неверный хеш: цель не должна измениться.
            Assert.False(UpdateInstaller.TryApplyUpdateFiles(newFile, target, new string('f', 64), out _));
            Assert.Equal("old-version", File.ReadAllText(target));

            // Верный хеш: замена и проверка.
            Assert.True(UpdateInstaller.TryApplyUpdateFiles(newFile, target, goodSha, out string error), error);
            Assert.Equal("new-version", File.ReadAllText(target));
            Assert.False(File.Exists(target + ".old"));
            Assert.False(File.Exists(target + ".new"));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void HelperModeReplacesFileAndReturnsZero()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ms-helper-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string target = Path.Combine(dir, "MinerSearch.exe");
            string newFile = Path.Combine(dir, "new.exe");
            File.WriteAllText(target, "old");
            File.WriteAllText(newFile, "new");
            string sha = UpdateService.ComputeFileSha256(newFile);
            int code = UpdateInstaller.RunApplyUpdate(new[]
            {
                "--apply-update", "-1", newFile, target, "--sha256", sha,
            });
            Assert.Equal(0, code);
            Assert.Equal("new", File.ReadAllText(target));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void AppInfoVersionIsNormalized()
    {
        Assert.False(string.IsNullOrWhiteSpace(AppInfo.Version));
        Assert.DoesNotContain("+", AppInfo.Version);
        Assert.False(AppInfo.Version.StartsWith("v", StringComparison.OrdinalIgnoreCase));
        Assert.StartsWith("v", AppInfo.VersionText);
    }
}
