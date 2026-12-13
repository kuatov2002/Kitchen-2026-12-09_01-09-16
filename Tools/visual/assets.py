"""The art of the Mushroom Cellar in the new art direction: sheets drawn by gpt-6.2-astra after the approved reference frame, then cut,
pressed to the palette of that frame, scaled to their size in the world and put into the project (Assets/Game/Art/Generated + Tools/art/sprites.csv).

  python Tools/visual/assets.py props            # draw the sheet, cut it, write the pictures and their table rows
  python Tools/visual/assets.py props --recut 2  # cut drawing number 2 again, no new request
  python Tools/visual/assets.py --list
Kinds of sheets: "grid" (things in cells on a transparent sheet), "strip" (one band repeating sideways, a texture of the stone),
"tile" (a texture repeating both ways), "panel" (a backdrop layer: panels of one layer share their left and right edges), "one" (one picture).
Raw drawings stay in Recordings/visual/gen/<sheet>/. Seams are solved by the model (seams.py), the code only measures them."""
import argparse
import glob
import json
import os
import re
import sys
import time

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ai  # noqa: E402
import gen  # noqa: E402
import seams  # noqa: E402

OUT = os.path.join(ai.ROOT, 'Assets', 'Game', 'Art', 'Generated')
TABLE = os.path.join(ai.ROOT, 'Tools', 'art', 'sprites.csv')
REF = os.path.join(ai.REC, 'ref', 'cellar_ref.png')
STYLE_REFS = [REF] + ai.STYLE
HEAD = ('{style}\n\nImage 1 is the approved reference frame of the Mushroom Cellar: copy its finish exactly: the same thick even dark outline on '
        'play-field objects, the same flat fills with one flat shadow patch, the same fine print grain, the same colours, the same crooked playful shapes. '
        'Images 2, 3 and 4 are the style references of the game, style only. ')
SIL = ('{style}\n\nImage 1 is the approved reference frame of the Mushroom Cellar. ')
SHEET = ('Draw a SPRITE SHEET on a fully transparent background: {n} separate objects in a grid of {cols} columns and {rows} rows, every object '
         'centred in its own cell with wide empty transparent gaps between objects; nothing touches the edge of its cell or another object; '
         'strict side view; no ground, no cast shadow, no frame, no labels, no text. In reading order:\n{items}\n{extra}\n{palette}')

