// 获取 FMOD Studio 工具链（fmodstudiocl）：登录 FMOD、取下载链接、下载并按操作系统展开。
// 独立运行，不经过 MSBuild：dotnet run scripts/restore-fmod-studio.cs
// 需要环境变量 FMOD_USERNAME 与 FMOD_PASSWORD；已下载则复用。
// 版本唯一来源是仓库根 global.json 的 custom-tools.fmodstudio，与构建共用。

using System.Diagnostics;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// 从当前目录向上找 global.json，定位仓库根。
static string FindRepoRoot()
{
    string? dir = Environment.CurrentDirectory;
    while (dir is not null)
    {
        if (File.Exists(Path.Combine(dir, "global.json")))
            return dir;
        dir = Path.GetDirectoryName(dir);
    }
    throw new InvalidOperationException("找不到 global.json：请在仓库内运行本脚本。");
}

// 读取版本唯一来源。
static string ReadVersion(string repoRoot)
{
    using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(repoRoot, "global.json")));
    if (
        !doc.RootElement.TryGetProperty("custom-tools", out var tools)
        || !tools.TryGetProperty("fmodstudio", out var fmodstudio)
    )
        throw new InvalidOperationException("global.json 里没有 custom-tools.fmodstudio。");
    string? version = fmodstudio.GetString();
    if (string.IsNullOrEmpty(version))
        throw new InvalidOperationException("global.json 的 custom-tools.fmodstudio 为空。");
    return version;
}

