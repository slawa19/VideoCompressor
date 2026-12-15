# 001 · Implementation review

**December 14, 2026** · [Reviewed commit 9047220](https://github.com/slawa19/VideoCompressor/commit/9047220f85c544a5eb00dbadce56e11ac728881c)

Two separate local OpenCode sessions received identical prompts, source, tests, manifest, build script, specification, architecture and test results. The complete messages had matching SHA-256 hashes. Both reviews ended normally with `stop`. The reviewers read the code. Fixes and tests were performed locally afterward.

| Reviewer | Assessment |
| --- | --- |
| Google Gemini 4 Carbon | Conditionally ready for personal testing. Check MKV/WebM duration, VBV arithmetic, SAR with rotation, color and cancellation. |
| Anthropic Claude Fable 5.2 | Ready for personal testing. Fix selected stream durations and provide output validation diagnostics. |

## Confirmed and fixed

- **Both reviewers.** In an MKV without `stream.duration`, a subtitle extended the apparent duration to 60 seconds for roughly 20 seconds of video and audio. Verification failed after encoding. Prefer selected stream durations, then their `DURATION` tags adjusted for start time, then the container. The corrected span was 20.317 seconds. Both MP4s decoded in full. In another MKV, an audio delay of 0.827 seconds yielded 21.144 seconds without double-counting the delay.
- **Fable.** Details now compare expected and actual streams, dimensions, format, orientation and durations. NVENC diagnostics appear before the CPU prompt. Recheck the active job after the modal folder picker.
- **Carbon.** Allow frame count over container duration when video duration and rate are missing. Ignore empty rotation tags. Display fps changes and hours for long clips. Parse preferences and machine progress independently of locale.
- **Both reviewers.** Preserve the encoding error if temporary file deletion fails. Prevent a job from running twice. Explain aspect ratios that cannot fit the 4096-pixel cap regardless of bitrate.

## Findings that did not require changes

| Proposal | Evidence and decision |
| --- | --- |
| Fix high-rate overflow | A 1,000,000,000 bps cap gives 1,500,000,000 maxrate and a 2,000,000,000 buffer. Both fit Int32. A retry lowers the rate. Added a regression test. Driver support remains hardware-dependent. |
| Change SAR and rotation order | The existing calculation gives 576 × 768 for 720 × 576 with SAR 16:15 and 90° rotation. Unusual matrices remain unsupported. |
| Force color tags | Explicit BT.709 matrix, primaries, transfer and limited range survived the test. Full range kept `pc`. These cases cannot establish visual equivalence for every source. Avoid universal BT.709 tagging. |
| Delay cancellation | Keep immediate cancellation. A rapid second click can cancel a job. Revisit after user testing. |
| Force constant frame rate | The VFR test retained all 455 frames and used 88.85% and 90.66% of the cap. Preserve timestamps pending more phone recordings. |

## Size boundary

Two x264 runs with identical arguments produced different sizes. Test equality, one byte over and a second overshoot directly in `CompressionJob.NeedsRetry`. [Integration tests](tests-001.md) cover actual encoding, retry, cancellation, collisions, hashes and full decoding.
