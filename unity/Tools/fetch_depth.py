"""Fetch and verify the Android depth estimator. No third-party Python dependencies."""
from pathlib import Path
from tempfile import NamedTemporaryFile
import hashlib
import urllib.request

URL = "https://github.com/isl-org/MiDaS/releases/download/v2_1/model_opt.tflite"
SHA = "93d871071edff1218973ce25ee27ce95ccd20450c70a55e1b89efa3f5a772cdd"
DEST = Path(__file__).resolve().parents[1] / "Assets/Plugins/Android/BBBridge.androidlib/src/main/assets/bb_models/midas-small.tflite"

def valid(path):
    if not path.is_file() or path.stat().st_size != 66338288:
        return False
    digest = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1048576), b""):
            digest.update(chunk)
    return digest.hexdigest() == SHA

def fetch(path=DEST):
    if valid(path):
        return
    path.parent.mkdir(parents=True, exist_ok=True)
    print("Fetching MiDaS small (66.3 MB)")
    with NamedTemporaryFile(dir=path.parent, delete=False) as f:
        tmp = Path(f.name)
    try:
        with urllib.request.urlopen(URL, timeout=90) as response, tmp.open("wb") as f:
            for chunk in iter(lambda: response.read(1048576), b""):
                f.write(chunk)
                if f.tell() > 66338288:
                    raise ValueError("Oversized depth model")
        if not valid(tmp):
            raise ValueError("MiDaS checksum mismatch")
        tmp.replace(path)
    finally:
        if tmp.exists():
            tmp.unlink()

if __name__ == "__main__":
    fetch()
