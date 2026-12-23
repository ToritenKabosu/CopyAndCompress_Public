using CopyAndCompressDLL;
using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;

namespace CopyAndCompressDLL;

public static class Program
{
    static bool running = false;
    static Task? spinnerTask = null;
    static Stopwatch sw; // 色んな時に使うSW
    static Stopwatch sw2; // 全体実行時間
    static readonly CancellationTokenSource cts = new();

    static void Main(string[] args)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("*********************\r\n** CopyAndCompress **\r\n*********************");
        Console.ForegroundColor = ConsoleColor.White;

        Config.buildConfig = SelectBuildConfiguration();
        // Console設定
        Console.InputEncoding = System.Text.Encoding.UTF8;
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true; // プロセスを強制終了しない
            cts.Cancel();
        };

        try
        {
            sw2 = Stopwatch.StartNew();

            // Configロード
            var configPath = Path.Combine(AppContext.BaseDirectory, "config.json");
            Config config;
            if (File.Exists(configPath))
            {
                var json = File.ReadAllText(configPath);
                config = JsonSerializer.Deserialize<Config>(json) ?? throw new Exception("config.jsonが無効です。");
            }
            else
            {
                config = new()
                {
                    PackageName = "TownOfHost-Fun",
                    TargetFramework = "6.0",
                    DllName = "TownOfHost-Fun"
                };
                var json = JsonSerializer.Serialize(config, new JsonSerializerOptions
                {
                    WriteIndented = true
                });
                File.WriteAllText(configPath, json);

                Logger.Info("CopyAndCompressへようこそ!!");
                Console.WriteLine();
                Logger.Info("config.jsonが見つからなかったため、生成を行いました。");
                Console.WriteLine();
                Logger.Info($"config.jsonは: {configPath} にあります。");
                Console.WriteLine();
                Logger.Info($"現在は完全にTownOfHost-Fun互換の設定です。この設定で続行してよろしいですか? (y/n): ");
                var input = Console.ReadLine();
                if (input?.ToLower() != "y")
                {
                    Console.WriteLine();
                    Logger.Info("キャンセルされました。プログラムを終了します。");
                    return;
                }
            }
            // 環境変数を取る
            var tempDllDirectory = GetRequiredEnvironmentVariable("TOHF_DllTemp");
            var tempBepInExBundleDirectory = GetRequiredEnvironmentVariable("TOHF_BepInExBundleTemp");
            var tempDistDirectory = Path.Combine(Path.GetDirectoryName(tempDllDirectory)!, "dist");
            Directory.CreateDirectory(tempDistDirectory);
            var tempSourceDirectory = GetRequiredEnvironmentVariable("TOHF_SourceCode_Folder");

            var dllPath = Path.Combine(tempSourceDirectory, "bin", Config.buildConfig, $"net{config.TargetFramework}", $"{config.DllName}.dll");

            Logger.Ok($"ビルド設定が選択されました: {Config.buildConfig}");

            Processing("Dllファイルを削除中...");

            var tempDll = Path.Combine(tempDllDirectory, config.DllName + ".dll");
            var tempBepInExBundlePluginsDirectory = Path.Combine(tempBepInExBundleDirectory, "BepInEx", "plugins");
            var tempBepInExBundle = Path.Combine(tempBepInExBundlePluginsDirectory, config.DllName + ".dll");
            if (File.Exists(tempDll)) File.Delete(tempDll);
            if (File.Exists(tempBepInExBundle)) File.Delete(tempBepInExBundle);

            ProcessFinish();

            Processing("Dllファイルをコピー中...");

            var copyTargets = new[]
            {
                (Directory: tempDllDirectory, Destination: tempDll),
                (Directory: tempBepInExBundlePluginsDirectory, Destination: tempBepInExBundle)
            };

            foreach (var (copyTarget, destination) in copyTargets)
            {
                cts.Token.ThrowIfCancellationRequested();

                if (!Directory.Exists(copyTarget))
                {
                    Directory.CreateDirectory(copyTarget);
                }
                File.Copy(dllPath, destination, true);
            }

            ProcessFinish();

            CompressFolder($"{config.PackageName}_Dll", tempDllDirectory);
            CompressFolder($"{config.PackageName}_BepInExBundle", tempBepInExBundleDirectory);
            CompressFolder($"{config.PackageName}_SourceCode", tempSourceDirectory);

            void CompressFolder(string filename, string sourceDirectoryName)
            {
                var zippath = Path.Combine(tempDistDirectory, filename + ".zip");

                if (File.Exists(zippath))
                {
                    Processing($"{filename}.zip を削除中...");

                    File.Delete(zippath);

                    if (File.Exists(zippath))
                    {
                        Logger.Err("ファイルの削除に失敗しました。");
                        Logger.Err("ファイルの圧縮をキャンセルしました。");
                        return;
                    }

                    ProcessFinish();

                }
                Compress(filename, sourceDirectoryName, zippath);
            }
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine();
            Logger.Info("ユーザーによってキャンセルされました。終了します。");
            Console.WriteLine();
        }
        catch (Exception ex)
        {
            Logger.Err(ex.ToString());
            Logger.Err("コピーもしくは圧縮に失敗しました。");
        }
        finally
        {
            Console.WriteLine();
            Logger.Info($"合計: {sw2.Elapsed.TotalSeconds.ToString("F2")} 秒");
            Console.WriteLine();

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine("press any key to exit...");
            Console.ResetColor();
            Console.ReadKey();
        }
    }

    static void Processing(string msg)
    {
        StartStopWatch();
        Logger.Run(msg);
        Console.Write(" ");
        running = true;
        spinnerTask = Task.Run(() =>
        {
            string[] spinner = { "|", "/", "-", "\\" };
            int i = 0;

            while (running)
            {
                cts.Token.ThrowIfCancellationRequested();

                Console.Write($"\b{spinner[i++ % spinner.Length]}");
                Thread.Sleep(100);
            }
        });
    }
    static void ProcessFinish()
    {
        running = false;
        spinnerTask?.Wait();
        Console.WriteLine("\b \b");
        Logger.Ok($"完了! ({sw.Elapsed.TotalSeconds:F2}s)");
    }

    static void ClearCurrentLine()
    {
        int currentLine = Console.CursorTop;
        Console.SetCursorPosition(0, currentLine);
        Console.Write(new string(' ', Console.WindowWidth));
        Console.SetCursorPosition(0, currentLine);
    }

    static void Compress(string fileName, string sourceDirectoryName, string destinationArchiveFileName)
    {
        Processing($"{fileName} のファイル数をカウントしています...");
        using var archive = ZipFile.Open(destinationArchiveFileName, ZipArchiveMode.Create);

        var ignoreFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".vs", "bin", "obj", ".git", "dist" };

        var allFiles = Directory.GetFiles(sourceDirectoryName, "*", SearchOption.AllDirectories)
            .Where(file =>
            {
                var relativePath = Path.GetRelativePath(sourceDirectoryName, file);
                var segments = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return !segments.Any(s => ignoreFolders.Contains(s));
            }).ToArray();

        ProcessFinish();

        // 描画用に2行分の領域をあらかじめ確保（画面下部でのスクロールによるズレを防止）
        Console.WriteLine();
        Console.WriteLine();
        int top = Console.CursorTop - 2;

        StartStopWatch();
        var count = 0;
        long processedBytes = 0;
        const int barWidth = 30;

        foreach (var file in allFiles)
        {
            cts.Token.ThrowIfCancellationRequested();

            var entryName = Path.GetRelativePath(sourceDirectoryName, file);
            archive.CreateEntryFromFile(file, entryName, CompressionLevel.Fastest);
            count++;

            int percent = count * 100 / allFiles.Length;
            int filled = percent * barWidth / 100;
            string greenBar = new string('█', filled);
            string remaingBar = new string('░', barWidth - filled);

            var fileInfo = new FileInfo(file);
            processedBytes += fileInfo.Length;

            double elapsed = sw.Elapsed.TotalSeconds;
            double bytesPerSec = elapsed > 0 ? processedBytes / elapsed : 0;

            var displayName = Path.GetRelativePath(sourceDirectoryName, file);

            // 表示名が長すぎる場合は省略
            const int maxLength = 50;
            if (displayName.Length > maxLength)
            {
                displayName = "..." + displayName[^(maxLength - 3)..];
            }

            // [RUN] タイトル + 現在処理中のファイル名
            Console.SetCursorPosition(0, top);
            Logger.RunInline($"{fileName} を圧縮しています... {displayName}");
            ClearToEol();

            // プログレスバー + 進捗率 + 速度
            Console.SetCursorPosition(0, top + 1);
            Console.Write("      ");
            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write(greenBar);
            Console.ForegroundColor = ConsoleColor.White;
            Console.Write($"{remaingBar} {percent,3}% ({count}/{allFiles.Length}) {FormatSpeed(bytesPerSec)}");
            ClearToEol();
        }

        // 完了時の描画
        /// ファイル名を消してシンプルなタイトルに戻す
        Console.SetCursorPosition(0, top);
        Logger.RunInline($"{fileName}を圧縮中...");
        ClearToEol();

        /// 100%バー + 最終ファイルサイズ
        Console.SetCursorPosition(0, top + 1);
        Console.Write("      ");
        Console.ForegroundColor = ConsoleColor.Green;
        Console.Write(new string('█', barWidth));
        Console.ForegroundColor = ConsoleColor.White;

        var info = new FileInfo(destinationArchiveFileName);
        double sizeMB = info.Length / 1024d / 1024d;
        Console.Write($" 100% ({allFiles.Length}/{allFiles.Length}): {sizeMB:F2} MB ({info.Length} bytes)");
        ClearToEol();

        /// 3行目へカーソルを移動してDoneを出力
        Console.SetCursorPosition(0, top + 2);
        Logger.Ok($"完了! ({sw.Elapsed.TotalSeconds:F2}s)");

        // 行末まで空白で安全にクリアする関数
        static void ClearToEol()
        {
            int remaining = Console.WindowWidth - Console.CursorLeft - 1;
            if (remaining > 0)
            {
                Console.Write(new string(' ', remaining));
            }
        }

        static string FormatSpeed(double bytesPerSec)
        {
            string[] units = ["B/s", "KB/s", "MB/s", "GB/s"];
            int unit = 0;

            while (bytesPerSec >= 1024 && unit < units.Length - 1)
            {
                bytesPerSec /= 1024;
                unit++;
            }

            return $"{bytesPerSec:F2} {units[unit]}";
        }
    }
    static string SelectBuildConfiguration()
    {
        string[] options =
        {
            "Debug",
            "Release"
        };
        int index = 0;

        while (true)
        {
            ClearCurrentLine();
            Logger.Ask("ビルド設定を選択してください: ");

            for (int i = 0; i < options.Length; i++)
            {
                if (i == index)
                {
                    Console.BackgroundColor = ConsoleColor.White;
                    Console.ForegroundColor = ConsoleColor.Black;
                }

                Console.Write($"{options[i]} DLL");

                Console.ResetColor();
                Console.Write(" ");
            }

            var key = Console.ReadKey(true).Key;
            switch (key)
            {
                case ConsoleKey.UpArrow:
                case ConsoleKey.LeftArrow:
                    index = (index - 1 + options.Length) % options.Length;
                    break;

                case ConsoleKey.DownArrow:
                case ConsoleKey.RightArrow:
                    index = (index + 1) % options.Length;
                    break;

                case ConsoleKey.Enter:
                    InputEnter(index);
                    return options[index];
            }

            void InputEnter(int _index)
            {
                index = _index;

                ClearCurrentLine();
                Logger.Ask("ビルド設定を選択してください: ");
                for (int i = 0; i < options.Length; i++)
                {
                    if (i == index)
                    {
                        Console.BackgroundColor = ConsoleColor.DarkGreen;
                        Console.ForegroundColor = ConsoleColor.White;
                    }

                    Console.Write($"{options[i]} DLL");

                    Console.ResetColor();
                    Console.Write(" ");
                }

                Console.WriteLine();
            }
        }
    }

    static string GetRequiredEnvironmentVariable(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            Logger.Err($"環境変数「{name}」が設定されていません。設定してから再試行してください。");
            throw new Exception($"Environment variable {name} is not set.");
        }
        return value;
    }

    static void StartStopWatch()
    {
        sw = Stopwatch.StartNew();
    }
}