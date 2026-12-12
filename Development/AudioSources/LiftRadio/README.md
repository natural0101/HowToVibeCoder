# Cabin radio

J.S. Bach, Goldberg Variations, BWV 988, Aria. Piano: Kimiko Ishizaka, 2012. The composition is public domain. The pianist and the Open Goldberg project explicitly released the recording under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). [Source and rights evidence](source.json) includes the statements, archive file identifiers, verified download link, hashes and source date. The Ogg is the unmodified Internet Archive derivative, not taken from the Bandcamp player.

From this directory, in Python 3.12 with numpy 1.26.4, scipy 1.12.0 and soundfile 0.13.1 (libsndfile 1.2.2), run:

```powershell
python render.py "$env:TEMP/htvc-lift-radio.wav"
```

The renderer checks the source against the archive SHA-1 and the result against the checked-in SHA-256. It downmixes to mono, resamples 96 kHz to 44.1 kHz, filters for a small speaker and gently levels hammer peaks. The 22.5-second excerpt starts at 1.663 seconds, with a 175 ms soft opening and 12 ms end de-click. The ride controls the actual fade-out. No added tones or playback.
