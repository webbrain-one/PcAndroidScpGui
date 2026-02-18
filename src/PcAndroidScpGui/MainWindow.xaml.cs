using System.Text;
using System.Windows;

using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;
using Renci.SshNet;
using Renci.SshNet.Common;
using Renci.SshNet.Sftp;

namespace PcAndroidScpGui;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private const int DefaultSshPort = 8022;
    private const string DefaultRemoteDownloadDir = "/data/data/com.termux/files/home/storage/shared/Download/";
    private const string AppDataFolderName = "PcAndroidScpGui";
    private const string KnownHostsFileName = "known_hosts.txt";
    private const string KeyFileName = "id_rsa";
    private const string SettingsFileName = "settings.json";

    private readonly string _appDataDir;
    private readonly string _knownHostsPath;
    private readonly string _privateKeyPath;
    private readonly string _settingsPath;

    private DateTime _transferStartTimeUtc;
    private long _transferTotalBytes;
    private long _transferLastBytes;
    private DateTime _transferLastUpdateUtc;

    public MainWindow()
    {
        InitializeComponent();

        _appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppDataFolderName);
        Directory.CreateDirectory(_appDataDir);
        _knownHostsPath = Path.Combine(_appDataDir, KnownHostsFileName);
        _privateKeyPath = Path.Combine(_appDataDir, KeyFileName);
        _settingsPath = Path.Combine(_appDataDir, SettingsFileName);

        PortTextBox.Text = DefaultSshPort.ToString();
        DefaultRemoteDirTextBox.Text = DefaultRemoteDownloadDir;
        AppendLog($"数据目录: {_appDataDir}");

        LoadSettingsIntoUi();

        Closing += (_, _) =>
        {
            try
            {
                SaveSettingsFromUi();
            }
            catch
            {
            }
        };
    }

    private sealed class AppSettings
    {
        [JsonPropertyName("host")]
        public string? Host { get; set; }

        [JsonPropertyName("port")]
        public int? Port { get; set; }

        [JsonPropertyName("username")]
        public string? Username { get; set; }

        [JsonPropertyName("remote_dir")]
        public string? RemoteDir { get; set; }
    }

    private void LoadSettingsIntoUi()
    {
        if (!File.Exists(_settingsPath))
        {
            return;
        }

        try
        {
            var json = File.ReadAllText(_settingsPath, Encoding.UTF8);
            var settings = JsonSerializer.Deserialize<AppSettings>(json);
            if (settings == null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(settings.Host))
            {
                PhoneIpTextBox.Text = settings.Host;
            }

            if (settings.Port is > 0)
            {
                PortTextBox.Text = settings.Port.Value.ToString();
            }

            if (!string.IsNullOrWhiteSpace(settings.Username))
            {
                UsernameTextBox.Text = settings.Username;
            }

            if (!string.IsNullOrWhiteSpace(settings.RemoteDir))
            {
                DefaultRemoteDirTextBox.Text = settings.RemoteDir;
            }
        }
        catch (Exception ex)
        {
            AppendLog("加载上次连接信息失败: " + ex.Message);
        }
    }

    private void SaveSettingsFromUi()
    {
        try
        {
            var settings = new AppSettings
            {
                Host = PhoneIpTextBox.Text.Trim(),
                Username = UsernameTextBox.Text.Trim(),
                RemoteDir = DefaultRemoteDirTextBox.Text.Trim(),
            };

            if (int.TryParse(PortTextBox.Text.Trim(), out var port) && port > 0)
            {
                settings.Port = port;
            }

            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions
            {
                WriteIndented = true,
            });
            File.WriteAllText(_settingsPath, json, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            AppendLog("保存上次连接信息失败: " + ex.Message);
        }
    }

    private void ResetTransferStats(long totalBytes)
    {
        _transferStartTimeUtc = DateTime.UtcNow;
        _transferTotalBytes = totalBytes;
        _transferLastBytes = 0;
        _transferLastUpdateUtc = _transferStartTimeUtc;

        Dispatcher.BeginInvoke(() =>
        {
            TransferProgressBar.Value = 0;
            TransferStatsTextBlock.Text = "";
        });
    }

    private void UpdateTransferStats(long currentBytes)
    {
        var now = DateTime.UtcNow;
        var elapsed = now - _transferStartTimeUtc;
        if (elapsed.TotalSeconds <= 0)
        {
            return;
        }

        var bytesPerSecAvg = currentBytes / elapsed.TotalSeconds;
        var remainingBytes = Math.Max(0, _transferTotalBytes - currentBytes);
        var etaSeconds = bytesPerSecAvg > 1e-6 ? remainingBytes / bytesPerSecAvg : double.NaN;

        string speedText = FormatBytes(bytesPerSecAvg) + "/s";
        string etaText = double.IsNaN(etaSeconds) ? "--:--" : FormatTime(TimeSpan.FromSeconds(etaSeconds));

        Dispatcher.BeginInvoke(() =>
        {
            if (_transferTotalBytes > 0)
            {
                var percent = (double)currentBytes * 100.0 / _transferTotalBytes;
                TransferProgressBar.Value = Math.Clamp(percent, 0, 100);
            }

            TransferStatsTextBlock.Text = $"{speedText}  ETA {etaText}";
        });

        _transferLastBytes = currentBytes;
        _transferLastUpdateUtc = now;
    }

    private static string FormatTime(TimeSpan ts)
    {
        if (ts.TotalHours >= 1)
        {
            return $"{(int)ts.TotalHours:D2}:{ts.Minutes:D2}:{ts.Seconds:D2}";
        }

        return $"{ts.Minutes:D2}:{ts.Seconds:D2}";
    }

    private static string FormatBytes(double bytes)
    {
        const double kb = 1024;
        const double mb = kb * 1024;
        const double gb = mb * 1024;

        if (bytes >= gb)
        {
            return $"{bytes / gb:0.00} GB";
        }
        if (bytes >= mb)
        {
            return $"{bytes / mb:0.00} MB";
        }
        if (bytes >= kb)
        {
            return $"{bytes / kb:0.00} KB";
        }

        return $"{bytes:0} B";
    }

    private void AppendLog(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => AppendLog(message));
            return;
        }

        LogTextBox.AppendText(line + Environment.NewLine);
        LogTextBox.ScrollToEnd();
    }

    private void ClearLogButton_Click(object sender, RoutedEventArgs e)
    {
        LogTextBox.Clear();
    }

    private (string host, int port, string username) ReadConnectionInfo()
    {
        var host = PhoneIpTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException("请先填写手机 IP");
        }

        var username = UsernameTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(username))
        {
            throw new InvalidOperationException("请先填写用户名（手机 Termux 里执行 whoami）");
        }

        if (!int.TryParse(PortTextBox.Text.Trim(), out var port))
        {
            port = DefaultSshPort;
        }

        return (host, port, username);
    }

    private string ReadRemoteDir()
    {
        var dir = DefaultRemoteDirTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(dir))
        {
            dir = DefaultRemoteDownloadDir;
        }

        if (!dir.EndsWith('/'))
        {
            dir += '/';
        }

        return dir;
    }

    private string GetLocalDownloadDir()
    {
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        Directory.CreateDirectory(downloads);
        return downloads;
    }

    private string ComputeHostKeyFingerprintSha256(byte[] hostKey)
    {
        // OpenSSH 常见的 SHA256 指纹显示方式：Base64(sha256(hostkey))，不带末尾 '='
        var hash = SHA256.HashData(hostKey);
        var b64 = Convert.ToBase64String(hash).TrimEnd('=');
        return $"SHA256:{b64}";
    }

    private Dictionary<string, string> LoadKnownHosts()
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(_knownHostsPath))
        {
            return dict;
        }

        foreach (var line in File.ReadAllLines(_knownHostsPath, Encoding.UTF8))
        {
            var trimmed = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                continue;
            }

            var parts = trimmed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2)
            {
                continue;
            }

            dict[parts[0]] = parts[1];
        }

        return dict;
    }

    private void SaveKnownHosts(Dictionary<string, string> knownHosts)
    {
        var lines = knownHosts
            .OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kvp => $"{kvp.Key} {kvp.Value}")
            .ToArray();
        File.WriteAllLines(_knownHostsPath, lines, Encoding.UTF8);
    }

    private ConnectionInfo CreatePasswordConnection(string host, int port, string username, string password)
    {
        var pwAuth = new PasswordAuthenticationMethod(username, password);
        return new ConnectionInfo(host, port, username, pwAuth);
    }

    private ConnectionInfo CreateKeyConnection(string host, int port, string username)
    {
        if (!File.Exists(_privateKeyPath))
        {
            throw new InvalidOperationException("尚未配对：本机不存在私钥，请先点击“首次配对”。");
        }

        var keyFile = new PrivateKeyFile(_privateKeyPath);
        var keyAuth = new PrivateKeyAuthenticationMethod(username, keyFile);
        return new ConnectionInfo(host, port, username, keyAuth);
    }

    private void AttachHostKeyValidation(BaseClient client, string host, int port, Action<string>? onObservedFingerprint = null)
    {
        var knownHosts = LoadKnownHosts();
        var hostKey = $"{host}:{port}";

        client.HostKeyReceived += (_, e) =>
        {
            var fp = ComputeHostKeyFingerprintSha256(e.HostKey);
            onObservedFingerprint?.Invoke(fp);
            Dispatcher.BeginInvoke(() => HostFingerprintTextBox.Text = fp);

            // 已保存指纹则严格校验；否则默认不信任（由首次配对流程人工确认后写入）
            if (knownHosts.TryGetValue(hostKey, out var savedFp))
            {
                e.CanTrust = string.Equals(savedFp, fp, StringComparison.OrdinalIgnoreCase);
                return;
            }

            e.CanTrust = false;
        };
    }

    private (SftpClient sftp, SshClient ssh) CreateConnectedClientsWithKey(string host, int port, string username)
    {
        var conn = CreateKeyConnection(host, port, username);
        var ssh = new SshClient(conn);
        var sftp = new SftpClient(conn);
        AttachHostKeyValidation(ssh, host, port);
        ssh.Connect();
        sftp.Connect();
        return (sftp, ssh);
    }

    private void EnsurePrivateKeyExists()
    {
        if (File.Exists(_privateKeyPath))
        {
            return;
        }

        // 直接调用系统 ssh-keygen 生成 RSA 私钥（Windows 10/11 通常自带 OpenSSH）
        // 这样避免自己实现 PEM 序列化。
        var psi = new ProcessStartInfo
        {
            FileName = "ssh-keygen",
            Arguments = $"-t rsa -b 4096 -N \"\" -f \"{_privateKeyPath}\"",
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = _appDataDir,
        };

        using var p = Process.Start(psi);
        if (p == null)
        {
            throw new InvalidOperationException("无法启动 ssh-keygen。请确认 Windows 已安装 OpenSSH 客户端。");
        }

        p.WaitForExit();
        if (p.ExitCode != 0)
        {
            var err = p.StandardError.ReadToEnd();
            throw new InvalidOperationException($"ssh-keygen 失败: {err}");
        }
    }

    private string ReadPublicKeyText()
    {
        var pubPath = _privateKeyPath + ".pub";
        if (!File.Exists(pubPath))
        {
            throw new InvalidOperationException("公钥文件不存在，请重试配对。");
        }

        return File.ReadAllText(pubPath, Encoding.UTF8).Trim();
    }

    private async void TestConnectButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var (host, port, username) = ReadConnectionInfo();
            AppendLog($"测试连接: {host}:{port} / {username}");

            await Task.Run(() =>
            {
                // 优先尝试免密
                try
                {
                    using var ssh = new SshClient(CreateKeyConnection(host, port, username));
                    AttachHostKeyValidation(ssh, host, port);
                    ssh.Connect();
                    ssh.Disconnect();
                    AppendLog("免密连接成功。");
                    return;
                }
                catch
                {
                    // 忽略，转为提示用户进行首次配对
                }

                AppendLog("免密未就绪：请先点击“首次配对”。");
            });
        }
        catch (Exception ex)
        {
            AppendLog("测试连接失败: " + ex.Message);
            MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenKnownHostsButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_appDataDir);
            if (!File.Exists(_knownHostsPath))
            {
                File.WriteAllText(_knownHostsPath, "", Encoding.UTF8);
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = _knownHostsPath,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            AppendLog("打开已配对列表失败: " + ex.Message);
        }
    }

    private async void PairButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var (host, port, username) = ReadConnectionInfo();
            var password = FirstTimePasswordBox.Password;

            if (string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException("首次配对需要输入一次手机 Termux 密码。请先在手机 Termux 里运行 passwd 设置密码，然后在此处输入。");
            }

            EnsurePrivateKeyExists();
            var pubKey = ReadPublicKeyText();
            AppendLog("开始首次配对：读取主机指纹...");

            string? observedFingerprint = null;

            // 第一步：用密码连接，读取指纹（先不信任，拿到指纹后弹窗让用户确认）
            await Task.Run(() =>
            {
                var conn = CreatePasswordConnection(host, port, username, password);
                using var ssh = new SshClient(conn);
                AttachHostKeyValidation(ssh, host, port, fp => observedFingerprint = fp);

                try
                {
                    // 这里预期会因为 CanTrust=false 导致连接失败，但 HostKeyReceived 仍会触发，从而拿到指纹
                    ssh.Connect();
                }
                catch
                {
                }
                finally
                {
                    if (ssh.IsConnected)
                    {
                        ssh.Disconnect();
                    }
                }
            });

            if (string.IsNullOrWhiteSpace(observedFingerprint))
            {
                throw new InvalidOperationException("未能获取手机主机指纹。请确认手机已启动 sshd，且网络可达。");
            }

            var confirm = MessageBox.Show(
                $"检测到手机主机指纹：\n{observedFingerprint}\n\n请确认你手机 Termux 弹窗里显示的指纹一致，再点“是”。",
                "首次配对确认",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes)
            {
                AppendLog("你取消了首次配对确认。");
                return;
            }

            // 第二步：用户确认后，把指纹写入本地 known_hosts，然后再用密码连接并写入 authorized_keys
            await Task.Run(() =>
            {
                var knownHosts = LoadKnownHosts();
                knownHosts[$"{host}:{port}"] = observedFingerprint!;
                SaveKnownHosts(knownHosts);

                // 重新建立连接：由于已保存指纹，AttachHostKeyValidation 会放行
                var conn = CreatePasswordConnection(host, port, username, password);
                using var ssh = new SshClient(conn);
                AttachHostKeyValidation(ssh, host, port);
                ssh.Connect();

                // 在手机上追加 authorized_keys
                // 注意：这里用 printf 写入，避免不同 shell 处理转义差异
                var cmd =
                    "mkdir -p ~/.ssh && chmod 700 ~/.ssh && " +
                    $"(grep -qxF '{EscapeForSingleQuotes(pubKey)}' ~/.ssh/authorized_keys 2>/dev/null || echo '{EscapeForSingleQuotes(pubKey)}' >> ~/.ssh/authorized_keys) && " +
                    "chmod 600 ~/.ssh/authorized_keys";

                var res = ssh.RunCommand(cmd);
                if (res.ExitStatus != 0)
                {
                    throw new InvalidOperationException("写入 authorized_keys 失败: " + res.Error);
                }

                ssh.Disconnect();
            });

            AppendLog("首次配对完成：已写入 authorized_keys，后续应可免密连接。");
            MessageBox.Show("首次配对完成！后续连接无需密码。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            AppendLog("首次配对失败: " + ex.Message);
            MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string EscapeForSingleQuotes(string s)
    {
        // 在单引号字符串中插入单引号的经典写法：'abc'\''def'
        return s.Replace("'", "'\\''");
    }

    private void BrowseUploadButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "选择要上传的文件",
            CheckFileExists = true,
        };

        if (dlg.ShowDialog(this) == true)
        {
            LocalUploadPathTextBox.Text = dlg.FileName;
        }
    }

    private async void UploadButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var localPath = LocalUploadPathTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
            {
                throw new InvalidOperationException("请选择要上传的本地文件");
            }

            var (host, port, username) = ReadConnectionInfo();
            var remoteDir = ReadRemoteDir();
            var fileName = Path.GetFileName(localPath);
            var remotePath = remoteDir + fileName;

            AppendLog($"上传: {localPath} -> {remotePath}");
            var fi = new FileInfo(localPath);
            ResetTransferStats(fi.Length);

            await Task.Run(() =>
            {
                using var sftp = new SftpClient(CreateKeyConnection(host, port, username));
                sftp.Connect();
                EnsureRemoteDirExists(sftp, remoteDir);

                using var fs = File.OpenRead(localPath);
                var total = fs.Length;
                sftp.UploadFile(fs, remotePath, uploaded =>
                {
                    UpdateTransferStats((long)uploaded);
                });

                sftp.Disconnect();
            });

            AppendLog("上传完成。");
        }
        catch (Exception ex)
        {
            AppendLog("上传失败: " + ex.Message);
            MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void DownloadButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var remoteRelative = RemoteDownloadPathTextBox.Text.Trim().TrimStart('/');
            if (string.IsNullOrWhiteSpace(remoteRelative))
            {
                throw new InvalidOperationException("请填写手机端文件名（相对 Download/），例如：test.zip");
            }

            var (host, port, username) = ReadConnectionInfo();
            var remoteDir = ReadRemoteDir();
            var remotePath = remoteDir + remoteRelative;
            var localDir = GetLocalDownloadDir();
            var localPath = Path.Combine(localDir, Path.GetFileName(remoteRelative));

            AppendLog($"下载: {remotePath} -> {localPath}");
            ResetTransferStats(0);

            await Task.Run(() =>
            {
                using var sftp = new SftpClient(CreateKeyConnection(host, port, username));
                sftp.Connect();
                var attr = sftp.GetAttributes(remotePath);
                var total = (long)attr.Size;

                _transferTotalBytes = total;

                using var fs = File.Create(localPath);
                sftp.DownloadFile(remotePath, fs, downloaded =>
                {
                    UpdateTransferStats((long)downloaded);
                });

                sftp.Disconnect();
            });

            AppendLog("下载完成。");
        }
        catch (Exception ex)
        {
            AppendLog("下载失败: " + ex.Message);
            MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void ListRemoteButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var (host, port, username) = ReadConnectionInfo();
            var remoteDir = ReadRemoteDir();
            AppendLog($"列出目录: {remoteDir}");

            await Task.Run(() =>
            {
                using var sftp = new SftpClient(CreateKeyConnection(host, port, username));
                sftp.Connect();
                var items = sftp.ListDirectory(remoteDir)
                    .Where(x => x.Name != "." && x.Name != "..")
                    .Select(x => x.IsDirectory ? x.Name + "/" : x.Name)
                    .ToArray();
                sftp.Disconnect();

                Dispatcher.Invoke(() =>
                {
                    AppendLog("Download/ 内容:\n" + string.Join("\n", items));
                });
            });
        }
        catch (Exception ex)
        {
            AppendLog("列目录失败: " + ex.Message);
            MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void EnsureRemoteDirExists(SftpClient sftp, string remoteDir)
    {
        // 逐级 mkdir，避免目录不存在导致上传失败
        var parts = remoteDir.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = "/";
        foreach (var part in parts)
        {
            current += part + "/";
            if (sftp.Exists(current))
            {
                continue;
            }
            sftp.CreateDirectory(current);
        }
    }
}