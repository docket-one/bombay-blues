"""Offline checks for QA launcher identity and artifact matching."""
import hashlib
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import verify_qa


class InstallTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.apk = Path(tmp.name) / "fresh.apk"
        self.apk.write_bytes(b"current")
        self.apps = "  com.bombayblues.vr.qa/com.unity3d.player.UnityPlayerGameActivity\n"
        self.digest = hashlib.sha256(self.apk.read_bytes()).hexdigest()
        check = patch.object(verify_qa, "adb", side_effect=self.adb)
        check.start()
        self.addCleanup(check.stop)

    def adb(self, *args):
        if args[1] == "cmd":
            return self.apps
        if args[1] == "pm":
            return "package:/data/app/~~a==/com.bombayblues.vr.qa-b==/base.apk\n"
        self.assertEqual(args[1], "sha256sum")
        return self.digest + "  " + args[2]

    def test_current(self):
        verify_qa.verify(self.apk, strict=True)

    def test_replaced_qa_build(self):
        self.digest = hashlib.sha256(b"old").hexdigest()
        with self.assertRaisesRegex(RuntimeError, "build has changed"):
            verify_qa.verify(self.apk)

    def test_duplicate_icons(self):
        self.apps += "  com.bombayblues.vrprobe/.HomeActivity\n"
        with self.assertRaisesRegex(RuntimeError, "Ambiguous"):
            verify_qa.verify(self.apk, strict=True)

    def test_probe_only(self):
        self.apps = "  com.bombayblues.vrprobe/.HomeActivity\n"
        with self.assertRaisesRegex(RuntimeError, "not launchable"):
            verify_qa.verify(self.apk)


if __name__ == "__main__":
    unittest.main()
