"""Packs Gameplay Football's movements (public domain) for FootballMoves.cs.
python pack_football_moves.py <animations folder> <out.bytes>"""
import pathlib, struct, sys
JOINTS = 'body middle neck left_shoulder left_elbow right_shoulder right_elbow left_thigh left_knee left_ankle right_thigh right_knee right_ankle'.split()
def text(s):
    b = s.encode(); assert len(b) < 128; return bytes([len(b)]) + b
# Theirs: left +x, up +z, forward -y. Ours: right +x, up +y, forward +z.
point = lambda x, y, z: struct.pack('<3f', -x, z, -y)
root = pathlib.Path(sys.argv[1]); moves = []
for file in sorted(root.rglob('*.anim')):
    name = file.relative_to(root).with_suffix('').as_posix()
    if name.startswith('templates'): continue
    keys = {}
    for line in file.read_text(errors='replace').split('\n'):
        part = line.strip().split(',')
        size = {'player': 4, 'extension': 4}.get(part[0], 5 if part[0] in JOINTS else 0)
        if not size: continue
        body = part[2:] if part[0] == 'extension' else part[1:]
        body = [float(v) for v in body if v]
        keys[part[0]] = [body[i:i + size] for i in range(0, len(body) - size + 1, size)]
    # A joint with no keys never turns.
    for j in JOINTS:
        if j in keys and not keys[j]: keys[j] = [[0, 0, 0, 0, 1]]
    if any(j not in keys for j in JOINTS) or 'player' not in keys: print('left out', name); continue
    out = text(name) + struct.pack('<H', int(keys['player'][-1][0]))
    touch = keys.get('extension')
    out += struct.pack('<h', int(touch[0][0]) if touch else -1) + (point(*touch[0][1:]) if touch else point(0, 0, 0))
    out += struct.pack('<H', len(keys['player'])) + b''.join(struct.pack('<H', int(k[0])) + point(*k[1:]) for k in keys['player'])
    for j in JOINTS:
        out += struct.pack('<H', len(keys[j]))
        for t, x, y, z, w in keys[j]:
            n = max(1e-9, (x * x + y * y + z * z + w * w) ** .5)
            out += struct.pack('<H4h', int(t), *(int(round(v / n * 32767)) for v in (x, -z, y, w)))
    moves.append(out)
data = struct.pack('<2i', 0x314D4642, len(moves)) + b''.join(moves)
pathlib.Path(sys.argv[2]).write_bytes(data); print(len(moves), 'movements', len(data), 'bytes')
