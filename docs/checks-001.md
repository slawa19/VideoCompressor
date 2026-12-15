# FFmpeg and NVENC experiments

**December 14, 2026.** These command-line experiments preceded the application. All inputs were synthetic. The measurements describe this build and these inputs.

## Environment

| Component | Observed |
| --- | --- |
| Windows x64 | Build 26300, 26H2 |
| NVIDIA | GeForce RTX 3060, driver 610.88 |
| FFmpeg and FFprobe | Both on PATH, 9.0.1-full_build-www.gyan.dev |
| Listed features | hevc_nvenc, h264_nvenc, libx264, libx265, AAC and scale_cuda. Listing alone does not establish runtime support. |
| Compiler | .NET Framework release 534296, system csc 14.8.10001.0 with C# 5. No SDK listed by `dotnet --list-sdks`. No compilation during this check. |

With eight `lavfi color` frames at 30 fps and output to `-f null NUL`, both NVENC codecs rejected 128 × 128 as too small. Changing only the resolution to 640 × 360 gave exit code 0 for both. This test cannot establish the exact minimum.

## Short clip and strict limit

The 12-second MP4 contained 1280 × 720 `testsrc2` at 30 fps, H.264 NVENC P4 at 5 Mbps and a 440 Hz sine wave in 48 kHz stereo AAC at 128 kbps. Its path included spaces and Cyrillic characters. Both output codecs used 640 × 360, P4, HQ, VBR, maxrate 1.5×, bufsize 2×, qres, yuv420p, AAC at 96 kbps and faststart MP4.

With a **961,539-byte limit** and the original 3% reserve, the video budget matches the 50 MB / 624 s example. The retry calculation subtracted 144,000 estimated audio bytes from both sizes. Files were measured after the muxer closed.

| Codec | First attempt at 525 kbps (bytes) | Retry (kbps) | Retry (bytes) | Video and audio duration |
| --- | ---: | ---: | ---: | ---: |
| HEVC | 1,014,391 | 478 | 924,762 | 12.000 s |
| H.264 | 1,016,804 | 477 | 925,338 | 12.000 s |

Both first attempts exceeded the limit. A retry worked here. Only checking the final byte count can enforce the upper bound.

## Container and orientation

- FFprobe opened the MP4 and its MKV copy with `-protocol_whitelist file -format_whitelist mov,matroska`.
- `-map_metadata -1 -map_metadata:s -1 -map_chapters -1` removed the test title and both stream handler names. The muxer added its own tags.
- A 90° display matrix, default autorotation and `scale=360:640,setsar=1` produced 360 × 640 HEVC, SAR 1:1, no residual rotation and 12 seconds on both tracks.

## Retry with continuous scaling

Each alternative was calculated independently from the same first attempt at 525 kbps and a 961,539-byte limit. Each recalculated the dimensions. The app allows only one retry.

| Codec | First attempt | Factor 0.97 | Factor 0.90 |
| --- | --- | --- | --- |
| HEVC | 830 × 466, 1,019,842 bytes | 475 kbps, 790 × 444, 933,337 bytes | 441 kbps, 762 × 428, 848,991 bytes |
| H.264 | 690 × 388, 967,861 bytes | 505 kbps, 678 × 380, **971,248 bytes** | 468 kbps, 652 × 366, 897,608 bytes |

The H.264 retry at 0.97 grew despite the lower target rate and resolution. The relationship is nonlinear. Both 0.90 outputs fit, decoded in full and retained 12 seconds of video and audio. One synthetic sample cannot establish quality or reliability on other footage.

## Changing one setting at 525 kbps

The baseline used the same 12-second input, HEVC at 830 × 466, 30 fps, P4, VBR, qres, maxrate 787,500, bufsize 1,050,000 and 96 kbps AAC. Each variant changed one aspect of the baseline. All files retained 12 seconds. The audio experiment left the video budget unchanged.

| Change | Actual video rate (bps) | MP4 size (bytes) |
| --- | ---: | ---: |
| Baseline | 573,647 | 1,019,842 |
| 640 × 360 | 570,013 | 1,014,391 |
| 24 fps | 592,067 | 1,042,624 |
| 64 kbps AAC | 573,647 | 971,476 |
| Preset P6 | 573,632 | 1,019,821 |
| 16-frame look-ahead | 558,188 | 996,661 |
| Spatial AQ | 566,944 | 1,009,787 |
| Maxrate 577,500 and buffer 525,000 | 573,594 | 1,019,763 |
| Keyframe interval 120 | 557,691 | 995,920 |
| Multipass off | 577,820 | 1,026,102 |
| CBR with maxrate 525,000 | 541,766 | 972,020 |
| Three explicit B-frames | 573,647 | 1,019,842 |

Even the smallest output exceeded 961,539 bytes. These settings affect rate accuracy and distribution. The experiment did not rank speed or quality, evaluate phone VFR sync or test CUDA, CPU encoders or the GUI. See [NVIDIA on look-ahead and AQ](https://docs.nvidia.com/video-technologies/video-codec-sdk/13.1/nvenc-video-encoder-api-prog-guide/index.html) and the [subsequent application tests](tests-001.md).
