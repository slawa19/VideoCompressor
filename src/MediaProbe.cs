using System;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

sealed class Media
{
    public string Path, Format, Codec, AudioCodec, PixelFormat;
    public int VideoIndex, AudioIndex = -1, Width, Height, Channels, SampleRate, Rotation;
    public long Size, AudioRate, Frames;
    public double Fps, Sar = 1, Duration, VideoDuration, AudioDuration;
    public bool Skipped;
    public double DisplayWidth { get { return Rotation % 180 == 0 ? Width * Sar : Height; } }
    public double DisplayHeight { get { return Rotation % 180 == 0 ? Height : Width * Sar; } }
}

static class MediaProbe
{
    // Strings cover both JSON numbers and FFprobe's "N/A".
    public sealed class Report
    {
        public Track[] streams { get; set; }
        public Track format { get; set; }
        public object[] chapters { get; set; }
    }

    public sealed class Flags
    {
        public int attached_pic { get; set; }
        public int @default { get; set; }
        public string rotation { get; set; }
        public string rotate { get; set; }
        public string DURATION { get; set; }
        public string side_data_type { get; set; }
        public string displaymatrix { get; set; }
    }

    public sealed class Track
    {
        public int index { get; set; }
        public string codec_type { get; set; }
        public string codec_name { get; set; }
        public string format_name { get; set; }
        public int width { get; set; }
        public int height { get; set; }
        public string pix_fmt { get; set; }
        public string color_transfer { get; set; }
        public string field_order { get; set; }
        public string duration { get; set; }
        public string start_time { get; set; }
        public string avg_frame_rate { get; set; }
        public string nb_frames { get; set; }
        public string sample_aspect_ratio { get; set; }
        public string bit_rate { get; set; }
        public string sample_rate { get; set; }
        public int channels { get; set; }
        public Flags disposition { get; set; }
        public Flags tags { get; set; }
        public Flags[] side_data_list { get; set; }
    }

    public static Media Read(Tools tools, string path, CancellationToken token)
    {
        if (!Tools.IsLocal(path)) throw new InvalidDataException("Выберите файл на локальном диске.");
        var file = new FileInfo(path);
        if (!file.Exists || file.Length == 0) throw new InvalidDataException("Файл недоступен или пуст.");
        var args = new[] { "-v","error","-show_entries",
            "format=duration,format_name:chapter=id:stream=index,codec_type,codec_name,width,height,pix_fmt," +
            "color_transfer,field_order,duration,start_time,avg_frame_rate,nb_frames,sample_aspect_ratio," +
            "bit_rate,sample_rate,channels:stream_tags=rotate,DURATION:stream_disposition=attached_pic,default:stream_side_data=rotation,side_data_type,displaymatrix",
            "-of","json" }.Concat(Tools.LocalOnly).Concat(new[] {file.FullName});
        var json = new StringBuilder();
        Tools.Run(tools.Ffprobe, args, token, line => {
            if (json.Length + line.Length > 2097152) throw new InvalidDataException("Слишком много метаданных.");
            json.AppendLine(line);
        }, "Не удалось прочитать видео. Проверьте формат и целостность файла.");
        Media media = Parse(json.ToString());
        media.Path = file.FullName;
        media.Size = file.Length;
        return media;
    }

