"""Offline staging only. No Unity, Steam client, credentials or uploads."""
import hashlib
import json
from contextlib import contextmanager
import re
import stat
import struct
import sys
from pathlib import Path

DATA = "HowToVibeCoder_Data"
MONO = "MonoBleedingEdge"
STREAMING = Path(__file__).resolve().parents[2] / "Assets/StreamingAssets"
STREAM_PREFIX = f"{DATA}/StreamingAssets/"
ASSEMBLIES = f"{DATA}/ScriptingAssemblies.json"
STEAM_PLUGIN = f"{DATA}/Plugins/x86_64/steam_api64.dll"
NATIVE = {
    "HowToVibeCoder.exe", "UnityPlayer.dll", "UnityCrashHandler64.exe",
    "steam_api64.dll", STEAM_PLUGIN, "D3D12/D3D12Core.dll",
    f"{DATA}/Plugins/x86_64/lib_burst_generated.dll",
    f"{MONO}/EmbedRuntime/mono-2.0-bdwgc.dll", f"{MONO}/EmbedRuntime/MonoPosixHelper.dll",
}
# Current four-scene Mono build. A changed layout needs review, not a wildcard copy.
REQUIRED = NATIVE | {f"{DATA}/{name}" for name in (
    "app.info", "boot.config", "globalgamemanagers", "globalgamemanagers.assets",
    "globalgamemanagers.assets.resS", "RuntimeInitializeOnLoads.json", "ScriptingAssemblies.json",
    "resources.assets", "resources.assets.resS", "resources.resource",
    "Resources/unity default resources", "Resources/unity_builtin_extra",
    "Managed/Assembly-CSharp.dll", "Managed/Steamworks.NET.dll", "Managed/UnityEngine.CoreModule.dll",
)}
REQUIRED.update(f"{DATA}/level{i}" for i in range(4))
REQUIRED.update(f"{DATA}/level{i}.resS" for i in range(1, 4))
REQUIRED.update(f"{DATA}/sharedassets{i}.assets{suffix}" for i in range(4) for suffix in ("", ".resS"))
REQUIRED.update(f"{DATA}/StreamingAssets/Config/{name}.json" for name in (
    "Floor1_GameplayData", "Floor1_Layout", "fps_grips", "hero_shotgun_grip_v16",
    "Localization_RU_EN", "Localization_ZH",
))
REQUIRED.update(f"{DATA}/StreamingAssets/Audio/SFX/{name}.wav" for name in (
    "belt_whip", "galley_whack", "lift_motor", "slot_win_fanfare", "slot_win_jackpot", "toilet_flush",
))
REQUIRED.update(f"{DATA}/StreamingAssets/ThirdPartyFonts/{name}-OFL.txt" for name in (
    "Bitter", "GolosText", "JetBrainsMono", "LiberationSans", "NotoSansCJKsc", "NotoSerifCJKsc",
    "Onest", "Podkova", "RussoOne", "SourceSans3", "Unbounded",
))
REQUIRED.update(f"{DATA}/StreamingAssets/ThirdPartyNotices/{name}.txt" for name in (
    "Newtonsoft.Json-3.2.2-Notices", "Steamworks.NET-2025.165.0-MIT",
))
REQUIRED.update(f"{MONO}/etc/mono/{name}" for name in ("browscap.ini", "config", "mconfig/config.xml"))
REQUIRED.update(f"{MONO}/etc/mono/{version}/{name}" for version in ("2.0", "4.0", "4.5")
                for name in ("DefaultWsdlHelpGenerator.aspx", "machine.config", "settings.map",
                             "web.config", "Browsers/Compat.browser"))
# Mono framework assemblies not listed by Unity in ScriptingAssemblies.json.
REQUIRED.update(f"{DATA}/Managed/{name}.dll" for name in (
    "Mono.Security", "mscorlib", "netstandard", "System.ComponentModel.Composition",
    "System.Configuration", "System.Core", "System.Data.DataSetExtensions", "System.Data",
    "System", "System.Drawing", "System.EnterpriseServices", "System.IO.Compression",
    "System.IO.Compression.FileSystem", "System.Net.Http", "System.Numerics", "System.Runtime",
    "System.Runtime.Serialization", "System.Security", "System.ServiceModel.Internals",
    "System.Transactions", "System.Xml", "System.Xml.Linq",
))


def checked_stat(path):
    info = path.lstat()
    if stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT:
        raise ValueError(f"Ссылка или точка подключения: {path}")
    return info


