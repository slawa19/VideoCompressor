using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

// All calls run on a worker thread. Drain stderr independently even when stdout is quiet.
sealed class Tools
{
    public readonly string Ffmpeg, Ffprobe;
    public static readonly string[] LocalOnly = { "-protocol_whitelist", "file", "-format_whitelist", "mov,matroska" };

    public readonly HashSet<string> Encoders = new HashSet<string>(StringComparer.Ordinal);

    public bool Supports(bool hevc)
    {
        return hevc ? Encoders.Contains("hevc_nvenc") || Encoders.Contains("libx265")
                    : Encoders.Contains("h264_nvenc") || Encoders.Contains("libx264");
    }

    public Tools(string folder = null, CancellationToken token = default(CancellationToken))
    {
        bool hasFF = false, hasProbe = false;
        var search = folder == null ? (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')
                                    : new[] { folder };
        foreach (string entry in search)
        {
            token.ThrowIfCancellationRequested();
            string dir = entry.Trim().Trim('"');
            if (!IsLocal(dir) || dir.IndexOfAny(Path.GetInvalidPathChars()) >= 0) continue;
            string ff = Path.Combine(dir, "ffmpeg.exe"), probe = Path.Combine(dir, "ffprobe.exe");
            bool foundFF = File.Exists(ff), foundProbe = File.Exists(probe);
            hasFF |= foundFF;
            hasProbe |= foundProbe;
            if (!foundFF || !foundProbe) continue;
            Ffmpeg = Path.GetFullPath(ff); Ffprobe = Path.GetFullPath(probe);
            CheckInstallation(token);
            return;
        }
        string reason = hasFF && hasProbe ? "FFmpeg и FFprobe находятся в разных папках."
            : hasFF ? "Не найден ffprobe.exe для анализа видео."
            : hasProbe ? "Не найден ffmpeg.exe для сжатия видео."
            : "Не найдены ffmpeg.exe и ffprobe.exe.";
        throw new FileNotFoundException(reason, new Exception(folder == null
            ? "Проверены локальные папки из PATH. Оба файла нужны в одной папке." : folder));
    }

    static string Entry(string line)
    {
        string[] columns = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        return columns.Length >= 2 ? columns[1] : "";
    }

    void CheckInstallation(CancellationToken token)
    {
        string exe = Ffprobe;
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            timeout.CancelAfter(10000);
            try
            {
                bool probe = false;
                Run(exe, new[] { "-version" }, timeout.Token,
                    line => probe |= line.StartsWith("ffprobe version ", StringComparison.OrdinalIgnoreCase),
                    "Не удалось запустить ffprobe.exe.");
                if (!probe) throw new InvalidDataException("Файл ffprobe.exe не распознан как FFprobe.");

                exe = Ffmpeg;
                Run(exe, new[] { "-hide_banner", "-encoders" }, timeout.Token,
                    line => Encoders.Add(Entry(line)), "Не удалось получить список кодировщиков FFmpeg.");
                if (!Supports(true) && !Supports(false))
                    throw new InvalidDataException("В FFmpeg нет подходящих кодировщиков H.264 или HEVC.");
                bool mp4 = false;
                Run(exe, new[] { "-hide_banner", "-muxers" }, timeout.Token,
                    line => mp4 |= Entry(line) == "mp4", "Не удалось проверить форматы FFmpeg.");
                if (!mp4) throw new InvalidDataException("Эта сборка FFmpeg не умеет записывать MP4.");
                // Exercise the actual filters and timestamp options without accessing user files.
                Run(exe, new[] { "-hide_banner", "-v", "error", "-nostdin", "-f", "lavfi", "-i",
                    "color=c=black:s=32x32:r=30", "-frames:v", "1", "-vf", "fps=30,scale=16:16,setsar=1",
                    "-enc_time_base:v", "demux", "-fps_mode", "passthrough", "-f", "null", "NUL" },
                    timeout.Token, null, "FFmpeg не поддерживает нужные параметры обработки видео.");
            }
            catch (OperationCanceledException)
            {
                token.ThrowIfCancellationRequested();
                throw new TimeoutException("Проверка " + Path.GetFileName(exe) + " заняла больше 10 секунд.",
                                           new Exception(exe));
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                throw new InvalidDataException("Windows не смогла запустить " + Path.GetFileName(exe) + ".",
                                               new Exception(exe + "\r\n" + ex.Message));
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException(ex.Message, new Exception(exe + "\r\n" + ex.GetBaseException().Message));
            }
        }
    }

    public static bool IsLocal(string path)
    {
        if (String.IsNullOrEmpty(path) || path.Length < 3 || !Char.IsLetter(path[0]) ||
            path[1] != ':' || (path[2] != '\\' && path[2] != '/')) return false;
        try { return new DriveInfo(path.Substring(0, 1)).DriveType != DriveType.Network; }
        catch (ArgumentException) { return false; }
        catch (IOException) { return false; }
    }

    public static string Quote(string value)
    {
        var result = new StringBuilder("\"");
        int slashes = 0;
        foreach (char c in value)
        {
            if (c == '\\') { slashes++; continue; }
            if (c == '"') result.Append('\\', slashes + 1);
            result.Append('\\', slashes).Append(c);
            slashes = 0;
        }
        return result.Append('\\', 2 * slashes).Append('"').ToString();
    }

    public static void Run(string exe, IEnumerable<string> args, CancellationToken token,
                           Action<string> line, string error)
    {
        token.ThrowIfCancellationRequested();
        var info = new ProcessStartInfo(exe, String.Join(" ", args.Select(Quote))) {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            WorkingDirectory = Path.GetDirectoryName(exe)
        };
        using (var child = new Process { StartInfo = info })
        {
            var log = new StringBuilder();
            child.ErrorDataReceived += (s, e) => {
                if (e.Data == null) return;
                log.AppendLine(e.Data);
                if (log.Length > 16384) log.Remove(0, log.Length - 16384);
            };
            child.Start();
            Action stop = () => {
                try { if (!child.HasExited) child.Kill(); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            };
            using (token.Register(stop))
            {
                try
                {
                    child.BeginErrorReadLine();
                    string text;
                    while ((text = child.StandardOutput.ReadLine()) != null)
                        if (line != null) line(text);
                }
                catch { stop(); throw; }
                finally { child.WaitForExit(); }
            }
            token.ThrowIfCancellationRequested();
            if (child.ExitCode == unchecked((int)0xC0000135))
                error = "Для запуска " + Path.GetFileName(exe) + " не хватает библиотеки DLL. Восстановите полный комплект FFmpeg.";
            if (child.ExitCode != 0)
                throw new InvalidDataException(error, new Exception(Path.GetFileName(exe) + " (" +
                    child.ExitCode + ")\r\n" + log.ToString().Trim()));
        }
    }
}
