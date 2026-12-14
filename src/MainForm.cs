using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Video Compressor")]
[assembly: System.Reflection.AssemblyVersion("0.1.2.0")]

sealed class MainForm : Form
{
    static readonly Color Ink = Color.FromArgb(24, 37, 60);
    static readonly Color Muted = Color.FromArgb(84, 101, 125);
    static readonly Color Blue = Color.FromArgb(41, 83, 207);
    static readonly Color Soft = Color.FromArgb(239, 244, 255);
    static readonly Color Border = Color.FromArgb(206, 215, 231);
    static readonly Color Red = Color.FromArgb(170, 48, 45);
    readonly string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                            "VideoCompressor", "preferences.txt");
    readonly float scale;
    readonly Panel drop, bar, fill;
    readonly Label name, metadata, summary, note, status, hint;
    readonly Button choose, hevc, avc, action, reveal, details;
    readonly TextBox limit;
    readonly ToolTip tips = new ToolTip();
    Panel recovery;
    Control[] hiddenDuringSetup;
    string[] pendingFiles;
    Tools tools;
    EncoderRunner encoder;
    CompressionJob job;
    CancellationTokenSource cancel;
    Media media;
    Plan plan;
    long lastLimit;
    bool useHevc = true, closing;
    string output, diagnostic;

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var form = new MainForm(null, args))
        {
            Application.Run(form);
        }
    }

    int Px(int n) { return (int)Math.Round(n * scale); }

    T Place<T>(Control parent, T item, int x, int y, int w, int h, float points = 10, bool bold = false)
        where T : Control
    {
        item.Font = new Font("Segoe UI", points, bold ? FontStyle.Bold : FontStyle.Regular);
        item.SetBounds(Px(x), Px(y), Px(w), Px(h));
        parent.Controls.Add(item);
        return item;
    }

    Label Caption(Control parent, string text, int x, int y, int w, int h, float size, Color color, bool bold = false)
    {
        return Place(parent, new Label { Text = text, ForeColor = color, AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, BackColor = Color.Transparent },
            x, y, w, h, size, bold);
    }

    Button Btn(Control parent, string text, int x, int y, int w, int h, EventHandler click)
    {
        var b = Place(parent, new Button { FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            BackColor = Color.White, ForeColor = Blue, Text = text, UseVisualStyleBackColor = false },
            x, y, w, h, 10, true);
        b.FlatAppearance.BorderColor = Border;
        b.Click += click;
        return b;
    }

    public MainForm(string settingsFile = null, string[] files = null)
    {
        pendingFiles = files;
        if (settingsFile != null) settings = settingsFile;
        AutoScaleMode = AutoScaleMode.None;
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
        Text = "Video Compressor";
        BackColor = Color.White;
        ForeColor = Ink;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        ClientSize = new Size(Px(558), Px(470));
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = false;
        DragEnter += (s, e) => e.Effect = cancel == null && e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (s, e) => LoadFiles(e.Data.GetData(DataFormats.FileDrop) as string[]);
        FormClosing += (s, e) => {
            if (cancel == null) return;
            e.Cancel = true;
            closing = true;
            Stop();
        };

        Caption(this, "Сжатие видео", 26, 17, 350, 40, 18, Ink, true);
        Caption(this, "MP4", 484, 23, 46, 28, 11, Muted, true).TextAlign = ContentAlignment.MiddleRight;
        drop = Place(this, new Panel { BackColor = Soft }, 28, 72, 502, 92);
        drop.Paint += PaintDrop;
        name = Caption(drop, "Перетащите видео сюда", 64, 17, 291, 30, 11, Ink, true);
        metadata = Caption(drop, "MP4, MOV, MKV или WebM", 64, 46, 306, 28, 9, Muted);
        choose = Btn(drop, "Выбрать файл", 361, 26, 126, 40, Browse);
        foreach (Control c in new Control[] {drop, name, metadata})
        {
            c.Cursor = Cursors.Hand;
            c.Click += Browse;
        }

        Caption(this, "Максимальный размер", 28, 181, 211, 27, 10, Ink, true);
        Caption(this, "Кодек", 256, 181, 270, 27, 10, Ink, true);
        var box = Place(this, new Panel { BackColor = Color.White }, 28, 214, 206, 44);
        box.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, box.ClientRectangle,
                                                      limit.Focused ? Blue : Border, ButtonBorderStyle.Solid);
        limit = Place(box, new TextBox { BorderStyle = BorderStyle.None, ForeColor = Ink, MaxLength = 21,
            BackColor = Color.White, AccessibleName = "Максимальный размер в МБ" }, 12, 8, 142, 30, 13, true);
        limit.GotFocus += (s, e) => box.Invalidate();
        limit.LostFocus += (s, e) => box.Invalidate();
        limit.TextChanged += (s, e) => RefreshPlan();
        Caption(box, "МБ", 161, 7, 40, 30, 10, Muted);
        tips.SetToolTip(limit, "1 МБ = 1 000 000 байт");
        hevc = Btn(this, "HEVC", 256, 214, 137, 44, (s, e) => SelectCodec(true));
        avc = Btn(this, "H.264", 393, 214, 137, 44, (s, e) => SelectCodec(false));
        hint = Caption(this, "", 256, 260, 286, 23, 8.5f, Muted);
        Caption(this, "1 МБ = 1 000 000 байт", 28, 260, 215, 23, 8.5f, Muted);

        summary = Caption(this, "", 28, 292, 502, 26, 10, Ink, true);
        note = Caption(this, "", 28, 319, 502, 37, 9, Muted);
        note.TextAlign = ContentAlignment.TopLeft;
        bar = Place(this, new Panel { BackColor = Color.FromArgb(229, 234, 244) }, 28, 362, 502, 5);
        fill = Place(bar, new Panel { BackColor = Blue }, 0, 0, 0, 5);
        status = Caption(this, "", 28, 370, 502, 32, 9.5f, Muted);
        reveal = Btn(this, "Открыть папку", 28, 407, 165, 42, Reveal);
        details = Btn(this, "Подробности", 28, 407, 165, 42, (s, e) =>
            MessageBox.Show(this, diagnostic, "Диагностика", MessageBoxButtons.OK, MessageBoxIcon.Information));
        action = Btn(this, "Сжать", 348, 407, 182, 42, StartOrCancel);
        action.FlatAppearance.BorderSize = 0;
        action.ForeColor = Color.White;
        AcceptButton = action;
        ReadSettings();
        SelectCodec(useHevc);
        Shown += (s, e) => CheckStartup(null);
    }

    static void CheckFramework()
    {
        // Force the JSON dependency to load before the first file is opened.
        new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject("{}");
    }

    internal async void CheckStartup(string folder)
    {
        if (cancel != null || tools != null) return;
        if (recovery != null)
        {
            recovery.Dispose();
            recovery = null;
            foreach (var control in hiddenDuringSetup) control.Visible = true;
        }
        status.Text = "Проверка FFmpeg и FFprobe…";
        cancel = new CancellationTokenSource();
        CancellationToken token = cancel.Token;
        bool frameworkReady = false;
        try
        {
            CheckFramework();
            frameworkReady = true;
            tools = await Task.Run(() => new Tools(folder, token));
            encoder = new EncoderRunner(tools);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!closing) ShowRecovery(ex, folder, frameworkReady);
        }
        finally
        {
            cancel.Dispose();
            cancel = null;
        }
        if (closing) { Close(); return; }
        if (tools == null) return;
        AllowDrop = true;
        SelectCodec(tools.Supports(useHevc) ? useHevc : !useHevc);
        if (!tools.Supports(!useHevc))
            note.Text = "В этой сборке FFmpeg доступен только " + (useHevc ? "HEVC." : "H.264.");
        if (pendingFiles != null && pendingFiles.Length > 0) LoadFiles(pendingFiles);
        pendingFiles = null;
    }

    void ShowRecovery(Exception ex, string folder, bool frameworkReady)
    {
        status.Text = "";
        hiddenDuringSetup = Controls.Cast<Control>().Where(c => c.Visible).ToArray();
        foreach (var control in hiddenDuringSetup) control.Visible = false;
        recovery = Place(this, new Panel { BackColor = Color.White }, 0, 0, 558, 470);
        recovery.BringToFront();
        Caption(recovery, frameworkReady ? "Проверка FFmpeg" : "Проверка Windows",
            28, 18, 502, 40, 18, Ink, true);
        var reason = Place(recovery, new Panel { BackColor = Soft }, 28, 75, 502, 88);
        Caption(reason, frameworkReady ? ex.Message : "Не удалось загрузить компонент .NET Framework для чтения данных.",
            16, 4, 470, 80, 11, Red, true);
        if (frameworkReady)
        {
            Caption(recovery, "Если FFmpeg уже установлен", 28, 176, 500, 28, 11, Ink, true);
            Caption(recovery, "Укажите папку bin с файлами ffmpeg.exe и ffprobe.exe из одной сборки. Выбор действует до закрытия программы.",
                28, 206, 500, 48, 10, Ink);
            Caption(recovery, "Если компонентов нет или они повреждены", 28, 262, 500, 28, 11, Ink, true);
            Caption(recovery, "Скачайте полную сборку для Windows x64 с ffmpeg.org/download.html. Распакуйте архив целиком, включая DLL, и укажите папку bin.",
                28, 290, 500, 65, 10, Ink);
            Caption(recovery, "Для автоматического поиска добавьте bin в PATH и перезапустите приложение.",
                28, 354, 505, 44, 9, Muted);
            var select = Btn(recovery, "Указать папку…", 358, 407, 172, 42, (s, e) => {
                using (var picker = new FolderBrowserDialog { Description = "Выберите доверенную папку с ffmpeg.exe и ffprobe.exe",
                                                            ShowNewFolderButton = false })
                    if (picker.ShowDialog(this) == DialogResult.OK) CheckStartup(picker.SelectedPath);
            });
            select.BackColor = Blue;
            select.ForeColor = Color.White;
        }
        else
            Caption(recovery, "Восстановите .NET Framework 4.8.1 через обновления Windows или установщик Microsoft. Затем запустите Video Compressor ещё раз.",
                28, 183, 500, 100, 11, Ink);
        Btn(recovery, "Повторить", 202, 407, 140, 42, (s, e) => CheckStartup(folder));
        Btn(recovery, "Подробности", 28, 407, 158, 42, (s, e) =>
            MessageBox.Show(this, ex.GetBaseException().Message, "Диагностика", MessageBoxButtons.OK, MessageBoxIcon.Information));
    }

    void PaintDrop(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.ScaleTransform(scale, scale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var pen = new Pen(Blue, 2))
        using (var brush = new SolidBrush(Blue))
        {
            g.DrawRectangle(pen, 18, 31, 32, 28);
            g.FillPolygon(brush, new[] {new Point(30, 38), new Point(30, 52), new Point(41, 45)});
        }
    }

    void ReadSettings()
    {
        try
        {
            var values = File.ReadAllLines(settings);
            long value;
            if (values.Length == 2 && Int64.TryParse(values[0], NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0 &&
                (values[1] == "hevc" || values[1] == "h264"))
            { lastLimit = value; useHevc = values[1] == "hevc"; }
        }
        catch (Exception) { /* Optional per-user preferences. */ }
    }

    void SaveSettings()
    {
        lastLimit = plan.Limit;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settings));
            File.WriteAllLines(settings, new[] { lastLimit.ToString(CultureInfo.InvariantCulture), useHevc ? "hevc" : "h264" });
        }
        catch (Exception) { /* A read-only profile must not block compression. */ }
    }

    void SelectCodec(bool hevcSelected)
    {
        useHevc = hevcSelected;
        foreach (var b in new[] {hevc, avc})
        {
            bool selected = (b == hevc) == useHevc;
            b.BackColor = selected ? Soft : Color.White;
            b.ForeColor = selected ? Blue : Muted;
            b.FlatAppearance.BorderColor = selected ? Blue : Border;
            b.AccessibleDescription = selected ? "Выбран" : "";
        }
        hint.Text = useHevc ? "Поддерживается не всеми плеерами" : "Широкая совместимость";
        RefreshPlan();
    }

    void ResetResult()
    {
        reveal.Visible = details.Visible = false;
        tips.SetToolTip(status, null);
        status.Text = "";
        status.ForeColor = Muted;
        fill.Width = 0;
    }

    void RefreshPlan()
    {
        if (cancel != null) return;
        ResetResult();
        plan = null;
        summary.Text = "Параметры подберутся автоматически";
        note.Text = "Результат сохранится рядом с оригиналом в новом файле.";
        note.ForeColor = Muted;
        if (media != null)
        {
            try
            {
                plan = CompressionPlanner.Create(media, CompressionPlanner.ParseLimit(limit.Text), useHevc);
                bool cpu = plan.NeedsCpu || !tools.Encoders.Contains(plan.Encoder(false));
                if (plan.Audio > 0 && !tools.Encoders.Contains("aac"))
                    throw new InvalidDataException("Для звука нужен кодировщик AAC. Установите полную сборку FFmpeg.");
                if (cpu && !tools.Encoders.Contains(plan.Encoder(true)))
                    throw new InvalidDataException("Для этого кадра нужен " + plan.Encoder(true) + ". Установите полную сборку FFmpeg.");
                summary.Text = plan.Describe(media, cpu);
                note.Text = (media.Skipped ? "Дополнительные дорожки, главы и субтитры не сохранятся. " : "") +
                    (media.Channels > 2 ? "Звук будет сведён в стерео. " : "") +
                    (Math.Min(plan.Width, plan.Height) < 360 ? "Низкое разрешение. " : "") +
                    (cpu ? "Потребуется CPU." : "");
                if (note.Text == "") note.Text = "Видео" + (plan.Audio > 0 ? " + звук AAC" : " без звука") +
                    ". Оригинал останется без изменений.";
            }
            catch (InvalidDataException ex)
            {
                summary.Text = plan == null ? "Проверьте размер" : "Проверьте сборку FFmpeg";
                plan = null;
                note.ForeColor = Red;
                note.Text = ex.Message;
            }
        }
        SetBusy(false);
    }

    void SetBusy(bool active)
    {
        limit.Enabled = !active && media != null;
        choose.Enabled = drop.Enabled = !active && tools != null;
        hevc.Enabled = !active && tools != null && tools.Supports(true);
        avc.Enabled = !active && tools != null && tools.Supports(false);
        if (tools != null)
        {
            tips.SetToolTip(hevc, tools.Supports(true) ? "" : "В этой сборке FFmpeg нет кодировщика HEVC.");
            tips.SetToolTip(avc, tools.Supports(false) ? "" : "В этой сборке FFmpeg нет кодировщика H.264.");
        }
        action.Text = active ? "Отмена" : "Сжать";
        action.Enabled = active || plan != null;
        action.BackColor = active ? Red : plan != null ? Blue : Border;
    }

    void Browse(object sender, EventArgs args)
    {
        if (cancel != null || tools == null) return;
        using (var dialog = new OpenFileDialog { Filter = "Видео|*.mp4;*.mov;*.mkv;*.webm|Все файлы|*.*",
                                               RestoreDirectory = true })
            if (dialog.ShowDialog(this) == DialogResult.OK) LoadFiles(dialog.FileNames);
    }

    void ShowMedia(Media value)
    {
        media = value;
        name.Text = Path.GetFileName(media.Path);
        tips.SetToolTip(name, media.Path);
        var time = TimeSpan.FromSeconds(media.Duration);
        string duration = time.TotalHours < 1 ? String.Format("{0}:{1:00}", time.Minutes, time.Seconds)
            : String.Format("{0}:{1:00}:{2:00}", (long)time.TotalHours, time.Minutes, time.Seconds);
        metadata.Text = String.Format("{0:0.##} МБ · {1} · {2:0}×{3:0} · {4:0.##} fps",
            media.Size / 1e6, duration, media.DisplayWidth, media.DisplayHeight, media.Fps);
        tips.SetToolTip(metadata, metadata.Text);
        limit.Text = ((lastLimit > 0 && lastLimit < media.Size ? lastLimit : media.Size / 2) /
                      1000000m).ToString("0.######", CultureInfo.GetCultureInfo("ru-RU"));
        RefreshPlan();
        limit.SelectAll();
        limit.Focus();
    }

    internal async void LoadFiles(string[] paths)
    {
        if (tools == null || cancel != null || paths == null) return;
        if (paths.Length != 1) { MessageBox.Show(this, "Выберите один файл."); return; }
        media = null;
        tips.SetToolTip(name, null);
        tips.SetToolTip(metadata, null);
        name.Text = "Перетащите видео сюда";
        metadata.Text = "MP4, MOV, MKV или WebM";
        limit.Clear();
        RefreshPlan();
        cancel = new CancellationTokenSource();
        SetBusy(true);
        status.Text = "Анализ видео…";
        Media next = null;
        try { next = await Task.Run(() => MediaProbe.Read(tools, paths[0], cancel.Token)); }
        catch (OperationCanceledException) { status.Text = "Анализ отменён."; }
        catch (Exception ex) { Fail(ex); }
        finally
        {
            bool accepted = !cancel.IsCancellationRequested && !closing;
            Finish();
            if (accepted && next != null) ShowMedia(next);
        }
    }

    void Stop()
    {
        action.Enabled = false;
        status.Text = "Отмена…";
        if (job != null) job.Cancel(cancel);
        else cancel.Cancel();
    }

    void Finish()
    {
        cancel.Dispose();
        cancel = null;
        job = null;
        SetBusy(false);
        if (closing) Close();
    }

    string Destination()
    {
        string dir = Path.GetDirectoryName(media.Path);
        while (true)
        {
            try
            {
                if (CompressionJob.FreeSpace(dir) < 2m * plan.Limit &&
                    MessageBox.Show(this, "На диске мало свободного места. Продолжить?", Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return null;
                return dir;
            }
            catch (Exception ex)
            {
                using (var picker = new FolderBrowserDialog { Description = "Выберите папку для результата. " + ex.Message })
                {
                    if (picker.ShowDialog(this) != DialogResult.OK) return null;
                    dir = picker.SelectedPath;
                }
            }
        }
    }

    async void StartOrCancel(object sender, EventArgs args)
    {
        if (cancel != null) { Stop(); return; }
        if (plan == null) return;
        Plan selected = plan;
        string folder = Destination();
        if (folder == null || plan != selected || cancel != null || IsDisposed) return;
        ResetResult();
        SaveSettings();
        job = new CompressionJob(tools, encoder);
        cancel = new CancellationTokenSource();
        CancellationToken token = cancel.Token;
        SetBusy(true);
        bool cpu = false;
        try
        {
            status.Text = "Проверка NVIDIA NVENC…";
            try { await Task.Run(() => encoder.CheckGpu(plan, token)); }
            catch (InvalidDataException ex)
            {
                token.ThrowIfCancellationRequested();
                if (!tools.Encoders.Contains(plan.Encoder(true)))
                    throw new InvalidDataException("NVENC недоступен. Обновите драйвер NVIDIA или установите FFmpeg с " +
                        plan.Encoder(true) + ".", ex.GetBaseException());
                string reason = ex.InnerException == null ? "" : "\r\n" + ex.InnerException.Message;
                if (reason.Length > 500) reason = reason.Substring(0, 500) + "…";
                if (MessageBox.Show(this, ex.Message + reason + "\r\n\r\nИспользовать " + plan.Encoder(true) +
                    " на процессоре? Это может занять больше времени.", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                { Fail(ex); return; }
                cpu = true;
            }
            token.ThrowIfCancellationRequested();
            var current = job;
            var progress = new Progress<JobProgress>(p => {
                if (current != job || token.IsCancellationRequested) return;
                summary.Text = p.Plan.Describe(media, cpu);
                fill.Width = bar.Width * p.Percent / 100;
                status.Text = String.Format("{0}%   ·   {1}{2}", p.Percent,
                    p.Attempt == 2 ? "Попытка 2/2   ·   " : "", p.Status);
            });
            output = await Task.Run(() => current.Run(media, plan, folder, cpu, token, progress));
            fill.Width = bar.Width;
            status.ForeColor = Color.FromArgb(0, 114, 81);
            status.Text = String.Format("100%   ·   Готово   ·   {0:0.######} МБ   ·   {1}",
                new FileInfo(output).Length / 1000000m, Path.GetFileName(output));
            tips.SetToolTip(status, output);
            reveal.Visible = true;
        }
        catch (OperationCanceledException) { fill.Width = 0; status.Text = "Сжатие отменено."; }
        catch (Exception ex) { Fail(ex); }
        finally { Finish(); }
    }

    void Fail(Exception ex)
    {
        status.Text = ex.Message;
        status.ForeColor = Red;
        diagnostic = ex.Message + (ex.InnerException == null ? "" : "\r\n\r\n" + ex.InnerException.Message);
        tips.SetToolTip(status, ex.Message);
        details.Visible = true;
    }

    void Reveal(object sender, EventArgs args)
    {
        try { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                            "/select," + Tools.Quote(output)); }
        catch (Exception ex) { reveal.Visible = false; Fail(ex); }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tips.Dispose();
        base.Dispose(disposing);
    }
}
