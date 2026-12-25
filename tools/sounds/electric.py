"""Synthesises what a station machine sounds like: high voltage, up close. Everything is generated, as in make_sounds.py.

    python electric.py <output folder>      (needs numpy, scipy and ffmpeg)

A machine like this has a spark gap that fires 120 times a second. All of it is built from single sparks, so that what is
heard as it starts, runs and stops is one and the same machine, faster or slower. Mono: the game places them in the world.
"""
import pathlib, sys
import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt
from make_sounds import RATE, band, clock, crackles, drift, looped, lowpass, moving_band, save, thump

GAP = 120           # sparks a second while it runs


def room(signal, seconds, mix, seed=1):
    """The hard, small room of metal it stands in: bright and short, unlike the halls of the wormholes. What is below 45 Hz stays out: that is the wormhole's."""
    local = np.random.default_rng(seed)
    t = clock(seconds)
    noise = local.standard_normal(len(t))
    tail = band(noise, 260, 2600) * np.exp(-6.5 * t / seconds) + 0.7 * band(noise, 2600, 9000) * np.exp(-10 * t / seconds)
    for delay in (0.0071, 0.0113, 0.0187, 0.0241):       # (its walls)
        tail[int(delay * RATE)] += local.choice([-1, 1]) * np.abs(tail).max() * 2
    dry = np.concatenate([signal, np.zeros(len(tail))])
    wet = fftconvolve(signal, tail)
    wet = np.concatenate([wet, np.zeros(len(dry) - len(wet))])
    out = dry * (1 - mix) + wet / (np.abs(wet).max() + 1e-9) * np.abs(signal).max() * mix
    return sosfilt(butter(2, 45, "highpass", fs=RATE, output="sos"), out)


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
        out += gain * moving_band(source, 60 * n * pitch * (1 + 0.004 * drift(t, 0.4, seed * 10 + i)), 0.012, 10)
    return out / (np.abs(out).max() + 1e-9)


def corona(t, seed):
    """The air round a high voltage, frying: a fine, uneven hiss."""
    local = np.random.default_rng(seed)
    hiss = band(local.standard_normal(len(t)), 3500, 12000) * (0.55 + 0.45 * drift(t, 3, seed + 1))
    return hiss / np.abs(hiss).max()


def running():
    """It holds a gate open. 8 s, seamless: the gap buzzing, swelling and stuttering, the iron humming under it, the air frying, stray snaps."""
    def make(t):
        swell = 0.72 + 0.28 * drift(t, 1.1, 11)
        stutter = np.where(drift(t, 5, 12) > 0.62, 0.35, 1.0)
        stutter = lowpass(stutter, 30, 1)
        buzz = sparks(t, np.full_like(t, GAP), swell * stutter, 13)
        mix = 1.5 * lowpass(buzz, 8000) + 0.26 * coil(t, np.ones_like(t), 14) + 0.10 * corona(t, 15) + 0.8 * crackles(t, 11, 16, sharp=1800)
        return room(np.tanh(1.3 * mix), 0.5, 0.22)[: len(t)]
    return looped(make, 8, overlap=1.0)


def powering_up():
    """A gate is summoned: the gap begins to fire, one spark at a time, faster and faster, while the iron strains upwards. After 2 s, when the
    ball is at its brightest (Rules/CorePower.cs), everything it has gathered goes at once; then it runs."""
    t = clock(5.0)
    full = 2.0
    up = np.clip(t / full, 0, 1)
    per_second = 7 + (GAP - 7) * up ** 2.2
    loud = np.where(t < full, 0.35 + 0.65 * up ** 1.4, np.exp(-(t - full) / 1.5) * 0.9)
    gap = sparks(t, per_second, loud, 21)
    strain = coil(t, 0.35 + 0.65 * up ** 1.5, 22) * np.where(t < full, 0.25 + 0.75 * up ** 2, np.exp(-(t - full) / 1.3))
    whine = moving_band(np.random.default_rng(23).standard_normal(len(t)), 260 * (2700 / 260) ** (up ** 1.3), 0.03, 30)
    whine = whine / np.abs(whine).max() * up ** 2 * np.where(t < full, 1, np.exp(-(t - full) / 0.12))
    after = np.clip(t - full, 0, None)
    bang = band(np.random.default_rng(24).standard_normal(len(t)), 300, 8000) * np.exp(-after / 0.05) * (t >= full)
    bang = bang / np.abs(bang).max() + 0.6 * thump(t, full, top=170, bottom=52, fall=16, decay=5)
    burst = crackles(t, np.where(t >= full, 420 * np.exp(-after / 0.35), 14 * up), 25, sharp=2200)
    mix = 1.5 * gap + 0.32 * strain + 0.34 * whine + 1.2 * bang + 0.8 * burst / np.abs(burst).max()
    return room(np.tanh(1.3 * mix), 1.1, 0.28)


