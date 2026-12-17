"""Offline drift check, not a legal clearance or a Steam publication step."""
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
import wave

ROOT = Path(__file__).resolve().parents[2]
AUDIO = ROOT / "Assets/Audio"
SOURCES = ROOT / "Development/AudioSources"
LEGACY = "681880728ebbdf08d5de64a0b78de48084dfe005"
UNITY_IMPORT = "c685c4fcbe06d5fc2a8915cb676cac27e46ac52b"
EFFECTS = "df295fe0f7dbf17e82a80b5b354eeb3d7a1bd903"
RETAKES = {"vo_veronika_frogs", "vo_veronika_buynet", "vo_veronika_done"}


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT, encoding="utf-8")


def tree(revision, folder):
    result = {}
    for line in git("ls-tree", "-r", revision, "--", folder).splitlines():
        header, path = line.split("\t", 1)
        if path.endswith(".wav"):
            result[path.removeprefix(folder + "/")] = header.split()[2]
    return result


def blob(path):
    data = path.read_bytes()
    return hashlib.sha1(f"blob {len(data)}\0".encode() + data).hexdigest()


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def check_voice_manifest(folder, entries):
    errors = []
    actual = {p.stem for p in folder.glob("*.wav")}
    for name in sorted(actual ^ entries.keys()):
        errors.append(f"{folder.name}/{name}: voice file and manifest must have matching IDs")
    for name in sorted(actual & entries.keys()):
        path = folder / (name + ".wav")
        entry = entries[name]
        try:
            with wave.open(str(path), "rb") as wav:
                rate = wav.getframerate()
                seconds = wav.getnframes() / rate
                matches = (wav.getnchannels() == 1 and wav.getsampwidth() == 2
                           and entry.get("bytes") == path.stat().st_size
                           and entry.get("sr") == rate
                           and abs(seconds - entry.get("duration")) <= .001)
        except (wave.Error, EOFError, OSError, TypeError, ZeroDivisionError, AttributeError):
            matches = False
        if not matches:
            errors.append(f"{folder.name}/{name}: check PCM format, bytes, sample rate and duration")
    return errors


def shipping_clips(clips):
    ids = Path(__file__).with_name("shipping_voice_ids.txt").read_text(encoding="utf-8-sig").splitlines()
    if not ids or len(ids) != len(set(ids)) or any(not re.fullmatch(r"vo_[a-z0-9_]+", k) for k in ids):
        raise ValueError("Invalid or duplicate shipping voice ID")
    shipped = {key: guid for key, guid in clips.items() if not key.startswith("VO/")}
    for language in ("en", "ru"):
        for voice in ids:
            key = f"VO/{language}/{voice}"
            if key not in clips:
                raise ValueError(f"{key}: required voice is missing")
            shipped[key] = clips[key]
    return shipped


def check_registry(text, clips):
    """Match logical names to the imported clips, not just files on disk."""
    block = re.search(r"^  AudioEntries:\n(.*?)^  BundledVoLanguages:", text, re.M | re.S)
    if not block or text.count("\n  AudioEntries:") != 1:
        return ["GameAssetRegistry: expected one serialized audio table"]
    if not re.search(r"^  BundledVoLanguages:\n  - en\n  - ru\n  ConfigEntries:", text, re.M):
        return ["GameAssetRegistry: expected the English and Russian voice banks"]
    rows = block[1].splitlines()
    if len(rows) % 2:
        return ["GameAssetRegistry: incomplete audio record"]
    errors = []
    seen = set()
    for key, clip in zip(rows[::2], rows[1::2]):
        name = key.removeprefix("  - Key: ")
        link = re.fullmatch(r"    Clip: \{fileID: 8300000, guid: ([a-f0-9]{32}), type: 3\}", clip)
        if name == key or name in seen or name not in clips or not link or link[1] != clips[name]:
            errors.append(f"{name}: unexpected, duplicate or misdirected audio reference")
        seen.add(name)
    for name in sorted(clips.keys() - seen):
        errors.append(f"{name}: clip missing in GameAssetRegistry")
    return errors


def imported_clips(folder):
    clips = {}
    owners = {}
    for path in sorted(folder.rglob("*.wav")):
        meta = path.with_suffix(".wav.meta")
        guids = re.findall(r"^guid: ([a-f0-9]{32})$", meta.read_text(encoding="utf-8-sig"), re.M)
        if len(guids) != 1:
            raise ValueError(f"{meta}: expected exactly one import GUID")
        guid = guids[0]
        if guid in owners:
            raise ValueError(f"{meta}: duplicate import GUID with {owners[guid]}")
        owners[guid] = path
        clips[path.relative_to(folder).with_suffix("").as_posix()] = guid
    return clips