# name, width in world units (or "h=…" for height), pivot (b bottom, t top, c centre; + also a padded copy), group, description
SHEETS = {
    'props': dict(kind='grid', cols=4, rows=2, items=[
        ('cellar_prop0', 'h=0.95', 'b', 'cellar', 'a plump burlap sack of flour tied at the top with a string, a patch sewn on'),
        ('cellar_prop1', 'h=1.0', 'b', 'cellar', 'a small round wooden barrel with two iron hoops, slightly lopsided'),
        ('cellar_prop2', 'h=1.4', 'b', 'cellar', 'two wooden crates stacked a little crooked, the top one smaller'),
        ('cellar_prop3', 'h=0.7', 'b', 'cellar', 'a wicker basket full of brown truffles and small mushrooms'),
        ('cellar_prop4', 'h=0.85', 'b', 'cellar', 'a dented copper pot with a wooden ladle sticking out'),
        ('cellar_prop5', 'h=0.75', 'b', 'cellar', 'a cluster of five small plain cellar mushrooms with dusty violet caps, not glowing'),
        ('cellar_prop6', 'h=0.6', 'b', 'cellar', 'a small stack of firewood logs'),
        ('cellar_prop7', 'h=0.9', 'b', 'cellar', 'a wooden bucket with a coil of rope leaning on it'),
    ], extra='Each object stands on an invisible flat floor line at its own bottom.'),
    'light': dict(kind='grid', cols=4, rows=3, items=[
        ('cellar_glow0', 'h=0.9', 'b', 'cellar', 'a cluster of three glowing honey-amber cellar mushrooms on a mossy stone, caps bright pale yellow with a light core, thick outline'),
        ('cellar_glow1', 'h=0.7', 'b', 'cellar', 'a cluster of five small glowing honey-amber mushrooms growing from a crack, bright caps, thick outline'),
        ('cellar_glow2', 'h=1.2', 'b', 'cellar', 'one tall glowing honey-amber mushroom with two small ones at its foot, thick outline'),
        ('cellar_lamp', 'h=1.3', 't', 'cellar', 'an iron lantern hanging from a short chain with a ring at the top, lit with a warm flame, thick outline; the chain ring is the top of the picture'),
        ('cellar_halo', 1.8, 'c', 'cellar_light', 'a round glow of pale honey colour: a flat solid disc whose outer rim breaks up into halftone dots that get smaller toward the edge, no airbrush'),
        ('cellar_light', 'h=5', 't', 'cellar_light', 'a vertical wedge of lantern light: a tall triangle that widens downward, one flat pale honey tone with straight sides; in its lowest third the flat tone breaks up into halftone dots that get smaller and sparser toward the bottom, no airbrush, nothing else'),
        ('cellar_pool', 2.2, 'c', 'cellar_light', 'a wide low pool of pale honey light lying on a floor: a flat oval whose ends break up into halftone dots, no airbrush'),
        ('cellar_mote0', 0.12, 'c', 'cellar_light', 'a tiny round spore, flat pale honey dot, no outline'),
        ('cellar_mote1', 0.09, 'c', 'cellar_light', 'a tiny speck of dust, flat pale lavender dot, no outline'),
        ('cellar_mote2', 0.14, 'c', 'cellar_light', 'a tiny water drop, flat pale lavender, no outline'),
        ('cellar_web0', 1.6, 't', 'cellar_bg', 'a cobweb filling an upper left corner: thin pale lavender threads, flat, no outline, the corner is the top left of the picture'),
        ('cellar_web1', 1.2, 't', 'cellar_bg', 'a small torn cobweb for an upper left corner, thin pale lavender threads, flat, no outline'),
    ], extra='Draw the light shapes as solid flat shapes: the game makes them see-through.'),
    'boards': dict(kind='grid', cols=2, rows=4, items=[
        ('cellar_shelf_cap', 'th=0.5', 'm', 'cellar', 'the LEFT END of a thick wooden shelf board: the board end is rounded, a black iron bracket under it'),
        ('cellar_shelf_m0', 'th=0.5', 'm', 'cellar', 'a straight middle piece of the same thick wooden shelf board, wood grain, a black iron bracket under its left end'),
        ('cellar_shelf_m1', 'th=0.5', 'm', 'cellar', 'another middle piece of the same shelf board with a knot and a little olive moss dripping from its front edge, a black iron bracket under its left end'),
        ('cellar_shelf_m2', 'th=0.5', 'm', 'cellar', 'another middle piece of the same shelf board, slightly sagging in the middle, a black iron bracket under its left end'),
        ('cellar_shelf_cloth0', 'th=0.5', 'm', 'cellar', 'a middle piece of the same shelf board with a red-and-white checkered cloth draped over its front edge, a black iron bracket under its left end'),
        ('cellar_plank_cap', 'th=0.44', 'm', 'cellar', 'the LEFT END of a CHUNKY hanging wooden plank, almost as thick as the shelf: a big thick rope knot tied around the end, a round iron bolt'),
        ('cellar_plank_m0', 'th=0.44', 'm', 'cellar', 'a chunky middle piece of the same hanging plank, two boards side by side with a crooked gap, wood grain, an iron bolt at its left end'),
        ('cellar_plank_m1', 'th=0.44', 'm', 'cellar', 'another middle piece of the same hanging plank with olive moss dripping from its underside, an iron bolt at its left end'),
    ], extra=('All shelf pieces are the SAME board thickness and all plank pieces the same thickness, so they can be joined end to end. The top edge '
              'of every board is perfectly straight and horizontal and is the very top of the object: nothing sticks up above it (the cloth hangs over the '
              'FRONT edge only). The boards are warm ochre wood, thick outline.')),
    'places': dict(kind='grid', cols=4, rows=3, items=[
        ('cellar_gate', 'h=3', 'c', 'cellar', 'a tall narrow portcullis of dark iron bars shaped like big forks in a wooden frame'),
        ('cellar_exit_arch', 2.6, 'b+', 'cellar', 'a crooked mossy stone archway doorway, pitch dark passage inside with a few stairs going on, a flat pale rim light on its stones'),
        ('cellar_lantern_way', 'h=1.15', 'c', 'cellar', 'a brightly lit brass wall lantern with a warm yellow flame hanging from a small hook'),
        ('cellar_campfire_logs', 1.5, 'b+', 'cellar', 'a ring of round grey stones with charred crossed logs, no flames'),
        ('cellar_camp_pot', 2.3, 'b', 'cellar', 'a tall camp tripod of three sticks with a big dented copper pot hanging from it'),
        ('cellar_crate', 1.1, 'b', 'cellar', 'a simple wooden crate turned upside down used as a stand'),
        ('cellar_cracked_wall', 2, 'b', 'cellar', 'a rectangle of the cellar stone wall in big rounded violet-grey blocks with one huge dark crack across them and a few loose stones, edge to edge, thick outline'),
        ('cellar_cracked_floor', 3, 'b', 'cellar', 'a wide rectangle of the cellar stone floor in big rounded violet-grey blocks broken by big dark cracks, loose stones, edge to edge, thick outline'),
        ('cellar_puddle_jam', 2.6, 'b', 'cellar', 'a flat wide very low puddle of deep plum-brown jam seen from the side, glossy, a drip or two'),
        ('cellar_spikes', 1, 'b', 'cellar', 'three rusty roasting forks and a skewer sticking straight up, dull grey iron'),
        ('cellar_lift', 2.0, 'b+', 'cellar', 'a wooden dumbwaiter kitchen lift in a crooked stone frame, ropes and a pulley on top, an open little cabin'),
        ('cellar_ladder', 3, 'c', 'cellar', 'a SEGMENT of a wide wooden ladder seen from the front: two side rails and exactly four rungs, empty gaps between rungs, the rails run off the top and bottom edges of the picture'),
    ], extra='Thick even outline on every object.'),
    'fixes': dict(kind='grid', cols=3, rows=1, items=[
        ('cellar_gate', 'h=3', 'c', 'cellar', 'a VERY NARROW tall portcullis: three dark iron bars shaped like long forks in a thin wooden frame, the whole thing four times taller than wide'),
        ('cellar_cracked_wall', 2, 'b', 'cellar', 'a TALL rectangle (two units wide, three tall) of the cellar stone wall in big rounded violet-grey blocks with one huge dark crack running down through them and a few loose stones, filling its rectangle edge to edge, thick outline'),
        ('cellar_cracked_floor', 3, 'b', 'cellar', 'a WIDE rectangle (three units wide, two tall) of the cellar stone floor in big rounded violet-grey blocks broken by big dark cracks, loose stones, filling its rectangle edge to edge, thick outline'),
    ], extra='Thick even outline on every object.'),
    'places2': dict(kind='grid', cols=3, rows=1, items=[
        ('cellar_lift_stop', 1.6, 'b+', 'cellar', 'a small wooden dumbwaiter kitchen lift booth in a crooked stone niche, a rope and a pulley, a little brass bell and a green courier flag, an open little cabin'),
        ('cellar_flour_sack', 'h=1.15', 'b', 'cellar', 'a plump burlap sack of flour tied with a string, a little flour leaking from a hole, a mushroom painted on it'),
        ('cellar_stem', 'h=2', 'c', 'cellar', 'a SEGMENT of the thick pale stem of a giant mushroom, seen from the side, running off the top and bottom edges of the picture, thick outline on its sides'),
    ], extra='Thick even outline on every object.'),
    'caps': dict(kind='grid', cols=1, rows=2, items=[
        ('cellar_cap0', 6, 'm', 'cellar', 'the broad CAP of a giant cellar mushroom seen from the side, wide and flat on top like a table, dusty violet with pale spots, a little olive moss dripping from its rim, its gills showing underneath, thick outline'),
        ('cellar_cap1', 6, 'm', 'cellar', 'another broad flat-topped CAP of a giant cellar mushroom seen from the side, slightly lopsided, warm brown-violet with pale spots, gills underneath, thick outline'),
    ], extra='Each cap fills most of the width of its row and is flat and level on top.'),
    'beam': dict(kind='grid', cols=1, rows=1, size='2160x3840', items=[
        ('cellar_light', 'h=5', 't', 'cellar_light', 'one vertical wedge of lantern light filling the picture top to bottom: a tall clean triangle that widens downward, one flat pale honey tone with crisp straight sides; only near its bottom the flat tone dissolves into a VERY FINE halftone screen of hundreds of tiny dots, each dot smaller than a hundredth of the picture, getting smaller toward the bottom edge; no blobs, no splatter, no airbrush'),
    ], extra='One object only.'),
    'rim': dict(kind='grid', cols=1, rows=3, items=[
        ('cellar_pool', 2.2, 'c', 'cellar_light', 'a long thin flat strip of pale honey light, like the lit top edge of a wooden plank, ten times longer than thick, its two ends tapering into a few tiny dots'),
        ('cellar_drip4', 'h=0.5', 't', 'cellar', 'ONLY a small blob of olive moss with two short drips hanging down, NO stone, thick outline'),
        ('cellar_drip5', 'h=0.6', 't', 'cellar', 'ONLY a dribble of deep plum jam with one long drip and a round drop hanging down, NO stone, thick outline'),
    ], extra='The light strip has no outline; the moss and jam have a thick outline.'),
    'marks': dict(kind='grid', cols=4, rows=2, items=[
        ('cellar_drip0', 'h=0.55', 't', 'cellar', 'ONLY a clump of olive moss with three uneven drips hanging down, NO stone, thick outline; its flat top is the top of the picture'),
        ('cellar_drip1', 'h=0.4', 't', 'cellar', 'ONLY a thin strip of olive moss with one tiny drip hanging down, NO stone, thick outline'),
        ('cellar_drip2', 'h=0.6', 't', 'cellar', 'ONLY a clump of olive moss with two tiny pale mushrooms growing from its top and a drip hanging down, NO stone, thick outline'),
        ('cellar_drip3', 'h=0.5', 't', 'cellar', 'ONLY a little tuft of grass with a creeping root hanging down, NO stone, thick outline'),
        ('cellar_root0', 'h=0.9', 't', 'cellar', 'ONLY a few thin brown roots hanging down with curly ends, NO stone, thick outline'),
        ('cellar_root1', 'h=1.2', 't', 'cellar', 'ONLY one long root with a small side branch and a moss tuft, hanging down, NO stone, thick outline'),
        ('cellar_root2', 'h=0.7', 't', 'cellar', 'ONLY a short tangle of roots with a cobweb thread, hanging down, NO stone, thick outline'),
        ('cellar_root3', 'h=1.0', 't', 'cellar', 'ONLY a string of dried garlic bulbs hanging from a short cord, NO stone, thick outline'),
    ], extra='Every object is cut flat at its top: it hangs from an edge that is NOT drawn.'),
    'inner': dict(kind='grid', cols=2, rows=1, items=[
        ('cellar_corner_in_t', 1.4, 'c', 'cellar', 'a SQUARE tile showing the INSIDE corner where the cellar stone floor (filling the bottom half of the square) meets a stone wall rising on the RIGHT (filling the right half): the upper-left quarter is empty transparent air; the floor top has the thick dark outline and a flat pale lavender rim, the wall face has the thick dark outline on its left side, a few big rounded stones turn the corner, a drip of olive moss'),
        ('cellar_corner_in_b', 1.4, 'c', 'cellar', 'a SQUARE tile showing the INSIDE corner where the cellar stone vault (filling the top half of the square) meets a stone wall going down on the RIGHT (filling the right half): the lower-left quarter is empty transparent air; the vault underside has the thick dark outline and a flat darker shadow, the wall face has the thick dark outline on its left side, a few big rounded stones turn the corner'),
    ], extra='The corner point is exactly in the middle of each square; everything is fully opaque except the empty quarter.'),
    'post': dict(kind='vstrip', size='2160x3840', name='cellar_post', width=0.3, prompt=(
        'Draw ONE vertical square wooden post of a pantry rack running from the very top edge to the very bottom edge of the picture, in the middle, on a '
        'transparent background, dark muted brown wood in shadow (it stands behind the shelves), thick dark outline on both sides, wood grain, it repeats seamlessly top to bottom.')),
    'inserts': dict(kind='grid', cols=4, rows=2, items=[
        ('cellar_rock0', 1.6, 'c', 'cellar_in', 'one big lumpy round boulder set into a stone wall'),
        ('cellar_rock1', 1.3, 'c', 'cellar_in', 'a cluster of three small rounded stones'),
        ('cellar_rock2', 1.8, 'c', 'cellar_in', 'a thick old root winding through stones'),
        ('cellar_rock3', 1.4, 'c', 'cellar_in', 'a patch of four old square kitchen wall tiles, one cracked, one missing'),
        ('cellar_rock4', 1.2, 'c', 'cellar_in', 'a long flat slab stone with a crack'),
        ('cellar_rock5', 1.0, 'c', 'cellar_in', 'a small burrow hole with a few pebbles around it'),
        ('cellar_rock6', 1.5, 'c', 'cellar_in', 'a fossil of a big snail shell in a stone'),
        ('cellar_rock7', 1.2, 'c', 'cellar_in', 'a patch of two old blue-grey kitchen tiles with a little flower pattern'),
    ], head=SIL, extra=('These lie INSIDE the dark stone mass behind the play, like the deep stones of image 1: flat fills in dark violet only (#2a2340, #3d3459, #554a77), '
              'a thin darker joint line, very low contrast, NO thick outline, no bright colours.')),
    'hook': dict(kind='grid', cols=2, rows=1, items=[
        ('cellar_hook', 'h=0.45', 't', 'cellar', 'a small black iron ring on a short spike driven into a ceiling, thick outline; the spike top is the top of the picture'),
        ('cellar_hook1', 'h=0.45', 't', 'cellar', 'a small black iron hook with a rope knot, thick outline; its top is the top of the picture'),
    ], extra='Thick even outline.'),
    'boards_long': dict(kind='grid', cols=1, rows=5, items=[
        ('cellar_shelf_m0', 'th=0.5', 'm', 'cellar', 'a LONG thick wooden shelf board, five times longer than the end pieces, wood grain and a knot, two black iron brackets under it near its ends'),
        ('cellar_shelf_m1', 'th=0.5', 'm', 'cellar', 'another long thick wooden shelf board, slightly sagging, with a knot hole, NO moss, two black iron brackets under it'),
        ('cellar_shelf_m2', 'th=0.5', 'm', 'cellar', 'a shorter thick wooden shelf board with a crack, one black iron bracket under its middle'),
        ('cellar_plank_m0', 'th=0.44', 'm', 'cellar', 'a LONG chunky hanging plank made of two boards side by side with a crooked gap, wood grain, round iron bolts near both ends'),
        ('cellar_plank_m1', 'th=0.44', 'm', 'cellar', 'a shorter chunky hanging plank of three boards with a crooked gap, NO moss, iron bolts near both ends'),
    ], extra=('Every board fills most of the width of its row and has the same thickness as the others of its kind; the top edge of every board is perfectly '
              'straight and horizontal and is the very top of the object; warm ochre wood, thick outline.')),
    'halo': dict(kind='grid', cols=2, rows=1, items=[
        ('cellar_halo', 1.8, 'c', 'cellar_light', 'a glow made of exactly two flat concentric discs with crisp clean edges: a small pale honey core disc and a larger disc of a slightly deeper honey tone around it; no dots, no gradient, no ragged edge'),
        ('cellar_halo1', 1.2, 'c', 'cellar_light', 'a smaller glow of two flat concentric discs with crisp clean edges, pale honey, no dots, no gradient'),
    ], extra='Solid flat shapes: the game makes them see-through.'),
    'caps2': dict(kind='grid', cols=1, rows=2, items=[
        ('cellar_cap2', 'th=0.6', 'm', 'cellar', 'a broad flat-topped CAP of a giant cellar mushroom seen from the side, tilted a little, pale cream-violet with dark violet spots, chewed edge on one side, gills underneath, thick outline'),
        ('cellar_cap3', 'th=0.6', 'm', 'cellar', 'a broad flat-topped CAP of a giant cellar mushroom seen from the side, honey-brown with cream spots and a tuft of olive moss on top, gills underneath, thick outline'),
    ], extra='Each cap fills most of the width of its row and is flat and level on top.'),
    'halo2': dict(kind='grid', cols=1, rows=1, size='2048x2048', items=[
        ('cellar_halo', 1.8, 'c', 'cellar_light', 'one round glow filling the picture: a flat pale honey disc in the middle whose outer third dissolves into a VERY FINE halftone screen of hundreds of tiny dots that get smaller toward the edge; no blobs, no splatter, no airbrush, no ring'),
    ], extra='One object only.'),
    'shelfsets': dict(kind='grid', cols=3, rows=2, items=[
        ('cellar_shelfset0', 1.5, 'b', 'cellar', 'three glass jars of amber, plum and cherry jam with cloth lids standing in a row'),
        ('cellar_shelfset1', 1.7, 'b', 'cellar', 'two tall jam jars, a small clay pot and a folded red-and-white checkered cloth hanging down over the front edge'),
        ('cellar_shelfset2', 1.3, 'b', 'cellar', 'a stack of three plates, a mug and a small jar of honey'),
        ('cellar_shelfset3', 1.6, 'b', 'cellar', 'a row of four small spice jars and a wooden spoon'),
        ('cellar_shelfset4', 1.4, 'b', 'cellar', 'a basket of eggs and a jar of pickled mushrooms'),
        ('cellar_shelfset5', 1.6, 'b', 'cellar', 'two round cheese wheels and a jam jar with a ribbon'),
    ], extra='Each group stands on an invisible flat shelf line at its own bottom; the cloth may hang below that line. Thick even outline, appetising.'),
    'heroes': dict(kind='grid', cols=4, rows=1, items=[
        ('cellar_bg_hero0', 'h=6.5', 'b', 'cellar_mid', 'a GIANT spotted cellar mushroom with a lopsided domed cap (round on top, not flat), a thick crooked stem and two small mushrooms at its foot'),
        ('cellar_bg_hero1', 'h=5', 'b', 'cellar_mid', 'a TALL crooked pantry shelving unit full of jam jars of many sizes, a checkered cloth hanging from one shelf, a ladle on a hook'),
        ('cellar_bg_hero2', 'h=3.4', 'b', 'cellar_mid', 'an ENORMOUS wooden wine cask lying on its side on a cradle, with a little tap'),
        ('cellar_bg_hero3', 'h=5.5', 'b', 'cellar_mid', 'a crooked arch of thick old roots growing out of the wall with small glowing honey mushrooms in it'),
    ], head=SIL, extra=('These are BIG BACKGROUND objects right behind the play field, like the copper pots and domes in the background of image 4 and the shelves behind the play in image 1: '
              'in COLOUR but muted and a little darker than the play field (dusty violet, muted ochre wood, muted amber jam, the honey mushrooms the only bright touch), flat fills, '
              'one flat shadow patch, fine grain, NO OUTLINE AT ALL, no dark contour lines.')),
    'wall2': dict(kind='grid', cols=3, rows=2, items=[
        ('cellar_bg_wine', 3.6, 'b', 'cellar_bg', 'a wine rack of crossed planks full of round bottle ends'),
        ('cellar_bg_rootwall', 3.0, 'b', 'cellar_bg', 'a curtain of thick roots growing down a wall to the floor'),
        ('cellar_bg_casks', 3.2, 'b', 'cellar_bg', 'three small casks stacked in a pyramid'),
        ('cellar_bg_vault', 'h=4.6', 'b', 'cellar_bg', 'a collapsed brick vault with a heap of fallen bricks'),
        ('cellar_bg_stairs', 3.6, 'b', 'cellar_bg', 'a few crooked stone stairs going up to a small closed door'),
        ('cellar_bg_crates', 3.0, 'b', 'cellar_bg', 'a heap of crates and a sack with a cat sleeping on top'),
    ], head=SIL, extra=('These are BACK WALL SILHOUETTES like the dark shapes of shelves, jars and barrels right behind the play field in image 1: '
              'each object is ONE flat deep violet shape #3d3459 with a few flat inner shapes in #554a77, NO OUTLINE AT ALL, NO LINES of any kind, no colours: a flat cut-out silhouette made of two flat tones only.')),
    'brace': dict(kind='grid', cols=2, rows=1, items=[
        ('cellar_brace', 1.0, 'c', 'cellar', 'a short diagonal wooden brace: a plank going from the lower left up to the upper right at 45 degrees, nailed, dark muted wood in shadow, thick outline'),
        ('cellar_brace1', 1.0, 'c', 'cellar', 'another short diagonal wooden brace at 45 degrees, rougher, dark muted wood, thick outline'),
    ], extra='Thick even outline.'),
    'boards_more': dict(kind='grid', cols=1, rows=4, items=[
        ('cellar_shelf_m3', 'th=0.5', 'm', 'cellar', 'a long thick wooden shelf board of two planks with a crooked join, NO moss, two black iron brackets under it'),
        ('cellar_shelf_m4', 'th=0.5', 'm', 'cellar', 'a medium thick wooden shelf board, slightly bowed, NO moss, one black iron bracket under it'),
        ('cellar_plank_m2', 'th=0.44', 'm', 'cellar', 'a long chunky hanging plank, lopsided, its two ends of slightly different thickness, iron bolts near both ends, NO moss'),
        ('cellar_plank_m3', 'th=0.44', 'm', 'cellar', 'a medium chunky hanging plank of two boards, iron bolts, NO moss'),
    ], extra='Every board fills most of the width of its row; the top edge of every board is perfectly straight and horizontal and is the very top of the object; warm ochre wood, thick outline.'),
    'front2': dict(kind='grid', cols=4, rows=2, items=[
        ('cellar_fg_low4', 'h=2.6', 'b', 'cellar_fg', 'a tall thin crooked mushroom with a drooping cap and a fern'),
        ('cellar_fg_low5', 'h=2.2', 'b', 'cellar_fg', 'a broken barrel with roots growing out of it'),
        ('cellar_fg_low6', 'h=2.8', 'b', 'cellar_fg', 'a clump of tall grass blades and a curled root'),
        ('cellar_fg_low7', 'h=2.0', 'b', 'cellar_fg', 'a pile of round stones with a ladle stuck in it'),
        ('cellar_fg_high4', 'h=2.8', 't', 'cellar_fg', 'a string of hanging bunting flags and a dangling rope'),
        ('cellar_fg_high5', 'h=3.2', 't', 'cellar_fg', 'long thin hanging roots with a few leaves'),
        ('cellar_fg_high6', 'h=2.4', 't', 'cellar_fg', 'a hanging cluster of dried herbs on a string'),
        ('cellar_fg_high7', 'h=3.0', 't', 'cellar_fg', 'a thick hanging root that curls into a loop'),
    ], head=SIL, extra=('These are FOREGROUND SILHOUETTES like the almost black shapes framing the corners of image 1: each object is ONE flat almost-black '
              'violet shape #1d1729, NO OUTLINE, no colours, no light: a flat cut-out silhouette. Rising ones are cut flat at the bottom; hanging ones are cut flat at the top.')),
    'glowlit': dict(kind='grid', cols=3, rows=2, soft=True, items=[
        ('cellar_glow0', 'h=1.5', 'b', 'cellar', 'a cluster of three glowing honey-amber mushrooms on a small mossy stone'),
        ('cellar_glow1', 'h=1.2', 'b', 'cellar', 'a cluster of five small glowing honey-amber mushrooms growing from a crack in a flat stone'),
        ('cellar_glow2', 'h=1.7', 'b', 'cellar', 'one tall glowing honey-amber mushroom with two small ones at its foot and a tuft of olive moss'),
        ('cellar_glow3', 'h=1.3', 'b', 'cellar', 'two glowing honey-amber mushrooms leaning apart, one with a chewed cap, on a mossy root'),
        ('cellar_glow4', 'h=1.4', 'b', 'cellar', 'a ring of four glowing honey-amber mushrooms of different heights on a mossy stone'),
        ('cellar_glow5', 'h=1.1', 'b', 'cellar', 'a low clump of six tiny glowing honey-amber mushrooms and a fern leaf'),
    ], extra=('Exactly like the glowing mushrooms in the bottom corners of image 1: each cluster has thick dark outlines, bright pale-yellow caps with a light core, '
              'and BEHIND its caps a soft warm amber glow that is part of the drawing: a rounded halo that fades out into the transparent background '
              'through a fine halftone of small dots. The glow is centred on the caps, is about twice as wide as the cluster and does not reach below the stone the cluster grows from; '
              'its bottom edge is the flat bottom of that stone.')),
    'front3': dict(kind='grid', cols=4, rows=2, items=[
        ('cellar_fg_low6', 'h=2.6', 'b', 'cellar_fg', 'the corner of a cellar shelf with three jars and a hanging cloth'),
        ('cellar_fg_low7', 'h=2.2', 'b', 'cellar_fg', 'a fat round cauldron with a ladle and steam curls'),
        ('cellar_fg_low8', 'h=2.4', 'b', 'cellar_fg', 'a pile of three sacks and a broom leaning on them'),
        ('cellar_fg_low9', 'h=2.0', 'b', 'cellar_fg', 'a cluster of short fat mushrooms with round caps of different sizes'),
        ('cellar_fg_high8', 'h=2.6', 't', 'cellar_fg', 'a hanging iron pot rack with two pans and a ladle'),
        ('cellar_fg_high9', 'h=3.0', 't', 'cellar_fg', 'a long braid of garlic bulbs hanging on a string'),
        ('cellar_fg_high10', 'h=2.4', 't', 'cellar_fg', 'a thick stone arch corner with drips hanging from it'),
        ('cellar_fg_high11', 'h=2.8', 't', 'cellar_fg', 'a hanging bucket on a chain with a few drips'),
    ], head=SIL, extra=('These are FOREGROUND SILHOUETTES like the almost black shapes framing the corners of image 1: each object is ONE flat almost-black '
              'violet shape #1d1729, NO OUTLINE, no colours, no light: a flat cut-out silhouette. Rising ones are cut flat at the bottom; hanging ones are cut flat at the top.')),
    'glowpool': dict(kind='grid', cols=2, rows=1, items=[
        ('cellar_glowpool0', 1.8, 'c', 'cellar_light', 'a glow of exactly two flat concentric discs with crisp clean edges: a pale honey core disc and a larger disc of a deeper honey tone around it; no dots, no gradient'),
        ('cellar_glowpool1', 1.4, 'c', 'cellar_light', 'a glow of two flat concentric slightly lopsided ovals with crisp clean edges, pale honey, no dots, no gradient'),
    ], extra='Solid flat shapes: the game makes them see-through.'),
    'beam2': dict(kind='grid', cols=1, rows=1, size='2160x3840', items=[
        ('cellar_light', 'h=5', 't', 'cellar_light', 'one wedge of lantern light filling the picture top to bottom: a tall triangle widening downward, one flat pale honey tone; BOTH of its long sides and its bottom dissolve into a VERY FINE halftone screen of tiny dots that get smaller outward, so no edge is a hard line; the core along the middle stays flat; no blobs, no airbrush'),
    ], extra='One object only.'),
    'stems': dict(kind='grid', cols=3, rows=1, size='3840x2160', items=[
        ('cellar_stem0', 'h=2.2', 'c', 'cellar', 'a SHORT thick pale stem of a giant mushroom, slightly crooked, a few violet spots, a ring of torn skin near its top, flaring at the foot with a little moss, thick outline'),
        ('cellar_stem1', 'h=3.6', 'c', 'cellar', 'a TALL thick pale stem of a giant mushroom, crooked, a few violet spots, flaring at the foot, thick outline'),
        ('cellar_stem2', 'h=5', 'c', 'cellar', 'a VERY TALL thick pale stem of a giant mushroom, bending a little to one side, a few violet spots, flaring at the foot with roots, thick outline'),
    ], extra='Each stem is one continuous piece from its cut flat top to its foot, standing upright.'),
    'planks_long': dict(kind='grid', cols=1, rows=2, items=[
        ('cellar_plank_m2', 'th=0.44', 'm', 'cellar', 'a VERY LONG chunky plank of two boards side by side with a crooked gap, wood grain, round iron bolts near both ends, NO rope, NO knots, nothing on top'),
        ('cellar_plank_m3', 'th=0.44', 'm', 'cellar', 'a LONG chunky plank, slightly lopsided, a knot hole, round iron bolts near both ends, NO rope, NO knots, nothing on top'),
    ], extra='Every board fills most of the width of its row; the top edge is perfectly straight and horizontal and is the very top of the object; warm ochre wood, thick outline.'),
    'planks_xl': dict(kind='grid', cols=1, rows=2, items=[
        ('cellar_plank_m4', 'th=0.44', 'm', 'cellar', 'ONE VERY LONG continuous chunky plank, twenty times longer than thick, slightly wavy, wood grain, one iron bolt near each end only, NO rope, NO knots'),
        ('cellar_plank_m5', 'th=0.44', 'm', 'cellar', 'ONE VERY LONG continuous chunky plank of two boards side by side, twenty five times longer than thick, a knot hole, one iron bolt near each end only, NO rope, NO knots'),
    ], extra='Each plank fills the whole width of its row; the top edge is perfectly straight and horizontal and is the very top of the object; warm ochre wood, thick outline.'),
    'corners2': dict(kind='grid', cols=4, rows=1, items=[
        ('cellar_corner_t1', 1.4, 'c', 'cellar', 'another TOP LEFT outer corner of the cellar stone floor: two rounded capstones turning the corner, thick dark outline on top and left, flat pale lavender rim on top, no moss'),
        ('cellar_corner_b1', 1.2, 'c', 'cellar', 'another BOTTOM LEFT outer corner of the cellar stone vault: one lumpy stone turning the corner, thick dark outline on its bottom and left, a flat darker shadow underneath'),
        ('cellar_corner_in_t1', 1.4, 'c', 'cellar', 'another SQUARE tile: the INSIDE corner where the stone floor (bottom half) meets a stone wall rising on the RIGHT (right half), the upper-left quarter empty; thick outline on the floor top and the wall face, a few rounded stones, no moss'),
        ('cellar_corner_in_b1', 1.4, 'c', 'cellar', 'another SQUARE tile: the INSIDE corner where the stone vault (top half) meets a stone wall going down on the RIGHT (right half), the lower-left quarter empty; thick outline on the vault underside and the wall face, rounded stones'),
    ], extra='The corner point is exactly in the middle of each square for the inside corners and a quarter in from the outlined sides for the outer ones.'),
    'stone2_top': dict(kind='strip', size='3840x2160', name='cellar_top', units=10.24, height=1.5, axes='x', prompt=(
        'Draw ONE horizontal band that repeats seamlessly left to right, on a transparent background, filling the full width, about one seventh of the picture '
        'width tall: the TOP of the cellar stone floor seen from the side, as in image 1: a top row of CHUNKY irregular rounded capstones of very different lengths, '
        'a few tilted, one cracked, with one thick even dark outline and one flat pale lavender rim light along their top edges; under them a second, '
        'lower row of smaller stones in a darker flat violet, the band ending in their dark joints. No moss. Above the capstones: empty transparency. '
        'The left and right ends join seamlessly.')),
    'stone2_under': dict(kind='strip', size='3840x2160', name='cellar_under', units=10.24, height=1.3, axes='x', prompt=(
        'Draw ONE horizontal band that repeats seamlessly left to right, on a transparent background, filling the full width, about one eighth of the picture '
        'width tall: the UNDERSIDE of a cellar stone vault seen from the side: a bottom row of CHUNKY irregular rounded stones of very different lengths, a few '
        'hanging a little lower than others, with one thick even dark outline along their bottom edges and one flat darker shadow on their lower half; above them '
        'smaller darker stones. Below the stones: empty transparency. No moss, no roots. The left and right ends join seamlessly.')),
    'stone2_side': dict(kind='strip', size='3840x2160', name='cellar_side', units=10.24, height=1.0, axes='x', prompt=(
        'Draw ONE horizontal band that repeats seamlessly left to right, on a transparent background, filling the full width, about one tenth of the picture '
        'width tall: the FACE of a cellar stone wall turned on its side: a row of CHUNKY irregular rounded stones of different sizes whose TOP edge has one thick '
        'even dark outline and one flat pale lavender rim; below them smaller darker stones. No moss. Above the stones: empty transparency. The left and right ends join seamlessly.')),
    'stone3_fill': dict(kind='tile', size='2048x2048', name='cellar_fill', units=20.48, axes='xy', prompt=(
        'Draw a square TEXTURE that repeats seamlessly in both directions: the inside of the cellar stone wall behind the play, like the coursed stone under '
        'the floor of image 1: horizontal COURSES of long, slightly crooked blocks of different lengths, flat soft violet #3d3459 with a few blocks a step '
        'lighter #463d63, joints thin and only a step darker #2f2846, NO outline, VERY LOW contrast, fine print grain; calm, no block stands out, '
        'so that the pattern does not show when it repeats. The left edge continues into the right edge and the top into the bottom.')),
    'stone2_fill': dict(kind='tile', size='2048x2048', name='cellar_fill', units=20.48, axes='xy', prompt=(
        'Draw a square TEXTURE that repeats seamlessly in both directions: the deep inside of the cellar stone mass behind the play: big soft irregular stones '
        'of many sizes in flat dark violet #3d3459 and #352d4f with very few slightly lighter ones #463d63, thin dark joints, NO outline, VERY LOW contrast, '
        'fine print grain; no stone stands out, so that the pattern does not show when it repeats. The left edge continues into the right edge and the top into the bottom.')),
    'stone2_corners': dict(kind='grid', cols=4, rows=2, items=[
        ('cellar_corner_t', 1.1, 'c', 'cellar', 'the TOP LEFT outer corner of the cellar stone floor: one chunky rounded capstone that turns the corner, thick even dark outline on its top and left, flat pale lavender rim on top'),
        ('cellar_corner_t1', 1.1, 'c', 'cellar', 'another TOP LEFT outer corner: two small chunky stones turning the corner, one a little tilted, thick outline on top and left, flat pale rim on top'),
        ('cellar_corner_b', 1.0, 'c', 'cellar', 'the BOTTOM LEFT outer corner of the cellar stone vault: one chunky rounded stone turning the corner, thick outline on its bottom and left, a flat darker shadow under it'),
        ('cellar_corner_b1', 1.0, 'c', 'cellar', 'another BOTTOM LEFT outer corner of the vault: a lumpy cracked stone turning the corner, thick outline on its bottom and left'),
        ('cellar_corner_in_t', 1.2, 'c', 'cellar', 'a SQUARE tile: the INSIDE corner where the stone floor (bottom half) meets a stone wall rising on the RIGHT (right half); the upper-left quarter empty; chunky stones, thick outline along the floor top and the wall face'),
        ('cellar_corner_in_t1', 1.2, 'c', 'cellar', 'another SQUARE tile of that inside corner (floor bottom half, wall on the right half, upper-left quarter empty), different stones'),
        ('cellar_corner_in_b', 1.2, 'c', 'cellar', 'a SQUARE tile: the INSIDE corner where the stone vault (top half) meets a stone wall going down on the RIGHT (right half); the lower-left quarter empty; chunky stones, thick outline along the vault underside and the wall face'),
        ('cellar_corner_in_b1', 1.2, 'c', 'cellar', 'another SQUARE tile of that inside corner (vault top half, wall on the right half, lower-left quarter empty), different stones'),
    ], extra='The stones are the same size, violet tones and outline as the floor capstones of image 1; the outer corners are a quarter in from their outlined sides, the inside corners exactly in the middle of the square.'),
    'deep': dict(kind='grid', cols=3, rows=1, items=[
        ('cellar_deep0', 3.5, 'c', 'cellar_deepin', 'one big irregular flat blob shape, like a puddle of shadow with a lobed edge'),
        ('cellar_deep1', 3.0, 'c', 'cellar_deepin', 'one long irregular flat blob shape with a few rounded lobes'),
        ('cellar_deep2', 2.6, 'c', 'cellar_deepin', 'one roundish irregular flat blob shape with a notch'),
    ], head=SIL, extra='Each shape is ONE flat very dark violet #241d36, NO outline, no inner details, crisp edge, nothing else.'),
    'heroes2': dict(kind='grid', cols=2, rows=1, items=[
        ('cellar_bg_hero3', 'h=6', 'b', 'cellar_mid', 'a GIANT cellar mushroom leaning to one side, with a tall bell-shaped cap with a few pale warts, a crooked stem and a ring, small mushrooms at its foot'),
        ('cellar_bg_hero4', 'h=5', 'b', 'cellar_mid', 'a group of two GIANT cellar mushrooms of different heights, their round caps touching, muted ochre-brown with cream spots, thick stems'),
    ], head=SIL, extra=('BIG BACKGROUND objects right behind the play field, like the copper pots and domes in the background of image 4: in COLOUR but muted, '
              'a little darker than the play field, flat fills, one flat shadow patch, fine grain, NO OUTLINE AT ALL.')),
    'jars': dict(kind='grid', cols=3, rows=1, items=[
        ('jam_jar0', 0.7, 'b', 'cellar', 'a glass jar of dark plum jam with a cloth lid tied by a string, glossy'),
        ('jam_jar1', 0.7, 'b', 'cellar', 'a glass jar of orange apricot jam with a cloth lid tied by a string, glossy'),
        ('jam_jar2', 0.65, 'b', 'cellar', 'a small squat glass jar of deep red cherry jam with a checkered cloth lid, glossy'),
    ], extra='Thick even outline, appetising, like the jars in image 1.'),
    'wall': dict(kind='grid', cols=4, rows=3, items=[
        ('cellar_bg_rack1', 4.6, 'b', 'cellar_bg', 'a big pantry rack with rows of jars of different sizes'),
        ('cellar_bg_rack2', 3.4, 'b', 'cellar_bg', 'a low crooked pantry rack with barrels and jars'),
        ('cellar_bg_barrels', 3.4, 'b', 'cellar_bg', 'a pile of old barrels and sacks'),
        ('cellar_bg_arch', 'h=5.2', 'b', 'cellar_bg', 'a lopsided bricked-up archway niche with small mushrooms at its foot'),
        ('cellar_bg_mushroom1', 'h=6', 'b', 'cellar_bg', 'a giant cellar mushroom with a wide spotted cap and a thick stem'),
        ('cellar_bg_mushroom2', 'h=4', 'b', 'cellar_bg', 'a cluster of three tall thin mushrooms'),
        ('cellar_bg_sacks', 3.0, 'b', 'cellar_bg', 'a heap of sacks with a broom leaning on them'),
        ('cellar_bg_cupboard', 'h=3.6', 'b', 'cellar_bg', 'a tall crooked kitchen cupboard with plates and a ladle'),
        ('cellar_hang_roots', 2.4, 't', 'cellar_bg', 'roots and moss hanging down from a ceiling'),
        ('cellar_hang_garlic', 2.0, 't', 'cellar_bg', 'strings of dried mushrooms and garlic hanging from a ceiling beam'),
        ('cellar_hang_bunting', 4.0, 't', 'cellar_bg', 'a string of little triangular bunting flags sagging between two hooks'),
        ('cellar_hang_ladles', 2.0, 't', 'cellar_bg', 'ladles, a sieve and a small pan hanging from hooks on a short rail'),
    ], head=SIL, extra=('These are BACK WALL SILHOUETTES like the dark shapes of shelves, jars and barrels right behind the play field in image 1: '
              'each object is ONE flat deep violet shape #3d3459 with a few flat inner shapes in #554a77, NO OUTLINE AT ALL, NO LINES of any kind, no darker '
              'contour around the shape or its parts, no colours, no wood, no yellow, no light, no shading: a flat cut-out silhouette made of two flat tones only, like a paper cut.')),
    'front': dict(kind='grid', cols=4, rows=2, items=[
        ('cellar_fg_low0', 'h=3', 'b', 'cellar_fg', 'a clump of giant mushroom stems and caps rising up'),
        ('cellar_fg_low1', 'h=2.4', 'b', 'cellar_fg', 'a tangle of thick roots and a broken jar rising up'),
        ('cellar_fg_low2', 'h=2.8', 'b', 'cellar_fg', 'two crooked mushrooms and a fern'),
        ('cellar_fg_low3', 'h=2.0', 'b', 'cellar_fg', 'a lumpy rock with small mushrooms on top'),
        ('cellar_fg_high0', 'h=3', 't', 'cellar_fg', 'thick roots hanging down, with a few curls'),
        ('cellar_fg_high1', 'h=3.4', 't', 'cellar_fg', 'a heavy iron chain hanging down with a hook at its end'),
        ('cellar_fg_high2', 'h=2.6', 't', 'cellar_fg', 'a curtain of hanging roots and moss'),
        ('cellar_fg_high3', 'h=2.2', 't', 'cellar_fg', 'a hanging cluster of vines with small leaves'),
    ], head=SIL, extra=('These are FOREGROUND SILHOUETTES like the almost black shapes framing the corners of image 1: each object is ONE flat almost-black '
              'violet shape #1d1729 with a few flat inner shapes in #2a2340, NO OUTLINE, no colours, no green, no light, no shading: a flat cut-out silhouette. '
              'Rising ones are cut flat at the bottom; hanging ones are cut flat at the top.')),
    # textures of the stone: 200 px per unit
    'stone_top': dict(kind='strip', size='3840x2160', name='cellar_top', units=10.24, height=1.1, axes='x', prompt=(
        'Draw ONE horizontal band that repeats seamlessly left to right, on a transparent background, filling the full width: the TOP EDGE of the cellar '
        'stone floor as in image 1: a row of big rounded capstones with a thick dark outline, one flat pale lavender rim light along their top, '
        'NO moss and no drips at all, the stones a little crooked and of different lengths. Above the stones is empty transparency. Below the row the '
        'band ends in a second row of smaller stones, fading to nothing but still flat. The left and right ends join seamlessly.')),
    'stone_under': dict(kind='strip', size='3840x2160', name='cellar_under', units=10.24, height=0.9, axes='x', prompt=(
        'Draw ONE horizontal band that repeats seamlessly left to right, on a transparent background, filling the full width: the UNDERSIDE of the '
        'cellar stone vault: a row of rounded stones of the SAME size, shape and violet tone as the floor capstones of image 1 (not bigger, not lighter), '
        'stones of different lengths, whose BOTTOM edge has a thick dark outline facing down into the room, one flat darker shadow on their lower half, no roots, no moss. '
        'Below the stones is empty transparency. The left and right ends join seamlessly.')),
    'stone_side': dict(kind='strip', size='3840x2160', name='cellar_side', units=10.24, height=0.75, axes='x', prompt=(
        'Draw ONE horizontal band that repeats seamlessly left to right, on a transparent background, filling the full width: the EDGE of a cellar stone '
        'wall turned on its side: a row of rounded stones laid end to end whose TOP edge has a thick dark outline and one flat pale lavender rim, no moss. '
        'Above the stones is empty transparency. The left and right ends join seamlessly.')),
    'rope': dict(kind='vstrip', size='2160x3840', name='cellar_rope', width=0.16, prompt=(
        'Draw ONE vertical twisted hemp rope running from the very top edge to the very bottom edge of the picture, in the middle, on a transparent '
        'background, thick dark outline on both sides, warm ochre, it repeats seamlessly top to bottom.')),
    'chain': dict(kind='vstrip', size='2160x3840', name='cellar_chain', width=0.22, prompt=(
        'Draw ONE vertical black iron chain of oval links running from the very top edge to the very bottom edge of the picture, in the middle, on a '
        'transparent background, thick dark outline, a flat lighter edge on each link, it repeats seamlessly top to bottom.')),
    'stone_fill': dict(kind='tile', size='2048x2048', name='cellar_fill', units=20.48, axes='xy', prompt=(
        'Draw a square TEXTURE that repeats seamlessly in both directions: the deep inside of the cellar stone mass, behind the play: MANY (about '
        'twenty across) irregular rounded '
        'stone blocks in flat dark violet #3d3459 and #2a2340 with a few slightly lighter blocks #554a77, thin dark joints, no outline, very low '
        'contrast, fine print grain. Calm and simple so that the play field in front stays the most contrasting. The left edge continues into the right '
        'edge and the top into the bottom.')),
    'stone_corners': dict(kind='grid', cols=2, rows=1, items=[
        ('cellar_corner_t', 1.4, 'c', 'cellar', 'the TOP LEFT outer corner of the cellar stone floor: one big rounded capstone that turns the corner, thick dark outline on its top and left sides, flat pale lavender rim light on top, a drip of olive moss'),
        ('cellar_corner_b', 1.2, 'c', 'cellar', 'the BOTTOM LEFT outer corner of the cellar stone vault: one big rounded stone that turns the corner, thick dark outline on its bottom and left sides, a flat darker shadow underneath'),
    ], extra='Each corner stone is drawn so that the corner point of the stone mass is a quarter of the picture in from its two outlined sides.'),
}

