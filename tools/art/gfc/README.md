# GFC players

Needs the Quaternius *Universal Base Characters [Standard]* zip (CC0) unpacked at `C:/Dev/gfc-src/characters`.

1. `python make_kits.py` draws the fourteen kits.
2. `blender -b --python make_player.py -- <folder for pictures>` slims the body, cuts the kit from it and writes `Footballer.fbx` with three levels of detail.
3. Copy `Footballer.fbx` and the kits to `unity/Assets/BombayBlues/Art/Football`.