    static double Number(string text, double missing = 0)
    {
        double n;
        return Double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out n)
            && !Double.IsInfinity(n) && !Double.IsNaN(n) ? n : missing;
    }

    static double Ratio(string text)
    {
        var pair = (text ?? "").Split('/', ':');
        return pair.Length == 2 && Number(pair[1]) > 0 ? Number(pair[0]) / Number(pair[1]) : 0;
    }

    static double TrackDuration(Track stream)
    {
        double seconds = Number(stream.duration);
        if (seconds > 0) return seconds;
        // Matroska written by FFmpeg stores the end timestamp, including a possible track offset.
        if (stream.tags == null || String.IsNullOrEmpty(stream.tags.DURATION)) return 0;
        var parts = stream.tags.DURATION.Split(':');
        if (parts.Length != 3) return 0;
        double h = Number(parts[0], -1), m = Number(parts[1], -1), s = Number(parts[2], -1);
        if (h < 0 || h > 1000000 || m < 0 || m >= 60 || s < 0 || s >= 60) return 0;
        return Math.Max(0, h * 3600 + m * 60 + s - Number(stream.start_time));
    }

    static int Rotation(Track v)
    {
        var matrix = v.side_data_list.FirstOrDefault(s => s.side_data_type == "Display Matrix");
        string value = matrix != null ? matrix.rotation : v.tags == null ? null : v.tags.rotate;
        double deg = matrix == null && String.IsNullOrWhiteSpace(value) ? 0 : Number(value, -1);
        if (deg % 90 != 0 || Math.Abs(deg) > 360)
            throw new InvalidDataException("Нестандартный поворот кадра не поддерживается.");
        if (matrix != null && matrix.displaymatrix != null)
        {
            var parts = matrix.displaymatrix.Split(new[] {'\n'}, StringSplitOptions.RemoveEmptyEntries)
                .Select(row => row.Substring(row.IndexOf(':') + 1).Split(new[] {' '}, StringSplitOptions.RemoveEmptyEntries))
                .ToArray();
            if (parts.Length < 2 || parts[0].Length < 2 || parts[1].Length < 2 ||
                Number(parts[0][0]) * Number(parts[1][1]) - Number(parts[0][1]) * Number(parts[1][0]) != 4294967296d)
                throw new InvalidDataException("Зеркальное отражение или деформация кадра не поддерживается.");
        }
        return (int)deg;
    }

    public static Media Parse(string json)
    {
        var data = new JavaScriptSerializer().Deserialize<Report>(json);
        var tracks = data.streams ?? new Track[0];
        var v = tracks.FirstOrDefault(t => t.codec_type == "video" &&
            (t.disposition == null || t.disposition.attached_pic == 0));
        if (v == null || v.width <= 0 || v.height <= 0 || data.format == null)
            throw new InvalidDataException("Не найден видеопоток с известными размерами.");
        var a = tracks.Where(t => t.codec_type == "audio")
            .OrderByDescending(t => t.disposition != null && t.disposition.@default == 1).FirstOrDefault();

        v.side_data_list = v.side_data_list ?? new Flags[0];
        if (v.color_transfer == "smpte2084" || v.color_transfer == "arib-std-b67" ||
            v.side_data_list.Any(s => (s.side_data_type ?? "").IndexOf("DOVI", StringComparison.OrdinalIgnoreCase) >= 0))
            throw new InvalidDataException("HDR и Dolby Vision пока не поддерживаются. Выберите SDR-видео.");
        if (!new[] {"yuv420p","yuv422p","yuv444p","yuvj420p","yuvj422p","yuvj444p","nv12",
                    "rgb24","bgr24","bgra","rgba","bgr0","rgb0","gbrp","gray","yuva420p"}.Contains(v.pix_fmt))
            throw new InvalidDataException("Поддерживается 8-битное SDR-видео. Формат кадра: " + v.pix_fmt);
        if (!String.IsNullOrEmpty(v.field_order) && v.field_order != "unknown" && v.field_order != "progressive")
            throw new InvalidDataException("Чересстрочное видео пока не поддерживается.");

        var m = new Media {
            VideoIndex = v.index, Codec = v.codec_name, PixelFormat = v.pix_fmt,
            Width = v.width, Height = v.height, Rotation = Rotation(v),
            Sar = Ratio(v.sample_aspect_ratio), Fps = Ratio(v.avg_frame_rate),
            VideoDuration = TrackDuration(v), Frames = (long)Number(v.nb_frames), Format = data.format.format_name,
            Skipped = tracks.Length > (a == null ? 1 : 2) || (data.chapters != null && data.chapters.Length > 0)
        };
        if (m.Sar <= 0) m.Sar = 1;
        if (a != null)
        {
            m.AudioIndex = a.index; m.AudioRate = (long)Number(a.bit_rate);
            m.Channels = a.channels; m.AudioCodec = a.codec_name;
            m.SampleRate = (int)Number(a.sample_rate); m.AudioDuration = TrackDuration(a);
        }

        double startV = Number(v.start_time), startA = a == null ? startV : Number(a.start_time, startV);
        double span = Math.Max(startV + m.VideoDuration, startA + m.AudioDuration) - Math.Min(startV, startA);
        bool known = m.VideoDuration > 0 && (a == null || m.AudioDuration > 0);
        m.Duration = known ? span : Number(data.format.duration);
        if (m.Duration <= 0 || m.Duration > TimeSpan.MaxValue.TotalSeconds || m.Duration + 0.5 < span)
            throw new InvalidDataException("Не удалось надёжно определить длительность видео.");
        if (m.Fps <= 0) m.Fps = m.Frames / (m.VideoDuration > 0 ? m.VideoDuration : m.Duration);
        if (m.Fps <= 0 || Double.IsInfinity(m.Fps))
            throw new InvalidDataException("Не удалось определить частоту кадров.");
        return m;
    }

    static bool Matches(double expected, double actual)
    {
        return expected <= 0 || (actual > 0 &&
            Math.Abs(expected - actual) <= Math.Min(2, Math.Max(0.5, 0.01 * expected)));
    }

    public static void Verify(Media source, Plan plan, Media output)
    {
        if (output.Size <= 0 || output.Format == null || !output.Format.Split(',').Contains("mp4") ||
            output.Codec != (plan.Hevc ? "hevc" : "h264") || output.Width != plan.Width ||
            output.Height != plan.Height || output.Sar != 1 || output.Rotation % 360 != 0 ||
            output.Skipped || (output.PixelFormat != "yuv420p" && output.PixelFormat != "yuvj420p") ||
            (plan.Audio == 0 ? output.AudioIndex >= 0 : output.AudioCodec != "aac" ||
                output.Channels != (source.Channels == 1 ? 1 : 2)) ||
            !Matches(source.Duration, output.Duration) || !Matches(source.VideoDuration, output.VideoDuration) ||
            !Matches(source.AudioDuration, output.AudioDuration))
        {
            string diagnostic = String.Format(CultureInfo.InvariantCulture,
                "Ожидалось: MP4, {0} {1}×{2}, SAR 1:1, без поворота, 4:2:0, {3}.\r\n" +
                "Получено: {4} байт, {5}, {6} {7}×{8}, SAR {9}, поворот {10}°, {11}, звук {12}, каналов {13}, лишние дорожки или главы: {14}.\r\n" +
                "Длительность в секундах (исходник → результат)\r\n" +
                "Файл: {15:0.###} → {16:0.###}\r\nВидео: {17:0.###} → {18:0.###}\r\nЗвук: {19:0.###} → {20:0.###}",
                plan.Hevc ? "HEVC" : "H.264", plan.Width, plan.Height,
                plan.Audio == 0 ? "без звука" : source.Channels == 1 ? "AAC моно" : "AAC стерео",
                output.Size, output.Format, output.Codec, output.Width, output.Height, output.Sar, output.Rotation,
                output.PixelFormat, output.AudioCodec ?? "нет", output.Channels, output.Skipped ? "да" : "нет",
                source.Duration, output.Duration, source.VideoDuration, output.VideoDuration,
                source.AudioDuration, output.AudioDuration);
            throw new InvalidDataException("Результат не прошёл проверку. Файл не сохранён.", new Exception(diagnostic));
        }
    }
}
