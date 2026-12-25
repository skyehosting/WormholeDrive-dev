"""Synthesises what a station machine sounds like: tonnes of machinery with a high voltage in it. Everything is generated, as in make_sounds.py.

    python electric.py <output folder>      (needs numpy, scipy and ffmpeg)

What is heavy and what turns comes from machinery.py and carries it all; the spark gap, which fires 120 times a second, lies on top. Both are the same
as it starts, runs and stops, only faster or slower, so it is heard to be one machine. Mono: the game places them in the world.
"""
import pathlib, sys
import numpy as np
from scipy.signal import fftconvolve
from machinery import click, even, gear, hall, motor, pump, rotor, seat, steady
from make_sounds import RATE, band, clock, crackles, drift, groan, impact, looped, lowpass, moving_band, save, thump

GAP = 120           # sparks a second while it runs


def spark(seed, bright=1.0):
    """One spark of the gap: a crack of a few milliseconds that the cage of metal round it rings on to."""
    local = np.random.default_rng(seed)
    t = clock(0.022)
    crack = band(local.standard_normal(len(t)), 900, 9000) * np.exp(-t / 0.0011) * bright
    body = band(local.standard_normal(len(t)), 220, 1400) * np.exp(-t / 0.0042)
    return crack / np.abs(crack).max() + 0.7 * body / np.abs(body).max()


def sparks(t, per_second, loud, seed):
    """The gap firing: per_second and loud (one value each per sample) may change over time. No two sparks are alike."""
    local = np.random.default_rng(seed)
    beat = np.floor(np.cumsum(per_second) / RATE)
    at = np.flatnonzero(np.diff(beat, prepend=0) > 0)
    at = np.clip(at + (local.normal(0, 0.00035, len(at)) * RATE).astype(int), 0, len(t) - 1)
    strength = np.clip(local.normal(1, 0.28, len(at)), 0.25, 1.9) * loud[at]
    out = np.zeros_like(t)
    for kind in range(6):       # (six kinds of spark, dealt out at random)
        hits = np.zeros_like(t)
        mine = local.integers(0, 6, len(at)) == kind
        np.add.at(hits, at[mine], strength[mine])
        out += fftconvolve(hits, spark(seed * 100 + kind))[: len(t)]
    return out / 2.2


def coil(t, pitch, seed):
    """The iron of the transformer: a hum on the mains and its overtones, from noise rung through narrow resonances, so it never stands still like a synth."""
    source = np.random.default_rng(seed).standard_normal(len(t))
    out = np.zeros_like(t)
    for i, (n, gain) in enumerate(((1, 1.0), (2, 0.9), (3, 0.45), (4, 0.5), (6, 0.22))):
        out += gain * moving_band(source, 60 * n * pitch * (1 + 0.004 * drift(t, 0.4, seed * 10 + i)), 0.03, 10)
    return out / (np.abs(out).max() + 1e-9)


def corona(t, seed):
    """The air round a high voltage, frying: a fine, uneven hiss."""
    local = np.random.default_rng(seed)
    hiss = band(local.standard_normal(len(t)), 3500, 12000) * (0.55 + 0.45 * drift(t, 3, seed + 1))
    return hiss / np.abs(hiss).max()


def running():
    """It holds a gate open. 12 s, seamless: the rotor throbbing, a pump, slow gears; over them the gap, which swells, stutters and drops away, and stray snaps."""
    def make(t):
        swell = np.clip(0.55 + 0.6 * drift(t, 0.6, 11), 0.1, 1)
        stutter = lowpass(np.where(drift(t, 5, 12) > 0.55, 0.3, 1.0), 30, 1)
        buzz = lowpass(sparks(t, np.full_like(t, GAP), swell * stutter, 13), 6500)
        gears = gear(t, 17 * (1 + 0.05 * drift(t, 0.5, 17)), 18, low=170, high=1900, dies=0.006, teeth=9)
        strain = groan(t, 3.1, 19, 0.5, base=88) + groan(t, 8.7, 20, 0.4, base=74)
        mix = (1.0 * steady(rotor(t, 1.0, 14)) + 0.34 * steady(coil(t, np.ones_like(t), 15)) + 0.62 * steady(buzz) + 0.34 * steady(gears) + 0.42 * steady(pump(t, 1.5, 16))
               + 0.24 * steady(strain) + 0.09 * steady(corona(t, 21)) + 0.20 * steady(crackles(t, 6, 22, sharp=1800)))
        return hall(np.tanh(0.42 * mix), 1.6, 0.26)[: len(t)]
    return looped(make, 12, overlap=1.5)


