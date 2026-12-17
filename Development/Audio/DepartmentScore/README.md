# Department music and near-field sounds

The 22 new cues are project-authored. No source recordings, sample packs or
external music models are required. The in-game first-floor jazz and Agent
battle bed remain unchanged. The Agent's two new percussion arrangements
follow its original 6,675,840-frame, 44.1 kHz recording, including the tail.

| Floor | Office | Battle | Layers |
|---|---|---|---|
| 1 | Original lobby | Original Agent | 120 BPM; panel, steel and low drums |
| 2 | Queue, 100 BPM | Review, 125 BPM | Half-swung eight-bar rhythm, strings |
| 3 | Clearing, 128 BPM | Leviathan, 150 BPM | Clocked pulses and machinery |
| 4 | Signature, 80 BPM | Warden, 140 BPM | Low brass and marching percussion |

The stereo beds and two independent phase loops start on a shared DSP clock.
Do not normalize or trim individual loops. The runtime changes their gains
from the actual encounter phase, not from a guessed percentage of health.
Mono foley is positional. Hand contacts and local emitters are separate from
the general ambience, voice, boss and UI pools.

## Reproduce one cue

Use Python 3.12.4, NumPy 1.26.4 and SciPy 1.12.0. Render only outside the
Unity project to an empty staging directory. Select a key from manifest.json
without the music_ prefix. Run one bounded CPU job at a time.

```text
python score.py review_p2 STAGING
ffmpeg -n -v error -i STAGING/music_review_p2.wav -map_metadata -1 -fflags +bitexact -flags:a +bitexact -c:a libvorbis -q:a 8 -threads 1 STAGING/music_review_p2.ogg
```

All masters are signed 16-bit PCM, 32 kHz. The mono effects ship as WAV
sources; stereo music uses the Ogg Vorbis source recipe above (FFmpeg 9.0.1).
The manifest records frame counts per channel and SHA-256 digests of the WAV
master and imported source file, not Unity's platform-transcoded bytes.
Floating point and encoder builds can affect byte-level reproducibility.

## Check the runtime

In an isolated campaign review, add -audibleAudit -auditDepartment N to
-reviewF1Entry (one floor at a time). The review redirects Unity's stereo
mix to a WAV before making sources audible. Physical output stays silent.
Use -auditLoops for a 74-second phase 3 pause to check the phase clocks.
Snapshots select phases to make crossfades repeatable, not to simulate
a successful fight. Confirm no clipped samples, the expected source gains,
pause and resume, room return, and listen to the result after player import.
