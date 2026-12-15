<p align="center">
  <img src="docs/images/icon.png" alt="" width="80" height="80">
</p>
<h1 align="center">Video Compressor</h1>
<p align="center"><strong>Fit a video under an upload limit without cutting it short.</strong></p>
<p align="center">Windows 11 x64 · Portable EXE · NVIDIA NVENC or CPU · English &amp; Russian</p>

<p align="center">
  <img src="docs/images/video-compressor.png" alt="Video Compressor planning an H.264 video under 3.2 MB at 972 × 546 and 29.97 fps" width="564">
</p>

Drop in a video, type the maximum size in MB and click **Compress**. The app calculates video and audio bitrates, scales the picture and, when useful, reduces the frame rate. Everything runs locally. Your original stays untouched.

## Get started

1. On Windows 11 x64, install a [Windows build of FFmpeg](https://ffmpeg.org/download.html) with `ffmpeg.exe` and `ffprobe.exe` in the same `bin` folder. Skip this step if both tools are already on your `PATH`.
2. Download the [source ZIP](https://github.com/slawa19/VideoCompressor/archive/refs/heads/main.zip), extract it and open PowerShell in the folder containing `build.ps1`. Run `.\build.ps1` to build version **0.1.3** with the Windows .NET Framework compiler. No NuGet packages or Visual Studio installation are required.
3. Launch `bin\VideoCompressor.exe`. You can copy this one file to any local folder on a machine with the prerequisites. If prompted, click **Choose folder…** and select the FFmpeg `bin` folder.

The app uses [.NET Framework 4.8.1](https://learn.microsoft.com/dotnet/framework/install/on-windows-and-server). The reference setup is Windows 11 x64, FFmpeg 9.0.1 and an NVIDIA RTX 3060. [Troubleshoot startup](docs/002.md).

## Compress a video

- Drag one local **MP4, MOV, MKV or WebM** onto the window or the EXE. Use **EN** or **RU** in the top right to switch languages.
- Enter the upload limit. **1 MB = 1,000,000 bytes**. Both `12.5` and `12,5` work. If the file already fits, the app leaves it alone.
- Choose **HEVC** for compression efficiency or **H.264** for wider playback support. Review the proposed resolution, frame rate and bitrates. If NVENC is unavailable, the app can offer a CPU encoder for the same codec.
- Click **Compress**. The app checks the output and retries once from the source if needed. It saves a complete MP4 within the limit or explains why it could not. Use **Open folder** to find `name_compressed.mp4`. Existing files keep their names.

Only the size limit, codec and language are saved in `%LOCALAPPDATA%\VideoCompressor\preferences.txt`. The app has no telemetry or upload step.

### What changes in the output?

The app accepts progressive 8-bit SDR video. It keeps one video stream and up to one AAC audio track, downmixing multichannel sound to stereo. Extra tracks, subtitles, chapters and attachments are omitted. HDR, 10-bit and interlaced inputs are unsupported. You can pick another output folder if the source folder is read-only.

## Tests

Run these commands from the repository root in PowerShell.

```powershell
.\build.ps1 -Test
.\build.ps1 -Integration 'D:\Video\sample.mp4' -Preview "$env:TEMP\vc"
.\bin\Tests.exe 'input=D:\Video\small.mp4' --cpu
```

The integration run needs a sufficiently large SDR clip and both NVENC codecs. It works on a temporary copy and decodes both outputs in full. The optional `-Preview` prefix also runs a hidden window test and saves screenshots. The last command exercises software encoding.

## Project notes

| Design | Evidence |
| --- | --- |
| [001 · File size and quality](docs/001.md) | [Sizing experiments on RTX 3060](docs/checks-001.md) |
| [002 · Startup checks](docs/002.md) | [Integration results](docs/tests-001.md) |
| [003 · Interface languages](docs/003.md) | [Specification review](docs/review-001.md) |
| [Architecture and FFmpeg commands](docs/architecture.md) | [Implementation review](docs/code-review-001.md) |
