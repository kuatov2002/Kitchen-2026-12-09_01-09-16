"""Slices for the playtest: ordinary saves of the game in states a player reaches by playing. python Tools/playtest/slices.py
Each is a folder with tavern.json (and run.json when a run is under way) for `-playtestSave`."""
import json
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "Recordings", "game", "saves"))
START = ["pepper_steak", "hot_roll", "adjika", "sauerkraut", "kvass", "pickled_utensil"]
USED = ["used:" + x for x in ("campfire", "chest", "guest", "merchant", "larder", "lift", "hatch", "vip")]


def count(**kw):
    return [{"id": k.replace("__", "-"), "n": v} for k, v in kw.items()]


def tavern(runs, wins, deaths, provision, goods, upgrades=(), recipes=(), utensils=(), fed=0, said=(), cooked=(), beasts=None, guests=("mimic",), **more):
    d = dict(version=1, runs=runs, wins=wins, deaths=deaths, provision=provision, goods=goods, upgrades=list(upgrades), recipes=START + list(recipes), cooked=list(cooked),
             utensils=["mousetrap", "pressure_cooker"] + list(utensils), weapons=["pan"], weapon="pan", aspect="", keys=[], bestiary=beasts or [],
             guests=[dict(id=g, scene=fed if g == "mimic" else 0, fed=fed if g == "mimic" else 0, arrivedRun=1) for g in guests], said=list(said), flags=USED + [f"arrived:{runs}"], stars=[], starWins=[], looks=[],
             gift="", giftFrom="", lastEnd="death:spore-toad", lastBiome="cellar", lastKills=14, lastHome=9, playTime=runs * 500.0)
    d.update(more)
    return d


def save(name, meta, run=None):
    p = os.path.join(ROOT, name)
    os.makedirs(p, exist_ok=True)
    for f in os.listdir(p):
        os.remove(os.path.join(p, f))
    json.dump(meta, open(os.path.join(p, "tavern.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    if run:
        json.dump(run, open(os.path.join(p, "run.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(name)


BEASTS = count(**{"truffle-slime": 18, "spore-toad": 7, "moss-mole": 6, "honey-slime": 3})
# the tavern after a few runs: something to spend, a delicacy to cook, the Mimic half told
save("tavern-after-4", tavern(4, 1, 3, 52, count(truffle=2, mushroom_honey=1), upgrades=count(thick_soup=1), fed=1,
                              said=["mimic.first", "mimic.store", "mimic.scene.1", "mimic.death1", "mimic.run2", "mimic.ferment"], cooked=START[:4], beasts=BEASTS))
# the whole pool of the cellar is open: for whoever builds
save("builds", tavern(9, 4, 5, 40, count(truffle=2, mushroom_honey=2), upgrades=count(thick_soup=1, r_kombucha=1, r_fiery_wings=1, u_toaster=1, spice_shelf=1), recipes=["kombucha", "fiery_wings"], utensils=["toaster"], fed=3,
                      said=["mimic.first", "mimic.store", "mimic.scene.1", "mimic.scene.2", "mimic.scene.3"], cooked=START, beasts=BEASTS))
