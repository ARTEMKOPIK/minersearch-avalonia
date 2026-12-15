namespace MinerSearch.Avalonia.Services;

public sealed class UpdateInfo
{
    public string Version { get; set; } = "";
    public string Tag { get; set; } = "";
    public string AssetName { get; set; } = "";
    public string AssetApiUrl { get; set; } = "";
    public string BrowserDownloadUrl { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Size { get; set; }
    public string ReleaseNotes { get; set; } = "";
    public string HtmlUrl { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTimeOffset? PublishedAt { get; set; }
}

public sealed class UpdateCheckResult
{
    public bool Success { get; set; }
    public bool HasUpdate { get; set; }
    public UpdateInfo? Info { get; set; }
    public string StatusMessage { get; set; } = "";
    public string LatestVersion { get; set; } = "";
    public DateTimeOffset CheckedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class UpdateDownloadProgress
{
    public long BytesReceived { get; set; }
    public long TotalBytes { get; set; }
    public double Percent { get; set; }
}

public sealed class UpdateDownloadResult
{
    public bool Success { get; set; }
    public string FilePath { get; set; } = "";
    public string Error { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public bool Canceled { get; set; }
}

public sealed class UpdateManifest
{
    public string Version { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Asset { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Size { get; set; }
    public string PublishedAt { get; set; } = "";
    public string Notes { get; set; } = "";
}

public sealed class UpdateInstallResult
{
    public bool Success { get; set; }
    public bool PendingSaved { get; set; }
    public string Message { get; set; } = "";
}
