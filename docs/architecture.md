# Architecture

[001 · Compression](001.md) · [002 · Startup](002.md) · [003 · Languages](003.md)

## Build and distribution

One x64 Windows Forms executable targets Windows 11 22H2+ with .NET Framework 4.8.1. The user supplies FFmpeg and FFprobe. The app runs without installation or administrator privileges. It never downloads tools.

[build.ps1](../build.ps1) calls the system C# 5 compiler and references System.Windows.Forms, System.Drawing and System.Web.Extensions for JSON. The EXE embeds the system-DPI manifest, icon and both languages. No NuGet packages are required. Modern .NET would simplify process arguments and asynchronous waiting, but the system compiler keeps the build small and avoids distributing another runtime. PowerShell is only needed for building.

## Components

| Source | Responsibility |
| --- | --- |
| [MainForm](../src/MainForm.cs) | One input, limit, preview, CPU confirmation, language, progress and cancellation |
| [Lang](../src/Lang.cs) | Paired strings and the selected display culture |
| [Tools](../src/Tools.cs) | Tool discovery, startup checks, quoting, process I/O and termination |
| [MediaProbe](../src/MediaProbe.cs) | FFprobe JSON, stream selection and validation of input and output |
| [CompressionPlanner](../src/CompressionPlanner.cs) | Pure calculations for the initial plan and retry from media data, limit, codec and first output size |
| [EncoderRunner](../src/EncoderRunner.cs) | Encoder arguments, NVENC test, progress and error handling |
| [CompressionJob](../src/CompressionJob.cs) | Temporary file ownership, encoding, verification, retry and final rename |

## Calling external tools

- Locate both executables in the same absolute local PATH entry. Ignore empty, relative and network entries. A trusted folder selected after a failure applies for the session. Use absolute executable paths.
- Check the JSON component on startup. In the background, run FFprobe, enumerate FFmpeg encoders and muxers and process one synthetic frame. These commands share a 10-second timeout. Enable each codec if its NVENC or CPU encoder exists.
- Accept ordinary local files only. Exclude URLs, UNC paths, mapped network drives, playlists and stdin. Restrict protocols and demuxers before opening the input. There is no free-form command field.
- Launch directly via `ProcessStartInfo` with `UseShellExecute=false` and `CreateNoWindow=true`. Keep arguments separate until applying Windows quoting rules for embedded quotes and backslashes. No shell interprets user input.
- Drain both redirected UTF-8 streams concurrently. FFprobe writes JSON and FFmpeg writes `key=value` progress to stdout. Keep a bounded stderr tail for diagnostics in memory. Wait for exit and both streams to close on a worker thread.
- Report progress through `IProgress`. Parse `out_time_us` in microseconds, ignore unknown values and clamp negatives to zero. Parse speed using invariant culture. Each attempt runs from 0 to 99%. Hide unknown speed and ETA. Mark faststart and verification separately. Display 100% after a successful rename.
- Use one cancellation source per operation. Check cancellation at transitions and after starting a process. Stop only the owned process, tolerate a concurrent exit and finish draining before cleanup. Delay window close until cancellation completes. Ignore stale analysis results.

## Example commands

Before the first use of each NVENC codec in a session, encode eight 640 × 360 synthetic frames with the [tested options](checks-001.md). Report stderr details on failure. Exit codes alone cannot identify a driver issue.

```text
ffprobe -v error -protocol_whitelist file -format_whitelist mov,matroska -show_format -show_streams -of json INPUT
```

The [50 MB example](001.md) uses the following first attempt. Line breaks are for readability. INPUT and TEMP are separate absolute path arguments.

```text
ffmpeg -hide_banner -loglevel warning -nostats -progress pipe:1 -nostdin -n -xerror
  -protocol_whitelist file -format_whitelist mov,matroska -i INPUT
  -map 0:0 -map 0:1 -c:a aac -b:a 96000 -ac 2
  -map_metadata -1 -map_metadata:s -1 -map_chapters -1
  -vf scale=830:466,setsar=1 -c:v hevc_nvenc -preset p4 -tune hq
  -rc vbr -multipass qres -b:v 525000 -maxrate 787500 -bufsize 1050000
  -pix_fmt yuv420p -enc_time_base:v demux -fps_mode passthrough
  -tag:v hvc1 -movflags +faststart TEMP.partial.mp4
```

Use stream indices from FFprobe. For silent inputs omit the audio map and AAC options and add `-an`. Keep mono. Use `h264_nvenc` and `avc1` for H.264. NVENC qres operates within a frame. It does not imply two full encodes. Rely on autorotation without an additional transpose.

Preserve VFR timestamps with `-enc_time_base:v demux` to keep nearby frames distinct. When reducing to 30 fps, add `fps=30` before scaling, omit the demux time base and avoid a second conversion with `-r`.

After CPU confirmation use `libx265` or `libx264` with `veryfast`. Keep the codec, bitrate budget, maxrate, buffer, verification and attempt limit. Omit NVENC tune, rate control and multipass options.

## Saving the result

1. Default to the source folder. On write failure offer another local folder. Warn if free space is below twice the target. Handle actual write errors using the process result.
2. Generate a unique GUID name ending in `.partial.mp4` in the destination directory. Use `-n`. Remove the owned temporary file before retrying with another name.
3. After [verification](001.md), serialize cancellation and publication. An accepted cancellation prevents publication. The final rename is a short critical section.
4. Use `File.Move` without overwriting. Start with `<name>_compressed.mp4`, then `<name>_compressed_2.mp4` and so on. Try another name only on a collision. Exclude a published output from cleanup.
5. On cancellation or error, wait for the process to exit and delete only the job's temporary file. Report the path if deletion fails. Never sweep files by pattern on the next launch.

## References

- Microsoft · [.NET Framework on Windows](https://learn.microsoft.com/dotnet/framework/install/on-windows-and-server), [single-file publishing](https://learn.microsoft.com/dotnet/core/deploying/single-file/overview), [Process.WaitForExit](https://learn.microsoft.com/dotnet/api/system.diagnostics.process.waitforexit?view=netframework-4.8.1)
- FFmpeg · [stream mapping, metadata and progress](https://ffmpeg.org/ffmpeg.html), [protocols](https://ffmpeg.org/ffmpeg-protocols.html), [formats](https://ffmpeg.org/ffmpeg-formats.html), [filters](https://ffmpeg.org/ffmpeg-filters.html)
- NVIDIA · [Using FFmpeg with NVENC](https://docs.nvidia.com/video-technologies/video-codec-sdk/13.1/ffmpeg-with-nvidia-gpu/index.html)
