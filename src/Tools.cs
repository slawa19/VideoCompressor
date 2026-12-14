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

    public Tools()
    {
        foreach (string entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            string dir = entry.Trim().Trim('"');
            if (!IsLocal(dir)) continue;
            string ff = Path.Combine(dir, "ffmpeg.exe"), probe = Path.Combine(dir, "ffprobe.exe");
            if (!File.Exists(ff) || !File.Exists(probe)) continue;
            Ffmpeg = Path.GetFullPath(ff); Ffprobe = Path.GetFullPath(probe);
            return;
        }
        throw new FileNotFoundException("Добавьте каталог с ffmpeg.exe и ffprobe.exe в PATH и перезапустите программу.");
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
            if (child.ExitCode != 0)
                throw new InvalidDataException(error, new Exception(Path.GetFileName(exe) + " (" +
                    child.ExitCode + ")\r\n" + log.ToString().Trim()));
        }
    }
}
