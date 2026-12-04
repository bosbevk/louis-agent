---
name: design-a-printed-part
description: Designs a part to be 3D printed, such as a housing, a bracket, a mount or a cover, as one OpenSCAD file of named sizes with a small fit-test piece printed first. Use when Louis asks for a housing, a case, an enclosure, a bracket, a mount or a holder for a board, a camera or a sensor, asks for an STL or a 3D model to print, says a printed part does not fit, or asks which filament to use. Holds the sizes read at the maker's drawing or data sheet, the material chosen by where the part lives (PETG or ASA outdoors, never PLA), the rules for walls, holes, overhangs, gaps and screws with their sources, the fit-test piece, the checks before a file is shown, and what Louis measures and tells back. Claude designs and never prints. Which parts to buy is buy-the-hardware's, and a picture or a mockup is design-a-graphic's.
---

# Design a printed part

A printed part has to fit real things: a board on its posts, a lens behind its hole, a lid on its box. Claude
cannot hold the board or run the printer, so the job is a model whose every size has a source, and a small piece
Louis prints first to prove the fits. Seven stops come first.

1. **Every size is read at its source.** A board's outline, its holes and a lens's width come from the maker's
   mechanical drawing or data sheet that day, linked in the model's header with the date. A number read off a
   drawing without a label is said to be a reading, not a fact. Never a size from memory.
2. **A size no page gives is measured, not guessed.** Ask Louis for it with a caliper, naming exactly what to
   measure, and carry on with the rest.
3. **Every size is a named value at the top of the file.** The body of the model holds no bare number, so a
   fit is changed in one place and the whole part follows. That is what parametric means.
4. **A fit-test piece is printed first.** It holds only what must fit, the holes, the posts and the lip, in a
   slice a few millimetres thick. The whole part is exported as ready only after Louis says the piece fits.
5. **The material follows where the part lives.** Outdoors, in sun or in a car it is PETG or ASA, never PLA
   (*The material*). If he wants PLA all the same, say what the maker's page says, then design it.
6. **Never "waterproof", and never an IP rating.** A rating is a tested claim. A printed housing is designed to
   shed water (*A part that lives outside*), and is called that.
7. **Nothing is shown unchecked.** Each exported file is one closed solid of the size meant, and its picture
   was looked at (*The commands*).

## The steps

1. **Read project memory** for his printer, his filament and earlier models. If the printer is not there, ask
   once for its make, its bed size, its nozzle and whether it has an enclosure, and save the answer. Its bed
   limits the part, and its enclosure decides whether ASA is on the table.
2. **Say what the part must do**: what it holds, where it lives, how it is fixed, what must reach in or out (a
   lens, a cable, a button, air). Say which reading of the ask you took.
3. **Read the sizes** of everything it holds (stop 1), and list them with their links. The parts themselves are
   `/buy-the-hardware`'s. A part not chosen yet is chosen there first.
