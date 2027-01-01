# Design system: interface, 2D sprites and fonts

The model of everything is the **pause menu** (asked for by Igor, 2026-12-31, decision 151). A new screen starts from these pieces; if one is missing, it goes here and in `Design.cs`, never loose in a screen.
The 3D models are in `docs/MODELING_3D.md`, the comics and the collection in `docs/PROGRESSION.md`.

## 1. Measures

- Everything is measured in **virtual pixels**. `PixelViewport` chooses how many pixels of the screen each one takes, always a whole number, so that the drawing stays sharp.
- Two shapes: **upright** (180 wide or more) and **sideways** (320x200 or more, `_view.Wide`). Every screen works in both.
- **Size for each device** (asked for by Igor): on a phone the interface is larger, for the finger. On PC, on the web with a mouse, on a large tablet (`largeTablet`) and on the Switch in the dock it is smaller and more fits. `Platform.Compact` says which; how much smaller is `interfaceRoom` in `content/graphics.json`. `--room 1.75` on desktop tries another size.
- On those large screens a menu stops growing at `menuWidth` x `menuHeight` and stays in the middle. Place everything by the `Sheet`, never by the window.

| | Phone, Switch in the hands | PC, web with a mouse, large tablet, Switch in the dock |
|---|---|---|
| Height of the buttons at the foot | 24 | 20 |
| Distance between option rows | up to 23 sideways, 26 upright | 20 |
| Back button, sideways | a third of the sheet | 80 |

The Switch changes between the two while the game runs, as it goes in and out of the dock.

## 2. The sheet

Each menu is **a single sheet** over the landscape, with no veil over the rest. `OpenSheet(title)` draws:

- the frame of 1 pixel (`Ui.Border`) and the background (`Ui.Panel`, 232 of 255 opacity);
- the title, in the middle and in gold; on the right, in small letters, the money (`note`) or the FPS (`keep` saves its place);
- **windows** (`windows`): holes in the background through which a 3D body is seen, which is drawn under the interface.

The sheet gives `Left`, `Right`, `Top`, `Bottom` and `Foot`. Nothing is drawn outside them.

| Piece | Function | When to use |
|---|---|---|
| Group name | `Section`, `RowGroup` | Small letters: gold for the first group, light for the second |
| Thin line | `Divide` | Between groups, upright or sideways; half a pixel, `PauseLine` |
| Shut place | `Cross` | A place for a weapon or an improvement that the player does not have yet: a box with a cross, and under it what opens it |
| Padlock | `Padlock` | Something that exists and cannot be used yet: dark drawing, padlock, and the comic and panel that open it (`PlaceWords`) |
| Panel of a comic | `DrawPanel` | One reward of the comics: white frame, number on a yellow tab, caption at the foot; gold frame for the next one |
| XP bar | `XpBar` | The XP of the next panel; the brighter part is what came in this run |
| Hero button | `FaceButton` | The face of a hero: gold frame when open, dark when shut, a gold dot on the comic that gets the XP |
| Option row | `OptionRow`, or `Ui.Button` with `"Name: value"` | The name goes on the left and the value on the right, in gold |
| Text that explains | `Explain` | Small letters, `Ui.Soft`; cut at the end of the sheet |
| Back | `FootBack` | Always at the bottom, on the left |
| Action of the screen | `FootGo` | Always at the bottom, on the right, with a gold border when it can be used |
| Pages | `FootPages` | At the bottom, on the right |

Sideways, the sheet has two columns with a thin line in the middle: what is chosen on the left, what changes because of it on the right. Upright, one column.

Outside the sheet, on purpose: the first screen (only the buttons have a frame, see `START_SCREEN.md`), the cards of the run, the panel of the run and Ajustes, which is a development tool.

## 3. Colours

| Name | Colour | Use |
|---|---|---|
| `Ui.Panel` | of the map (`panel` in `content/themes.json`) | Background of the sheet and of the buttons |
| `Ui.Border` | of the map (`border`) | Frames and common buttons |
| `Ui.Gold` | `#FFD850` | Chosen, main action, current value, money |
| `Ui.Bright` | `#A8ECE0` | Common text; border of what opens another screen |
| `Ui.Soft` | `#96A0C8` | Explanation and what is off |
| `Ui.Token` | `#D99BFF` | Fichas, the money of the run |
| `Ui.Short` | `#807C96` | Price that cannot be paid |
| `SlotFill` | `#0C0C20` | Background of an icon; with 120 opacity, background of a field or an unavailable item |
| `Dim` | `#606482` | Border and icon of what is shut |
| `PauseLine` | `#505078` | Thin lines and frames of windows |