def inventory(root, *, source, partial=False):
    files = {}

    def visit(folder):
        count = len(files)
        for path in folder.iterdir():
            info = checked_stat(path)
            name = path.name.casefold()
            if stat.S_ISDIR(info.st_mode):
                if source and (name.endswith("_donotship") or name in {
                        "logs", "temp", "tmp", "crashes", "debug", "screenshots", "backup", ".vs"}):
                    continue
                visit(path)
                continue
            if not stat.S_ISREG(info.st_mode) or info.st_nlink != 1:
                raise ValueError(f"Необычный тип файла: {path}")
            if source and (name in {"steam_appid.txt", "desktop.ini", "thumbs.db", ".ds_store"}
                           or name.endswith((".pdb", ".mdb", ".ilk", ".log", ".dmp", ".tmp", ".bak", ".old", "~"))):
                continue
            rel = path.relative_to(root).as_posix()
            if not partial and not info.st_size:
                raise ValueError(f"Пустой файл: {rel}")
            files[rel] = (info.st_size, info.st_mtime_ns, info.st_ino)
        if not source and not partial and len(files) == count:
            raise ValueError(f"Неожиданный пустой каталог: {folder}")

    checked_stat(root)
    visit(root)
    return files


def validate(root, files):
    missing = REQUIRED - files.keys()
    if missing:
        raise ValueError(f"Нет обязательных файлов: {sorted(missing)}")
    manifest = json.loads((root / ASSEMBLIES).read_text(encoding="utf-8-sig"))
    names = manifest.get("names") if isinstance(manifest, dict) else None
    if not isinstance(names, list) or not all(isinstance(s, str) and re.fullmatch(r"[\w.+-]+\.dll", s)
                                             for s in names):
        raise ValueError(f"Некорректный {ASSEMBLIES}")
    # An instrumented build can list its own diagnostic DLLs. A matching file
    # inventory by itself does not make that build suitable for installation.
    kinds = manifest.get("types")
    if (not isinstance(kinds, list) or len(kinds) != len(names)
            or not all(type(k) is int for k in kinds)
            or len(set(name.casefold() for name in names)) != len(names)):
        raise ValueError(f"Несогласованные записи в {ASSEMBLIES}")
    for name in names:
        key = name.casefold()
        if (key.startswith(("unity.pipeline.", "unitypipeline.", "microsoft.codeanalysis.", "unityeditor."))
                or key in {"ilinterpreteranalyzer.dll", "unityengine.testrunner.dll", "nunit.framework.dll"}):
            raise ValueError(f"Служебная DLL в поставке: {name}")
    if not {"Assembly-CSharp.dll", "Steamworks.NET.dll", "UnityEngine.CoreModule.dll"}.issubset(names):
        raise ValueError("В списке Unity нет основных сборок")
    expected = REQUIRED | {f"{DATA}/Managed/{name}" for name in names}
    if files.keys() != expected:
        raise ValueError(f"Нет файлов: {sorted(expected - files.keys())}; лишние: {sorted(files.keys() - expected)}")
    startup = root / DATA / "RuntimeInitializeOnLoads.json"
    initialization = json.loads(startup.read_text(encoding="utf-8-sig"))
    entries = initialization.get("root") if isinstance(initialization, dict) else None
    if not isinstance(entries, list) or not entries:
        raise ValueError(f"Нет точек запуска в {startup.name}")
    for entry in entries:
        if (not isinstance(entry, dict)
                or not all(isinstance(entry.get(k), str) and entry[k].strip()
                           for k in ("assemblyName", "className", "methodName"))
                or f"{entry['assemblyName']}.dll" not in names
                or str(entry.get("nameSpace")).split(".")[0] == "LocalQA"
                or entry.get("className") == "FullCampaignInputDriver"):
            raise ValueError(f"Неизвестный или диагностический модуль в {startup.name}: {entry}")
    if (root / DATA / "app.info").read_text(encoding="utf-8-sig").splitlines() != [
            "EntropicStudio", "How to Vibe Coder"]:
        raise ValueError("Не тот продукт в app.info")
    for line in (root / DATA / "boot.config").read_text(encoding="utf-8-sig").splitlines():
        key, _, value = line.partition("=")
        if re.search(r"debug|profil|development|player-connection", key, re.I) and value.strip() != "0":
            raise ValueError(f"Подозрительная настройка boot.config: {key}")
    for name in NATIVE:
        with (root / name).open("rb") as binary:
            if binary.read(2) != b"MZ":
                raise ValueError(f"Не PE: {name}")
            binary.seek(60)
            offset, = struct.unpack("<I", binary.read(4))
            binary.seek(offset)
            if binary.read(6) != b"PE\0\0\x64\x86":
                raise ValueError(f"Не Windows x64: {name}")


def manifest_bytes(hashes):
    return "".join(f"{hashes[r]}  {r}\n" for r in sorted(hashes)).encode()


