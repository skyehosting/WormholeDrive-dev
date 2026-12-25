"""Synthesises what a station machine sounds like. Everything is generated, as in make_sounds.py. What each part is made of, and so what it can sound like, and how
loud each is against the others: station.md.

    python electric.py <output folder>      (needs numpy, scipy and ffmpeg)

The wormhole in the glass is the loud one (wobble.py); the machine round it works quietly (machinery.py), and the electricity is small static on top. Mono: the
game places them in the world.
"""
import pathlib, sys
import numpy as np
from scipy.signal import fftconvolve
from machinery import coolant, even, hall, rotor, screw, seat, steady
from make_sounds import RATE, band, clock, crackles, drift, groan, impact, looped, lowpass, moving_band, save
from wobble import bent, deep, glass, swing

GAP = 120           # sparks a second as the gate is torn open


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


def static(t, busy, seed):
    """Small static, near and soft: fine ticks that come in little flurries, never a crack. busy: how many a second, at its liveliest."""
    flurry = np.clip(drift(t, 2.2, seed) * 1.7 - 0.25, 0, 1) ** 1.5
    return band(crackles(t, busy * (0.04 + flurry), seed + 1, sharp=1400), 1300, 7000)


def windage(t, speed, seed):
    """The flywheel drags the air in its housing round with it: a rush that gets higher and louder with its speed (0 to 1)."""
    source = np.random.default_rng(seed).standard_normal(len(t))
    return even(moving_band(source, 260 + 1500 * np.broadcast_to(speed, t.shape), 0.6, 20)) * speed ** 1.5 * (0.88 + 0.12 * drift(t, 5, seed + 1))


def running():
    """It holds a gate open, for hours if need be, so it is calm: iron that hums in its oil, the flywheel under it, coolant, a little static, and all of it bent
    to and fro by what is in the glass. 16 s, seamless."""
    def make(t):
        phase = swing(t, 0.55, 12)
        low = 1.0 * steady(rotor(t, 1.0, 14, turns=0.8)) + 0.45 * steady(coil(t, np.ones_like(t), 15)) + 0.75 * steady(deep(t, phase, 16, throbs=0.45, bright=420))
        mix = lowpass(bent(low, phase, 0.022), 900) + 0.16 * steady(coolant(t, 17)) + 0.09 * steady(static(t, 60, 22))
        return hall(np.tanh(0.36 * mix), 1.6, 0.26)[: len(t)]
    return looped(make, 16, overlap=1.5)


def strain():
    """The wormhole as it presses against the glass, as loud and as high as it is pressed (Rules/CoreSounds.cs, Strained): the deep wobble, at one to two swings a
    second, the globe that moans with it, and what is loose on the machine shivering. 16 s, seamless."""
    def make(t):
        phase = swing(t, 1.45, 52, uneven=0.45)
        low = steady(deep(t, phase, 51, root=41.2 * (1 + 0.04 * drift(t, 0.2, 53)), bends=0.09, throbs=0.86, bright=1100)) + 0.55 * steady(deep(t, 0.5 * phase + 1, 54, root=61.7, bends=0.05, throbs=0.6, bright=600))
        shiver = band(crackles(t, 160 * np.clip(np.sin(phase), 0, 1) ** 4, 55, sharp=900), 900, 5000)
        mix = 0.30 * low + 0.07 * steady(glass(t, phase, 56)) + 0.022 * steady(shiver)
        return hall(np.tanh(0.8 * bent(mix, 0.5 * phase, 0.018)), 2.0, 0.30)[: len(t)]
    return looped(make, 16, overlap=2.0)


