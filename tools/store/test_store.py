import contextlib
import io
import json
from pathlib import Path
import tempfile
import threading
import unittest
import urllib.request
from unittest.mock import patch
from cryptography.exceptions import InvalidSignature
import store

class StoreTests(unittest.TestCase):
    def test_usb_link_is_scoped_and_preserves_existing_routes(self):
        with patch("store.subprocess.check_output",return_value="UsbFfs tcp:18765 tcp:18765") as adb:
            store.connect_usb("phone")
            self.assertEqual(adb.call_count,1)
            adb.return_value=""
            store.connect_usb("phone")
            self.assertEqual(adb.call_args.args[0],
                ["adb","-s","phone","reverse","--no-rebind","tcp:18765","tcp:18765"])
            with self.assertRaises(ValueError):
                store.connect_usb("192.0.2.1:5555")

    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        root = Path(tmp.name)
        scope = patch.multiple(store,ROOT=root/"public",UNITY=root,CONFIG=root/"config.json",KEY=root/"private.pem")
        scope.start()
        self.addCleanup(scope.stop)
        env = patch.dict("os.environ",BB_STORE_ORIGIN=store.LOCAL)
        env.start()
        self.addCleanup(env.stop)
        store.configure()
        (root/"StoreSource").mkdir()
        (root/"Builds/StoreInput").mkdir(parents=True)
        for name in store.APPS:
            if name != "mirror":
                (root/"Builds/StoreInput"/(name+".bundle")).write_bytes(name.encode())
        for name in ["midas-small.tflite","Sintel trailer.mp4"]:
            (root/"StoreSource"/name).write_bytes(name.encode())
        self.index = store.ROOT/"catalog.json"

    def publish(self):
        with contextlib.redirect_stdout(io.StringIO()):
            store.publish()
        return {app["id"]:app for app in store.decode(json.loads(self.index.read_bytes()))["apps"]}

    def test_shared_and_incremental(self):
        first = self.publish()
        self.assertEqual(first["mirror"]["files"][0],first["cinema"]["files"][0])
        self.assertEqual(first,self.publish())
        (store.UNITY/"StoreSource/midas-small.tflite").write_bytes(b"replacement")
        after = self.publish()
        self.assertEqual(after["mirror"]["version"],2)
        self.assertEqual(first["cinema"],after["cinema"])
        self.assertEqual(len(after["escape-beach"]["files"]),1)

    def test_tamper_and_atomic(self):
        self.publish()
        before = self.index.read_bytes()
        envelope = json.loads(before)
        envelope["payload"] = store.encoded(b"{}")
        with self.assertRaises(InvalidSignature):
            store.decode(envelope)
        (store.UNITY/"StoreSource/midas-small.tflite").unlink()
        with self.assertRaises(FileNotFoundError):
            self.publish()
        self.assertEqual(self.index.read_bytes(),before)

    def test_range(self):
        files=self.publish()["cinema"]["files"]
        server=store.ThreadingHTTPServer(("127.0.0.1",0),store.Origin)
        self.addCleanup(server.server_close)
        threading.Thread(target=server.serve_forever,daemon=True).start()
        self.addCleanup(server.shutdown)
        url="http://127.0.0.1:%s/objects/%s"%(server.server_port,files[0]["sha256"])
        with urllib.request.urlopen(urllib.request.Request(url, headers={"Range":"bytes=2-"})) as result:
            self.assertEqual(result.status,206)
            self.assertEqual(result.read(),b"nema")
        with self.assertRaises(urllib.error.HTTPError) as error:
            urllib.request.urlopen(url+"/../private.pem")
        self.assertEqual(error.exception.code,404)
        error.exception.close()

if __name__ == "__main__":
    unittest.main()
