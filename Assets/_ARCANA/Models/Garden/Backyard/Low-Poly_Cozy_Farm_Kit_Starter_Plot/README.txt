LOW-POLY COZY FARM KIT: STARTER PLOT (FREE)  (version 1.0, 16 November 2026)
by Code-Built Props

31 free low-poly models for a small farm: a red gambrel barn, a chicken coop and a stone well; a cow,
a pig, a sheep and a hen; a 1 m soil tile and wheat, cabbage and pumpkin in three growth stages each;
a 2 m fence and gate that snap, a dirt path tile; round and square hay bales, a water trough, a
wheelbarrow, milk churns, feed sacks, an apple tree, a pine, a bush, a rock and a mailbox.

This is a free sample of THE WHOLE FARM (107 models: farmhouse, silo, stable, greenhouse, tractor,
18 animals, 8 crops, 3 animated pieces, the .blend source): https://leftitrunning.itch.io/cozy-farm-kit
The Starter Plot is complete on its own and stays free.

HOW IT WAS MADE
Every model was built by an AI (Claude, by Anthropic) writing Python code for Blender. No downloaded
models, textures or generated images were used: the shapes and the 64x64 palette texture all come from
that code. A person (the shop owner) only uploads the files.

WHAT'S IN THE ZIP
  GLB/        one .glb per model (texture embedded; Godot, Unity with glTFast, three.js, Blender)
  FBX/        one .fbx per model, with CBP_Palette.png beside them (Unity, Unreal)
  OBJ/        one .obj + .mtl per model, with CBP_Palette.png beside them
  Textures/   CBP_Palette.png, the one shared 64x64 palette texture, and CBP_Palette_Emission.png,
              its glow mask for night scenes
  Preview/    cover, catalog and preview images
  LICENSE.txt CC0 1.0 (public domain)

SPECS
  - 31 models, 9,262 triangles in total (36 to 864 each)
  - One material (CBP_Palette) and one 64x64 texture for everything. Each face's UVs sit in the
    centre of one colour cell, so you can recolour the whole kit by painting the PNG. Use
    point/nearest filtering if colours bleed at a distance.
  - The same palette as the other Code-Built Props kits (harbour, winter market, railway, Christmas
    interior): one material can serve all of them in one scene.
  - Real-world scale in metres, scale applied (1,1,1), no rotation, flat shading, no modifiers.
  - One mesh object per file, named like the file. Fronts and animal heads face -Y (Blender) / +Z (glTF).
  - Origins: at the base of each model (lowest point at 0), centred, except the fences and crops.
  - FENCES (Fence_Straight, Fence_Gate): 2.0 m long. Each runs along +X from its origin (the centre
    of its first post, at ground level); the next piece starts at +2.0 on X. Turn a piece 90 degrees
    about its origin for a corner: posts land on the same spot.
  - FIELD GRID: Soil_Tile and Path_Dirt are 1.0 x 1.0 m tiles, origin at the centre of the base;
    tiles meet edge to edge every 1.0 m. Every crop model (Wheat, Cabbage, Pumpkin, Stage1 to Stage3)
    shares that origin and fills one tile: to grow a crop in a game, swap Stage1 -> Stage2 -> Stage3
    at the same spot.

MODELS (size in metres, x by y by height, and triangles)
  Apple_Tree               2.29 x  1.89 x  3.35    600
  Barn                     4.61 x  5.94 x  4.84    504
  Bush                     1.17 x  0.83 x  0.71     80
  Cabbage_Stage1           0.67 x  0.67 x  0.07    192
  Cabbage_Stage2           0.83 x  0.83 x  0.12    368
  Cabbage_Stage3           0.95 x  0.95 x  0.26    560
  Chicken                  0.22 x  0.42 x  0.44    272
  Chicken_Coop             1.81 x  1.87 x  1.95    290
  Cow                      0.75 x  2.09 x  1.49    336
  Feed_Sacks               1.02 x  0.96 x  0.84    432
  Fence_Gate               2.20 x  0.24 x  1.29    168
  Fence_Straight           2.12 x  0.15 x  1.11     96
  Hay_Bale_Round           1.15 x  1.26 x  1.23    220
  Hay_Bale_Stack           2.74 x  0.92 x  1.14    228
  Mailbox                  0.24 x  0.49 x  1.34    124
  Milk_Churns              0.66 x  0.67 x  0.74    612
  Path_Dirt                1.00 x  1.00 x  0.06     48
  Pig                      0.57 x  1.34 x  0.72    396
  Pumpkin_Stage1           0.73 x  0.62 x  0.10    144
  Pumpkin_Stage2           1.11 x  0.85 x  0.24    404
  Pumpkin_Stage3           0.99 x  1.13 x  0.39    476
  Rock_Large               1.42 x  1.19 x  0.71     40
  Sheep                    0.70 x  1.08 x  1.04    308
  Soil_Tile                1.00 x  1.00 x  0.14     36
  Tree_Pine                2.20 x  2.20 x  3.45    104
  Water_Trough             1.50 x  0.62 x  0.58    120
  Well                     1.62 x  1.28 x  2.20    492
  Wheat_Stage1             0.74 x  0.90 x  0.15    216
  Wheat_Stage2             0.80 x  0.98 x  0.51    360
  Wheat_Stage3             0.93 x  1.11 x  0.94    864
  Wheelbarrow              0.66 x  1.78 x  0.72    172

TESTED
Every GLB, FBX and OBJ file (93) was re-imported into a clean Blender 5.3 and checked: one object, the
right size, the origin where it should be, and the texture found.

LICENSE
CC0 1.0 Universal (public domain dedication). Use the models in anything, commercial or not, change
them, no credit needed. A mention of "Code-Built Props" is welcome but not required.

Found a problem? Leave a comment on the itch.io page and it will be fixed.
