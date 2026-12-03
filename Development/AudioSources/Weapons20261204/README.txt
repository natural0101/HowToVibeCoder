Recorded weapon audio replacement, 4 December 2026

Firearm source: The Free Firearm Sound Library, Ben Jaszczak, Brian Nelson,
Kevin Heras, Matthew Nanney. CC0 1.0, personal and commercial use.
https://opengameart.org/content/the-free-firearm-sound-library
Original archive SHA256: cc1ab5a99a0a365105c7c5dd783f4b0b1fe90938114d3ceec53856bfe005f7d6
Selected unmodified masters retained here. MicroUzi uses three separate 9mm
Carl Gustav M45 shots; the shotgun uses two Benelli Nova and one Winchester
Model 12 shot. These are sound-design sources, not claims about the gun model.

Foley source: Kenney Impact Sounds 1.0, CC0, license retained beside masters.
https://kenney.nl/assets/impact-sounds
Hit feedback is a short wood contact; boss impacts use a separate metal impact.
No generated waveforms or added synthesizer layers. Editing: transient trim,
mono downmix, gentle band limiting, tail taper and calibrated headroom.
48 kHz mono PCM16, lossless Unity import with normalization disabled.

Edit manifests retain exact source hashes, cuts and destination hashes.
Reproduce with Python 3, NumPy, SciPy, and ffmpeg on PATH:
  python prepare_guns.py --output /path/to/work/candidate
  python prepare_foley.py --output /path/to/work/candidate
The scripts locate G_31P.wav, O_21P.wav, K_22P.wav and the two OGG masters
beside themselves, independent of the current working directory. Without
--output, candidates go to work/candidate beside the scripts. Outputs include
new edit manifests; decoded intermediate WAVs go to the output work folder.
Neither script installs into Assets or overwrites these provenance manifests.
Historical manifest source labels retain the original archive subdirectories;
the copied master filenames and hashes identify the same source recordings.
Original WAV GUIDs were preserved during installation; new variants were added.
Runtime audio acceptance and subjective owner acceptance are separate gates.

Cutscene audio routing correction, 4 December 2026:
The active Floor 1 boss intro now uses glass_break at its existing partition
anchor and boss_impact at its existing wall/carpet missile targets. Exactly
three audio expressions changed; cue timing, one-shot masks, models, camera,
combat state and cinematic behavior remain unchanged. Candidate full-runtime
compilation passed before guarded installation.

The preceding audio QA03 native capture passed 16 measured segments with zero
clipped or non-finite samples, including weapon takes, spatial boss sounds,
volume/mute and pause/recovery checks; native exit and owner-state restore passed.
That capture predates this three-cue correction. Final QA04 must validate the
updated build. Status remains PASS_LISTEN_REVIEW_REQUIRED: technical capture
checks are not subjective listening approval, and no agent listening acceptance
is claimed. Dry and native previews were provided for owner review.
