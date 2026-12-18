"""Check a local Android export before deployment. Never touches phone data."""
import hashlib
import json
from pathlib import Path
import re
import zipfile
import store

def verify():
    apk = store.UNITY/"Builds/BombayBlues.apk"
    with zipfile.ZipFile(apk) as archive:
        names = set(archive.namelist())
        scenes = sorted(n for n in names if re.fullmatch(r"assets/bin/Data/level\d+", n))
        if scenes != ["assets/bin/Data/level0","assets/bin/Data/level1"]:
            raise ValueError(f"Expected Core and Home only. Found {scenes}")
        for name in names:
            if name.lower().endswith((".mp4",".bundle","midas-small.tflite")):
                raise ValueError(f"Optional content bundled in APK: {name}")
        config = json.loads(archive.read("assets/bb_store.json"))
        if config != json.loads(store.CONFIG.read_bytes()):
            raise ValueError("APK store origin or signing key mismatch")
        public = store.ser.load_der_public_key(store.base64.b64decode(config["publicKey"]))
        if public.public_numbers() != store.key().public_key().public_numbers():
            raise ValueError("Publisher signing key mismatch")
    catalog = store.decode(json.loads((store.ROOT/"catalog.json").read_bytes()))
    products = {a["id"]: a for a in catalog["apps"]}
    if set(products) != set(store.APPS) or len(products) != len(catalog["apps"]):
        raise ValueError("Unexpected catalogue entries")
    seen = set()
    for name,item in products.items():
        kinds = ["bundle"]
        if name=="mirror":
            kinds.append("depth")
        if name=="cinema":
            kinds.append("video")
        if [f["kind"] for f in item["files"]] != kinds:
            raise ValueError(f"Unexpected dependency in {name}")
        for f in item["files"]:
            digest=f["sha256"]
            if not re.fullmatch("[a-f0-9]{64}",digest):
                raise ValueError("Invalid object identifier")
            path=store.ROOT/"objects"/digest
            with path.open("rb") as stream:
                if path.stat().st_size!=f["bytes"] or hashlib.file_digest(stream,"sha256").hexdigest()!=digest:
                    raise ValueError("Object verification failed")
            seen.add(path)
    if products["mirror"]["files"][0]!=products["cinema"]["files"][0]:
        raise ValueError("Hall not shared")
    with apk.open("rb") as stream:
        return dict(apkBytes=apk.stat().st_size,sha256=hashlib.file_digest(stream,"sha256").hexdigest(),
                    scenes=scenes, revision=catalog["revision"], products=len(products),
                    uniqueObjects=len(seen),uniqueContentBytes=sum(p.stat().st_size for p in seen))

if __name__=="__main__":
    print(json.dumps(verify(),indent=2))