PANEL = ('Image 1 is the approved reference frame of the Mushroom Cellar: use its flat poster finish and fine print grain. Draw ONLY ONE LAYER of '
         'its background, as a separate picture for a parallax backdrop, 16:9, repeating seamlessly left to right (the left edge continues into the right edge). '
         '{what} No outline anywhere, flat fills only, simplified silhouettes, no characters, no platforms, no lights, no particles, no foreground, no text. {palette}')
PANELS = {
    'cellar_back2_v1': dict(out='cellar_back2_1', transparent=True, what=('This is the NEAREST background layer on a transparent background: dark silhouettes in #3d3459 with details in #554a77 of '
                         'low brick vaults, a big wooden cask on its side, a barrel rack and hanging roots, standing on a ground band that runs off the bottom edge, rising to about half of the height; transparent above.')),
    'cellar_back2_v2': dict(out='cellar_back2_2', transparent=True, what=('This is the NEAREST background layer on a transparent background: dark silhouettes in #3d3459 with details in #554a77 of '
                         'a grove of crooked giant mushrooms of different heights, a heap of sacks and a broken cart wheel, standing on a ground band that runs off the bottom edge, rising to about half of the height; transparent above.')),
    'cellar_back1_v1': dict(out='cellar_back1_1', transparent=True, what=('This is a MIDDLE layer on a transparent background: silhouettes in #6e6390 with a few details in #7d72a0 of '
                         'a hall of enormous copper jam vats with ladders leaning on them, pipes and a big wooden ladle, standing on a flat ground band that runs off the bottom edge, '
                         'rising to about sixty percent of the height; transparent above. No arches, no sky.')),
    'cellar_back1_v2': dict(out='cellar_back1_2', transparent=True, what=('This is a MIDDLE layer on a transparent background: silhouettes in #6e6390 with a few details in #7d72a0 of '
                         'an earthen burrow wall with round tunnel mouths, tangled thick roots hanging and crossing, and small mushroom clumps, standing on a flat ground band that runs off '
                         'the bottom edge, rising to about sixty percent of the height; transparent above. No arches, no sky.')),
    'cellar_back2_v3': dict(out='cellar_back2_2', transparent=True, what=('This is the NEAREST background layer on a transparent background: dark silhouettes in #3d3459 with details in #554a77 of '
                         'tall racks of casks lying on their sides, a big wooden jam press with a screw, and crates, standing on a ground band that runs off the bottom edge, rising to about half of the height; transparent above.')),
    'cellar_back0': dict(transparent=False, what=('This is the FARTHEST layer and it fills the whole picture: a light dusty lavender wall (#a59bbd) with soft silhouettes '
                         'of huge lopsided vaulted brick arches and of a few giant distant mushrooms, all in #8c80a8 and #9a8fb5, almost one tone, very low contrast. '
                         'Nothing near, no shelves, no barrels, nothing dark.')),
    'cellar_haze0': dict(transparent=True, what=('This layer is ONLY a ribbon of haze: one flat horizontal ribbon of solid pale lavender #b3a9c9 crossing the whole width through the '
                         'middle of the picture, about a fifth of the height thick, with BOTH its top and bottom edges gently waving; transparent above and below it. Nothing else.')),
    'cellar_back1': dict(transparent=True, what=('This is a MIDDLE layer on a transparent background: silhouettes in #6e6390 with a few details in #7d72a0 of enormous crooked pantry '
                         'shelving with rows of jars, stacked barrels and hanging roots, standing on a flat ground band that runs off the bottom edge, rising to about '
                         'sixty percent of the height; transparent above. No arches, no sky.')),
    'cellar_back2': dict(transparent=True, what=('This is the NEAREST background layer on a transparent background: dark silhouettes in #3d3459 with details in #554a77 of giant '
                         'mushrooms, thick roots, a jam rack and sacks, standing on a ground band that runs off the bottom edge, rising to about half of the height; transparent above.')),
    'cellar_haze1': dict(transparent=True, what=('This layer is ONLY two thin ribbons of haze: flat horizontal ribbons of solid lavender #8c80a8 crossing the whole width in the middle '
                         'of the picture, each with BOTH edges waving; transparent everywhere else. Nothing else.')),
}


