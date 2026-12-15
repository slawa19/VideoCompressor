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
[assembly: System.Reflection.AssemblyVersion("0.1.3.0")]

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
    readonly Label heading, sizeLabel, codecLabel, unit, unitHint;
    readonly Panel languages;
    readonly Button english, russian;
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
    string setupFolder;
    long outputBytes;
    Plan outputPlan;
    bool outputCpu;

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
        ReadSettings();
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

        heading = Caption(this, Lang.Heading, 26, 17, 350, 40, 18, Ink, true);
        languages = Place(this, new Panel(), 440, 22, 90, 31);
        english = Btn(languages, "EN", 0, 0, 45, 31, (s, e) => SetLanguage("en"));
        russian = Btn(languages, "RU", 45, 0, 45, 31, (s, e) => SetLanguage("ru"));
        tips.SetToolTip(english, english.AccessibleName = "English");
        tips.SetToolTip(russian, russian.AccessibleName = "Русский");
        MarkLanguage();
        drop = Place(this, new Panel { BackColor = Soft }, 28, 72, 502, 92);
        drop.Paint += PaintDrop;
        name = Caption(drop, Lang.Drop, 64, 17, 291, 30, 11, Ink, true);
        metadata = Caption(drop, Lang.Formats, 64, 46, 306, 28, 9, Muted);
        choose = Btn(drop, Lang.Browse, 361, 26, 126, 40, Browse);
        foreach (Control c in new Control[] {drop, name, metadata})
        {
            c.Cursor = Cursors.Hand;
            c.Click += Browse;
        }

        sizeLabel = Caption(this, Lang.MaxSize, 28, 181, 211, 27, 10, Ink, true);
        codecLabel = Caption(this, Lang.Codec, 256, 181, 270, 27, 10, Ink, true);
        var box = Place(this, new Panel { BackColor = Color.White }, 28, 214, 206, 44);
        box.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, box.ClientRectangle,
                                                      limit.Focused ? Blue : Border, ButtonBorderStyle.Solid);
        limit = Place(box, new TextBox { BorderStyle = BorderStyle.None, ForeColor = Ink, MaxLength = 21,
            BackColor = Color.White, AccessibleName = Lang.LimitLabel }, 12, 8, 142, 30, 13, true);
        limit.GotFocus += (s, e) => box.Invalidate();
        limit.LostFocus += (s, e) => box.Invalidate();
        limit.TextChanged += (s, e) => RefreshPlan();
        unit = Caption(box, Lang.MB, 161, 7, 40, 30, 10, Muted);
        tips.SetToolTip(limit, Lang.Bytes);
        hevc = Btn(this, "HEVC", 256, 214, 137, 44, (s, e) => SelectCodec(true));
        avc = Btn(this, "H.264", 393, 214, 137, 44, (s, e) => SelectCodec(false));
        hint = Caption(this, "", 256, 260, 286, 23, 8.5f, Muted);
        unitHint = Caption(this, Lang.Bytes, 28, 260, 215, 23, 8.5f, Muted);

        summary = Caption(this, "", 28, 292, 502, 26, 10, Ink, true);
        note = Caption(this, "", 28, 319, 502, 37, 9, Muted);
        note.TextAlign = ContentAlignment.TopLeft;
        bar = Place(this, new Panel { BackColor = Color.FromArgb(229, 234, 244) }, 28, 362, 502, 5);
        fill = Place(bar, new Panel { BackColor = Blue }, 0, 0, 0, 5);
        status = Caption(this, "", 28, 370, 502, 32, 9.5f, Muted);
        reveal = Btn(this, Lang.ShowFolder, 28, 407, 165, 42, Reveal);
        details = Btn(this, Lang.Details, 28, 407, 165, 42, (s, e) =>
            MessageBox.Show(this, diagnostic, Lang.Diagnostics, MessageBoxButtons.OK, MessageBoxIcon.Information));
        action = Btn(this, Lang.Compress, 348, 407, 182, 42, StartOrCancel);
        action.FlatAppearance.BorderSize = 0;
        action.ForeColor = Color.White;
        AcceptButton = action;
        SelectCodec(useHevc);
        Shown += (s, e) => CheckStartup(null);
    }

    void MarkLanguage()
    {
        foreach (Button button in new[] { english, russian })
        {
            bool selected = button == (Lang.Code == "ru" ? russian : english);
            button.ForeColor = selected ? Blue : Muted;
            button.BackColor = selected ? Soft : Color.White;
            button.FlatAppearance.BorderColor = selected ? Blue : Border;
            button.AccessibleDescription = selected ? Lang.Selected : "";
        }
    }

    void SetLanguage(string code)
    {
        if (cancel != null || Lang.Code == code) return;
        bool completed = reveal.Visible;
        Lang.Code = code;
        SaveSettings();
        MarkLanguage();
        heading.Text = Lang.Heading;
        sizeLabel.Text = Lang.MaxSize;
        codecLabel.Text = Lang.Codec;
        unit.Text = Lang.MB;
        unitHint.Text = Lang.Bytes;
        limit.AccessibleName = Lang.LimitLabel;
        tips.SetToolTip(limit, Lang.Bytes);
        choose.Text = Lang.Browse;
        reveal.Text = Lang.ShowFolder;
        details.Text = Lang.Details;
        if (media == null)
        {
            name.Text = Lang.Drop;
            metadata.Text = Lang.Formats;
        }
        else
        {
            UpdateMetadata();
            limit.Text = code == "ru" ? limit.Text.Replace('.', ',') : limit.Text.Replace(',', '.');
        }
        SelectCodec(useHevc);
        if (completed) ShowResult();
        if (recovery != null) CheckStartup(setupFolder);
    }

    static void CheckFramework()
    {
        // Force the JSON dependency to load before the first file is opened.
        new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject("{}");
    }

    internal async void CheckStartup(string folder)
    {
        if (cancel != null || tools != null) return;
        setupFolder = folder;
        languages.Enabled = false;
        if (recovery != null)
        {
            Controls.Add(languages);
            recovery.Dispose();
            recovery = null;
            foreach (var control in hiddenDuringSetup) control.Visible = true;
        }
        status.Text = Lang.CheckingTools;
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
            languages.Enabled = true;
        }
        if (closing) { Close(); return; }
        if (tools == null) return;
        AllowDrop = true;
        SelectCodec(tools.Supports(useHevc) ? useHevc : !useHevc);
        if (pendingFiles != null && pendingFiles.Length > 0) LoadFiles(pendingFiles);
        pendingFiles = null;
    }

    void ShowRecovery(Exception ex, string folder, bool frameworkReady)
    {
        status.Text = "";
        hiddenDuringSetup = Controls.Cast<Control>().Where(c => c.Visible && c != languages).ToArray();
        foreach (var control in hiddenDuringSetup) control.Visible = false;
        recovery = Place(this, new Panel { BackColor = Color.White }, 0, 0, 558, 470);
        recovery.BringToFront();
        recovery.Controls.Add(languages);
        Caption(recovery, frameworkReady ? Lang.Setup : Lang.WindowsSetup,
            28, 18, 395, 40, 18, Ink, true);
        var reason = Place(recovery, new Panel { BackColor = Soft }, 28, 75, 502, 88);
        Caption(reason, frameworkReady ? ex.Message : Lang.MissingFramework,
            16, 4, 470, 80, 11, Red, true);
        if (frameworkReady)
        {
            Caption(recovery, Lang.AlreadyInstalled, 28, 176, 500, 28, 11, Ink, true);
            Caption(recovery, Lang.SelectBin,
                28, 206, 500, 48, 10, Ink);
            Caption(recovery, Lang.RepairTools, 28, 262, 500, 28, 11, Ink, true);
            Caption(recovery, Lang.DownloadTools,
                28, 290, 500, 65, 10, Ink);
            Caption(recovery, Lang.PathTip,
                28, 354, 505, 44, 9, Muted);
            var select = Btn(recovery, Lang.SelectFolder, 358, 407, 172, 42, (s, e) => {
                using (var picker = new FolderBrowserDialog { Description = Lang.TrustedFolder,
                                                            ShowNewFolderButton = false })
                    if (picker.ShowDialog(this) == DialogResult.OK) CheckStartup(picker.SelectedPath);
            });
            select.BackColor = Blue;
            select.ForeColor = Color.White;
        }
        else
            Caption(recovery, Lang.RepairFramework,
                28, 183, 500, 100, 11, Ink);
        Btn(recovery, Lang.Retry, 202, 407, 140, 42, (s, e) => CheckStartup(folder));
        Btn(recovery, Lang.Details, 28, 407, 158, 42, (s, e) =>
            MessageBox.Show(this, ex.GetBaseException().Message, Lang.Diagnostics, MessageBoxButtons.OK, MessageBoxIcon.Information));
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
        Lang.Code = Lang.DefaultFor(CultureInfo.CurrentUICulture);
        try
        {
            var values = File.ReadAllLines(settings);
            long value;
            if (values.Length == 3 && (values[2] == "en" || values[2] == "ru")) Lang.Code = values[2];
            if ((values.Length == 2 || values.Length == 3) && Int64.TryParse(values[0], NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 0 &&
                (values[1] == "hevc" || values[1] == "h264"))
            { lastLimit = value; useHevc = values[1] == "hevc"; }
        }
        catch (Exception) { /* Optional per-user preferences. */ }
    }

    void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settings));
            File.WriteAllLines(settings, new[] { lastLimit.ToString(CultureInfo.InvariantCulture), useHevc ? "hevc" : "h264", Lang.Code });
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
            b.AccessibleDescription = selected ? Lang.Selected : "";
        }
        hint.Text = useHevc ? Lang.HevcHint : Lang.AvcHint;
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
        summary.Text = Lang.Automatic;
        note.Text = Lang.SaveNext;
        if (tools != null && !tools.Supports(!useHevc))
            note.Text = Lang.OnlyCodec + (useHevc ? "HEVC." : "H.264.");
        note.ForeColor = Muted;
        if (media != null)
        {
            try
            {
                plan = CompressionPlanner.Create(media, CompressionPlanner.ParseLimit(limit.Text), useHevc);
                bool cpu = plan.NeedsCpu || !tools.Encoders.Contains(plan.Encoder(false));
                if (plan.Audio > 0 && !tools.Encoders.Contains("aac"))
                    throw new InvalidDataException(Lang.AacRequired);
                if (cpu && !tools.Encoders.Contains(plan.Encoder(true)))
                    throw new InvalidDataException(Lang.FrameNeeds + plan.Encoder(true) + Lang.InstallFull);
                summary.Text = plan.Describe(media, cpu);
                note.Text = (media.Skipped ? Lang.ExtraTracks : "") +
                    (media.Channels > 2 ? Lang.Downmix : "") +
                    (Math.Min(plan.Width, plan.Height) < 360 ? Lang.LowResolution : "") +
                    (cpu ? Lang.CpuNeeded : "");
                if (note.Text == "") note.Text = Lang.Video + (plan.Audio > 0 ? Lang.WithAudio : Lang.WithoutAudio) +
                    Lang.OriginalSafe;
            }
            catch (InvalidDataException ex)
            {
                summary.Text = plan == null ? Lang.CheckSize : Lang.CheckBuild;
                plan = null;
                note.ForeColor = Red;
                note.Text = ex.Message;
            }
        }
        SetBusy(false);
    }

    void SetBusy(bool active)
    {
        languages.Enabled = !active;
        limit.Enabled = !active && media != null;
        choose.Enabled = drop.Enabled = !active && tools != null;
        hevc.Enabled = !active && tools != null && tools.Supports(true);
        avc.Enabled = !active && tools != null && tools.Supports(false);
        if (tools != null)
        {
            tips.SetToolTip(hevc, tools.Supports(true) ? "" : Lang.NoHevc);
            tips.SetToolTip(avc, tools.Supports(false) ? "" : Lang.NoAvc);
        }
        action.Text = active ? Lang.Cancel : Lang.Compress;
        action.Enabled = active || plan != null;
        action.BackColor = active ? Red : plan != null ? Blue : Border;
    }

    void Browse(object sender, EventArgs args)
    {
        if (cancel != null || tools == null) return;
        using (var dialog = new OpenFileDialog { Filter = Lang.Filter,
                                               RestoreDirectory = true })
            if (dialog.ShowDialog(this) == DialogResult.OK) LoadFiles(dialog.FileNames);
    }

    void ShowMedia(Media value)
    {
        media = value;
        name.Text = Path.GetFileName(media.Path);
        tips.SetToolTip(name, media.Path);
        UpdateMetadata();
        limit.Text = ((lastLimit > 0 && lastLimit < media.Size ? lastLimit : media.Size / 2) /
                      1000000m).ToString("0.######", Lang.Culture);
        RefreshPlan();
        limit.SelectAll();
        limit.Focus();
    }

    void UpdateMetadata()
    {
        var time = TimeSpan.FromSeconds(media.Duration);
        string duration = time.TotalHours < 1 ? String.Format("{0}:{1:00}", time.Minutes, time.Seconds)
            : String.Format("{0}:{1:00}:{2:00}", (long)time.TotalHours, time.Minutes, time.Seconds);
        metadata.Text = String.Format(Lang.Culture, Lang.Metadata,
            media.Size / 1e6, duration, media.DisplayWidth, media.DisplayHeight, media.Fps);
        tips.SetToolTip(metadata, metadata.Text);
    }

    internal async void LoadFiles(string[] paths)
    {
        if (tools == null || cancel != null || paths == null) return;
        if (paths.Length != 1) { MessageBox.Show(this, Lang.OneFile); return; }
        media = null;
        tips.SetToolTip(name, null);
        tips.SetToolTip(metadata, null);
        name.Text = Lang.Drop;
        metadata.Text = Lang.Formats;
        limit.Clear();
        RefreshPlan();
        cancel = new CancellationTokenSource();
        SetBusy(true);
        status.Text = Lang.Analyzing;
        Media next = null;
        try { next = await Task.Run(() => MediaProbe.Read(tools, paths[0], cancel.Token)); }
        catch (OperationCanceledException) { status.Text = Lang.AnalysisCanceled; }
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
        status.Text = Lang.Canceling;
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
                    MessageBox.Show(this, Lang.LowSpace, Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return null;
                return dir;
            }
            catch (Exception ex)
            {
                using (var picker = new FolderBrowserDialog { Description = Lang.OutputFolder + ex.Message })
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
        lastLimit = plan.Limit;
        SaveSettings();
        job = new CompressionJob(tools, encoder);
        cancel = new CancellationTokenSource();
        CancellationToken token = cancel.Token;
        SetBusy(true);
        bool cpu = false;
        try
        {
            status.Text = Lang.CheckingNvenc;
            try { await Task.Run(() => encoder.CheckGpu(plan, token)); }
            catch (InvalidDataException ex)
            {
                token.ThrowIfCancellationRequested();
                if (!tools.Encoders.Contains(plan.Encoder(true)))
                    throw new InvalidDataException(Lang.NoNvenc +
                        plan.Encoder(true) + ".", ex.GetBaseException());
                string reason = ex.InnerException == null ? "" : "\r\n" + ex.InnerException.Message;
                if (reason.Length > 500) reason = reason.Substring(0, 500) + "…";
                if (MessageBox.Show(this, ex.Message + reason + Lang.UseCpu + plan.Encoder(true) +
                    Lang.CpuSlower, Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                { Fail(ex); return; }
                cpu = true;
            }
            token.ThrowIfCancellationRequested();
            var current = job;
            outputPlan = selected;
            outputCpu = cpu;
            var progress = new Progress<JobProgress>(p => {
                if (current != job || token.IsCancellationRequested) return;
                outputPlan = p.Plan;
                summary.Text = outputPlan.Describe(media, cpu);
                fill.Width = bar.Width * p.Percent / 100;
                status.Text = String.Format("{0}%   ·   {1}{2}", p.Percent,
                    p.Attempt == 2 ? Lang.SecondAttempt : "", p.Status);
            });
            output = await Task.Run(() => current.Run(media, plan, folder, cpu, token, progress));
            outputBytes = new FileInfo(output).Length;
            ShowResult();
        }
        catch (OperationCanceledException) { fill.Width = 0; status.Text = Lang.Canceled; }
        catch (Exception ex) { Fail(ex); }
        finally { Finish(); }
    }

    void ShowResult()
    {
        summary.Text = outputPlan.Describe(media, outputCpu);
        fill.Width = bar.Width;
        status.ForeColor = Color.FromArgb(0, 114, 81);
        status.Text = String.Format(Lang.Culture, Lang.Done, outputBytes / 1000000m, Path.GetFileName(output));
        tips.SetToolTip(status, output);
        reveal.Visible = true;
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