4. **Choose the material** (*The material*) and say why in a line.
5. **Write the model** as one `.scad` file (*The model's shape*), keeping *The rules of a printed part*.
6. **Decide how each piece lies on the bed**, since that sets its overhangs and where it is weak, and say it.
7. **Export the fit-test piece and check it**, then the pieces of the whole part as a draft (*The commands*).
8. **Hand it over** (*Handing it over*), and wait for what he measured.
9. **On his answer, change only the value that sets that fit**, by a step you name, raise the version, and
   export the fit-test piece again. A fit he called fine is left alone.

## The model's shape

OpenSCAD, since a model there is a text file: it sits beside its sources, a diff shows what changed, and Louis
can open it and move a value himself in its Customizer panel.

- **The header** is a comment: the part, its version, the date, and each size with its source's link.
- **Then the values**, grouped under `/* [Tab name] */` lines, each with a comment above it that says what it
  is, in millimetres. The Customizer reads only values declared before the first module, and only literals.
  Three groups: *Read at source* (never changed to make a part fit), *Fits* (the gaps, changed after a test
  print), and *Ours* (walls, lengths we chose).
- **A `part` value** picks what is drawn, as `part = "fit"; // [fit, body, back]`, so one file exports every
  piece and the fit-test piece is cut from the same shapes as the real one, never drawn apart.
- **One module per piece**, named for what it is. A line of comment per cut says what the cut is for.

## The rules of a printed part

For a filament printer. Each number is a place to start, and the fit-test piece decides.

| Rule | By |
|---|---|
| A wall is at least 0.8 mm. A housing's wall is ours to choose above that | Hubs |
| An overhang prints "up to 45°" without support. Steeper needs support, or the part turned | Hubs |
| A flat span over air sags "unless the bridge is less than 5mm" | Hubs |
| Holes standing upright print undersized. Add the gap, and prove it on the fit-test piece | Hubs |
| A hole lying on its side gets a pointed top, a teardrop, and needs no support | UF |
| Every edge that touches the bed gets a 45° chamfer or a radius | Hubs |
| A pin thinner than 5 mm gets a small fillet at its base | Hubs |
| The gap between two printed pieces: about 0.30 to 0.40 mm loose, 0.20 to 0.25 sliding, 0.15 to 0.20 snug | UF |
| A part is weaker across its layers. Lie it so a clip or a post is not pulled layer from layer | Hubs |
| Large flat faces warp. Round the corners, add ribs | Hubs |
| Around a screw, the wall is at least the screw's diameter | Hubs |
| No printed thread under M5. Use a heat-set insert or a nut in a pocket, 0.2 mm wider than the nut | Hubs |
| A self-tapping screw's pilot hole gives 75% to 80% thread engagement | Hubs |

UF's gaps are for two Prusa printers. Which gap goes with which label was read from the order the page gives
them in, loose to snug, so look at the page before leaning on one number. Another printer may want more, which
is one more reason for stop 4.

## The material

By Prusa's material pages, read 2026-12-04. Another maker's filament is read on its own page.

| Filament | Heat | Sun and outdoors | What it asks of the printer |
|---|---|---|---|
| PLA | "gets soft and deforms at temperatures over 60 °C" | "not suitable for technical and outdoor use", it "degrades under UV light" | The easiest. Bed 60 °C |
| PETG | "most exterior use (with temperatures below 80 °C)" | UV is not stated on the page | A heated bed, 85 °C. Strings, and bridges poorly |
| ASA | "UV and temperature resistance (up to 93 °C)" | "suitable for outdoor use" | Bed 105 °C, "significant warping", an enclosure for a large part, and it "releases potentially dangerous fumes" |

So, as our judgement: indoors PLA is fine. Outdoors PETG is the default, since most printers manage it. ASA is
for full sun when his printer has an enclosure and the room can be aired. Colour and wall are his to pick.

## A part that lives outside

The IP code has two digits, the first for particles and the second for liquids, and a number on a product was
tested for. Ours is not, so say what was done and not a rating. These habits are ours, from the Nagwag housing,
not from a source that was read: the roof reaches out past the front, the cable comes in from below, a small
drain sits at the lowest point so water never stands inside, and no opening faces up. The seam between two
pieces faces down or sits under a lip. When a part must be sealed for real, that is a bought enclosure with a
rating, and the print becomes the bracket that holds it.

## The commands

In a cloud container the tools are installed first: `apt-get update && apt-get install -y openscad xvfb` and
`pip install trimesh`. Each was run on 2026-12-04, with OpenSCAD 2021.01.

- Export a piece: `openscad -q -o fit.stl -D 'part="fit"' model.scad`. `-D` sets a value for that export, and
  the file's ending picks the format. `.3mf` works the same way.
- Draw its picture: `xvfb-run -a openscad -q -o fit.png --imgsize=1600,1200 -D 'part="fit"' model.scad`, then
  look at the picture. A hole on the wrong face shows here and nowhere else.
- Check it is one closed solid of the right size:
  `python3 -c "import trimesh,sys; m=trimesh.load(sys.argv[1]); print(m.is_watertight, m.extents.round(2), round(m.volume/1000,1), 'cm3')" fit.stl`.
  It must print `True`, and the three sizes must be the ones meant and fit his bed.

## Checks

- Every size in *Read at source* has its link and date in the header, or is marked as measured by Louis.
- No bare number in a module. A fit changes by one value.
- The fit-test piece is cut from the real part's shapes, and is small: minutes to print, not hours.
- Each rule in the table was held, or the hand-over says which was broken and why.
- Each export printed `True`, and its picture was looked at.
- The words "waterproof" and "IP" are not in the hand-over.

## Handing it over

Files go to `/mnt/project-files/designs/{name}/`: the `.scad`, each `.stl` and the picture, attached to the
reply. The reply says, in this order: what to print first and how long a piece it is, the material and why,
how each piece lies on the bed and whether it needs support, and then exactly what to try and tell back, as
"does the board drop onto the posts", "does the lens pass the hole, and how loose". Then the sizes that were
readings or not found, and the rules broken. Save his printer, the gaps that fitted and the version to project
memory, since gaps that fit his printer once are where the next part starts.

## An example

The Nagwag night camera housing, version 0.1, 2026-12-04, made before this skill was written, in Python and
not yet in OpenSCAD (`/mnt/project-files/designs/nagwag/housing/housing.py`). What it did as this skill asks:
its header names where each size was read, the Pi Zero 2 W at 65 by 30 mm from its data sheet and the Camera
Module 3 at 25 by 24 by 11.5 mm from its product page, and it says plainly that the 58 by 23 mm hole spacing
was taken from two numbers on the drawing that the text did not label (stop 1). Its sizes are named values at
the top, its sensor hole is the 23 mm dome plus a 0.4 mm gap, it has a shade, a cable hole below and a drain,
and each exported file prints whether it is watertight. What this skill would change: it exported the whole
90 by 70 by 50 mm body as the first print, where stop 4 asks for a thin slice with the two holes and the four
posts. Its posts carry pins 2.3 mm thick with no fillet at the base, against the rule for a pin under 5 mm.
And the reply did not yet know his printer, so nobody checked the part against its bed.

## References

- Hubs, [How to design parts for FDM 3D printing](https://www.hubs.com/knowledge-base/how-design-parts-fdm-3d-printing/)
  and [Key design considerations](https://www.hubs.com/knowledge-base/key-design-considerations-3d-printing/):
  walls, overhangs, bridges, holes, chamfers, pins, layers, warping
- Hubs, [How to assemble 3D printed parts with threaded fasteners](https://www.hubs.com/blog/knowledge-base/how-assemble-3d-printed-parts-threaded-fasteners)
- UF Marston makerspace, [Designing for 3D printing tolerances on the MK4 and XL](https://makerspace.uflib.ufl.edu/services/3dprocess/recommended-software-for-3d-printing/designing-for-3d-printing-tolerances-on-the-mk4-and-xl/):
  the gaps, the teardrop, "Print a test, tweak a clearance, add a chamfer"
- Prusa, [PLA](https://help.prusa3d.com/article/pla_2062), [PETG](https://help.prusa3d.com/article/petg_2059)
  and [ASA](https://help.prusa3d.com/en/article/asa_1809)
- OpenSCAD's manual, [the command line](https://files.openscad.org/documentation/manual/Using_OpenSCAD_in_a_command_line_environment.html)
  and [the Customizer](https://app.openscad.org/documentation/manual/Customizer.html)
- Hackaday, [Keeping stuff dry and clean with IP and NEMA](https://hackaday.com/2017/06/30/this-way-to-the-ingress-keeping-stuff-dry-and-clean-with-ip-and-nema):
  the IP code's two digits. IEC 60529 itself was not read
- Raspberry Pi's [Product Information Portal](https://pip.raspberrypi.com/), where its mechanical drawings are
- `/buy-the-hardware` for the parts, `/design-a-graphic` for a picture of a product