def powering_up():
    """A gate is summoned: a breaker the size of a door goes in, the rotor winds up out of the floor, and the gap begins to fire, faster and faster. After 2 s,
    when the ball is at its brightest (Rules/CorePower.cs), everything it has gathered goes at once; then it runs."""
    t = clock(5.6)
    full = 2.0
    up = np.clip(t / full, 0, 1)
    after = np.clip(t - full, 0, None)
    runs = np.where(t < full, 1, np.exp(-after / 1.3)) * np.clip((5.5 - t) / 1.4, 0, 1)
    turning = rotor(t, 0.5 + 0.5 * up ** 1.3, 26, turns=5) * (0.35 + 0.65 * up ** 1.2) * runs
    gears = gear(t, 9 + 150 * up ** 2, 27, low=160, high=1700, dies=0.005, teeth=11) * up * np.where(t < full, 1, np.exp(-after / 0.35))
    gap = sparks(t, 7 + (GAP - 7) * up ** 2.2, np.where(t < full, 0.3 + 0.7 * up ** 1.4, 0.9 * runs), 21)
    strain = coil(t, 0.35 + 0.65 * up ** 1.5, 22) * np.where(t < full, 0.2 + 0.8 * up ** 2, runs)
    pull = even(moving_band(np.random.default_rng(23).standard_normal(len(t)), 90 * (720 / 90) ** (up ** 1.4), 0.10, 30)) * up ** 2 * np.where(t < full, 1, np.exp(-after / 0.10))
    crack = even(band(np.random.default_rng(24).standard_normal(len(t)), 240, 6500) * np.exp(-after / 0.045) * (t >= full))
    burst = even(crackles(t, np.where(t >= full, 420 * np.exp(-after / 0.35), 10 * up), 25, sharp=2200))
    mix = (seat(t, 0.0, 28, 0.9) + seat(t, 0.16, 29, 0.5) + 0.36 * turning + 0.55 * even(gears) + 0.95 * even(gap) + 0.26 * strain + 0.42 * pull
           + 1.2 * crack + 0.75 * impact(t, full, 1.0, top=120, bottom=42) * np.exp(-after / 0.55) + 0.7 * burst)
    return hall(np.tanh(1.1 * mix), 2.2, 0.28)


def powering_down():
    """The gate is let go: a breaker drops out, the rotor runs down for as long as the ball takes to go dim, the last sparks can be counted, and it settles with a sigh of air."""
    t = clock(5.4)
    fall = np.clip(t / 3.5, 0, 1)
    turning = rotor(t, 1 - 0.55 * fall ** 0.9, 36, turns=4.4) * (1 - 0.92 * fall ** 1.4) * np.clip((4.3 - t) / 0.8, 0, 1)
    gears = gear(t, 120 * (1 - fall) ** 1.6 + 3, 37, low=150, high=1500, dies=0.006, teeth=11) * (1 - 0.6 * fall) * (t < 3.6)
    gap = sparks(t, np.maximum(GAP * (1 - fall) ** 2.4, 2.2), (0.8 - 0.5 * fall) * (t < 3.2), 31)
    sag = coil(t, 1 - 0.6 * fall ** 0.8, 32) * (1 - fall) ** 1.1
    since = np.clip(t - 3.62, 0, None)
    sigh = even(band(np.random.default_rng(33).standard_normal(len(t)), 320, 2600)) * np.clip(since / 0.05, 0, 1) * np.exp(-since / 0.30)
    mix = (seat(t, 0.0, 34, 0.7) + 0.36 * turning + 0.62 * even(gears) + 0.95 * even(gap) + 0.26 * sag + 0.26 * groan(t, 0.9, 38, 1.0, base=78)
           + seat(t, 3.55, 35, 0.95) + 0.34 * sigh)
    return hall(np.tanh(1.1 * mix), 2.0, 0.28)


