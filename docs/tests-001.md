# Integration results

## Version 0.1.0 · December 14, 2026

Windows 11 x64, RTX 3060 with driver 610.88, FFmpeg/FFprobe 9.0.1 and the system C# 5 compiler.

Source clips came from Samplelib ([1080p](https://samplelib.com/lib/preview/mp4/sample-20s.mp4) and [4K](https://samplelib.com/mp4/sample-10s-2160p.mp4)). Other inputs were derived or synthetic. Times include encoding, validation and final rename. Input probing, the NVENC startup check and separate full decoding are excluded.

| Input | Codec | Limit (bytes) | Output (bytes) | Resolution | Time (s) |
| --- | --- | ---: | ---: | --- | ---: |
| 1080p, 20.29 s | HEVC | 3,247,038 | 3,213,868 | 1178 × 662 | 1.025 |
| 1080p, 20.29 s | H.264 | 3,247,038 | 3,126,573 | 980 × 550 | 0.885 |
| 4K, 10 s | HEVC | 1,600,000 | 1,556,166 | 1196 × 672 | 1.061 |
| 4K, 10 s | H.264 | 1,600,000 | 1,570,446 | 994 × 560 | 1.022 |

All 26 outputs across 13 inputs fit and decoded in full. Of those, 21 fit on the first attempt. Both codecs retried on silent VFR and full-range footage. HEVC also retried on a 61-second recording. Coverage included synthetic 4K60, 5.1 and default track selection, 4:4:4, mono, WebM, MKV, 90° rotation and CPU encoding at 128 × 128. PQ-tagged HDR, a playlist and a damaged file were rejected.

Temporary input names included Cyrillic, spaces, an ampersand and a leading hyphen. Tests compared source SHA-256 before and after, protected an occupied name and an unrelated `.partial.mp4`, verified cancellation and checked cleanup. A hidden window used an isolated preferences file.

### Changes supported by the results

- A 3% reserve required a retry for all four source/codec combinations in the table. At 10% all four fit immediately. The 30-second threshold is empirical.
- Duplicate DTS values caused an error on VFR input. Using the demuxer time base when preserving fps kept all 455 frames.
- Accept full-range 8-bit 4:2:0 labeled `yuvj420p` alongside `yuv420p`.
- For silent 1280 × 720 HEVC to a null sink, software decoding and scaling with NVENC took 1.07–1.15 seconds. CUDA with `scale_cuda` took 5.39–6.33 seconds including startup. Each path ran twice per original. Keep one processing path.

### After implementation review

Following [review fixes](code-review-001.md), 38 non-GPU checks and four rejection cases passed, including 10-bit SDR. The expanded set of 19 inputs added MKV with a 60-second subtitle tail, delayed audio in MKV and MP4, MOV with SAR 16:15, 720p60 and odd dimensions of 721 × 405. All 38 outputs fit and decoded in full, 33 on the first attempt and five on the second. This included 36 hardware and two software encodes.

The hidden window test needs NVENC, enough free space and a supported clip that requires no CPU confirmation. It verified starting compression, displaying the result, saving preferences and canceling the next operation.

## Version 0.1.3 · December 15, 2026

Both the 1080p and silent VFR runs passed 187 checks each with the bilingual window test enabled. The VFR fixture needed a second attempt for both codecs. The resulting files used 2,869,823 and 2,928,181 bytes of a 3,229,893-byte limit. Checks also covered 4K input and 128 × 128 software encoding. See [language behavior](003.md) and [startup recovery](002.md).

## Limits of testing

No subjective evaluation on personal videos, listening test of phone VFR sync, physical 125% or 150% display check or hardware disk/driver failure simulation was performed. Timing and size accuracy depend on the source and machine.