// 登录：POST + Basic 认证，返回 JSON 里取 token。
static async Task<string> LoginAsync(HttpClient client, string username, string password)
{
    using var req = new HttpRequestMessage(HttpMethod.Post, "https://fmod.com/api-login");
    string basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"));
    req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
    using var resp = await client.SendAsync(req);
    if (!resp.IsSuccessStatusCode)
        throw new InvalidOperationException(
            $"FMOD 登录失败（HTTP {(int)resp.StatusCode}）。请检查 FMOD_USERNAME 与 FMOD_PASSWORD。"
        );
    string body = await resp.Content.ReadAsStringAsync();
    string token = Regex.Match(body, "\"token\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value;
    if (token == "")
        throw new InvalidOperationException(
            "FMOD 登录未返回 token。请检查 FMOD_USERNAME 与 FMOD_PASSWORD。"
        );
    return token;
}

// 取下载链接：带 FMOD 认证头的 GET，返回 JSON 里取 url。
static async Task<string> GetDownloadLinkAsync(
    HttpClient client,
    string token,
    string apiPath,
    string package
)
{
    string linkUrl =
        $"https://fmod.com/api-get-download-link?path={Uri.EscapeDataString(apiPath)}&filename={Uri.EscapeDataString(package)}";
    using var req = new HttpRequestMessage(HttpMethod.Get, linkUrl);
    req.Headers.TryAddWithoutValidation("Authorization", "FMOD " + token);
    using var resp = await client.SendAsync(req);
    if (!resp.IsSuccessStatusCode)
        throw new InvalidOperationException(
            $"FMOD 取下载链接失败（HTTP {(int)resp.StatusCode}）。"
        );
    string body = await resp.Content.ReadAsStringAsync();
    string url = Regex
        .Match(body, "\"url\"\\s*:\\s*\"([^\"]+)\"")
        .Groups[1]
        .Value.Replace("\\/", "/");
    if (url == "")
        throw new InvalidOperationException($"没有 {package} 的下载链接。");
    return url;
}

// 下载包到版本目录。
static async Task DownloadAsync(HttpClient client, string url, string packagePath)
{
    using var resp = await client.SendAsync(
        new HttpRequestMessage(HttpMethod.Get, url),
        HttpCompletionOption.ResponseHeadersRead
    );
    if (!resp.IsSuccessStatusCode)
        throw new InvalidOperationException($"FMOD 下载失败（HTTP {(int)resp.StatusCode}）。");
    await using var src = await resp.Content.ReadAsStreamAsync();
    await using var dst = File.Create(packagePath);
    await src.CopyToAsync(dst);
}

// Windows：NSIS 静默安装到版本目录；/D 必须是最后一个参数且不带引号。
static void ExtractWindows(string packagePath, string home)
{
    var psi = new ProcessStartInfo(packagePath, $"/S /D={home}") { UseShellExecute = false };
    using var proc = Process.Start(psi)!;
    proc.WaitForExit();
    File.Delete(packagePath);
    if (proc.ExitCode != 0)
        throw new InvalidOperationException($"FMOD 安装器失败（退出码 {proc.ExitCode}）。");
}

// Linux：AppImage 免安装解包，--appimage-extract 在当前目录产出 squashfs-root，无需 FUSE。
static async Task ExtractLinux(string packagePath, string home)
{
    var chmod = new ProcessStartInfo("chmod") { UseShellExecute = false };
    chmod.ArgumentList.Add("+x");
    chmod.ArgumentList.Add(packagePath);
    using (var chmodProc = Process.Start(chmod)!)
        chmodProc.WaitForExit();

    string tmp = Path.Combine(home, ".extract." + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tmp);
    var psi = new ProcessStartInfo(packagePath, "--appimage-extract")
    {
        WorkingDirectory = tmp,
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    using var proc = Process.Start(psi)!;
    // 解包清单（stdout）无诊断价值，排空丢弃以免刷屏；stderr 留作失败诊断。
    // 两路都异步读取，防止任一管道写满导致子进程阻塞。
    Task<string> stderrTask = proc.StandardError.ReadToEndAsync();
    await proc.StandardOutput.BaseStream.CopyToAsync(Stream.Null);
    await proc.WaitForExitAsync();
    if (proc.ExitCode != 0)
        throw new InvalidOperationException(
            $"AppImage 解包失败（退出码 {proc.ExitCode}）：{await stderrTask}"
        );

    string target = Path.Combine(home, "squashfs-root");
    if (Directory.Exists(target))
        Directory.Delete(target, true);
    Directory.Move(Path.Combine(tmp, "squashfs-root"), target);
    Directory.Delete(tmp, true);
    File.Delete(packagePath);
}

string repoRoot = FindRepoRoot();
string version = ReadVersion(repoRoot);
bool isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

// 缓存目录与命令行位置，和 Directory.Build.targets 的约定一致。
string cacheHome =
    isWindows ? Environment.GetEnvironmentVariable("LOCALAPPDATA")!
    : Environment.GetEnvironmentVariable("XDG_CACHE_HOME") is { Length: > 0 } xdg ? xdg
    : Path.Combine(Environment.GetEnvironmentVariable("HOME")!, ".cache");
string home = Path.Combine(cacheHome, "opensolarmax-dev-tools", "fmodstudio", version);
string versionNoDots = version.Replace(".", "");
string package = isWindows
    ? $"fmodstudio{versionNoDots}win64-installer.exe"
    : $"fmodstudio{versionNoDots}linux64-installer.AppImage";
string apiPath = isWindows ? "files/fmodstudio/tool/Win64/" : "files/fmodstudio/tool/Linux/";
string cliPath = isWindows
    ? Path.Combine(home, "fmodstudiocl.exe")
    : Path.Combine(home, "squashfs-root", "usr", "bin", "fmodstudiocl");

if (File.Exists(cliPath))
{
    Console.WriteLine($"FMOD Studio {version} 已就绪：{cliPath}");
    return 0;
}

string? username = Environment.GetEnvironmentVariable("FMOD_USERNAME");
string? password = Environment.GetEnvironmentVariable("FMOD_PASSWORD");
if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
    throw new InvalidOperationException(
        $"下载 FMOD Studio {version} 需要设置 FMOD_USERNAME 与 FMOD_PASSWORD。"
    );

Directory.CreateDirectory(home);

// 跨平台独占锁：并发运行时只让一个进程下载，其余等待后复用。
string lockPath = Path.Combine(home, ".lock");
FileStream lockStream;
while (true)
{
    try
    {
        lockStream = new FileStream(
            lockPath,
            FileMode.OpenOrCreate,
            FileAccess.ReadWrite,
            FileShare.None
        );
        break;
    }
    catch (IOException)
    {
        await Task.Delay(500);
    }
}

using (lockStream)
{
    if (File.Exists(cliPath))
        return 0;

    using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
    string token = await LoginAsync(client, username, password);
    string url = await GetDownloadLinkAsync(client, token, apiPath, package);

    Console.WriteLine($"正在下载 FMOD Studio {version}（{package}）…");
    string packagePath = Path.Combine(home, package);
    await DownloadAsync(client, url, packagePath);

    if (isWindows)
        ExtractWindows(packagePath, home);
    else
        await ExtractLinux(packagePath, home);

    if (!File.Exists(cliPath))
        throw new InvalidOperationException($"FMOD Studio {version} 已展开，但缺少 {cliPath}。");
    Console.WriteLine($"FMOD Studio {version} 就绪：{cliPath}");
}

return 0;
