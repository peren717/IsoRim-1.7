# Model packs for IsoRim Waylith (for model authors)

A model pack gives buildings and items of the game or of another mod their own 3D model in IsoRim's 3D view. It is XML
and `.obj` files only: no code of your own. This page covers how to build the model, how to bind it, how to gate the
binding on IsoRim's version, and the two dev-mode tools that help: the **model binder** and the **coverage report**.

Things without a model are not broken: IsoRim raises their sprite into a solid shape ("raised sprite"), or keeps it flat.
A model is worth it for things players see often and whose raised sprite reads badly.

## Pack layout

```
MyModelPack/
  About/About.xml                  your mod; depends on and loads after Peren.IsoRim17 (and the mod whose things you model)
  1.7/Assemblies/IsoRimPackGate.dll   the patch class below (copy it from IsoRim's Tools/PackGate/ or from an export)
  Defs/MyPack_Models.xml           the ModelDefs, WITHOUT <thingDef>
  Patches/MyPack_Models.xml        adds each <thingDef> when IsoRim's Api is new enough
  Models/*.obj, *.mtl              the models and their materials
```

The model binder's export writes exactly this layout. IsoRim's VFE Medieval 2 pack is a full-size example.

## Making the model

### Units, axes, origin

| | Rule |
|---|---|
| Unit | 1 unit = 1 map cell. |
| Axes in Blender | +Z up, +Y north, +X east. Export OBJ with Blender's defaults (Forward -Z, Up Y, scale 1). In the file Y is up and -Z is north; IsoRim flips z on load. Don't change the export axes. |
| Origin | The centre of the whole footprint, on the ground (y = 0). A 2x1 thing has its origin on the line between its two cells. |
| Facing | Build the thing as it stands facing north (`Rot4.North`), matching the game's `*_north.png` seen from above. IsoRim turns it for the other facings (clockwise seen from above: north, east, south, west). Workbenches: the worker stands south (`interactionCellOffset (0,0,-1)`). |
| Footprint | X from -size.x/2 to +size.x/2, north-south from -size.z/2 to +size.z/2. Keep 0.04-0.07 clear at each edge so outlines of neighbours don't merge. |
| Ground | Nothing below y = 0 (it is flattened onto the ground). No bottom faces needed for things standing on the ground. |

Height references (walls default to 1.2 cells): bed 0.72, shelf 0.60, cryptosleep casket 0.60, tube television 1.40, tool
cabinet 1.70, comms console 2.42, wind turbine 3.19. Models don't follow the wall height unless they set `wallFit`.

### Mesh

- **Closed shells, normals outward.** The dark outline is a slightly grown copy of the shell drawn inside out; a face turned
  the wrong way has no outline there. IsoRim turns a closed model that is entirely inside out round by itself; open parts
  can't be fixed. In Blender: Recalculate Outside, Face Orientation all blue.
- **Thickness.** Give thin parts at least 0.02 thickness. The outline is 0.03 cells: details under about 0.04 vanish in it.
  A single sheet (zero thickness) gets no outline.
- **Coplanar faces flicker.** Lift a face that lies on another face of a different material by 0.003 along its normal.
- **Triangulate on export** (or use only triangles and convex quads): polygons are split as fans.
- `vn`, `o`, `g`, `s` are ignored: shading is flat per face. A file is one model; parts that move must be separate files.
- **Face budget** (triangles): 1x1 furniture 60-200, 2x1 to 3x2 things 150-350, large things up to about 800. More faces
  cost map-mesh space and read worse, not better.

### Style: big simple shapes

At play zoom a model is 30-100 pixels tall. Keep only what reads there: a clear silhouette and one or two colour zones per
part. Concept art is a guide to the silhouette, not a list of details. Cylinders: 6-10 sides. Normals are quantized to 26
directions, so give slopes a clear angle. Colours as vanilla: low saturation, two or three shades per part (1.0 / 0.8 /
0.62 of a base colour).

### Materials

The `.obj` names its `.mtl` files with `mtllib` (one or several lines, paths relative to the `.obj`). IsoRim reads `Kd`
(colour, 0-1 as it looks) and `map_Kd` (a texture by its game content path: the part after `Textures/`, no extension).
Everything else in the `.mtl` is ignored. Write the `.mtl` by hand: Blender writes absolute texture paths and linear colours.

- Tileable textures that come with IsoRim: `IsoRim/Swatches/` Wood, Stone, Metal, Fabric, Rock, Bark, Leaf, Soil, Solar,
  Glow, Flame. Each face draws its `Kd` colour, and the texture times `Kd` over it; players can switch textures off, so
  `Kd` alone must already be the right colour.
