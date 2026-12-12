"""Small synthetic tree, never the developer's Win64 directory."""
import hashlib
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import stage_steam_win64 as staging


class StageTest(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(dir=Path(__file__).resolve().parent)
        self.addCleanup(temp.cleanup)
        self.builds = Path(temp.name)
        self.src = self.builds / "Win64"
        pe = b"MZ" + bytes(58) + b"\x40\0\0\0PE\0\0\x64\x86"
        for rel in staging.REQUIRED:
            if rel.startswith(staging.STREAM_PREFIX):
                self.put(rel, (staging.STREAMING / rel.removeprefix(staging.STREAM_PREFIX)).read_bytes())
            else:
                self.put(rel, pe if rel in staging.NATIVE else b"fixture")
        self.put(f"{staging.DATA}/app.info", b"EntropicStudio\nHow to Vibe Coder\n")
        self.put(f"{staging.DATA}/boot.config", b"wait-for-native-debugger=0\n")
        self.put(staging.ASSEMBLIES, json.dumps({"names": [
            "Assembly-CSharp.dll", "Steamworks.NET.dll", "UnityEngine.CoreModule.dll", "TestFixture.dll"
        ], "types": [16, 16, 2, 16]}).encode())
        self.put(f"{staging.DATA}/Managed/TestFixture.dll", b"fixture")
        self.boot = f"{staging.DATA}/RuntimeInitializeOnLoads.json"
        self.put(self.boot, json.dumps({"root": [
            {"assemblyName": "Assembly-CSharp", "nameSpace": "HowToVibeCoder.Core",
             "className": "CampaignProgress", "methodName": "Reset", "loadTypes": 4}
        ]}).encode())

    def put(self, rel, data):
        file = self.src / rel
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_bytes(data)

    def test_only_runtime_files_with_external_hashes(self):
        for rel in ("steam_appid.txt", f"{staging.DATA}/STEAM_APPID.TXT",
                    "How to Vibe Coder_BurstDebugInformation_DoNotShip/data/symbols.txt",
                    "Player.log", "stale.tmp", f"{staging.DATA}/Managed/test.pdb"):
            self.put(rel, b"exclude")
        job = staging.stage(self.builds)
        content = job / "content"
        self.assertEqual((self.src / "steam_appid.txt").read_bytes(), b"exclude")
        files = {f.relative_to(content).as_posix() for f in content.rglob("*") if f.is_file()}
        self.assertEqual(files, staging.REQUIRED | {f"{staging.DATA}/Managed/TestFixture.dll"})
        expected = [hashlib.sha256((self.src / rel).read_bytes()).hexdigest() + "  " + rel for rel in sorted(files)]
        self.assertEqual((job / "manifest.sha256").read_text().splitlines(), expected)
        self.assertTrue(all((self.src / r).read_bytes() == (content / r).read_bytes() for r in files))

    def test_reject_unknown(self):
        self.put(f"{staging.DATA}/StreamingAssets/Config/privatesave.json", b"unsafe")
        with self.assertRaisesRegex(ValueError, "лишние"):
            staging.stage(self.builds)

    def test_reject_debug(self):
        self.put(f"{staging.DATA}/boot.config", b"wait-for-native-debugger=1")
        with self.assertRaisesRegex(ValueError, "boot.config"):
            staging.stage(self.builds)

    def test_reject_review_components_even_if_listed_by_unity(self):
        manifest = json.loads((self.src / staging.ASSEMBLIES).read_bytes())
        for name in ("Unity.Pipeline.dll", "Unity.Pipeline.Attributes.dll", "Microsoft.CodeAnalysis.CSharp.dll",
                     "Unity.Pipeline.IlInterpreter.dll", "UnityPipeline.Microsoft.CodeAnalysis.dll",
                     "IlInterpreterAnalyzer.dll", "UnityEngine.TestRunner.dll", "nunit.framework.dll"):
            with self.subTest(name=name):
                self.put(staging.ASSEMBLIES, json.dumps({"names": manifest["names"] + [name],
                         "types": manifest["types"] + [16]}).encode())
                rel = f"{staging.DATA}/Managed/{name}"
                self.put(rel, b"fixture")
                try:
                    with self.assertRaisesRegex(ValueError, "DLL"):
                        staging.stage(self.builds)
                finally:
                    (self.src / rel).unlink()

    def test_reject_misaligned_types_and_duplicate_names(self):
        path = self.src / staging.ASSEMBLIES
        data = json.loads(path.read_bytes())
        self.put(staging.ASSEMBLIES, json.dumps({**data, "types": [16]}).encode())
        with self.assertRaisesRegex(ValueError, "ScriptingAssemblies"):
            staging.stage(self.builds)
        data["types"].append(16)
        data["names"].append("TestFixture.dll")
        self.put(staging.ASSEMBLIES, json.dumps(data).encode())
        with self.assertRaisesRegex(ValueError, "ScriptingAssemblies"):
            staging.stage(self.builds)

    def test_reject_diagnostic_copy_and_missing_startup_assembly(self):
        for assembly, namespace, cls in [("Absent", "HowToVibeCoder.UI", "Startup"),
                                         ("TestFixture", "LocalQA", "Desk"),
                                         ("Assembly-CSharp", "HowToVibeCoder.QA", "FullCampaignInputDriver"),
                                         ("Assembly-CSharp", "HowToVibeCoder.UI", "")]:
            with self.subTest(namespace=namespace, cls=cls):
                entry = {"assemblyName": assembly, "nameSpace": namespace,
                         "className": cls, "methodName": "Boot", "loadTypes": 1}
                self.put(self.boot, json.dumps({"root": [entry]}).encode())
                with self.assertRaisesRegex(ValueError, "RuntimeInitializeOnLoads"):
                    staging.stage(self.builds)

    def test_stale_content_cannot_replace_verified_package(self):
        current = staging.stage(self.builds)
        receipt = (current / "manifest.sha256").read_bytes()
        for asset in ("ThirdPartyFonts/Onest-OFL.txt", "ThirdPartyNotices/Steamworks.NET-2025.165.0-MIT.txt",
                      "Config/Localization_RU_EN.json", "Audio/SFX/lift_motor.wav"):
            with self.subTest(asset=asset):
                rel = staging.STREAM_PREFIX + asset
                self.put(rel, b"old version")
                with self.assertRaisesRegex(ValueError, "изменённый ресурс"):
                    staging.stage(self.builds)
                self.assertEqual((current / "manifest.sha256").read_bytes(), receipt)
                self.assertEqual(list(current.parent.iterdir()), [current])
                self.put(rel, (staging.STREAMING / asset).read_bytes())

    def test_require_all_notices(self):
        assets = Path(__file__).resolve().parents[2] / "Assets" / "StreamingAssets"
        notices = {f"{staging.DATA}/StreamingAssets/{folder}/{file.name}"
                   for folder in ("ThirdPartyFonts", "ThirdPartyNotices")
                   for file in (assets / folder).glob("*.txt")}
        self.assertEqual(len(notices), 13)
        self.assertTrue(notices.issubset(staging.REQUIRED))

    def test_reject_missing_assembly(self):
        self.put(staging.ASSEMBLIES, (self.src / staging.ASSEMBLIES).read_bytes().replace(b"TestFixture", b"Missing"))
        with self.assertRaisesRegex(ValueError, "Missing.dll"):
            staging.stage(self.builds)

    def test_corrupted_copy_never_publishes_content(self):
        with patch.object(staging.hashlib, "file_digest", return_value=hashlib.sha256(b"corrupted")):
            with self.assertRaisesRegex(ValueError, "проверки копии"):
                staging.stage(self.builds)
        self.assertEqual(list((self.builds / "SteamStaging").iterdir()), [])

    def test_only_one_current(self):
        current = staging.stage(self.builds)
        self.assertEqual(current.name, "Current")
        self.put(f"{staging.DATA}/level1", b"upgraded")
        self.assertEqual(staging.stage(self.builds), current)
        self.assertEqual((current / "content" / staging.DATA / "level1").read_bytes(), b"upgraded")
        self.assertEqual(list(current.parent.iterdir()), [current])

    def test_foreign_content_blocks_replacement(self):
        current = staging.stage(self.builds)
        foreign = current / "content" / "notes.txt"
        foreign.write_text("keep")
        with self.assertRaises(ValueError):
            staging.stage(self.builds)
        self.assertEqual(foreign.read_text(), "keep")
        self.assertEqual(list(current.parent.iterdir()), [current])

    def test_modified_file_blocks_replacement(self):
        current = staging.stage(self.builds)
        changed = current / "content" / staging.DATA / "level0"
        changed.write_text("changed")
        with self.assertRaises(ValueError):
            staging.stage(self.builds)
        self.assertEqual(changed.read_text(), "changed")

    def test_unmarked_output_is_not_ours(self):
        current = staging.stage(self.builds)
        marker = current / ".htvc-staging"
        marker.write_text("someone else's output")
        with self.assertRaises(ValueError):
            staging.stage(self.builds)
        self.assertEqual(marker.read_text(), "someone else's output")

    def test_preexisting_workdir_is_not_ours(self):
        existing = self.builds / "SteamStaging" / ".pending"
        existing.mkdir(parents=True)
        (existing / "keep").write_text("reserved")
        with self.assertRaises(FileExistsError):
            staging.stage(self.builds)
        self.assertEqual((existing / "keep").read_text(), "reserved")

    def test_hardlink_blocks_replacement(self):
        current = staging.stage(self.builds)
        link = self.builds / "outside"
        link.hardlink_to(current / "content" / staging.DATA / "level0")
        with self.assertRaises(ValueError):
            staging.stage(self.builds)
        self.assertEqual(link.read_bytes(), b"fixture")

    def test_rollback_on_rename_error(self):
        current = staging.stage(self.builds)
        original = Path.rename
        self.put(f"{staging.DATA}/level1", b"upgraded")

        def fail_install(path, other):
            if path.name == ".pending":
                raise OSError("install failed")
            return original(path, other)

        with patch.object(Path, "rename", fail_install):
            with self.assertRaisesRegex(OSError, "install failed"):
                staging.stage(self.builds)
        self.assertEqual((current / "content" / staging.DATA / "level1").read_bytes(), b"fixture")
        self.assertEqual(list(current.parent.iterdir()), [current])


if __name__ == "__main__":
    unittest.main()