def zap(seed):
    """One bolt between two parts of the machine: a crack with the weight of the air behind it, a rasp as it clings on, re-striking, and lets go; the hall answers."""
    local = np.random.default_rng(seed)
    t = clock(0.85)
    lasts = 0.08 + 0.14 * local.random()
    whip = band(local.standard_normal(len(t)), 500, 8500) * np.exp(-t / (0.004 + 0.004 * local.random()))
    rasp = lowpass(sparks(t, np.full_like(t, GAP * (1.1 + 0.9 * local.random())), np.exp(-t / lasts) * (0.6 + 0.4 * drift(t, 18, seed + 1)), seed + 2), 6500)
    fizz = crackles(t, 500 * np.exp(-t / lasts), seed + 3, sharp=3200)
    air = band(local.standard_normal(len(t)), 55, 330) * np.exp(-t / 0.075)
    mix = 1.3 * even(whip) + 1.35 * even(rasp) + 0.55 * even(fizz) + 0.55 * even(air) + 0.34 * thump(t, 0, top=170, bottom=52, fall=20, decay=16)
    return hall(np.tanh(1.5 * mix), 1.2, 0.24, seed)


def clamps():
    """The rods of the vessel, pulling its plates off or laying them back: brakes let go, a small geared motor on each rod winds the plate along for the second it
    takes (Rules/ArmourBreath.cs), and the weight comes to rest. Two of them are near enough to hear tooth by tooth; the others chatter behind them."""
    t = clock(1.6)
    wound = np.zeros_like(t)
    local = np.random.default_rng(41)
    for rod, loud in enumerate((1.0, 0.72, 0.3, 0.26, 0.22, 0.2)):
        late, ratio = 0.011 * rod + 0.01 * local.random(), 1 + 0.22 * (local.random() - 0.5)
        speed = pace((t - late) / 0.99)
        pinion = gear(t, 128 * ratio * speed, 420 + rod, low=1000, high=5200, dies=0.0011, teeth=12)
        wheel = gear(t, 31 * ratio * speed, 440 + rod, low=380, high=3000, dies=0.0032, teeth=8)
        wound += loud * (0.34 * even(pinion) + 0.80 * even(wheel) + 0.07 * motor(t, speed, 460 + rod, top=520 * ratio) + click(t, late, 480 + rod, 0.5) + click(t, late + 1.0, 500 + rod, 0.4))
    speed = pace(t)
    air = np.random.default_rng(43).standard_normal(len(t))
    mass = even(band(air, 48, 190)) * speed * (0.7 + 0.3 * drift(t, 14, 44))
    scrape = even(moving_band(air, 260 + 240 * speed, 0.25, 12)) * speed
    mix = 1.5 * even(wound) + 0.36 * mass + 0.10 * scrape + seat(t, 0.0, 45, 0.24) + seat(t, 1.03, 46, 0.46)
    return hall(np.tanh(1.2 * mix), 1.0, 0.16)


def pace(x):
    """How fast a geared motor runs over its way, 0 to 1: up to speed at once, then steady, and as quickly at rest."""
    x = np.clip(x, 0, 1)
    return np.clip(6.5 * x * (1 - x), 0, 1)


if __name__ == "__main__":
    out = pathlib.Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    save(out, "coil", running(), -5, fade_out=False)
    save(out, "coil_up", powering_up(), -4)
    save(out, "coil_down", powering_down(), -6)
    for i in range(5):
        save(out, f"zap{i + 1}", zap(900 + i * 41), -5)
    save(out, "clamps", clamps(), -4)
