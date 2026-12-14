using System;
using System.IO;
using System.Threading;

sealed class CompressionJob
{
    readonly Tools tools;
    readonly EncoderRunner encoder;
    readonly object gate = new object();
    bool published;

    public CompressionJob(Tools tools, EncoderRunner encoder)
    {
        this.tools = tools; this.encoder = encoder;
    }

    public void Cancel(CancellationTokenSource source)
    {
        lock (gate) { if (!published) source.Cancel(); }
    }

    public static long FreeSpace(string folder)
    {
        if (!Tools.IsLocal(folder)) throw new IOException("Выберите папку на локальном диске.");
        string path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
        using (new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1,
                               FileOptions.DeleteOnClose)) { }
        return new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace;
    }

    public static string Publish(string temp, string folder, string input)
    {
        string stem = Path.Combine(folder, Path.GetFileNameWithoutExtension(input) + "_compressed");
        for (int n = 1; ; n++)
        {
            string output = stem + (n == 1 ? "" : "_" + n) + ".mp4";
            try { File.Move(temp, output); return output; }
            catch (IOException)
            {
                if (!File.Exists(output) && !Directory.Exists(output)) throw;
            }
        }
    }

    public string Run(Media m, Plan plan, string folder, bool cpu, CancellationToken token,
                      IProgress<JobProgress> progress)
    {
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            token.ThrowIfCancellationRequested();
            string temp = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".partial.mp4");
            if (File.Exists(temp)) throw new IOException("Временное имя занято.");
            Action<int, string> update = (percent, status) => progress.Report(new JobProgress {
                Attempt = attempt, Percent = percent, Status = status, Plan = plan
            });
            try
            {
                update(0, "Начало сжатия");
                encoder.Encode(m, plan, cpu, temp, token, update);
                token.ThrowIfCancellationRequested();
                update(99, "Проверка результата");
                Media result = MediaProbe.Read(tools, temp, token);
                MediaProbe.Verify(m, plan, result);
                if (result.Size <= plan.Limit)
                {
                    lock (gate)
                    {
                        token.ThrowIfCancellationRequested();
                        string final = Publish(temp, folder, m.Path);
                        published = true;
                        return final;
                    }
                }
                if (attempt == 2) break;
                plan = CompressionPlanner.Retry(m, plan, result.Size);
            }
            finally
            {
                if (!published)
                {
                    try { File.Delete(temp); }
                    catch (Exception ex) { throw new IOException("Не удалось удалить временный файл " + temp, ex); }
                }
            }
        }
        throw new InvalidDataException("Обе попытки превысили лимит. Увеличьте размер в МБ.");
    }
}