The comics have their own paper and ink (`PagePaper`, `PageInk`, `CaptionInk`, `DeepBlue`, in `ComicScreens.cs`), used only inside panels.

Rarity uses `RarityColors` and each player uses `PlayerColors`. Colour is never the only clue: what is shut also has words, what is chosen also has a frame.

## 4. Buttons and controller

- Everything to touch goes through `Ui.Button` or `Ui.Hit`. That alone puts the button within reach of the controller.
- No A/B or X/O marks. L1/R1 are shown only over the top row of the screen, which they go through (`Ui.Tabs`), and on the cards of the local room.
- Text that does not fit the button shrinks by itself (`CenterWithin`). If it shrinks a lot, use a short version in `strings.json`. Never cut a word of a label.
- A button that is only a picture passes its name as the label of `Ui.Hit`, so that tests and controllers can name it.
- All text comes from `content/strings.json`.

### Alignment by the pixel

Asked for by Igor (2026-12-31, decision 152): nothing is aligned by eye. The middle is the middle of what is **seen**, not of the room the letter takes.

| For | Use |
|---|---|
| Text in the middle of a box | `_font.CenterIn(text, x, y, w, h, colour)`: measures the ink of the letters and leaves the same on both sides |
| Text that starts at an edge | `_font.StartAt(text, x, middle, width, colour)`: the first letter touches `x` |
| Equal parts side by side | `Part(left, width, i, count, gap)`: the last one ends on the exact edge |
| Buttons with words of different lengths | `PartsFor(left, width, gap, words)`: the same margin around each word |
| Controller button (A, LB, R1) | `DrawGlyph`: 14 high, border of 1 pixel, letter in the middle |

- Inside a card the margin is `CardMargin` (4) around everything and between the lines. It does not fit? Take a line out, not the margin.
- `AlignmentTests` draws the buttons and measures the pixels: what is left on one side and on the other may not differ by more than 3 pixels of the screen, that is, 1.5 off the middle.

## 5. Fonts

- `GameFont` writes, `GlyphSheet` paints the letters once for each scale, with outline and shadow, in a single texture. Each letter is a rectangle: do not draw an outline apart.
- Two sizes: **normal** (`_font`, line of 11) for titles, buttons and names; **small** (`_smallFont`, 0.6 of the normal, line of 8) for groups, explanations and counts.
- Default: Audiowide. Others in Opções > Outros: Audiowide pixel, Oxanium, Russo One, Tektur and Lilita One, all under the SIL OFL licence in `assets/fonts`. A test checks that each one fits every screen (`EveryFontFits`).
- A new font: a `LetterFont`, the file and the licence in `assets/fonts`, and the tests.

## 6. 2D sprites

Nothing is drawn by hand in an editor: the programs in `tools/` write the pictures, and what changes is the code.

| What | Program | Size |
|---|---|---|
| Icons of everything to choose | `tools/IconGen` | 24x24 (`Icon`), 28x28 with a frame (`IconSlot`) |
| Stick, buttons and drawings of the controllers | `tools/SpriteGen` | controllers: 42x30 |
| Name of the game | `tools/SpriteGen` (`Logo.cs`) | |

Rules of the icons (`tools/IconGen/Art.cs`):

- 16-bit style: 5 tones per material plus the dark line, light from above and the left, hue from cold in the shade to warm in the light.
- Use the ready ramps (`Red`, `Fire`, `Gold`, `Green`, `Teal`, `Blue`, `Ice`, `Purple`, `Pink`, `Steel`, `Dark`, `Wood`, `Paper`, `Bone`, `Bronze`, `Night`).
- `Part` is a part with a line around it; `Glow` is light or detail, without a line; `Dots` sets pixel by pixel.
- A single idea per icon, recognisable by its silhouette.
- The name is the group plus the id of the content: `power_saw`, `map_cabos`. Without an icon a question mark shows up, and `IconTests` names it.
- Portraits of monsters, people and bosses, and the icons of colours, hats, whole looks and pets (`color_*`, `hat_*`, `look_*`, `pet_*`) come from the 3D models: run `IconGen` after `ModelGen`. `effect_*` is the icon of the weapon in the colours of the effect.

Rules of the sprites of the panel:

- Draw at scale 1 to 1 and on whole pixels. What is symmetric is drawn by half and mirrored, with the middle between two pixels (`Pads.cs`).
- Drawings of the same family have the same cell, to swap one for the other without touching the screen.

## 7. Checking a screen

1. `tools/test.sh menus`: nothing leaves the screen, nothing covers anything, in both shapes and with each font.
2. One picture sideways and one upright, with `Compact` on and off.
3. With the controller: everything can be reached and left.