def panels(name, s, recut=None):
    """One panel per layer, made to repeat with itself (seams.py); it is 1.25 screens wide, a far layer repeats after many screens of travel."""
    d = os.path.join(ai.REC, 'gen', name); os.makedirs(d, exist_ok=True)
    prompt = gen.job_text(PANEL.format(what=s['what'], palette='{palette}'))
    rawp = os.path.join(d, f'raw{recut}.png') if recut else None
    if not rawp:
        im = ai.draw(prompt, '3840x2160', s['transparent'], [REF]); rawp = os.path.join(d, f'raw{len(glob.glob(os.path.join(d, "raw*.png")))}.png'); im.save(rawp)
    im = Image.open(rawp).convert('RGBA')
    if s['transparent']: im = ai.make.clean(im, soft=True)
    im, r = seams.fix(im, 'x', 'one layer of a parallax backdrop of a cellar', s['transparent'])
    print(f'  {name} seams {r}')
    pic = im if s['transparent'] else im.convert('RGB').convert('RGBA')
    out = s.get('out', name + '_0')
    pic.resize((im.width // 2, im.height // 2), Image.LANCZOS).save(os.path.join(OUT, out + '.png'))      # 1920 px per 1.25 screen heights: flat shapes need no more
    set_row(out, 'cellar_back', 32.0, 18.0, 'b', s['what'][:120])


# ---------------------------------------------------------------- palette

def palette():
    """The colours of the approved reference frame: 40 most used after merging near ones (computed once)."""
    p = os.path.join(ai.REC, 'ref', 'palette.json')
    if os.path.exists(p): return np.array(json.load(open(p)), float)
    im = Image.open(REF).convert('RGB').resize((960, 540))
    q = im.quantize(40, method=Image.Quantize.MEDIANCUT)
    cols = np.array(q.getpalette()[:120], float).reshape(-1, 3)
    json.dump(cols.astype(int).tolist(), open(p, 'w'))
    return cols


def press_to(im, cols):
    """A silhouette is two flat tones of its layer: every pixel goes to the nearest of them (an outline the model added melts into the body)."""
    a = np.array(im.convert('RGBA')).astype(float); pal = np.array(cols, float)
    rgb = a[..., :3].reshape(-1, 3); k = ((rgb[:, None] - pal[None]) ** 2).sum(2).argmin(1)
    a[..., :3] = pal[k].reshape(a.shape[:2] + (3,))
    return Image.fromarray(a.astype(np.uint8))


LAYER_TONES = {'cellar_bg': [(0x3d, 0x34, 0x59), (0x55, 0x4a, 0x77)], 'cellar_fg': [(0x1d, 0x17, 0x29)], 'cellar_deepin': [(0x24, 0x1d, 0x36)]}
INSERT = 'cellar_in'      # inserts in the stone: pressed to the stone fill's own colours


def fill_tones():
    """The five most used colours of the stone fill texture."""
    im = Image.open(os.path.join(OUT, 'cellar_fill.png')).convert('RGB').resize((256, 256)).quantize(5)
    return [tuple(c) for c in np.array(im.getpalette()[:15]).reshape(-1, 3)]


def press(im, limit=26.0):
    """Flat fills go to the nearest colour of the palette; outlines' smoothing, glints and anything far from it stay as drawn."""
    a = np.array(im.convert('RGBA')).astype(float)
    pal = palette()
    rgb = a[..., :3].reshape(-1, 3)
    d = ((rgb[:, None, :] - pal[None, :, :]) ** 2).sum(2)
    k = d.argmin(1); near = np.sqrt(d[np.arange(len(k)), k]) < limit
    solid = a[..., 3].reshape(-1) > 250
    sel = near & solid
    rgb[sel] = pal[k[sel]]
    a[..., :3] = rgb.reshape(a.shape[:2] + (3,))
    return Image.fromarray(a.clip(0, 255).astype(np.uint8))


# ---------------------------------------------------------------- the table

def rows():
    return [l.rstrip('\n') for l in open(TABLE, encoding='utf-8')]


def set_row(name, group, w, h, pivot, text):
    """Several sheets may be cut at once: the table is changed under a lock file."""
    lock = TABLE + '.lock'
    for _ in range(600):
        try: fd = os.open(lock, os.O_CREAT | os.O_EXCL); break
        except FileExistsError: time.sleep(0.05)
    else: fd = None
    try:
        lines = rows(); row = f'{name};{group};{w:.3g};{h:.3g};200;{pivot};;{text}'
        for i, l in enumerate(lines):
            if l.split(';', 1)[0] == name: lines[i] = row; break
        else: lines.append(row)
        open(TABLE, 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
    finally:
        if fd is not None: os.close(fd); os.remove(lock)


def size_of(spec, im):
    """World width and height of a cut picture from "w" or "h=…"."""
    ar = im.height / im.width
    if isinstance(spec, str) and spec.startswith('h='): h = float(spec[2:]); return h / ar, h
    return float(spec), float(spec) * ar


def board(im):
    """A board piece hangs from its walking surface: the first row as wide as half the widest. Transparent rows are added so that this row is
    the middle of the picture, which is then its pivot (a knot or a cloth may stick out above or below)."""
    a = np.array(im)[..., 3] > 24
    cover = a.sum(1); top = int(np.where(cover >= cover.max() * 0.5)[0][0])
    below = im.height - top
    H = 2 * max(top, below); out = Image.new('RGBA', (im.width, H), (0, 0, 0, 0)); out.paste(im, (0, H // 2 - top))
    rows = np.where(cover >= cover.max() * 0.5)[0]
    return out, int(rows[-1] - rows[0] + 1)          # and the thickness of the board in pixels


def save_sprite(name, im, spec, pivot, group, text):
    w, h = size_of(spec, im)
    px = min(4096, int(round(w * 200)))
    if im.width > px: im = im.resize((px, max(1, int(round(px * im.height / im.width)))), Image.LANCZOS)
    im.save(os.path.join(OUT, name + '.png'))
    set_row(name, group, w, h, pivot, text)
    return w, h


# ---------------------------------------------------------------- kinds

def draw_raw(sheet, prompt, size, transparent, refs, n=1):
    d = os.path.join(ai.REC, 'gen', sheet); os.makedirs(d, exist_ok=True)
    open(os.path.join(d, 'prompt.txt'), 'w', encoding='utf-8').write(prompt)
    first = len(glob.glob(os.path.join(d, '[0-9]*.png'))) + 1
    out = []
    for k in range(first, first + n):
        im = ai.draw(prompt, size, transparent, refs); p = os.path.join(d, f'{k}.png'); im.save(p); out.append(p)
    return out


def raw(sheet, recut):
    d = os.path.join(ai.REC, 'gen', sheet)
    return os.path.join(d, f'{recut}.png') if recut else None


def grid(sheet, s, recut=None):
    items = s['items']
    text = '\n'.join(f'{i + 1}. {t}' for i, (_, _, _, _, t) in enumerate(items))
    prompt = gen.job_text(s.get('head', HEAD) + SHEET.format(n=len(items), cols=s['cols'], rows=s['rows'], items=text, extra=s.get('extra', ''), palette='{palette}'))
    p = raw(sheet, recut) or draw_raw(sheet, prompt, s.get('size', '3840x2160'), True, STYLE_REFS)[0]
    im = ai.make.clean(Image.open(p).convert('RGBA'), soft=s.get('soft', False))      # soft: a drawn glow keeps its see-through edge
    cut = ai.make.cut(im, [n for n, *_ in items], s['cols'], s['rows'])
    bad = {k: v for k, v in cut.items() if isinstance(v, str)}
    for name, spec, pivot, group, t in items:
        if name in bad: print(f'  {name}: {bad[name]}'); continue
        if group == INSERT: pic = press_to(cut[name], fill_tones()); group = 'cellar'
        elif group in LAYER_TONES: pic = press_to(cut[name], LAYER_TONES[group])
        else: pic = None
        pic = pic if pic is not None else cut[name] if group.endswith('_light') else press(cut[name])
        if pivot == 'm':
            pic, tpx = board(pic); pivot = 'c'
            if isinstance(spec, str) and spec.startswith('th='): spec = float(spec[3:]) * pic.width / tpx      # every piece of a board as thick as the others
        w, h = save_sprite(name, pic, spec, pivot, group, t)
        print(f'  {name}: {w:.2f} x {h:.2f}')
    return bad


def strip(sheet, s, recut=None):
    prompt = gen.job_text(HEAD + s['prompt'] + ' {palette}')
    p = raw(sheet, recut) or draw_raw(sheet, prompt, s['size'], True, STYLE_REFS)[0]
    im = ai.make.clean(Image.open(p).convert('RGBA'), soft=True)
    a = np.array(im)[..., 3] > 24
    ys = np.where(a.mean(1) > 0.02)[0]
    im = im.crop((0, ys[0], im.width, ys[-1] + 1))          # the band only, full width
    fixed, r = seams.fix(im, s['axes'], 'a horizontal band of cellar stone edge', True)
    print(f'  {s["name"]} seams {r}')
    W = int(s['units'] * 200); H = int(round(W * fixed.height / fixed.width))
    press(fixed).resize((W, H), Image.LANCZOS).save(os.path.join(OUT, s['name'] + '.png'))
    set_row(s['name'], 'tex', s['units'], H / 200, 'c', s['prompt'][:120])
    return r


def vstrip(sheet, s, recut=None):
    prompt = gen.job_text(HEAD + s['prompt'] + ' {palette}')
    p = raw(sheet, recut) or draw_raw(sheet, prompt, s['size'], True, STYLE_REFS)[0]
    im = ai.make.clean(Image.open(p).convert('RGBA'))
    xs = np.where((np.array(im)[..., 3] > 24).mean(0) > 0.3)[0]
    im = im.crop((xs[0] - 2, 0, xs[-1] + 3, im.height))
    fixed, r = seams.fix(im, 'y', 'a vertical rope that repeats top to bottom', True)
    print(f'  {s["name"]} seams {r}')
    w = s['width']; px = int(w * 400); h = w * fixed.height / fixed.width
    fixed.resize((px, int(px * fixed.height / fixed.width)), Image.LANCZOS).save(os.path.join(OUT, s['name'] + '.png'))
    set_row(s['name'], 'cellar', w, h, 'c', s['prompt'][:120])
    return r


def tile(sheet, s, recut=None):
    prompt = gen.job_text(HEAD + s['prompt'] + ' {palette}')
    p = raw(sheet, recut) or draw_raw(sheet, prompt, s['size'], False, STYLE_REFS)[0]
    im = Image.open(p).convert('RGBA')
    fixed, r = seams.fix(im, s['axes'], 'a repeating texture of deep cellar stone', False)
    print(f'  {s["name"]} seams {r}')
    W = int(s['units'] * 200)
    press(fixed).resize((W, W), Image.LANCZOS).save(os.path.join(OUT, s['name'] + '.png'))
    set_row(s['name'], 'tex', s['units'], s['units'], 'c', s['prompt'][:120])
    return r


def main():
    sys.stdout.reconfigure(encoding='utf-8')
    ap = argparse.ArgumentParser(); ap.add_argument('sheets', nargs='*'); ap.add_argument('--recut', type=int); ap.add_argument('--list', action='store_true')
    a = ap.parse_args()
    if a.list: print(' '.join(list(SHEETS) + list(PANELS))); return
    for sh in a.sheets:
        print(sh, flush=True)
        if sh in PANELS: panels(sh, PANELS[sh], a.recut); continue
        s = SHEETS[sh]
        {'grid': grid, 'strip': strip, 'tile': tile, 'vstrip': vstrip}[s['kind']](sh, s, a.recut)


if __name__ == '__main__':
    main()
