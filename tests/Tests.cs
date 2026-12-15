using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

static class Tests
{
    static int passed;
    static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
        passed++;
    }
    static void Reject(Action test)
    {
        try { test(); }
        catch (InvalidDataException) { passed++; return; }
        throw new Exception("Expected rejection");
    }

    static void Unit()
    {
        Check(Lang.DefaultFor(CultureInfo.GetCultureInfo("ru-RU")) == "ru" &&
              Lang.DefaultFor(CultureInfo.GetCultureInfo("en-GB")) == "en" &&
              Lang.DefaultFor(CultureInfo.GetCultureInfo("uk-UA")) == "en", "UI language default");
        string previous = Lang.Code;
        foreach (var property in typeof(Lang).GetProperties().Where(item => item.PropertyType == typeof(string)))
        {
            Lang.Code = "en";
            string en = (string)property.GetValue(null);
            Lang.Code = "ru";
            string ru = (string)property.GetValue(null);
            Check(!String.IsNullOrWhiteSpace(en) && !String.IsNullOrWhiteSpace(ru) &&
                  !en.Any(c => c >= '\u0400' && c <= '\u04ff') && en != ru, property.Name);
        }
        Lang.Code = previous;
        var m = new Media { Height = 1080, Width = 1920, Size = 100000000,
            Fps = 30, Duration = 624, AudioIndex = 1, Channels = 2, AudioRate = 128000 };
        var p = CompressionPlanner.Create(m, 50000000, true);
        Check(p.Video == 525000 && p.Audio == 96000 && p.Width == 830 && p.Height == 466, "HEVC");
        var h = CompressionPlanner.Create(m, 50000000, false);
        Check(h.Width == 690 && h.Height == 388, "AVC");
        Check(CompressionPlanner.ParseLimit("0,000001") == 1 && CompressionPlanner.ParseLimit("25.5") == 25500000, "MB");
        foreach (var bad in new[] {"-1","abc","0","1,3.4","1.0000001","1e3","99999999999999"})
            Reject(() => CompressionPlanner.ParseLimit(bad));
        Reject(() => CompressionPlanner.Create(m, 100000000, true));
        Reject(() => CompressionPlanner.Create(m, 1000, true));
        Check(CompressionPlanner.Retry(m, p, p.Limit + 1).Video < p.Video, "retry");
        Reject(() => CompressionPlanner.Retry(m, p, p.Limit));
        Check(!CompressionJob.NeedsRetry(p.Limit, p.Limit, 1), "exact size");
        Check(CompressionJob.NeedsRetry(p.Limit + 1, p.Limit, 1), "one byte over");
        Check(!CompressionJob.NeedsRetry(p.Limit, p.Limit, 2), "second exact size");
        Reject(() => CompressionJob.NeedsRetry(p.Limit + 1, p.Limit, 2));
        var shortClip = new Media { Height = 1080, Width = 1920, Size = 4000000, Fps = 30, Duration = 10 };
        Check(CompressionPlanner.Create(shortClip, 1600000, true).Video == 1152000, "short reserve");
        shortClip.Size = 500000000; shortClip.Duration = 1;
        var capped = CompressionPlanner.Create(shortClip, 300000000, true);
        var large = EncoderRunner.Arguments(shortClip, capped, false, "file");
        Check(capped.Video == 1000000000 && large.Contains("1500000000") && large.Contains("2000000000"), "VBV cap");
        Check(CompressionPlanner.Retry(shortClip, capped, capped.Limit + 1).Video < capped.Video, "VBV retry");
        var result = new Media { Format = "mov,mp4", Codec = "hevc", Width = p.Width, Height = p.Height,
            Size = p.Limit, Duration = 624, AudioCodec = "aac", Channels = 2, AudioIndex = 1, PixelFormat = "yuv420p" };
        MediaProbe.Verify(m, p, result);
        result.Duration -= 3;
        try { MediaProbe.Verify(m, p, result); throw new Exception("expected duration mismatch"); }
        catch (InvalidDataException ex)
        {
            Check(ex.InnerException != null && ex.InnerException.Message.Contains("624 → 621"), "verify diagnostics");
        }
        result.Duration = m.Duration;
        result.Rotation = 90;
        Reject(() => MediaProbe.Verify(m, p, result));
        m.Fps = 60;
        var reduced = CompressionPlanner.Create(m, 50000000, true);
        Check(reduced.ReduceFps, "60 fps");
        var keep = EncoderRunner.Arguments(m, p, false, "out");
        var drop = EncoderRunner.Arguments(m, reduced, false, "out");
        Check(keep.Contains("-n") && keep.Contains("0:0") && keep.Contains("0:1") &&
              keep.Contains("-enc_time_base:v") && keep.Contains("demux") && keep.Contains("hevc_nvenc"), "NVENC args");
        Check(!drop.Contains("-enc_time_base:v") && drop.Contains("fps=30,scale=830:466,setsar=1"), "30 fps args");
        m.Rotation = -90;
        Check(CompressionPlanner.Create(m, 50000000, true).Width == 466, "rotation");
        m.AudioRate = 20000;
        Check(CompressionPlanner.Create(m, 50000000, true).Audio == 48000, "AAC min");
        m.AudioIndex = -1; m.Sar = 1.5; m.Width = 1001;
        var silent = CompressionPlanner.Create(m, 50000000, true);
        Check(silent.Audio == 0 && silent.Height % 2 == 0 && silent.Width % 2 == 0, "odd SAR");
        var args = EncoderRunner.Arguments(m, silent, true, "file");
        Check(args.Contains("-an") && !args.Contains("-rc") && !args.Contains("-fs"), "CLI");
        Check(Tools.Quote("a b\\") == "\"a b\\\\\"" && Tools.Quote("a\"b") == "\"a\\\"b\"", "quotes");
        Check(!Tools.IsLocal(@"\\host\video.mp4") && !Tools.IsLocal("https://test"), "local");
        string json = @"{ 'format':{'duration':'120'}, 'streams':[
          {'index':0,'codec_type':'video','disposition':{'attached_pic':1}},
          {'index':1,'codec_type':'video','width':1280,'height':720,'pix_fmt':'yuv420p',
           'duration':'10','avg_frame_rate':'0/0','nb_frames':'240','sample_aspect_ratio':'4:3'},
          {'index':2,'codec_type':'audio'},
          {'index':3,'codec_type':'audio','duration':'10','disposition':{'default':1}}]}".Replace('\'','"');
        var chosen = MediaProbe.Parse(json);
        Check(chosen.VideoIndex == 1 && chosen.AudioIndex == 3 && chosen.Skipped &&
            chosen.Duration == 10 && chosen.Fps == 24 && chosen.Sar > 1, "streams");
        string webm = @"{ 'format':{'duration':'10'}, 'streams':[
          {'index':0,'codec_type':'video','width':720,'height':576,'pix_fmt':'yuv420p',
           'avg_frame_rate':'0/0','nb_frames':'300','sample_aspect_ratio':'16:15','tags':{'rotate':''}}]}".Replace('\'','"');
        Check(MediaProbe.Parse(webm).Fps == 30, "fallback FPS");
        var mkv = MediaProbe.Parse(webm.Replace("\"10\"", "\"120\"")
            .Replace("\"rotate\":\"\"", "\"rotate\":\"90\",\"DURATION\":\"00:00:10.000000000\""));
        Check(mkv.Duration == 10 && mkv.Fps == 30 && mkv.DisplayHeight == 768 &&
              mkv.DisplayWidth == 576, "Matroska tag, SAR before rotation");
        Reject(() => MediaProbe.Parse(json.Replace("yuv420p","yuv420p10le")));
        Reject(() => MediaProbe.Parse(json.Replace("\"pix_fmt\"", "\"color_transfer\":\"smpte2084\",\"pix_fmt\"")));
        Reject(() => MediaProbe.Parse(json.Replace("\"pix_fmt\"", "\"field_order\":\"tt\",\"pix_fmt\"")));
    }

    sealed class Watch : IProgress<JobProgress>
    {
        public int Attempt;
        public CancellationTokenSource Stop;
        public void Report(JobProgress p)
        {
            Attempt = p.Attempt;
            if (p.Percent > 0 && Stop != null) Stop.Cancel();
        }
    }

    static void Preview(string path, MainForm form)
    {
        using (var bmp = new Bitmap(form.Width, form.Height))
        {
            form.DrawToBitmap(bmp, new Rectangle(Point.Empty, bmp.Size));
            bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }
    }

    static void WaitUi(Func<bool> done)
    {
        var timer = Stopwatch.StartNew();
        while (!done())
        {
            Application.DoEvents();
            Thread.Sleep(10);
            if (timer.Elapsed.TotalSeconds > 90) throw new Exception("No UI completion");
        }
    }

    static void StartupTests(string folder)
    {
        string ff = Path.Combine(folder, "ffmpeg.exe"), probe = Path.Combine(folder, "ffprobe.exe");
        string oldPath = Environment.GetEnvironmentVariable("PATH");
        try
        {
            Environment.SetEnvironmentVariable("PATH", ".");
            try { new Tools(); throw new Exception("relative PATH"); }
            catch (FileNotFoundException e) { Check(e.Message.Contains("ffmpeg.exe") && e.Message.Contains("ffprobe.exe"), "no tools"); }
            File.WriteAllText(ff, "invalid file");
            try { new Tools(folder); throw new Exception("missing probe"); }
            catch (FileNotFoundException e) { Check(e.Message.Contains("ffprobe.exe"), "no probe"); }
            File.Move(ff, probe);
            try { new Tools(folder); throw new Exception("missing ffmpeg"); }
            catch (FileNotFoundException e) { Check(e.Message.Contains("ffmpeg.exe"), "no ffmpeg"); }
            File.WriteAllText(ff, "invalid file");
            try { new Tools(folder); throw new Exception("invalid probe"); }
            catch (InvalidDataException e) { Check(e.Message.Contains("ffprobe.exe"), "broken image"); }
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", oldPath);
            File.Delete(ff);
            File.Delete(probe);
        }
    }

    static Button FindButton(Control parent, string text)
    {
        foreach (Control c in parent.Controls)
        {
            if (c is Button && c.Text == text) return (Button)c;
            Button found = FindButton(c, text);
            if (found != null) return found;
        }
        return null;
    }

    static void InterfaceTest(string input, string preview, Tools tools)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string config = input + ".settings";
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        File.WriteAllLines(config, new[] {"3200000", "h264"});
        string oldPath = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", null);
        try
        {
            using (var recovery = new MainForm(config, new[] { input }))
            {
                recovery.ShowInTaskbar = false;
                recovery.StartPosition = FormStartPosition.Manual;
                recovery.Location = new Point(-30000, -30000);
                recovery.Opacity = 0;
                Exception error = null;
                recovery.Shown += (s, e) => {
                    try
                    {
                        WaitUi(() => FindButton(recovery, "Retry") != null);
                        Preview(preview + "-missing.png", recovery);
                        Check(!recovery.AllowDrop, "no drag before setup");
                        FindButton(recovery, "RU").PerformClick();
                        WaitUi(() => FindButton(recovery, "Повторить") != null);
                        Check(File.ReadAllLines(config).SequenceEqual(new[] {"3200000","h264","ru"}), "legacy preferences");
                        Preview(preview + "-missing-ru.png", recovery);
                        recovery.CheckStartup(Path.GetDirectoryName(tools.Ffmpeg));
                        WaitUi(() => recovery.AllowDrop && recovery.Controls.OfType<Button>().Any(b => b.Text == "Сжать" && b.Enabled));
                        Check(!recovery.Controls.OfType<Panel>().Any(p => p.Controls.OfType<Button>().Any(b => b.Text == "Повторить")),
                              "manual location, pending file");
                    }
                    catch (Exception ex) { error = ex; }
                    finally { recovery.Close(); }
                };
                Application.Run(recovery);
                if (error != null) throw error;
            }
        }
        finally { Environment.SetEnvironmentVariable("PATH", oldPath); }
        using (var form = new MainForm(config))
        {
            form.ShowInTaskbar = false;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-30000, -30000);
            form.Opacity = 0;
            Exception failure = null;
            form.Shown += (sender, e) => {
                try
                {
                    WaitUi(() => form.AllowDrop);
                    Check(form.ShowIcon && form.Icon != null && form.Icon != SystemIcons.Application, "Window icon");
                    Preview(preview + "-empty.png", form);
                    Button compress = form.Controls.OfType<Button>().Single(b => b.Text == "Сжать");
                    Button reveal = form.Controls.OfType<Button>().Single(b => b.Text == "Открыть папку");
                    form.LoadFiles(new[] { input });
                    WaitUi(() => compress.Text == "Сжать");
                    Check(compress.Enabled, "UI ready");
                    var field = form.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<TextBox>()).Single();
                    Check(field.Text == (new FileInfo(input).Length > 3200000 ? "3,2" :
                        (new FileInfo(input).Length / 2 / 1000000m).ToString("0.######", Lang.Culture)), "Russian size");
                    string originalLimit = field.Text;
                    Preview(preview + "-loaded-ru.png", form);
                    FindButton(form, "EN").PerformClick();
                    Check(field.Text == originalLimit.Replace(',', '.') && compress.Text == "Compress" &&
                          reveal.Text == "Open folder" && File.ReadAllLines(config)[2] == "en", "live English");
                    field.Text = "0";
                    Check(!compress.Enabled && form.Controls.OfType<Label>().Any(l => l.Text.Contains("positive size")), "English validation");
                    field.Text = originalLimit.Replace(',', '.');
                    Preview(preview + "-loaded.png", form);
                    compress.PerformClick();
                    Check(!FindButton(form, "RU").Enabled, "no language change during encoding");
                    WaitUi(() => compress.Text == "Compress");
                    Check(reveal.Visible && File.ReadAllLines(config).Length == 3, "UI save");
                    Preview(preview + "-done.png", form);
                    var resultPlan = form.Controls.OfType<Label>().Single(l => l.Text.Contains(" kbps"));
                    string usedRates = resultPlan.Text.Split('·')[2].Trim().Split('k')[0].Trim();
                    FindButton(form, "RU").PerformClick();
                    Check(resultPlan.Text.Contains(usedRates + " кбит/с"), "preserve actual encoding rates");
                    Check(reveal.Visible && reveal.Text == "Открыть папку" &&
                          form.Controls.OfType<Label>().Any(l => l.Text.Contains("Готово")), "translated result");
                    compress.PerformClick();
                    compress.PerformClick();
                    WaitUi(() => compress.Text == "Сжать");
                    Check(!reveal.Visible && compress.Enabled, "UI cancel");
                }
                catch (Exception ex) { failure = ex; }
                finally { form.Close(); }
            };
            Application.Run(form);
            if (failure != null) throw failure;
        }
        File.Delete(config);
        File.Delete(Path.Combine(Path.GetDirectoryName(input), Path.GetFileNameWithoutExtension(input) + "_compressed.mp4"));
    }

    static void Integration(string file, string preview, bool cpu)
    {
        var tools = new Tools();
        var encoder = new EncoderRunner(tools);
        var token = CancellationToken.None;
        var m = MediaProbe.Read(tools, file, token);
        string folder = Path.Combine(Path.GetTempPath(), "vc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string originalName = Path.Combine(folder, "-Тест & demo.mp4");
        string sentinel = Path.Combine(folder, "-Тест & demo_compressed.mp4");
        string unrelated = Path.Combine(folder, "other.partial.mp4");
        File.Copy(file, originalName);
        if (preview != "")
        {
            StartupTests(folder);
            string example = Path.Combine(folder, "Weekend.mp4");
            File.Copy(file, example);
            InterfaceTest(example, preview, tools);
            File.Delete(example);
        }
        File.WriteAllText(sentinel, "untouched");
        File.WriteAllText(unrelated, "untouched");
        m = MediaProbe.Read(tools, originalName, token);
        Console.WriteLine("input {0}x{1} {2:F2}s {3} B", m.Width, m.Height, m.Duration, m.Size);
        Check(CompressionJob.FreeSpace(folder) > 0, "space");
        long limit = Math.Min(m.Size / 2, (long)(m.Duration * 160000));
        foreach (bool hevc in new[] {true,false})
        {
            var p = CompressionPlanner.Create(m, limit, hevc);
            if (!cpu) encoder.CheckGpu(p, token);
            var watch = new Watch();
            var clock = Stopwatch.StartNew();
            string final = new CompressionJob(tools, encoder).Run(m, p, folder, cpu, token, watch);
            clock.Stop();
            long size = new FileInfo(final).Length;
            var result = MediaProbe.Read(tools, final, token);
            Console.WriteLine("{0} {1}x{2} {3} / {4} B attempt {5} time {6}ms", result.Codec,
                result.Width, result.Height, size, limit, watch.Attempt, clock.ElapsedMilliseconds);
            Check(size <= limit && watch.Attempt <= 2 && final.EndsWith("_2.mp4"), "limit, collision");
            if (m.Frames > 0 && m.Fps <= 30) Check(m.Frames == result.Frames, "frame count");
            Tools.Run(tools.Ffmpeg, new[] {"-v","error","-nostdin","-xerror","-i",final,"-f","null","NUL"},
                token, null, "decode");
            File.Delete(final);
        }
        using (var stop = new CancellationTokenSource())
        {
            try
            {
                new CompressionJob(tools, encoder).Run(m, CompressionPlanner.Create(m, limit, true), folder,
                    cpu, stop.Token, new Watch { Stop = stop });
                throw new Exception("cancel failed");
            }
            catch (OperationCanceledException) { passed++; }
        }
        Check(File.ReadAllText(sentinel) == "untouched" && File.ReadAllText(unrelated) == "untouched" &&
            Directory.GetFiles(folder).Length == 3, "cleanup");
        using (var sha = System.Security.Cryptography.SHA256.Create())
        using (var a = File.OpenRead(file))
        using (var b = File.OpenRead(originalName))
            Check(sha.ComputeHash(a).SequenceEqual(sha.ComputeHash(b)), "source hash");
        File.Delete(originalName); File.Delete(sentinel); File.Delete(unrelated);
        Directory.Delete(folder);
    }

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            Unit();
            if (args.Length > 0 && args[0].StartsWith("reject="))
                Reject(() => MediaProbe.Read(new Tools(), args[0].Substring(7), CancellationToken.None));
            else if (args.Length > 0 && args[0].Length > 6)
                Integration(Path.GetFullPath(args[0].Substring(6)),
                    args.Length > 1 && args[1].StartsWith("preview=") ? args[1].Substring(8) : "", args.Contains("--cpu"));
            Console.WriteLine("OK: {0} checks", passed);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
