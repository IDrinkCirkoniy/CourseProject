using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Автоматически запускает локальный сервер RhythmSort.Api при старте игры (если ApiUrl указывает на localhost
/// и порт ещё не занят) и корректно останавливает дочерний процесс при выходе из игры / Play Mode.
/// </summary>
public class LocalApiServerLauncher : MonoBehaviour
{
    private const int DefaultPort = 5026;
    private static LocalApiServerLauncher instance;

    private Process serverProcess;
    private bool ownsProcess;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoCreateOnStartup()
    {
        if (instance != null)
        {
            return;
        }

        GameObject go = new GameObject("LocalApiServerLauncher");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<LocalApiServerLauncher>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        TryStartLocalApiIfNeeded();
    }

    private void OnApplicationQuit()
    {
        StopOwnedServer();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            StopOwnedServer();
            instance = null;
        }
    }

    private void TryStartLocalApiIfNeeded()
    {
        string configuredUrl = PlayerPrefs.GetString("ApiUrl", $"http://localhost:{DefaultPort}");
        if (!TryGetLocalPort(configuredUrl, out int port))
        {
            return; // Удалённый сервер — локальный процесс не запускаем
        }

        if (IsPortListening(port))
        {
            Debug.Log($"LocalApiServerLauncher: локальный API уже запущен на порту {port}.");
            return;
        }

        if (!TryResolveApiExecutable(out string fileName, out string arguments, out string workingDir))
        {
            Debug.LogWarning("LocalApiServerLauncher: бинарник RhythmSort.Api не найден — автозапуск пропущен.");
            return;
        }

        try
        {
            string fullArgs = string.IsNullOrEmpty(arguments)
                ? $"--urls \"http://localhost:{port}\""
                : $"{arguments} --urls \"http://localhost:{port}\"";

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = fullArgs,
                WorkingDirectory = workingDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            serverProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };
            serverProcess.OutputDataReceived += (_, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    // Читаем stdout, чтобы не переполнялся буфер
                }
            };
            serverProcess.ErrorDataReceived += (_, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    Debug.LogWarning($"[RhythmSort.Api] {e.Data}");
                }
            };

            if (serverProcess.Start())
            {
                ownsProcess = true;
                serverProcess.BeginOutputReadLine();
                serverProcess.BeginErrorReadLine();
                Debug.Log($"LocalApiServerLauncher: запущен {Path.GetFileName(fileName)} на http://localhost:{port}");
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"LocalApiServerLauncher: не удалось запустить локальный API: {ex.Message}");
            StopOwnedServer();
        }
    }

    private void StopOwnedServer()
    {
        if (!ownsProcess || serverProcess == null)
        {
            return;
        }

        try
        {
            if (!serverProcess.HasExited)
            {
                serverProcess.Kill();
                serverProcess.WaitForExit(1500);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"LocalApiServerLauncher: ошибка при остановке API: {ex.Message}");
        }
        finally
        {
            serverProcess.Dispose();
            serverProcess = null;
            ownsProcess = false;
        }
    }

    private static bool TryGetLocalPort(string url, out int port)
    {
        port = DefaultPort;
        if (string.IsNullOrWhiteSpace(url))
        {
            return true;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri uri))
        {
            return false;
        }

        bool isLocal = uri.IsLoopback
            || string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(uri.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase);

        if (!isLocal)
        {
            return false;
        }

        port = uri.Port > 0 ? uri.Port : DefaultPort;
        return true;
    }

    private static bool IsPortListening(int port)
    {
        try
        {
            using TcpClient client = new TcpClient();
            IAsyncResult result = client.BeginConnect("127.0.0.1", port, null, null);
            bool connected = result.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(180));
            if (!connected)
            {
                return false;
            }

            client.EndConnect(result);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryResolveApiExecutable(out string fileName, out string arguments, out string workingDir)
    {
        fileName = null;
        arguments = null;
        workingDir = null;

        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? "";
        string[] candidateDirs =
        {
            Path.Combine(Application.streamingAssetsPath, "Api"),
            Path.Combine(projectRoot, "Api"),
            Path.Combine(projectRoot, "RhythmSort.Api")
        };

        for (int i = 0; i < candidateDirs.Length; i++)
        {
            string dir = candidateDirs[i];
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                continue;
            }

            // 1. Готовый бинарник в корне папки Api (для билдов / publish)
            if (TryFindBinaryInDir(dir, dir, out fileName, out arguments, out workingDir))
            {
                return true;
            }

            // 2. Скомпилированный Debug/Release билд внутри RhythmSort.Api (для Unity Editor)
            string[] subBuilds =
            {
                Path.Combine(dir, "bin", "Release", "net10.0"),
                Path.Combine(dir, "bin", "Debug", "net10.0"),
                Path.Combine(dir, "bin", "Release", "net9.0"),
                Path.Combine(dir, "bin", "Debug", "net9.0")
            };

            for (int j = 0; j < subBuilds.Length; j++)
            {
                if (Directory.Exists(subBuilds[j]) &&
                    TryFindBinaryInDir(subBuilds[j], dir, out fileName, out arguments, out workingDir))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool TryFindBinaryInDir(
        string binDir,
        string contentRootDir,
        out string fileName,
        out string arguments,
        out string workingDir)
    {
        fileName = null;
        arguments = null;
        workingDir = contentRootDir;

        bool isWindows = Application.platform == RuntimePlatform.WindowsPlayer
            || Application.platform == RuntimePlatform.WindowsEditor;

        if (isWindows)
        {
            string exePath = Path.Combine(binDir, "RhythmSort.Api.exe");
            if (File.Exists(exePath))
            {
                fileName = exePath;
                return true;
            }
        }
        else
        {
            string macBinPath = Path.Combine(binDir, "RhythmSort.Api");
            if (File.Exists(macBinPath))
            {
                fileName = macBinPath;
                return true;
            }
        }

        string dllPath = Path.Combine(binDir, "RhythmSort.Api.dll");
        if (File.Exists(dllPath))
        {
            fileName = "dotnet";
            arguments = $"\"{dllPath}\"";
            return true;
        }

        return false;
    }
}
