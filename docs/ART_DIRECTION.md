# Art direction

The pictures in `reference/` are **targets, not assets**. They were drawn by code from posed 3D figures, slowly, one frame at a time. The game must get close to them in real time. It does not need to match them stroke for stroke.

- `corner-in-control.jpg`: the main reference. Camera, cone, blind spots, dotted players.
- `tackle-boiling-heat.jpg`: the same system at high Heat, with motion ghosts and an impact.
- `big-call.jpg`: the Big Call takeover.

Known weaknesses in the pictures, not to be copied: lumpy hands, blank faces, helmet-like hair on Brenda.

## What must survive

In this order. If something has to be simplified, start from the bottom.

1. The bright view cone with blind spots behind bodies
2. Seen players solid, unseen players dotted
3. The swirling pitch, changing with Heat
4. Loose, wobbling pen outlines with a pale cut-out edge
5. Hatching in the shadows
6. Colour slipping slightly outside the lines
7. Paper grain and chalk texture

## Colours

| Use | Values |
|---|---|
| Ink, paper | `#120f1c`, `#fbf0d6` |
| Referee yellow | `#ffd21a` |
| Pitch, in control, seen | `#12665f` `#1c8573` `#2cab8b` `#52cda0` |
| Pitch, in control, unseen | `#0a1a2c` `#0d2136` `#112a42` `#16354f` |
| Pitch, boiling, seen | `#8c1230` `#c7252f` `#ee4a2e` `#ff8440` |
| Pitch, boiling, unseen | `#1d0a26` `#2a0e33` `#3a1240` `#4a184a` |
| Big Call | `#17131f` with `#f2a900` `#ffc917` `#ffd84a` `#ffe27a` |
| Team kits so far | `#ff5a3c`, `#3fb6ff`, paper white with ink shorts |

Yellow is reserved for the referee. The keeper in the corner picture breaks this rule and should change.

## How each part could be built

These are starting ideas. Check them against the current Godot documentation and choose what works.

**Players.** Simple 3D models with natural proportions, flat colours per area and no detailed textures. Two or three light bands, not smooth shading.

**Pen outline.** Edges found from depth, normals and a per-player ID, or an inverted hull. Shift the lines with noise. A wider pale edge sits behind the ink line.

**Hatching.** Parallel strokes in the shadow bands, with a second direction in the darkest areas. Compare strokes fixed to the screen with strokes fixed to the body, and keep whichever looks steadier.

**Hand-drawn time.** Change the noise only 8 to 12 times a second, while the camera and interface stay smooth. Also try updating the character poses at that rate. This should make flicker look like redrawing.

**Pitch.** A ground shader: twist the coordinates around a centre point, warp them with layered sine waves, then cut the result into flat colour bands. Heat drives palette, twist and speed. The centre moves to the incident.

**Cone and blind spots.** The rules supply positions and what is visible. The ground shader receives the referee's position, direction and angle, plus a list of player circles, and darkens the wedge behind each one.

**Unseen players.** Swap to a dotted material with a broken pale outline. A player is wholly seen or wholly unseen, never sliced.

**Impact.** A freeze of a few frames, a burst of pale strokes, and chalk outlines of the last few poses.

## Test B: one moving tackle

**In:** one looping tackle of about 3 seconds, two players, one bystander who creates a blind spot, one unseen player, Brenda standing still, the pitch, the cone, a Heat slider and a slider that moves Brenda.

**Out:** rules, scores, menus, crowd, faces, sound, final models.

Placeholder models and rough animation are fine. The contact between boot and ankle must be clear.

**It passes if**
- It holds 60 frames a second at 1920×1080 on the development PC.
- The lines feel redrawn by hand and don't crawl or shimmer.
- You can tell foul from clean tackle when Brenda has a good view.
- You can't tell when she has a bad one.
- A still frame clearly belongs to the same game as the reference pictures.

**If it fails,** simplify from the bottom of "What must survive" and try again.
