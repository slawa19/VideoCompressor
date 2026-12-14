using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

sealed class Plan
{
    public readonly long Limit;
    public readonly int Audio, Video, Width, Height;
    public readonly bool Hevc, ReduceFps;
    public bool NeedsCpu { get { return Math.Min(Width, Height) < 160; } }
    public string Encoder(bool cpu)
    {
        return cpu ? (Hevc ? "libx265" : "libx264") : (Hevc ? "hevc_nvenc" : "h264_nvenc");
    }

    public Plan(long limit, bool hevc, int audio, int video, int w, int h, bool reduce)
    {
        Limit = limit; Hevc = hevc; Audio = audio; Video = video;
        Width = w; Height = h; ReduceFps = reduce;
    }

    public string Describe(Media m, bool cpu)
    {
        return String.Format("{0}×{1}   ·   {2} fps   ·   {3}{4} кбит/с   ·   {5}",
            Width, Height, m.Fps.ToString("0.##") + (ReduceFps ? " → 30" : ""), Video / 1000,
            Audio == 0 ? "" : " + " + Audio / 1000, Encoder(cpu));
    }
}

static class CompressionPlanner
{
    const string TooSmall = "Для этого ролика лимит слишком мал. Увеличьте размер в МБ.";

    public static long ParseLimit(string value)
    {
        decimal mb;
        value = value.Trim().Replace(',', '.');
        if (!Regex.IsMatch(value, @"^[0-9]+(\.[0-9]{1,6})?$") ||
            !Decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out mb)
            || mb <= 0 || mb > Int64.MaxValue / 1000000m)
            throw new InvalidDataException("Введите положительный размер в МБ, например 12,5.");
        return (long)(mb * 1000000m);
    }

    public static Plan Create(Media m, long limit, bool hevc)
    {
        if (m.Size <= limit)
            throw new InvalidDataException("Файл уже помещается. Сжатие и смена формата не нужны.");
        decimal margin = m.Duration < 30 ? 0.10m : 0.03m;
        double reserve = Math.Max((double)Math.Ceiling(margin * limit),
                                  4096 + Math.Ceiling(1500 * m.Duration));
        if (limit <= reserve) throw new InvalidDataException(TooSmall);
        double total = Math.Floor(8 * (limit - reserve) / m.Duration);
        int audio = 0;
        if (m.AudioIndex >= 0)
        {
            foreach (int rate in m.Channels == 1 ? new[] {64000, 48000, 32000} : new[] {96000, 64000, 48000})
            {
                audio = rate;
                if (rate <= total / 4 && total - rate >= 80000 &&
                    (m.AudioRate <= 0 || rate <= m.AudioRate)) break;
            }
        }
        // Keep the VBV buffer within signed 32-bit FFmpeg limits.
        return Fit(m, limit, hevc, audio, Math.Min(total - audio, 1000000000));
    }

    public static Plan Retry(Media m, Plan p, long size)
    {
        double sound = Math.Ceiling(p.Audio * m.Duration / 8);
        if (size <= p.Limit || sound >= p.Limit) throw new InvalidDataException(TooSmall);
        return Fit(m, p.Limit, p.Hevc, p.Audio, 0.90 * p.Video * (p.Limit - sound) / (size - sound));
    }

    static Plan Fit(Media m, long limit, bool hevc, int audio, double rate)
    {
        if (rate < 80000) throw new InvalidDataException(TooSmall);
        int video = (int)(rate / 1000) * 1000;
        double w = m.DisplayWidth, h = m.DisplayHeight;
        double max = Math.Min(1, Math.Min(Math.Sqrt((double)m.Width * m.Height / (w * h)),
                                         4096 / Math.Max(w, h)));
        double pixels = video / (hevc ? 0.045 : 0.065);
        double edge = Math.Min(w, h);
        if (edge >= 240 && Even(edge * max) < 240)
            throw new InvalidDataException("Слишком вытянутый кадр для допустимых размеров видео.");
        double scale = edge < 240 ? max : Math.Min(max, Math.Sqrt(pixels / (m.Fps * w * h)));
        bool reduce = false;
        if (edge >= 240 && edge * scale < 480 && m.Fps > 30)
        {
            double alt = Math.Min(max, Math.Sqrt(pixels / (30 * w * h)));
            if (Even(edge * alt) > Even(edge * scale)) { scale = alt; reduce = true; }
        }
        if (edge >= 240 && Even(edge * scale) < 240) throw new InvalidDataException(TooSmall);
        if (Even(edge * scale) == 0) throw new InvalidDataException("Неподдерживаемые пропорции кадра.");
        return new Plan(limit, hevc, audio, video, Even(w * scale), Even(h * scale), reduce);
    }

    static int Even(double side) { return 2 * (int)(side / 2); }
}
