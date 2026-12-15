# 001 · Specification review decisions

**December 14, 2026.** Two independent local OpenCode 2.5.1 sessions through OpenRouter received the same prompt and both documents from [2507728](https://github.com/slawa19/VideoCompressor/commit/25077283603f49afd4b104cee8801ba2eb8e3030). They had no tools or access to each other. SHA-256 matched for the full messages. Both responses ended normally with `stop`.

| Reviewer | Assessment |
| --- | --- |
| Carbon · `google/gemini-4-carbon` | Supported WinForms and the system compiler subject to constraints. Flagged reserve, conflicting AAC rules, dimension limits, executable discovery and frame rate handling. |
| Fable · `anthropic/claude-fable-5.2` | Supported .NET Framework and the five core components. Suggested a modern compiler if available, continuous scaling, VFR tests, a stricter retry, HEVC compatibility guidance and color checks. |

Both assessments were conditional. The project owner retained approval of implementation. The following decisions reflect the reviews and [local experiments](checks-001.md).

## Adopted changes

| Question | Decision |
| --- | --- |
| Build | Keep one EXE and a pure planner. The available compiler supports C# 5 and no SDK was installed. Embed a system-DPI manifest and make argument generation testable. A manifest alone cannot guarantee long-path support. |
| Reserve | Both flagged MP4 overhead. Use a floor on the reserve to avoid counting overhead twice. Test long and short inputs. Correct the example budget to 621,794 bps. |
| Retry | Carbon proposed deriving overhead from `video.bit_rate`, which may be estimated. Fable proposed limiting peaks with VBV, which does not cover the whole MP4. Keep an audio estimate, 10% retry headroom and a final byte check. At 3% the H.264 retry grew. |
| Resolution | Replace the jump from 480 to 360 with Fable's continuous scaling, bounded area and even dimensions rounded down. The HEVC example gives 830 × 466. Evaluate text and motion independently of pixel count. |
| Audio | Accept Carbon's AAC minimum for low-rate sources. Clarify channel selection and budget share. Keep stereo when available. |
| Duration and files | Use Carbon's selected track spans and Fable's capped tolerance. The previous rule allowed 72 seconds of loss over two hours. Limit executable discovery and protocols, check collisions and strip both global and stream tags. |
| Interface | Reuse the last applicable limit or half the input size. Preview settings and show a finalization stage. Keep HEVC as default with a compatibility hint and make H.264 one click away. |

## Follow-up decisions

- **VFR.** A filter can supply new timestamps to passthrough mode. Keep original timestamps by default and use a single `fps=30` filter for reductions. Check phone footage for sync, size and duplicate timestamps before imposing constant fps.
- **Color.** Preserve known tags. Do not infer BT.709 from height. Both reviewers suggested accepting 10-bit SDR. Defer it until conversion and HDR detection are verified.
- **Acceleration.** Carbon suggested a 20% speed gain threshold, Fable a three-way comparison with a 1.5× threshold. Start with one path. Measure real 1080p and 4K clips before complicating rotation and cancellation.
- **Quality.** Compare the default with look-ahead for size, speed, motion and text. Choose one preset. Treat suggested NVENC thresholds as estimates.

Deferred features include Windows Job Objects, packet analysis, VMAF, predictive stopping, an extra pass to fill unused space and HDR tone mapping. A forced process termination can leave a child process or partial file behind. Normal cancellation and closing must clean up.
