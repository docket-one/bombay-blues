# GFC players and pictures

Needs the Quaternius *Universal Base Characters [Standard]* zip (CC0) unpacked at `C:/Dev/gfc-src/characters`, Blender 5.2, and Python with numpy, scipy and Pillow.

1. `blender -b --python make_player.py -- <work folder>` slims the body, builds the suit, five hairstyles and the simple body for light and shadow, and writes `Footballer.fbx` with three levels of detail.
2. `python paint_suits.py <work folder> <pictures folder>` paints the fourteen suits.
3. `python make_pictures.py <pictures folder>` draws the threads of light (`silk.png`), the people in the stands (`crowd.png`) and the running screen (`screens.png`).
4. Copy `Footballer.fbx` and the pictures to `unity/Assets/BombayBlues/Art/Football`.
5. `python make_menu.py <pictures of both grounds> <pictures folder>` draws the badges, logo, menu back and ground tiles.
6. `python make_trailer.py <films>` cuts the opening trailer from three films of the game.