def owner_marker(manifest):
    return b"HTVC/Win64/staging-v1\n" + hashlib.sha256(manifest).hexdigest().encode() + b"\n"


def file_hash(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def verify_current(folder):
    files = inventory(folder, source=False)
    payload = folder / "content"
    entries = inventory(payload, source=False)
    validate(payload, entries)
    expected = {"content/" + r for r in entries} | {"manifest.sha256", ".htvc-staging"}
    if files.keys() != expected:
        raise ValueError("Current содержит посторонние файлы или создан не этим скриптом")
    manifest = manifest_bytes({r: file_hash(payload / r) for r in entries})
    if ((folder / "manifest.sha256").read_bytes() != manifest or
            (folder / ".htvc-staging").read_bytes() != owner_marker(manifest)):
        raise ValueError("Обнаружены изменения в Current, замена отменена")
    return files


def discard(folder, files, directories):
    # No recursive deletion. Only remove the exact entries this run created or verified.
    if inventory(folder, source=False, partial=True) != files:
        raise ValueError(f"Содержимое {folder} изменилось, очистка отменена")
    for rel in files:
        (folder / rel).unlink()
    for path in sorted(directories, key=lambda p: len(p.parts), reverse=True):
        path.rmdir()
    folder.rmdir()


@contextmanager
def output_file(root, rel, written, directories):
    target = root / rel
    for parent in reversed(target.parents):
        if root in parent.parents and parent not in directories:
            parent.mkdir()
            directories.add(parent)
    stream = target.open("xb")
    try:
        with stream:
            yield stream
    finally:
        info = checked_stat(target)
        written[rel] = (info.st_size, info.st_mtime_ns, info.st_ino)


def prepare(source, pending, before, written, directories):
    hashes = {}
    for rel in sorted(before):
        digest = hashlib.sha256()
        with (source / rel).open("rb") as src, output_file(
                pending, "content/" + rel, written, directories) as dest:
            while block := src.read(1024 * 1024):
                digest.update(block)
                dest.write(block)
        hashes[rel] = digest.hexdigest()
    if hashes["steam_api64.dll"] != hashes[STEAM_PLUGIN]:
        raise ValueError("Копии steam_api64.dll расходятся")
    for rel, expected in hashes.items():
        if file_hash(pending / "content" / rel) != expected:
            raise ValueError(f"Ошибка проверки копии: {rel}")
    # Unity copies these verbatim. Check the incoming build, never compare a
    # previous verified package to newer project files when replacing it.
    for rel, expected in hashes.items():
        if rel.startswith(STREAM_PREFIX) and file_hash(STREAMING / rel.removeprefix(STREAM_PREFIX)) != expected:
            raise ValueError(f"В сборке устаревший или изменённый ресурс: {rel}")
    if inventory(source, source=True) != before:
        raise ValueError("Исходный билд изменился во время подготовки")
    manifest = manifest_bytes(hashes)
    for name, data in (("manifest.sha256", manifest), (".htvc-staging", owner_marker(manifest))):
        with output_file(pending, name, written, directories) as out:
            out.write(data)
        if (pending / name).read_bytes() != data:
            raise ValueError(f"Ошибка проверки {name}")
    if inventory(pending, source=False) != written:
        raise ValueError("Состав копии изменился")


def stage(builds):
    checked_stat(builds)
    source = builds / "Win64"
    before = inventory(source, source=True)
    validate(source, before)
    parent = builds / "SteamStaging"
    parent.mkdir(exist_ok=True)
    checked_stat(parent)
    current, old, pending = (parent / name for name in ("Current", ".previous", ".pending"))
    if old in parent.iterdir():
        raise ValueError("Есть незавершённый откат, проверьте .previous")
    pending.mkdir()  # Exclusive: never adopt an existing work folder.
    written, directories = {}, set()
    try:
        previous = verify_current(current) if current in parent.iterdir() else None
        prepare(source, pending, before, written, directories)
        if previous is not None:
            if inventory(current, source=False) != previous:
                raise ValueError("Current изменился при подготовке копии")
            current.rename(old)
        try:
            pending.rename(current)
        except BaseException:
            if previous is not None:
                old.rename(current)
            raise
    except BaseException:
        discard(pending, written, directories)
        raise
    if previous is not None:
        old_dirs = {p for rel in previous for p in (old / rel).parents if old in p.parents}
        discard(old, previous, old_dirs)
    return current


if __name__ == "__main__":
    if len(sys.argv) != 1:
        sys.exit("Запускайте без аргументов.")
    try:
        result = stage(Path(__file__).resolve().parents[2] / "Builds")
    except (OSError, ValueError, struct.error) as error:
        sys.exit(f"Staging отклонён: {error}")
    print(f"Локальная копия проверена, публикации не было: {result}")
