using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;

sealed class JobProgress
{
    public int Attempt, Percent;
    public string Status;
    public Plan Plan;
}

sealed class EncoderRunner
{
    readonly Tools tools;
    readonly HashSet<string> ready = new HashSet<string>();
    public EncoderRunner(Tools tools) { this.tools = tools; }

    static void VideoOptions(List<string> args, bool cpu, string encoder, int rate)
    {
        args.AddRange(new[] { "-c:v", encoder, "-preset", cpu ? "veryfast" : "p4" });
        if (!cpu) args.AddRange(new[] { "-tune","hq","-rc","vbr","-multipass","qres" });
        args.AddRange(new[] { "-b:v", rate.ToString(CultureInfo.InvariantCulture),
            "-maxrate", (rate / 2 * 3).ToString(CultureInfo.InvariantCulture),
            "-bufsize", (rate * 2).ToString(CultureInfo.InvariantCulture), "-pix_fmt","yuv420p" });
    }

    public void CheckGpu(Plan plan, CancellationToken token)
    {
        string name = plan.Encoder(false);
        if (plan.NeedsCpu) throw new InvalidDataException("Слишком маленький кадр для профиля NVENC.");
        if (!tools.Encoders.Contains(name))
            throw new InvalidDataException("В установленной сборке FFmpeg нет " + name + ".");
        if (ready.Contains(name)) return;
        var args = new List<string> { "-v","error","-nostdin","-f","lavfi","-i",
            "color=c=black:s=640x360:r=30","-frames:v","8" };
        VideoOptions(args, false, name, 525000);
        args.AddRange(new[] { "-f","null","NUL" });
        Tools.Run(tools.Ffmpeg, args, token, null,
            "Не удалось запустить NVENC. Если есть видеокарта NVIDIA, проверьте её драйвер.");
        ready.Add(name);
    }

    public static List<string> Arguments(Media m, Plan plan, bool cpu, string temp)
    {
        var args = new List<string> { "-hide_banner","-loglevel","warning","-nostats",
            "-progress","pipe:1","-nostdin","-n","-xerror" };
        args.AddRange(Tools.LocalOnly);
        args.AddRange(new[] { "-i", m.Path, "-map", "0:" + m.VideoIndex });
        if (plan.Audio > 0) args.AddRange(new[] { "-map","0:" + m.AudioIndex,
            "-c:a","aac","-b:a",plan.Audio.ToString(CultureInfo.InvariantCulture),
            "-ac", m.Channels == 1 ? "1" : "2" });
        else args.Add("-an");
        if (m.SampleRate > 48000 && plan.Audio > 0) args.AddRange(new[] { "-ar","48000" });
        string filter = (plan.ReduceFps ? "fps=30," : "") + "scale=" + plan.Width + ":" + plan.Height + ",setsar=1";
        args.AddRange(new[] { "-map_metadata","-1","-map_metadata:s","-1","-map_chapters","-1","-vf", filter });
        VideoOptions(args, cpu, plan.Encoder(cpu), plan.Video);
        // The average frame rate can quantize two distinct VFR timestamps to the same tick.
        if (!plan.ReduceFps) args.AddRange(new[] { "-enc_time_base:v", "demux" });
        args.AddRange(new[] { "-fps_mode","passthrough","-tag:v",plan.Hevc ? "hvc1" : "avc1",
            "-movflags","+faststart",temp });
        return args;
    }

    public void Encode(Media m, Plan plan, bool cpu, string temp, CancellationToken token,
                       Action<int, string> update)
    {
        double elapsed = 0, speed = 0;
        Tools.Run(tools.Ffmpeg, Arguments(m, plan, cpu, temp), token, line => {
            int split = line.IndexOf('=');
            if (split < 0) return;
            string key = line.Substring(0, split), value = line.Substring(split + 1).Trim();
            long us;
            if (key == "out_time_us" && Int64.TryParse(value, NumberStyles.Integer,
                CultureInfo.InvariantCulture, out us)) elapsed = Math.Max(0, us / 1e6);
            if (key == "speed") Double.TryParse(value.TrimEnd('x'), NumberStyles.Float,
                                                CultureInfo.InvariantCulture, out speed);
            if (key != "progress") return;
            int percent = (int)Math.Min(99, elapsed * 100 / m.Duration);
            string detail = "Сжатие";
            if (percent == 99 || value == "end") detail = "Завершение MP4";
            else if (speed > 0)
            {
                double remaining = Math.Max(0, m.Duration - elapsed) / speed;
                detail += String.Format("  ·  {0:0.##}×  ·  осталось ≈ {1:0} с", speed, Math.Ceiling(remaining));
            }
            update(percent, detail);
        }, "FFmpeg не смог завершить сжатие. Проверьте файл и свободное место.");
    }
}