def surge():
    """A ship comes on: what is in the glass swells out within a second (Rules/CorePressure.cs) and goes down again in slower and slower swings. The air is pushed
    along, the clamps take the load, and their steel creeps once."""
    t = clock(6.5)
    peak = 0.75
    come = np.clip(t / peak, 0, 1)
    after = np.clip(t - peak, 0, None)
    swell = np.where(t < peak, come ** 1.7, np.exp(-after / 1.5)) * np.clip((6.4 - t) / 1.2, 0, 1)
    phase = swing(t, 1.1 + 2.6 * np.where(t < peak, come, np.exp(-after / 1.1)), 62, uneven=0.2) - 1.2
    body = steady(deep(t, phase, 61, root=30 + 24 * np.where(t < peak, come ** 1.5, 0.35 + 0.65 * np.exp(-after / 0.8)), bends=0.11, throbs=0.6 * np.clip(after / 0.3 + 0.3, 0, 1), dark=90, bright=1000)) * swell
    push = even(moving_band(np.random.default_rng(63).standard_normal(len(t)), 120 + 620 * swell, 0.5, 20)) * swell ** 1.5
    load = impact(t, 0.55, 1.0, top=74, bottom=31) * np.exp(-np.clip(t - 0.55, 0, None) / 0.9)
    loose = band(crackles(t, 260 * swell ** 3 * (0.5 + 0.5 * np.sin(2 * np.pi * 8.5 * t)), 64, sharp=900), 800, 5000)
    mix = 0.36 * body + 0.42 * push + 0.50 * load + 0.10 * groan(t, 0.7, 65, 1.0, base=71) + 0.11 * even(glass(t, phase, 66)) * swell ** 0.5 + 0.10 * even(loose)
    return hall(np.tanh(1.1 * bent(mix, phase, 0.02 * swell)), 2.4, 0.32)


def powering_up():
    """A gate is summoned. The breaker goes in, in its tank of oil; the flywheel gives what it has stored, and the wormhole in the glass wakes: its swings come
    faster and faster until they run together. After 2 s, when the ball is at its brightest (Rules/CorePower.cs), it goes at once; then the swings run out."""
    t = clock(6.6)
    full = 2.0
    up = np.clip(t / full, 0, 1)
    after = np.clip(t - full, 0, None)
    runs = np.where(t < full, 1, np.exp(-after / 1.5)) * np.clip((6.4 - t) / 1.6, 0, 1)
    phase = swing(t, np.where(t < full, 0.9 + 8.5 * up ** 2.2, 1.1 + 4.2 * np.exp(-after / 0.9)), 27, uneven=0.12)
    wakes = steady(deep(t, phase, 28, root=np.where(t < full, 30 + 32 * up ** 1.6, 36 + 14 * np.exp(-after / 0.7)), bends=np.where(t < full, 0.05 + 0.05 * up, 0.12), throbs=0.84, dark=110, bright=1500)) * np.where(t < full, 0.12 + 0.88 * up ** 1.5, runs)
    turning = rotor(t, 0.5 + 0.5 * up ** 1.3, 26, turns=3) * (0.25 + 0.75 * up ** 1.2) * runs
    gap = sparks(t, 7 + (GAP - 7) * up ** 2.2, np.where(t < full, 0.15 + 0.85 * up ** 2.4, 0.5 * runs), 21)
    iron = coil(t, 0.35 + 0.65 * up ** 1.5, 22) * np.where(t < full, 0.1 + 0.9 * up ** 2, runs)
    pull = even(moving_band(np.random.default_rng(23).standard_normal(len(t)), 90 * (560 / 90) ** (up ** 1.4), 0.14, 30)) * up ** 2.5 * np.where(t < full, 1, np.exp(-after / 0.10))
    crack = even(band(np.random.default_rng(24).standard_normal(len(t)), 240, 5000) * np.exp(-after / 0.040) * (t >= full))
    burst = even(crackles(t, np.where(t >= full, 300 * np.exp(-after / 0.30), 3 * up), 25, sharp=2200))
    low = 0.36 * wakes + 0.22 * turning + 0.24 * iron
    mix = (0.42 * lowpass(seat(t, 0.0, 28, 1.0), 420) + bent(low, phase, 0.03) + 0.30 * even(gap) + 0.42 * pull + 0.17 * windage(t, (0.25 + 0.75 * up) * runs, 30)
           + 0.36 * crack + 0.80 * impact(t, full, 1.0, top=104, bottom=30) * np.exp(-after / 0.8) + 0.16 * burst)
    return hall(np.tanh(1.05 * mix), 2.4, 0.30)


