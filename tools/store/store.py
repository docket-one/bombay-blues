"""Signed content index and local QA origin. Python 3.11+, cryptography."""
import base64
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import sys
import subprocess
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from cryptography.hazmat.primitives import hashes, serialization as ser
from cryptography.hazmat.primitives.asymmetric import padding, rsa

UNITY = Path(__file__).resolve().parents[2] / "unity"
ROOT = UNITY / "Builds/Store"
KEY = Path(os.environ.get("BB_SIGNING_KEY", Path.home()/".bombayblues/store-qa.pem"))
CONFIG = UNITY / "Assets/Plugins/Android/BBBridge.androidlib/src/main/assets/bb_store.json"
LOCAL = "http://127.0.0.1:18765"
APPS = {
    "cinema": "Watch your own videos in a private auditorium.",
    "mirror": "View one Android app locally. Includes immersive depth. Requires Android 14 or newer.",
    "escape-monsoon": "Rain and wind in the Sahyadri hills.",
    "escape-himalaya": "A sunrise panorama with mountain wind.",
    "escape-beach": "A night panorama with surf and wind.",
    "calm-preview": "Paced breathing with a sea glass garden.",
    "hand-lessons": "Practice hand controls.",
    "hunter-inbound": "Run on your own two arms, hunt or be hunted. Frightening, with blood."
}

def encoded(data):
    return base64.b64encode(data).decode("ascii")

def key():
    return ser.load_pem_private_key(KEY.read_bytes(), None)

def configure():
    url = os.environ.get("BB_STORE_ORIGIN", LOCAL).rstrip("/")
    if url != LOCAL and (not url.startswith("https://") or "BB_SIGNING_KEY" not in os.environ):
        raise ValueError("Set a dedicated signing key and HTTPS origin")
    if not KEY.exists() and url == LOCAL:
        KEY.parent.mkdir(parents=True, exist_ok=True)
        with KEY.open("xb") as f:
            f.write(rsa.generate_private_key(public_exponent=65537, key_size=3072).private_bytes(
                ser.Encoding.PEM, ser.PrivateFormat.PKCS8, ser.NoEncryption()))
    public = key().public_key().public_bytes(ser.Encoding.DER, ser.PublicFormat.SubjectPublicKeyInfo)
    CONFIG.write_text(json.dumps(dict(origin=url, publicKey=encoded(public))))

def blob(path, kind):
    with path.open("rb") as f:
        digest = hashlib.file_digest(f, "sha256").hexdigest()
    target = ROOT/"objects"/digest
    if not target.exists():
        tmp = target.with_suffix(".tmp")
        shutil.copyfile(path, tmp)
        tmp.replace(target)
    with target.open("rb") as f:
        if hashlib.file_digest(f, "sha256").hexdigest() != digest:
            raise ValueError("Object corrupted " + digest)
    return dict(kind=kind, sha256=digest, bytes=target.stat().st_size)

def decode(envelope):
    payload = base64.b64decode(envelope["payload"], validate=True)
    key().public_key().verify(base64.b64decode(envelope["signature"]),payload,padding.PKCS1v15(),hashes.SHA256())
    return json.loads(payload)

def publish():
    (ROOT/"objects").mkdir(parents=True,exist_ok=True)
    index = ROOT/"catalog.json"
    old = decode(json.loads(index.read_bytes())) if index.exists() else {"revision":0,"apps":[]}
    previous = {item["id"]: item for item in old["apps"]}
    apps = []
    for name,description in APPS.items():
        scene = "cinema" if name == "mirror" else name
        files = [blob(UNITY/"Builds/StoreInput"/(scene+".bundle"),"bundle")]
        if name == "mirror":
            files.append(blob(UNITY/"StoreSource/midas-small.tflite","depth"))
        if name == "cinema":
            files.append(blob(UNITY/"StoreSource/Sintel trailer.mp4","video"))
        app = dict(id=name,description=description,runtime=1,minApi=34 if name=="mirror" else 29,files=files)
        for suffix,kind in ((".jpg","screenshot"),(".mp4","trailer")):
            media = UNITY/"StoreSource"/(name+suffix)
            if media.exists():
                app[kind] = blob(media,kind)
        before = previous.get(name,{})
        app["version"] = before.get("version",0) + int(files != before.get("files"))
        apps.append(app)
        print(name,app["version"],sum(f["bytes"] for f in files))
    payload = json.dumps(dict(schema=1,revision=old["revision"]+1,apps=apps),sort_keys=True).encode()
    signature = key().sign(payload,padding.PKCS1v15(),hashes.SHA256())
    tmp = index.with_suffix(".tmp")
    tmp.write_text(json.dumps(dict(payload=encoded(payload), signature=encoded(signature))))
    tmp.replace(index)

class Origin(BaseHTTPRequestHandler):
    def do_GET(self):
        if not re.fullmatch(r"/(catalog[.]json|objects/[a-f0-9]{64})",self.path):
            return self.send_error(404)
        path = ROOT/self.path[1:]
        if not path.is_file():
            return self.send_error(404)
        with path.open("rb") as f:
            size = os.fstat(f.fileno()).st_size
            header = self.headers.get("Range")
            start = 0
            if header:
                match = re.fullmatch(r"bytes=(\d{1,18})-",header)
                if not match or int(match[1]) >= size:
                    return self.send_error(416)
                start = int(match[1])
            self.send_response(206 if header else 200)
            if header:
                self.send_header("Content-Range",f"bytes {start}-{size-1}/{size}")
            self.send_header("Accept-Ranges","bytes")
            self.send_header("Content-Length",str(size-start))
            self.end_headers()
            f.seek(start)
            try:
                shutil.copyfileobj(f,self.wfile)
            except ConnectionError:
                pass

def connect_usb(serial):
    """Restore the QA origin on a new USB transport without replacing other routes."""
    def adb(*args):
        return subprocess.check_output(["adb","-s",serial,*args],text=True,timeout=10)
    if not re.fullmatch(r"[A-Za-z0-9._-]+",serial):
        raise ValueError("Use the USB serial from adb devices")
    port="tcp:18765"
    routes=[line.split()[-2:] for line in adb("reverse","--list").splitlines()]
    if [port,port] not in routes:
        adb("reverse","--no-rebind",port,port)

def follow_usb(serial):
    # Only set up on connection. An intentional offline trial on a connected
    # phone can still remove the route until the next physical reconnect.
    if not re.fullmatch(r"[A-Za-z0-9._-]+",serial):
        raise ValueError("Use the USB serial from adb devices")
    while True:
        try:
            subprocess.run(["adb","-s",serial,"wait-for-usb-device"],check=True)
            connect_usb(serial)
            print("QA Store USB connected",flush=True)
            subprocess.run(["adb","-s",serial,"wait-for-usb-disconnect"],check=True)
        except subprocess.SubprocessError:
            time.sleep(4)

if __name__ == "__main__":
    if sys.argv[1:] == ["configure"]:
        configure()
    elif sys.argv[1:] == ["publish"]:
        publish()
    elif len(sys.argv)==3 and sys.argv[1]=="link":
        follow_usb(sys.argv[2])
    elif sys.argv[1:] == ["serve"]:
        ThreadingHTTPServer(("127.0.0.1",18765),Origin).serve_forever()
    else:
        sys.exit("store.py configure | publish | serve | link USB_SERIAL")
