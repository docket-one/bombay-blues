"""Render all mockups with installed Chrome; all browser data stays in allowed paths."""
from pathlib import Path
import json, subprocess, struct, xml.etree.ElementTree as ET
ROOT=Path(__file__).resolve().parents[2]
M=ROOT/'design/mockups'; B=ROOT/'design/brand'
browser=next((p for p in [Path('C:/Program Files/Google/Chrome/Application/chrome.exe'),Path('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe')] if p.exists()),None)
if not browser: raise SystemExit('No local browser available')
entries=[(M/(s['name']+'.html'),s['width'],s['height']) for s in json.loads((M/'render-manifest.json').read_text())]
entries += [(B/'icon-preview.html',512,512),(M/'index.html',1600,2200)]
for source,w,h in entries:
    output=source.with_suffix('.png')
    args=[str(browser),'--headless','--no-sandbox','--disable-gpu','--disable-software-rasterizer','--no-first-run','--no-default-browser-check','--disable-background-networking','--hide-scrollbars','--allow-file-access-from-files',f'--user-data-dir={M/".render-profile"}',f'--screenshot={output}',f'--window-size={w},{h}','--force-device-scale-factor=1','--virtual-time-budget=1000',source.as_uri()]
    result=subprocess.run(args,capture_output=True,timeout=40)
    if not output.exists(): raise RuntimeError(result.stderr.decode(errors='replace'))
    data=output.read_bytes(); dims=struct.unpack('>II',data[16:24]); assert dims==(w,h),(source,dims)
    print(output.name, dims,flush=True)
for file in B.glob('*.svg'): ET.parse(file)
print('Verified SVG XML and PNG dimensions.')