def powering_down():
    """The gate is let go: the gap slows down until its sparks can be counted, the iron sags, and a breaker falls open."""
    t = clock(4.4)
    fall = np.clip(t / 3.5, 0, 1)        # (as long as the ball takes to go dim)
    per_second = np.maximum(GAP * (1 - fall) ** 2.4, 2.2) * (t < 3.3)
    gap = sparks(t, per_second, (0.9 - 0.45 * fall) * (t < 3.3), 31)
    sag = coil(t, 1 - 0.72 * fall ** 0.8, 32) * (1 - fall) ** 1.1
    whine = moving_band(np.random.default_rng(33).standard_normal(len(t)), 2300 * (170 / 2300) ** (fall ** 0.7), 0.03, 30)
    whine = whine / np.abs(whine).max() * (1 - fall) ** 1.6 * np.clip(t / 0.08, 0, 1)
    mix = 1.5 * gap + 0.34 * sag + 0.24 * whine + 0.5 * latch(t, 3.45, 34, 1.0)
    return room(np.tanh(1.3 * mix), 1.1, 0.26)


def zap(seed):
    """One bolt between two parts of the machine: a crack like a whip, then a rasp as it clings on, re-striking as fast as the gap fires, and lets go."""
    local = np.random.default_rng(seed)
    t = clock(0.75)
    lasts = 0.09 + 0.16 * local.random()
    whip = band(local.standard_normal(len(t)), 700, 11000) * np.exp(-t / (0.004 + 0.004 * local.random()))
    rasp = sparks(t, np.full_like(t, GAP * (1.4 + 1.2 * local.random())), np.exp(-t / lasts) * (0.6 + 0.4 * drift(t, 18, seed + 1)), seed + 2)
    fizz = crackles(t, 700 * np.exp(-t / lasts), seed + 3, sharp=3500)
    slap = thump(t, 0, top=260, bottom=85, fall=30, decay=26)
    mix = 1.2 * whip / np.abs(whip).max() + 1.0 * rasp / np.abs(rasp).max() + 0.45 * fizz / (np.abs(fizz).max() + 1e-9) + 0.28 * slap
    return room(np.tanh(1.6 * mix), 0.7, 0.28, seed)


def latch(t, at, seed, size):
    """Heavy steel against steel: a dull knock and the short ring of what it is bolted to."""
    local = np.random.default_rng(seed)
    since = np.clip(t - at, 0, None)
    out = np.zeros_like(t)
    for k, f in enumerate((172, 283, 431, 617, 904, 1390)):
        out += np.sin(2 * np.pi * f * (1 + 0.02 * local.random()) * since) * np.exp(-since * (13 + 9 * k)) * (0.9 ** k)
    knock = band(local.standard_normal(len(t)), 120, 2400) * np.exp(-since / 0.007)
    return size * (0.45 * out + 1.0 * knock / np.abs(knock).max() + 0.45 * thump(t, at, top=160, bottom=62, fall=26, decay=16)) * (t >= at)


def clamps():
    """The rods of the vessel, pulling its plates off or laying them back: bolts let go, pistons hiss for the second it takes (Rules/ArmourBreath.cs), and they lock."""
    t = clock(1.7)
    travel = np.clip((t - 0.07) / 0.06, 0, 1) * np.clip((1.04 - t) / 0.10, 0, 1)
    air = np.random.default_rng(41).standard_normal(len(t))
    hiss = band(air, 1800, 8000) * travel * (0.5 + 0.5 * np.exp(-np.clip(t - 0.07, 0, None) / 0.25))
    slide = moving_band(air, 210 + 170 * np.clip(t, 0, 1), 0.10, 16) * travel
    mix = (latch(t, 0.0, 42, 0.7) + latch(t, 0.055, 43, 0.45) + 0.55 * hiss / np.abs(hiss).max() + 0.22 * slide / np.abs(slide).max()
           + latch(t, 1.02, 44, 1.0) + latch(t, 1.065, 45, 0.6))
    return room(np.tanh(1.2 * mix), 0.9, 0.24)


if __name__ == "__main__":
    out = pathlib.Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    save(out, "coil", running(), -5, fade_out=False)
    save(out, "coil_up", powering_up(), -4)
    save(out, "coil_down", powering_down(), -6)
    for i in range(5):
        save(out, f"zap{i + 1}", zap(900 + i * 41), -5)
    save(out, "clamps", clamps(), -7)