def powering_down():
    """The gate is let go: the breaker drops out, the flywheel runs down for as long as the ball takes to go dim, and the swings of what is in the glass get slower
    and lower until there is one last one."""
    t = clock(5.8)
    fall = np.clip(t / 3.5, 0, 1)
    left = 1 - fall
    phase = swing(t, 0.7 + 3.4 * left ** 1.6, 37, uneven=0.12)
    sinks = steady(deep(t, phase, 38, root=26 + 30 * left ** 1.2, bends=0.10, throbs=0.84, bright=1000)) * (0.05 + 0.95 * left ** 1.1) * np.clip((4.6 - t) / 1.1, 0, 1)
    turning = rotor(t, 1 - 0.55 * fall ** 0.9, 36, turns=2.6) * (1 - 0.92 * fall ** 1.4) * np.clip((4.3 - t) / 0.8, 0, 1)
    gap = sparks(t, np.maximum(GAP * left ** 2.4, 2.2), (0.8 - 0.5 * fall) * (t < 2.6), 31)
    iron = coil(t, 1 - 0.6 * fall ** 0.8, 32) * left ** 1.1
    low = 0.36 * sinks + 0.26 * turning + 0.22 * iron
    mix = (0.40 * lowpass(seat(t, 0.0, 34, 1.0), 420) + bent(low, phase, 0.03) + 0.18 * even(gap) + 0.14 * windage(t, 0.9 * left, 40) + 0.12 * groan(t, 0.9, 38, 1.0, base=74) + 0.10 * even(glass(t, phase, 39)) * left ** 0.5
           + 0.22 * lowpass(seat(t, 3.55, 35, 1.0), 260))
    return hall(np.tanh(1.05 * mix), 2.2, 0.30)


def zap(seed):
    """One bolt between two parts of the machine, as small static: a flick, a few finer ones after it, closer and fainter, and a breath of fizz."""
    local = np.random.default_rng(seed)
    t = clock(0.30)
    out = np.zeros_like(t)
    at, loud = 0.002, 1.0
    for k in range(local.integers(4, 9)):
        since = np.clip(t - at, 0, None)
        out += loud * even(band(local.standard_normal(len(t)), 1100 + 900 * local.random(), 5200 + 2200 * local.random()) * np.exp(-since / (0.0010 + 0.0016 * local.random())) * (t >= at))
        at += 0.007 + 0.028 * local.random()
        loud *= 0.55 + 0.35 * local.random()
    fizz = band(local.standard_normal(len(t)), 2500, 7500) * np.exp(-t / 0.045)
    tick = band(local.standard_normal(len(t)), 240, 900) * np.exp(-t / 0.006)
    return hall(1.0 * even(out) + 0.12 * even(fizz) + 0.22 * even(tick), 0.45, 0.10, seed)


def clamps():
    """The plates of the vessel come off, or lie down again, in the second it takes (Rules/ArmourBreath.cs): sixteen screws, two of them near enough to be made out.
    Rubber leaves its frame at the start and is pressed together at the end; nothing strikes anything."""
    t = clock(1.6)
    local = np.random.default_rng(41)
    wound = np.zeros_like(t)
    for rod, loud in enumerate((1.0, 0.7, 0.32, 0.28, 0.24, 0.22)):
        wound += loud * screw(t, 0.02 + 0.014 * rod, 0.98, 420 + 10 * rod, 1 + 0.24 * (local.random() - 0.5))
    rubber = lowpass(local.standard_normal(len(t)), 520) * (np.exp(-np.clip(t - 0.03, 0, None) / 0.035) * (t >= 0.03) + 0.9 * np.exp(-((t - 1.06) / 0.05) ** 2))
    return hall(band(even(wound) + 0.16 * even(rubber), 160, 4000), 0.7, 0.14)


def brace(seed):
    """One plate corrects by a few centimetres as the pressure on it changes: its motor, for a third of a second."""
    local = np.random.default_rng(seed)
    t = clock(0.75)
    return hall(band(screw(t, 0.02, 0.26 + 0.22 * local.random(), seed, 0.9 + 0.25 * local.random()), 200, 3600), 0.6, 0.16, seed)


if __name__ == "__main__":
    out = pathlib.Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    save(out, "coil", running(), -13, fade_out=False)          # (quiet: it may be heard for hours)
    save(out, "strain", strain(), -8, fade_out=False)
    save(out, "surge", surge(), -6.5)
    save(out, "coil_up", powering_up(), -1.5)
    save(out, "coil_down", powering_down(), -5.5)
    for i in range(5):
        save(out, f"zap{i + 1}", zap(900 + i * 41), -6)
    save(out, "clamps", clamps(), -28.5)
    for i in range(4):
        save(out, f"brace{i + 1}", brace(700 + i * 37), -29)