- IsoRim's block textures (`IsoRim/Walls/`: walls, natural rock, ore) are not for models. If you replace them:
  RockOreTop/RockOreSide.png: alpha is a mask, 1 = rock and outlines, 0.6 = nugget faces (the ore's second colour), never
  below 0.6; a file without alpha gives the one-colour look.
- Textured faces are drawn 0.004 cells out along their normal. A plain face 0.0025 to 0.0046 over a textured one would land on that
  layer and shimmer, so IsoRim moves it 0.006 further out when the model loads; nothing to do in the file. Closer than 0.0025 the
  textured face hides it. Faces of the same kind must not be exactly coplanar: no lift settles those.
- IsoRim's own materials are in its `Models/isorim.mtl` (stuff, metal, hull, glass, glow ...). To use them, ship a copy of
  that file next to your `.obj` (`mtllib isorim.mtl`) and never edit it. Own materials go in your own `.mtl` with your own
  prefix (`mypack_trim`).
- **Material name prefixes have a meaning:**

| Prefix | Effect |
|---|---|
| `stuff...` | Tinted by what the thing is made of; `{stuff}` in its texture path becomes Wood, Stone, Metal or Fabric. Use `stuff` / `stuff_dark` / `stuff_deep` for the body of things made of stuff. |
| `stuff_round...` | Api 52: as `stuff`, for a material with no texture on a baked model: lit by smooth normals, no light steps, so round things read round. Faces meeting at more than the smoothing crease keep a hard edge. |
| `sheet...` | Api 24: multiplied by the thing's second colour (`DrawColorTwo`), as the game tints the second-colour mask of its sprite: a bed's sheets in green, blue (medical), orange (prisoner) or yellow (slave), also for mod beds. Give it a light grey `Kd` (most other things' second colour is white). On an older IsoRim it simply keeps its `Kd`. |
| `glow...`, `flame...`, `ember...` | Unlit (screens, lamps, fire). |
| `leaf...`, `twig...` | Trees only (hidden / shown while bare). |

Names like `stuffing` or `glowing_rock` are caught by the prefixes too. Things not made of stuff: prefer fixed colours;
their `stuff*` faces take the colour of the main material in their cost list (steel grey, wood brown).

## Binding: `IsoRim.ModelDef`

```xml
<IsoRim.ModelDef>
  <defName>R3D_MyPack_Workbench</defName>   <!-- unique; R3D_<pack>_<thing> -->
  <model>Models/my_workbench.obj</model>    <!-- relative to the root of the mod that holds this def -->
  <builtFor>(3, 1)</builtFor>               <!-- the footprint the model was built for -->
</IsoRim.ModelDef>
```

`<thingDef>` (the ThingDef's defName, exact) is what binds it; in a pack the patch adds it (next section). Other ways to
match, in this order: `thingDef`, model rules (a pack's code names the ModelDef, Api 42; see "Models by rule" below),
`graphicPath` (every thing drawn with that texture path), `thingCategory`, `match` (words
of the defName), `fallback`. With two `thingDef` entries for one thing, the def loaded later wins: load your pack after the
mod that already has one. `thingCategory`, `match` and `fallback` skip a thing whose graphic links to its neighbours
(`linkType`: conduits, fences, linked pipes) unless the entry is made for runs (`alongRun`, `linked` or `shape` Tube);
bind such a thing with `thingDef` (or a model rule or `graphicPath`).

Common fields:

| Field | Default | Meaning |
|---|---|---|
| `model` | | The `.obj` file. `models` (a list): variants, each thing keeps one |
| `builtFor` | (0, 0) | Footprint (x, z) the model was built for. On a thing of another size it is stretched to fit; turned a quarter turn if its long side runs the other way. Always fill it in |
| `offset` | (0, 0, 0) | Move in model space (cells; turns with the thing). y lifts it |
| `rotation` | 0 | Extra turn in degrees, clockwise seen from above (e.g. 180 for a model built facing south) |
| `rotationByFacing` | | Api 6: one more turn per facing (north, east, south, west), for things whose game sprite for one facing is another's |
| `scale` | 1 | Uniform size |
| `surfaceHeight` | -1 | Where a lying pawn or things placed on it rest (shelves; work tables and tables, i.e. defs with a `surfaceType`, carry items and bill ingredients here; 0 = no top, items stay on the ground, e.g. a campfire); -1 = top of the model. `seatHeight`, `beddingTop` for seats and beds |
| `barAt` | | Api 36: where the thing's fillable bars (a charge or fuel gauge drawn with `GenDraw.DrawFillableBar`) sit: one point `(x, height, z)`, model space facing north, turned and fitted with the model; the bar is centred there, flat, its size and orientation as the game or mod gives it. Unset: where the game puts it, on the model's top (`barHeight` for a progress bar's height) |
| `barScale` | (1, 1) | Api 36: those bars resized, `(length, thickness)` in the bar's own frame (follows its rotation); margin scaled by the smaller factor. The background drawn is size + margin per side |
| `slots` | | Api 28: one entry per sleeping slot, in the game's slot order: `<li><height>1.25</height></li>` is that slot's surface height (like `surfaceHeight`; -1 keeps it). For stacked beds (a bunk bed mod's levels): each sleeper lies on their own level. Missing or too short: `surfaceHeight` |
| `itemShelves`, `itemTopWidth`, `itemTopForward` | | Api 82, storage buildings (shelves, racks): the boards under the top that stored items also stand on, lowest first: `<li><height>0.14</height></li>` (model units before the fit, like `surfaceHeight`). The items of a cell are split evenly over the boards and the top (the upper ones take the extra; one item: the top) and stand in rows along the building's long side, each cell's items inside that cell's share. Optional per board: `<width>` (the row's length, centred; default the whole building) and `<forward>` (the row moved toward the front); for the top: `itemTopWidth`, `itemTopForward`. An item's centre never leaves its own cell. A style def (`style`) has only its own list. No list: all on the top, as before. See "Items on a shelf's boards" below (Api part 60) |
| `wallMounted`, `mountHeight` | false, -1 | Hung on the wall the thing faces. Build it in the cell in front of the wall, against the wall at z = +0.5 (north) |
| `wallFit` | 0 | The model was built for walls this tall; its height follows the wall height setting |
| `cutaway` | Auto | Api 20: whether the cut-away lowers this wall: `Auto` (built walls, low walls included), `Never` (e.g. a half wall that keeps its window), `Always` (also a block IsoRim would not count as a wall). Walls only; see `Docs/Api.md` |
| `overArt` | false | Items: drawn with the model even while items use the game's art (the default; needs the option "3D raw materials") |
| `layFlat` | false | Items built as held: tipped onto their side on the ground |
| `outline`, `outlineMinSize` | 1, 0 | Outline strength (0: none); pieces smaller than `outlineMinSize` get none |
| `groundShadow` | true | Soft shading on the ground under it |
| `height` | -1 | With no model: height of the automatic shape (the raised sprite) or of a `Box`, or thickness of a `Tube`, in cells; -1 lets the mod decide |
| `flat` | false | Keeps the thing as a flat sprite |
| `shape` | None | (Api 52) A shape in place of a model file: `Card` or `Box`, see [Shapes without a model](#shapes-without-a-model-api-52); (Api 58) `Tube` |
| `tubeColor` | from the atlas | (Api 58) `Tube`: its colour |
| `boxFaces` | none | (Api 52) `Box`: what each face shows; a side not listed shows its sprite |
| `topInset` | 0 | (Api 52) `Box`: how far in the top is drawn from the sides, in cells (a tapered top) |
| `raisedOutline` | 0 | (Api 52) With no model and no shape: how bold an outline the raised sprite gets; 0 none |
| `byAppearance`, `byState`, `byStyle` | | Other models by stuff look (Planks, Bricks ...), by an addon's state (Api 6), by Ideology style |
| `holdAsBuilt`, `carryStand`, `carryLean`, `bakedItem` | | Weapons: held as built, carried standing in front of the figure, an item with its own drawing baked as its model (Api 54, Docs/Api.md part 38) |
| `aged` | 0 | Api 15: drawn old and rusty |
| `immatureModels`, `immatureHide` | | Api 24, plants: the young stage, drawn while the plant is not yet harvestable (as the game's `immatureGraphic`, growth up to `harvestMinGrowth`). `immatureModels`: own models, one per variant of `models` (same order). `immatureHide`: material names left out of the young stage, e.g. the produce; with no `immatureModels` the young stage is the mature model without them. `growthScale` still shrinks it |
| `geneDef`, `geneAnchor`, `geneTint`, `geneBuilds`, `geneTuck`, `geneHidesHair`, `geneTintsHead` | | Api 35: a gene part on 3D people instead of a thing; see "Gene parts" below |
| `hairDef`, `beardDef` | | Api 78: your model for a hairstyle (a HairDef defName) or a beard style (a BeardDef defName) on 3D people instead of a thing; see "Hair and beard models" below |
| `spinModel`, `spinSpeed`, `spinAlways`, `spinMote` | | A part turned every frame over the body (upright about the model's origin): `spinSpeed` degrees a second while powered (always with `spinAlways`, Api 55); the game's mote for it left out in 3D |
| `spinPivot`, `spinAxis`, `spinSource`, `spinDips` | (0,0,0), (0,1,0), Power, false | Api 79: the spin part on an axle through a pivot (model space), never stretched; turned by power, by the share of full power output, by the vanilla watermill's own angle, or by an addon's angle; its lowest point kept under the ground; see "Spinning parts" below |
| `hoverHeight`, `hoverBob` | 0 | Api 32, animals and mechs: the figure floats this many cells over the ground (times its size) while up and about, drifting up and down by `hoverBob`; downed, dead or lying it settles onto the ground (Api part 21) |
| `slither`, `slitherWave` | 0 | Api 81, legless animals: while it moves the body bends side to side in a wave from the head (still) to the tail (`slither`: the reach there, model units), one wave per stride walked; `slitherWave` the wavelength along the body (0: the model's length) (Api part 59) |

Doors (`doorLeafModel`, ...), turrets (`topModel`), animals, mechs and many special parts have their own fields; see the
comments in IsoRim's `Source/Models.cs` and `Docs/Api.md`.

Examples:

```xml
<!-- An item (1x1), drawn with its model also while items use the game's art -->
<IsoRim.ModelDef>
  <defName>R3D_MyPack_Gizmo</defName>
  <model>Models/my_gizmo.obj</model>
  <builtFor>(1, 1)</builtFor>
  <overArt>true</overArt>
</IsoRim.ModelDef>

<!-- A wall lamp -->
<IsoRim.ModelDef>
  <defName>R3D_MyPack_WallLamp</defName>
  <model>Models/my_wall_lamp.obj</model>
  <builtFor>(1, 1)</builtFor>
  <wallMounted>true</wallMounted>
</IsoRim.ModelDef>

<!-- A crop (Api 24 fields: gate them, see below): two variants; young = the same plants without the fruit -->
<IsoRim.ModelDef>
  <defName>R3D_MyPack_Pepper</defName>
  <models>
    <li>Models/my_pepper_1.obj</li>
    <li>Models/my_pepper_2.obj</li>
  </models>
  <randomRotation>true</randomRotation>
  <growthScale>true</growthScale>
  <immatureHide>
    <li>mypack_pepper_fruit</li>
  </immatureHide>
</IsoRim.ModelDef>
```

## Shapes without a model (Api 52)

For things nobody has made a model for. No `model`; the thing's own sprite does the work, so its stuff colour, facings and
random variants come along, and a pack needs no `Models/` folder.

- **Raised** is no `shape`: a def with no model and `height`, `offset`, `groundShadow`, `raisedOutline`. It is the automatic
  look, adjusted, so it works on any IsoRim (`height` always; the rest from Api 52). Walls, linked things and things the game
  draws every frame have no raised form.
- **`Card`**: the sprite stood up in the middle of the footprint, facing the camera. `scale` sizes it, `offset` moves it; empty rows
  under the paint go below the ground. No thickness; a building's art may be top-down, so it suits towers, signs, tall things.
- **`Box`**: a box of the footprint, `height` tall (default 0.6), `scale` sizing it. Set `builtFor` to the thing's size.
  Faces turn with the box. Its plain faces take the sprite's mean colour, which also shows through see-through pixels. Buildings only.

- **`Tube`** (Api 58): a low linked thing (a conduit, a pipe) as a tube along the sides its sprite joins, as thick as its atlas's pipe and in its colour
  unless `height` or `tubeColor` say otherwise. Set `groundShadow` false. See Docs/Api.md part 41.

```xml
<IsoRim.ModelDef>
  <defName>R3D_MyPack_Press</defName>
  <thingDef>Press</thingDef>
  <shape>Box</shape>
  <height>0.8</height>
  <builtFor>(2, 1)</builtFor>
  <topInset>0.1</topInset>
  <boxFaces>
    <li><side>North</side><look>Edge</look></li>
    <li><side>West</side><look>SpriteEast</look><mirror>true</mirror></li>
    <li><side>Top</side><look>None</look></li>
  </boxFaces>
</IsoRim.ModelDef>
```

`side` is `Top`, `North`, `East`, `South` or `West`. `look`:

| Look | The face shows |
|---|---|
| `Sprite` | The sprite the thing shows now, whole (its empty margin left out). The default |
| `SpriteNorth`, `SpriteEast`, `SpriteSouth`, `SpriteWest` | The sprite of that facing (Graphic_Multi) |
| `Edge` | Sides only: a strip of the sprite from that side, stretched up the face, like a raised sprite's sides |
| `MeanColour` | The sprite's mean colour |
| `None` | Left open: the box gets thin walls and a dark inside |

`mirror` flips the sprite left to right. Gate these fields on Api 52 (the binder's export does): an older IsoRim leaves the thing as it is.
Per-frame overlays (power icons, fuel bars, glows) stay where the game draws them.

## Gating on IsoRim's version

Keep the ModelDefs in `Defs/` **without** `<thingDef>` (IsoRim skips an entry that names no thing) and let a patch add the
binding only when IsoRim's `Api.Version` is new enough for the fields the entry uses. An entry with only base fields
(those without a number below):

```xml
<Patch>
  <Operation Class="IsoRimPackGate.PatchOperation_IfIsoRimApi">
    <minVersion>2</minVersion>
    <apply Class="PatchOperationAdd">
      <xpath>/Defs/IsoRim.ModelDef[defName="R3D_MyPack_Workbench"]</xpath>
      <value><thingDef>MyMod_Workbench</thingDef></value>
    </apply>
  </Operation>
</Patch>
```

`IsoRimPackGate.dll` (in your `1.7/Assemblies`) holds that class. It needs no reference to IsoRim and does nothing when
IsoRim is missing or older than `minVersion`, so the pack loads either way. Every pack ships the same file; its source is in
IsoRim's `Tools/PackGate/`. A pack with code of its own may use its own copy of the class instead (the VFE Medieval 2 pack
does).

**Newer fields go into the patch too, never into `Defs/`.** An IsoRim older than a field doesn't know it, and a field it
doesn't know in `Defs/` is an XML error. Put the fields that need more than version 2 into the same `<value>` as
`<thingDef>`, and gate it on the highest version among them; an older IsoRim then leaves the thing as it is (no error, no
half-set model), a new enough one gets the whole entry:

```xml
<Operation Class="IsoRimPackGate.PatchOperation_IfIsoRimApi">
  <minVersion>20</minVersion>
  <apply Class="PatchOperationAdd">
    <xpath>/Defs/IsoRim.ModelDef[defName="R3D_MyPack_Tank"]</xpath>
    <value>
      <thingDef>MyMod_Tank</thingDef>
      <rotationByFacing>
        <li>0</li>
        <li>90</li>
        <li>0</li>
        <li>0</li>
      </rotationByFacing>
      <cutaway>Never</cutaway>
    </value>
  </apply>
</Operation>
```

`minVersion` by field: base fields and the plain binding 2; `hackedGlowOff`, `deadBellyUp`, `legFromHip`, `legLift`,
`legYaw` 5; `rotationByFacing`, `byState`, `style`, `crownTop`, `doorLeafRise` 6; `wallTop` 11; `backHeight` 13; wing
fields 14 (`wingsInFlightOnly` 80, Api part 58); `slither`, `slitherWave` 81 (a legless animal slithering, Api part 59); `itemShelves`, `itemTopWidth`, `itemTopForward` 82 (items on a shelf's boards, below; Api part 60); `aged` 15; `graphicPath` 16; `doorLeafGather` 18; `cutaway` 20; `immatureModels`, `immatureHide` 24; alien packs
(`IsoRim.AlienModelDef`, `ApparelModelDef.aliens`) 25; `bobByState` 27; `slots` 28; any binding of a multi-cell supported door (not the
game's `Building_MultiTileDoor`) 29, which draws it from its models (Api part 18); `glassTint`, `glassOpacity`, `glassGlow`
and a door's `glassModel` 30 (Api part 19); `topThroughRoof`, `roofModel` 31 (Api part 20); `hoverHeight`, `hoverBob` 32 (Api part 21); `geneDef` and the other gene fields 35 (Api part 24); `hairDef`, `beardDef` 78 (hair and beard models, below; Api part 56); `barAt`, `barScale` 36 (Api part M); `femaleModel`, `femaleModels`, `femaleLegModel`, `femaleWingModel` 38 (female animals, below); `byGraphic` 39 (models by runtime sprite, below); `byBodyGraphic` 65 (animals by body graphic, below); `ApparelModelDef.shown` 43 (when a held shield's model shows: `Default`, `Weapon`, `Always`; Api part 3); `ApparelModelDef.byStyle` 56 (worn models by style; Api part 40); `bodyModels` in a `byStyle` entry 57 (worn style models per body type; Api part 40). The highest one used counts.

## Models by runtime sprite (byGraphic)

Some mods pick a thing's sprite while the game runs: a conveyor piece shows a straight belt, a turn, a merger or a
splitter by what is next to it; a hopper lights up for input or output. Give its ModelDef one `byGraphic` entry per
sprite (IsoRim Api 39): the thing's current `Graphic.path` picks the model, and the block is rebuilt when it changes.

```xml
<IsoRim.ModelDef>
  <defName>R3D_MyBelt</defName>
  <thingDef>MyMod_Belt</thingDef>
  <model>Models/my_belt.obj</model>                  <!-- no match: this one -->
  <surfaceHeight>0.22</surfaceHeight>               <!-- where items it carries ride -->
  <byGraphic>
    <li><path>Things/Building/Belts/BeltTurnLeft_north</path><model>Models/my_belt_turn_left.obj</model></li>
    <li><path>Things/Building/Belts/BeltTurnLeft_east</path><model>Models/my_belt_turn_left.obj</model><yaw>90</yaw></li>
    <li><path>Things/Building/Belts/BeltSplitter_EastWest</path><prefix>true</prefix><model>Models/my_split_t.obj</model><yaw>90</yaw></li>
  </byGraphic>
</IsoRim.ModelDef>
```

- `path` is the full texture path the mod gives the graphic (no `_north` suffix of a Graphic_Multi). `prefix`: every path
  that starts with it (a suffix that flips while the thing works then does not rebuild anything).
- `facing` (North, East, South, West) limits an entry to things facing that way: when one sprite path stands for pieces that differ by the thing's facing (a 2-output splitter's sprite names its outputs, the belt's facing says which side feeds it), give one entry per facing.
- Build each model facing north as the north sprite. A Graphic_Multi sprite's model turns with the thing; a single sprite
  (Graphic_Single) is drawn north-up, as the game draws it, so one OBJ with a `yaw` per sprite covers sprites that are the
  same piece in other directions.
- While the model stands in, the mod's own per-frame drawing of the sprite is left out; items it carries are still drawn.
- Add the field through `PatchOperation_IfIsoRimApi` with `minVersion` 39 so older IsoRim keeps `model`.

## Models by rule (code, Api 42)

When the things to model are only known at load (another mod generates or patches them, or maps a whole family of defs to
a few looks), a pack with a DLL can name the ModelDef per thing in code instead of writing one `thingDef` entry each.

1. Put the ModelDefs in `Defs/` as usual, **without** `thingDef` (their model files are found from your mod's folder):

```xml
<IsoRim.ModelDef>
  <defName>R3D_MyPack_Crate</defName>
  <stackModels>
    <li>Models/my_crate_a.obj</li>
    <li>Models/my_crate_b.obj</li>
    <li>Models/my_crate_c.obj</li>
  </stackModels>
  <overArt>true</overArt>
</IsoRim.ModelDef>
```

2. Register a rule in your `Mod` constructor, after checking the version:

```csharp
public MyPackMod(ModContentPack content) : base(content)
{
    int v;
    try { v = IsoRim.Api.Version; } catch (Exception) { v = 0; }
    if (v >= 42) { AddRules(); }
}

[MethodImpl(MethodImplOptions.NoInlining)]
private static void AddRules()
{
    IsoRim.Api.AddModelRule(new Func<ThingDef, string>(Rule));
}

private static string Rule(ThingDef def)
{
    return def.defName.StartsWith("OtherMod_Crate") ? "R3D_MyPack_Crate" : null;   // ModelDef defName or null
}
```

- IsoRim asks the rule once per ThingDef that has **no `thingDef` entry**, at startup, after the `thingDef` entries and
  before `graphicPath`, `thingCategory`, `match` and `fallback`. A `thingDef` entry (yours or anyone's) always wins.
- The named ModelDef is bound exactly as if its `thingDef` named that thing: stack models, `byGraphic`, colours and all
  other fields work as usual. One ModelDef can serve many things.
- Several rules (from several mods) are asked in load order; the first that names a real ModelDef wins. Return null to pass.
- A ModelDef with a `thingDef` of its own still binds that thing as usual and can also be named by rules (a template entry
  whose `thingDef` names no loaded thing simply binds nothing itself).
- A rule that throws is logged once and passes; a misspelt ModelDef name is warned about once. Check Player.log after
  changing a rule.
- Only `System.Func<ThingDef, string>` is used, so the pack loads on an older IsoRim (version below 42): there the rule is
  not registered and the things keep their old look. Keep the call in its own `NoInlining` method as above.

## Female animals

Some animals look different by gender (the game gives them a female texture, `femaleGraphicData` in a life stage). Give
the animal's ModelDef her own body with `femaleModel` (or `femaleModels` for several variants; each animal keeps the same
one, as with `models`). A female is then drawn with it everywhere: walking, asleep, downed, as a corpse, flying, carried.
Males, genderless animals and entries without it stay as before; keep `model` set for the males. `femaleLegModel` and
`femaleWingModel` give her own legs and wings (unset: `legModel`, `wingModel`). Hips (`legs`), wing hinges (`wings`),
`legLength`, `scale` and the other fields are shared, so build her on the same hips and hinges. Needs Api 38: add the
fields by gated patch (`minVersion` 38).

```xml
<Operation Class="MyPack.PatchOperation_IfIsoRimApi">
  <minVersion>38</minVersion>
  <apply Class="PatchOperationAdd">
    <xpath>/Defs/IsoRim.ModelDef[defName="R3D_MyPack_Elk"]</xpath>
    <value>
      <femaleModel>Models/my_elk_female.obj</femaleModel>   <!-- no antlers -->
    </value>
  </apply>
</Operation>
```

## Animals by body graphic

The game draws an animal from one of several sprites: its life stage's, her `femaleGraphicData`, or one of the kind's
`alternateGraphics` (a horse's six coats). `byBodyGraphic` follows that sprite: the first entry whose `path` matches the
sprite's texture path (or its last whole segments: `Horse3`, `Deer/DeerBaby`) gives that animal its `model`, `legModel`,
`wingModel`, `texture` (replaces the body's own textures) and/or `tint` (as `tintFromGraphic`); what an entry leaves unset
stays as before. So a young tom drawn by the game as a hen can use the hen's model, a fawn the doe's model with a spotted
texture. Needs Api 65 (gated patch, `minVersion` 65); details in Api.md part 44.

```xml
<byBodyGraphic>
  <li><path>Turkey/TurkeyHen</path><model>Models/my_turkey_hen.obj</model></li>
  <li><path>Horse3</path><tint>(150,110,80)</tint></li>
</byBodyGraphic>
```

## Gene parts

Api 35: a ModelDef with `geneDef` (a GeneDef defName) instead of `thingDef` draws its model on 3D people with that gene
(active), merged into the head or body like hair and clothes. Build it in figure space, on IsoRim's own figure
(`Models/person_head.obj`, `person_<build>_upper/_lower.obj`: one unit = one cell, +y up, the face at -z as loaded, an adult of
size 1), placed where it belongs as built.

```xml
<IsoRim.ModelDef>
  <defName>MyPack_Gene_FloppyEars</defName>
  <geneDef>Ears_Floppy</geneDef>
  <model>Models/floppy_ears.obj</model>
  <geneAnchor>Head</geneAnchor>   <!-- Head, UpperBody, LowerBody (fur: left out under clothing), LowerBack (tails) -->
  <geneTint>Skin</geneTint>       <!-- stuff* faces in the skin or hair colour, or None -->
</IsoRim.ModelDef>
```

- `geneBuilds`: `<li><build>Fat</build><model>Models/x_fat.obj</model></li>` per build (Male, Female, Thin, Fat, Hulk).
- `geneTuck`: head parts hidden where the game hides hair and tucked into headgear like hair; `geneHidesHair`: the hair
  is left out; `geneTintsHead`: the head takes this part's tint. Several ModelDefs may name one gene.
- Gate the whole entry: an older IsoRim does not know `geneDef` (keep the ModelDef without it and add `geneDef` by patch
  with `minVersion` 35). The setting "3D gene parts" turns all gene parts off.
- A mod that draws gene parts itself makes IsoRim leave them out with `IsoRim.GenePartsYieldDef` (by packageId or
  Workshop id; these genes, all, or all but some) or `Api.YieldGeneParts`; see `Docs/Api.md` part 24. Put a yield def in a
  folder loaded only with IsoRim 35 or newer (an older IsoRim does not know the def type).

## Hair and beard models

Api 78: a ModelDef with `hairDef` (a HairDef defName) or `beardDef` (a BeardDef defName) instead of `thingDef` is your model
for that style on 3D people. It replaces the part IsoRim would pick for the style (for a vanilla style too) and is drawn
exactly as IsoRim's own hair or beard part is; nothing else changes.

```xml
<!-- Defs/MyPack_Hair.xml: the def without the field (an IsoRim older than 78 does not know it) -->
<Defs>
  <IsoRim.ModelDef>
    <defName>MyPack_Hair_Braids</defName>
    <model>Models/hair_braids.obj</model>
  </IsoRim.ModelDef>
</Defs>

<!-- Patches/MyPack_Hair.xml: the binding, only on IsoRim 78 or newer -->
<Patch>
  <Operation Class="IsoRimPackGate.PatchOperation_IfIsoRimApi">
    <minVersion>78</minVersion>
    <apply Class="PatchOperationAdd">
      <xpath>/Defs/IsoRim.ModelDef[defName="MyPack_Hair_Braids"]</xpath>
      <value><hairDef>SomeMod_Braids</hairDef></value>   <!-- a HairDef defName; or <beardDef>SomeMod_LongBeard</beardDef> -->
    </apply>
  </Operation>
</Patch>
```

On an IsoRim older than 78 the patch does nothing and the def, naming no style, is skipped: the style keeps IsoRim's own
part and nothing is logged. `IsoRimPackGate.dll` is the file every pack ships (see "Gating on IsoRim's version").

- **Template:** start from a copy of one of IsoRim's own parts, `Models/person_hair_*.obj` or `Models/person_beard_*.obj`
  (e.g. `person_hair_long.obj`, `person_beard_full.obj`), and build on `Models/person_head.obj`. Your model is used in the
  same space and fit, as built: one unit = one cell, +y up, the face at -z as loaded, an adult of size 1, the head between
  y 0.745 and 1.25 round (0, 1.0, 0). Keep the faces wound as in IsoRim's files.
- **Placement:** with the head: widened or narrowed with the head type as IsoRim's hair is, scaled with the figure
  (children), lying, in bed and dead as the head is.
- **Colour:** faces whose material name starts with `stuff` take the person's hair colour; other faces keep their own
  colour (a ribbon, a bead), and textured faces (Api 75) are drawn with their texture, both as on any figure part.
- **Shown and hidden** by the game's own rules, as any hair or beard: under headgear that hides it, with a bound hat's
  `hides` / `shows`, under a gene part with `geneHidesHair`. Shown together with headgear (the option "hair under hats",
  beards under helmets) it is tucked inside the headgear like IsoRim's own hair; nothing to set.
- **Styles the game draws nothing for** (`noGraphic` on the style: vanilla's `Bald` and `NoBeard`) get no model: a
  binding to one is skipped, so bald and beardless people stay so. `Shaved`, `Stubble` and the like are drawn by the game
  and can be bound.
- **One model per style.** No variants per build or head type, no second part, no options. Of two ModelDefs naming one
  style the later one in load order wins (as with `thingDef`). A ModelDef may name both a `hairDef` and a `beardDef` (the
  same model for both); `thingDef` or `geneDef` in the same def keep working on their own, as they do next to
  `geneDef`, but give each binding its own def.
- **Skipped without a message** (the style keeps IsoRim's own part): a style from a mod that is not loaded; a def with
  no `model` (`models` is not read here); a def a patch adds whole (it has no mod folder of its own, so its file cannot
  be found: keep the def in `Defs/` and add only the field by patch, as above). A model file that cannot be read is
  skipped too (with the usual dev-mode warning for the file), and such a def does not win over an earlier def that binds
  the style with a readable file: that one stays.
- **Races:** on a race whose alien pack says `hair` `IsoRim` the bound model is used as on people; `Card` and `None`
  keep theirs. A ghoul's own head and hair are unchanged.
- Never put `hairDef` / `beardDef` into `Defs/`: an older IsoRim does not know the fields (an XML error). Always the
  two files above.

## Items on a shelf's boards

Api 82: a storage building (a shelf, a rack: the game's `Building_Storage`) shows the items stored in each of its cells
on its boards and its top, not all on the top. List the boards below the top, lowest first; the top is `surfaceHeight`:

```xml
<IsoRim.ModelDef>
  <defName>R3D_MyRack</defName>
  <thingDef>MyMod_Rack</thingDef>
  <model>Models/my_rack.obj</model>
  <surfaceHeight>1.10</surfaceHeight>
  <itemShelves>
    <li><height>0.15</height></li>
    <li><height>0.62</height></li>
  </itemShelves>
</IsoRim.ModelDef>
```

The items of a cell (as many as the game lets the building hold there) are split evenly over the tiers, the upper ones
taking the extra, and on each tier they stand in a row along the building's long side, from the left as seen from its
front. Measure each board's top in the OBJ (model units, y up) and list the boards lowest first, each below the top
(IsoRim warns once per def otherwise). Leave about the height of what the building stores between a board and the one
above it: an item taller than the gap sticks through the board above. `width` and `forward` per board (and
`itemTopWidth`, `itemTopForward` for the top) shorten a row or move it toward the front, for a board that does not span
the building or a stepped rack; an item's centre never leaves its own cell, so a row longer than the building or moved
far stops at the cell's edge. On a building of three or more cells a row shorter than the building does the same in the
end cells (the row is centred, so their shares of it lie over the middle cells), and the items of an end cell that stop
at that edge stand on one spot.

- **Styles.** A style model inside the def (`byStyle`) shares the def's boards. A style def of its own (`style`, a
  separate ModelDef for one style of a thing) is another model: give it its own `itemShelves` if its model has boards.
  Without a list of its own it has none, whatever the thing's own def lists, and its items lie on its top as before.
- **Only for buildings whose items the game lays out.** On a building with `itemShelves` IsoRim's row replaces the
  game's own place of each item (across the ground; the game's height value is kept) and also what another mod's own
  patch of the game's item centre worked out before IsoRim's ran, for every reader of the item's centre while the 3D
  view is on; a patch of another mod that runs after IsoRim's can still move the item again. Do not add the list to a
  building whose own mod places or draws its stored items itself (a storage framework's shelves).
- On an IsoRim older than 82 the fields are unknown (an XML error in `Defs/`), so add them by patch behind `minVersion`
  82 (above); without them all items lie on the top.

## Spinning parts

Api 79: a wheel, a fan or a rotor that turns about any axle. Build the part as its own OBJ **in the model's space** (the same
origin and facing as `model`, where it sits on the model), give the axle with `spinPivot` and `spinAxis`, and say what
turns it with `spinSource`. On an IsoRim older than 79 the fields are unknown (an XML error in `Defs/`), so add them by
patch, as for hair (the def in `Defs/` names no thing until the patch binds it):

```xml
<!-- Defs/MyPack_Mill.xml: the def without the Api 79 fields -->
<Defs>
  <IsoRim.ModelDef>
    <defName>MyPack_Mill</defName>
    <model>Models/mill.obj</model>
    <spinModel>Models/mill_wheel.obj</spinModel>
  </IsoRim.ModelDef>
</Defs>

<!-- Patches/MyPack_Mill.xml: the binding, only on IsoRim 79 or newer -->
<Patch>
  <Operation Class="IsoRimPackGate.PatchOperation_IfIsoRimApi">
    <minVersion>79</minVersion>
    <apply Class="PatchOperationAdd">
      <xpath>/Defs/IsoRim.ModelDef[defName="MyPack_Mill"]</xpath>
      <value>
        <thingDef>SomeMod_Mill</thingDef>
        <spinPivot>(0, 1.2, 2.36)</spinPivot>   <!-- z 2.36: copied from RimWorld CompPowerPlantWater.BladeOffset -->
        <spinAxis>(0, 0, 1)</spinAxis>
        <spinSource>PowerOutput</spinSource>
        <spinSpeed>60</spinSpeed>
        <spinDips>true</spinDips>
      </value>
    </apply>
  </Operation>
</Patch>
```

- **`spinSource`:** `Power` (default: `spinSpeed` while powered, always with `spinAlways`), `PowerOutput` (`spinSpeed` times
  the share of its full output the thing makes now), `WatermillAngle` (the angle vanilla's watermill keeps; for a thing with
  `CompPowerPlantWater`; the 3D wheel turns as a real wheel in the river, its bottom moving with the flow, where vanilla's
  flat top-down blades show no direction). Any other value is warned at load and the part stands. A mod with its own
  angle (its own comp) answers in C# with `Api.AddSpinAngle` (Docs/Api.md part 57).
- **Never stretched:** the pivot moves with the model's fit and `wallFit`, the part keeps `scale`. With `spinDips` the
  pivot never rises so far that the part's lowest point leaves the ground (water).
- **Below the ground:** a part that reaches below the ground or water is hidden there by the ground itself; nothing to set.
- **Model:** big simple pieces, as any model; a part on an axle may reach below the ground (its outline is built all round).
- The vanilla watermill (`Models/watermill_wheel.obj` in IsoRim) is a worked example.

## Alien packs

Humanlike races from other mods (Humanoid Alien Races and the like) are drawn as flat cards in IsoRim's 3D view. An **alien
pack** makes one a 3D figure (IsoRim Api 25). It is XML and `.obj` files like a model pack, plus the shared
`IsoRimPackGate.dll`. Players can still keep any race flat with the setting **Keep as paper**.

An alien pack gives each race an `IsoRim.AlienModelDef` with one of three figures:

| `figure` | What it draws |
|---|---|
| `Human` | IsoRim's human figure, placed for the race: its size, head size and head offset are measured from the game (HAR's `customDrawSize`, `customHeadDrawSize`, `headOffset`); IsoRim's clothes, hats, hair and eyes as on people. For races close to humans. |
| `Own` | The pack's own body (upper and lower) and head models, with named anchors and fits so IsoRim's clothes, hats, hair, eyes, weapons and other mods' attachments land on them. |
| `Card` | A flat card (also what every race without a pack gets). |

The race's own HAR body addons (ears, tails, horns, hair drawn as an addon) are drawn as cards of their sprites on a 3D race
(with HAR's offsets, colours and conditions: a hat hides ears that HAR hides). A pack can give one a model or hide it.

The def type is new in Api 25, so the whole pack is added by a gated patch (the defs themselves cannot be in `Defs/`). A def
a patch adds has no mod of its own: name your mod in `modPackageId` so IsoRim finds the model files.

```
MyAlienPack/
  About/About.xml                     loads after IsoRim (Peren.IsoRim17), HAR and the race mod
  1.7/Assemblies/IsoRimPackGate.dll   the shared gate (IsoRim's Tools/PackGate/)
  Patches/MyAlienPack.xml              the AlienModelDefs (and alien apparel bindings), gated on minVersion 25
  Models/*.obj, *.mtl                 Own races: body, head, addon and apparel models
```

A full example (one `Human` race, one `Own` race with a tail model, a race-only hat):

```xml
<Patch>
  <Operation Class="IsoRimPackGate.PatchOperation_IfIsoRimApi">
    <minVersion>25</minVersion>
    <apply Class="PatchOperationAdd">
      <xpath>/Defs</xpath>
      <value>
        <IsoRim.AlienModelDef>
          <defName>MyAlienPack_Close</defName>
          <alien>MyRace_Close</alien>
          <figure>Human</figure>
          <build>
            <MyRace_Slim>thin</MyRace_Slim>
          </build>
        </IsoRim.AlienModelDef>

        <IsoRim.AlienModelDef>
          <defName>MyAlienPack_Beast</defName>
          <alien>MyRace_Beast</alien>
          <figure>Own</figure>
          <modPackageId>You.IsoRimWaylith.MyAlienPack</modPackageId>
          <bodies>
            <li><upper>Models/myrace_upper.obj</upper><lower>Models/myrace_lower.obj</lower><fitAs>male</fitAs></li>
          </bodies>
          <heads>
            <li><graphicPath>Things/Pawn/Humanlike/Heads/</graphicPath><model>Models/myrace_head.obj</model></li>
          </heads>
          <addons>
            <li><graphicPath>MyRace/Addons/Tail/Tail</graphicPath><model>Models/myrace_tail.obj</model><anchor>tailRoot</anchor><rotation>(-25, 0, 0)</rotation></li>
            <li><graphicPath>MyRace/Addons/Ears/</graphicPath><hide>true</hide></li>
          </addons>
          <anchors>
            <head>(0, 0.64, 0)</head>
            <headFit>(0.72, 0.6, 0.75)</headFit>
            <handLeft>(-0.275, 0.36, 0)</handLeft>
            <handRight>(0.275, 0.36, 0)</handRight>
            <tailRoot>(0, 0.3, -0.15)</tailRoot>
            <bodyFit>(1.05, 0.88, 1.12)</bodyFit>
          </anchors>
        </IsoRim.AlienModelDef>

        <IsoRim.ApparelModelDef>
          <defName>MyAlienPack_BeastCowboyHat</defName>
          <apparel>Apparel_CowboyHat</apparel>
          <slot>Head</slot>
          <model>Models/myrace_hat.obj</model>
          <aliens><li>MyRace_Beast</li></aliens>
        </IsoRim.ApparelModelDef>
      </value>
    </apply>
  </Operation>
</Patch>
```

`IsoRim.AlienModelDef` fields:

| Field | Default | Meaning |
|---|---|---|
| `alien` / `aliens` | | The race's ThingDef defName (or a list). A later def for the same race wins. |
| `figure` | Card | `Human`, `Own` or `Card`. |
| `modPackageId` | | Your mod's packageId: model paths are relative to its folder. |
| `scale` | measured / 1 | Size of the whole figure (1 = a human). `Human`: measured from the game's body mesh; `Own`: 1 (your models' own size). |
| `headScale` | measured | `Human`: the head's size next to the body, about the neck. |
| `headOffset` | measured | `Human`: the head moved, `(0, up, forward)` in cells of a figure of size 1. |
| `build` | by name | The race's body types onto IsoRim's builds: `<MyBody>thin</MyBody>` (`male`, `female`, `thin`, `fat`, `hulk`). Without one: the vanilla types keep theirs, others by name (Female, Thin, Hulk, Fat), else by the body type's art, else male. |
| `face` | IsoRim | `IsoRim`: IsoRim's face (eyes, Facial Animation's face, other mods' face drawers); on an `Own` head at the `face` anchor, scaled by `faceFit`. `None`: no face (your head model has its own). |
| `hair` | IsoRim | `IsoRim`: IsoRim's hair shapes by the hairstyle (or a pack's model for the style, Api 78); `Card`: the game's own hair and beard sprites as cards (races with hair art of their own); `None`: no hair. |
| `addonCards` | true | The race's addons without a model of their own drawn as cards. |
| `clothes` | Show | `Hide`: only apparel with a binding for this race (`ApparelModelDef.aliens`) shows. |
| `bodies` | | `Own`: `<li>` with `upper`, `lower`, `fitAs` (the build whose clothes fit it), optional `bodyType`, `lifeStage`; first match. |
| `heads` | | `Own`: `<li>` with `model` and `headType` or `graphicPath` (the head type's texture path; a trailing `/` matches all under it); first match. |
| `addons` | | `<li>` with `graphicPath` (the addon's texture path, as HAR's `path`; trailing `/` for a prefix) and `model` (placed at `anchor`, then `offset`, `rotation`, `scale`; `colour` Material (HAR's colour channel), Skin, Hair or White) or `hide`; `hatLift` (head addons, card or model): while a hat is drawn, lifted that share of the way from its lowest point to the hat's top (1: standing on the hat; ears the game shows over hats). An entry with only options keeps the card. |
| `anchors` | IsoRim's figure | `head` (the head's pivot; IsoRim's human neck is (0, 0.74, 0)), `headFit` (IsoRim's head parts scaled about it onto your head), `face`, `neck`, `back`, `waist`, `handLeft`, `handRight`, `tailRoot`, `bodyFit` (IsoRim's clothes for the `fitAs` build scaled onto your body), `faceFit` (IsoRim's face scaled about its eyes' middle onto the `face` anchor; default `headFit`). Other mods use the anchors through `FigureFrame.Anchor`. |

Own models: the same axes and units as IsoRim's `person_*.obj` (one unit = one cell, +y up, feet at the origin, the figure
faces -z of the file). The upper body takes the shirt colour (or the skin when bare), the lower body the trousers, the head
the skin, on faces whose material name starts with `stuff`; other materials keep their colour. Keep shapes big and simple, as
for any model. Dried to bones, an `Own` race keeps its card.

Alien apparel: an `ApparelModelDef` (part 3 of `Docs/Api.md`) with `aliens` is used only for those races, before a binding
without `aliens`; Body bindings can give `alienBodyModels` (`<li><bodyType>MyBody</bodyType><model>Models/x.obj</model></li>`).
Apparel without a race binding is fitted onto the race (`Human`: as on people; `Own`: by `headFit` / `bodyFit`).

Gene parts (Biotech tails, ears, horns) on people are not drawn by IsoRim; mods such as "IsoRim - Biotech Pawn Parts" do that.

**Tuning in dev mode**: Debug actions > IsoRim > **Alien tuning...** on a race pawn: live sliders for the scale, head scale and
offset, every anchor and `headFit` / `bodyFit` / `faceFit`, buttons for the figure and the face, and **Copy XML**, which puts
the tuned fields and anchors on the clipboard as `AlienModelDef` XML to paste into your pack. Changes show on every pawn of
the race until Reset or a new game.

A race with hair and ears of its own art (tried on Kiiro Race): `Own` with simple body, head and tail models and
`hair` `None`; its hair addons get shared 3D hair models by `graphicPath` (one model for each group of similar styles,
anchored at `head`, the back-hair addons hidden), and its ears get solid ear models (`colour` Skin) with `hatLift`
so they stay out of hats as in 2D.

## Apparel on layers added by mods

Apparel whose layers are all ones the game does not define (`ApparelLayerDef`s added by mods) is not left out. IsoRim gives
it a figure slot from its body part groups and its layers' `drawOrder`, then draws it as it draws a game item in that slot:

| Groups (and draw order) | Slot | Drawn as |
|---|---|---|
| `FullHead` / `UpperHead` | Head | headgear, as any hat (its own model by name, else the generic hat or helmet) |
| `Teeth` / `Mouth` (with `Eyes`) | Face | its own face model by name, else the gas mask (with `Eyes`) or the cloth mask |
| `Eyes` only | Eyes | its own model by name, else the blindfold band |
| `Neck` only | Neck | its own model by name, else the collar |
| worn picture drawn as a pack (`renderUtilityAsPack`) | Belt, mount `pack` | a stand-in pack on the back |
| `Waist` only | Belt, mount `belt` | a stand-in belt |
| anything else (torso, legs ...) | Body | as the game's layer nearest its draw order: `OnSkin` (< 50), `Middle` (< 150), else `Shell` (also above it); IsoRim's name rules and shapes apply as on that layer, else the generic coat |

These items are taken after the ones on the game's own layers, so they never take a slot from them (a mapped coat stays
hidden under a real coat; a stand-in mask or band only shows where no other is drawn). Stand-ins are not used for laid
items (the game's picture instead). Left as before: items with any layer the game knows, items whose class draws its own
worn picture (overrides `DrawWornExtras`, e.g. shields) and items drawn through render nodes of another mod's classes. An
`ApparelModelDef` binding always wins: bind an item for its real look (a shield on such a layer needs a `Shield` binding).

## Pitfalls

- **Never add or replace a whole ModelDef from a patch.** A def that a patch adds has no mod of its own
  (`modContentPack` is null), so IsoRim finds none of its model files and the thing stays as it was. Defs in `Defs/`,
  only the binding in the patch.
- **A pack with code: no method groups of Api delegate types.** The compiler caches a method group in a static field of the
  delegate's type, and the game's startup scan of static fields throws `TypeLoadException` on an older IsoRim that lacks
  the type, even if your code checks `Api.Version` first. Use `new IsoRim.SomeDelegate(Method)` or
  `Delegate.CreateDelegate(...)`, inside a method that only runs after the version check.
- **Items** use the game's art by default ("Items and weapons use the game's art"); only entries with `overArt` show
  their model then, and only with "3D raw materials" on. Apparel and weapons on the ground are drawn by IsoRim's ground gear
  (worn clothes laid down, held sprites), not by a model entry.
- **Doors, turrets, animals, mechs** need their special fields and drawers; a plain `model` on them is not enough. Supported doors, one-cell and (version 29) multi-cell: Api part 18.
- **Textures** named in an `.mtl` are loaded once; a changed texture needs a game restart (a changed `.obj` doesn't, see
  Reload below).
- **Load order:** after IsoRim and after the mod whose things you model. A binding for a thing from a mod that is not
  loaded is skipped quietly.

## Dev-mode model binder

With the game's development mode on and the 3D view on: Debug actions menu → **IsoRim → Model binder...**. With one
building or item selected it opens on that; otherwise click one on the map. It takes plain buildings (also ones the game
draws every frame) and items; it refuses doors, turrets, pawns, styled things and things whose model is shared by many defs
(a category or name match), with the reason.

The panel (it does not pause the game; typing in its fields doesn't move the camera):

- **Shape**: **Model** (a file, below), or (Api 52) **Raised**, **Card** and **Box** with no file, see
  [Shapes without a model](#shapes-without-a-model-api-52). Only the shapes the thing can take are listed; a thing with no model opens on
  Raised, its look now. A shape starts from an empty def; going back to Model restores the model. **Box** has an unfolded box: click a
  face, choose what it shows, **Mirror** it, **Apply to sides** copies the selected side to all four.
- **File**: paste a full path to an `.obj` (for example a fresh Blender export), or **Pick** one from a searchable list:
  **Templates** first (20 simple shapes in `Models/Templates/`: picking one sets Built for to one cell, so it fills the footprint, and on
  a thing without stuff turns on **Sprite colour**, `spriteTint`), then every `Models/*.obj` of IsoRim and of each active mod in your local
  Mods folder, and the workspace `<save data>/IsoRimBinder/Models/`. Under it: triangles and size, and warnings (below the ground, wider than the
  footprint, stuff faces on a thing without stuff). **Reload** reads the file again; a file saved again is also reloaded
  by itself within a second.
- **Built for, Offset, Rotation** (with 0/90/180/270 buttons), **Per facing** (`rotationByFacing`), **Turn** (turns the
  thing itself a quarter turn, to check each facing; the line under it shows the resulting turn per facing), **Scale**,
  **Surface height** (seat, bedding for seats and beds), **Wall fit**, **On the wall** and **Mount height**, **Cut-away**
  (`cutaway`, buildings, Api 20), **Over the
  game's art** and **Lay flat** for items, **Outline**, **Ground shadow**.
- Every change shows at once: the panel edits a copy of the thing's ModelDef and IsoRim draws the thing with it until you
  press **Revert** or load a game. Closing the panel keeps the change; opening it again on the thing carries on.
- **Copy from existing**: start from a model another thing already has (or this thing's own, to edit it).
- **Export** with a **Pack** name writes `<save data>/IsoRimBinder/<Pack>/`: `Defs/` (the ModelDef, defName
  `R3D_<Pack>_<thing>`, no thingDef, base fields only), `Patches/` (the binding plus the newer fields, gated on the
  `minVersion` they need), `Models/`
  (copies of the `.obj` and the `.mtl` files it names; none for a shape), and, the first time, `About/About.xml` and the gate DLL. Exporting
  more things with the same pack name adds them to the same folder. Fill in `About.xml` (author, packageId) and move the
  folder into your Mods folder to load it. The binder never writes into a mod or Workshop folder.

`<save data>` is the folder with your saves and config (on Windows `%USERPROFILE%\AppData\LocalLow\Ludeon Studios\RimWorld
by Ludeon Studios`).

## Coverage report

Debug actions menu → **IsoRim → Model coverage...**: for every loaded mod, its buildings and items that have no 3D model
(and no entry that sets their look otherwise: a turret gun, a wall top, kept flat ...), with their size and what IsoRim draws instead with your current options (raised sprite, flat sprite, block, IsoRim's 3D door,
worn look ...). Click a mod to list its things. **Export** writes the full list as `.tsv` and `.csv` to
`<save data>/IsoRimBinder/Coverage/`. Natural rock is left out; apparel and weapons are listed but usually need no model
(ground gear draws them).