def audit():
    errors = []
    registry = ROOT / "Assets/Resources/GameAssetRegistry.asset"
    imported = imported_clips(AUDIO)
    clips = shipping_clips(imported)
    errors.extend(check_registry(registry.read_text(encoding="utf-8-sig"), clips))
    print(f"Checked {len(clips)} shipping keys against {len(imported)} source WAV identifiers.")
    effects = tree(EFFECTS, "Assets/Audio/SFX")
    tracks = tree(UNITY_IMPORT, "Assets/Audio/Music")
    voices = tree(LEGACY, "assets/sounds/vo")
    docs = (AUDIO / "THIRD_PARTY_AUDIO.md").read_text(encoding="utf-8-sig")
    table = dict(re.findall(r"\| `([^|]+?\.wav)` \| [A-Z] \| `([a-f0-9]{12})`", docs))
    for name, digest in effects.items():
        if name in table:
            if not digest.startswith(table[name]):
                errors.append(f"{name}: provenance table points to different audio")
        elif f"`SFX/{name}`" not in docs:
            errors.append(f"{name}: missing source entry")

    expected = {AUDIO / "SFX" / name: value for name, value in effects.items()}
    for name, value in voices.items():
        language = "en" if name.startswith("en/") else "ru"
        expected[AUDIO / "VO" / language / Path(name).name] = value
    expected.update({AUDIO / "Music" / name: value for name, value in tracks.items()})
    retakes = read(SOURCES / "CounterRetakes/recordings.json")["takes"]
    repairs = {"ru": RETAKES, "en": RETAKES | {"vo_veronika_intro"}}
    if set(retakes) != {lang + "/" + key for lang, ids in repairs.items() for key in ids}:
        errors.append("Unexpected or incomplete counter replacement list")
    for language, prefix in [("ru", ""), ("en", "en/")]:
        original = json.loads(git("show", f"{LEGACY}:assets/sounds/vo/{prefix}vo_manifest.json"))
        current = read(AUDIO / "VO" / language / "vo_manifest.json")
        errors.extend(check_voice_manifest(AUDIO / "VO" / language, current))
        changed = {key for key, entry in original.items()
                   if entry["text"] != current.get(key, {}).get("text")}
        for key in repairs[language]:
            entry = retakes.get(language + "/" + key, {})
            if not entry:
                continue
            folder = AUDIO / "VO" / language
            path = folder / (key + ".wav")
            reference = folder / ("vo_veronika_intro.wav" if language == "ru" else "vo_veronika_shop_open.wav")
            if (entry["replaced_blob"] != expected[path] or entry["reference"] != reference.stem
                    or entry["reference_sha256"] != hashlib.sha256(reference.read_bytes()).hexdigest()
                    or entry["text"] != current.get(key, {}).get("text")
                    or entry["output_sha256"] != hashlib.sha256(path.read_bytes()).hexdigest()
                    or entry["output_blob"] == expected[path]):
                errors.append(f"{language}/{key}: counter retake does not match the recorded evidence")
            expected[path] = entry["output_blob"]
        if original.keys() != current.keys() or changed != repairs[language]:
            errors.append(f"{language}: check recording scripts against the actual voice takes")

    lift = AUDIO / "Music/music_lift_radio.wav"
    for path in sorted(set(AUDIO.rglob("*.wav")) | set(expected) | {lift}):
        if not path.is_file():
            errors.append(f"{path.name}: missing WAV")
        elif path == lift:
            if hashlib.sha256(path.read_bytes()).hexdigest() != read(SOURCES / "LiftRadio/source.json")["output_sha256"]:
                errors.append("Lift radio does not match the documented CC0 edit")
        elif blob(path) != expected.get(path):
            errors.append(f"{path.relative_to(ROOT)}: new or changed audio; review origin and update evidence")

    streaming = ROOT / "Assets/StreamingAssets/Audio"
    copies = tree(EFFECTS, "Assets/StreamingAssets/Audio")
    for path in sorted(set(streaming.rglob("*.wav")) | {streaming / name for name in copies}):
        name = path.relative_to(streaming).as_posix()
        if (not path.is_file() or name not in copies or blob(path) != copies[name]
                or copies[name] != expected.get(AUDIO / name)):
            errors.append(f"{name}: new, missing or divergent streaming copy")

    print(f"Compared with source history: {len(effects)} effects, {len(voices)} voice takes, "
          f"{len(tracks)} original Unity tracks and the lift radio, {len(copies)} streaming copies.")
    print("NOT CLEARED by this check: licenses for generated music and voices. Six price retakes and the English greeting are checked against the counter log.")
    return errors


if __name__ == "__main__":
    findings = audit()
    for finding in findings:
        print(finding, file=sys.stderr)
    sys.exit(1 if findings else 0)
