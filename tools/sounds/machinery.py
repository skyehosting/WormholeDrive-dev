"""What is heavy in a station machine, and what turns in it: gears, a rotor, a pump, steel that seats. Used by electric.py.

Nothing here rings on a note of its own: steel this thick, bolted down, is dull. A few clear tones that fade together are a bell, and sound like a cartoon.
"""
import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt
from make_sounds import RATE, band, clock, drift, lowpass, moving_band, thump


def even(signal):
    """At its loudest, 1."""
    return signal / (np.abs(signal).max() + 1e-9)


def steady(signal):
    """As strong as any other steady sound: a buzz is all peaks and a rumble has none, so their peaks can't be compared."""
    return signal / (np.sqrt(np.mean(signal ** 2)) + 1e-9)


def hall(signal, seconds, mix, seed=1):
    """The hall of steel a machine this big stands in: the walls answer first, then what is low rolls on longest. Below 30 Hz there is only the wormhole."""
    local = np.random.default_rng(seed)
    t = clock(seconds)
    noise = local.standard_normal(len(t))
    tail = 1.2 * band(noise, 38, 240) * np.exp(-4.2 * t / seconds) + band(noise, 240, 1500) * np.exp(-7 * t / seconds) + 0.35 * band(noise, 1500, 6000) * np.exp(-13 * t / seconds)
    for delay in (0.013, 0.021, 0.034, 0.047):
        tail[int(delay * RATE)] += local.choice([-1, 1]) * np.abs(tail).max() * 1.6
    dry = np.concatenate([signal, np.zeros(len(tail))])
    wet = fftconvolve(signal, tail)
    wet = np.concatenate([wet, np.zeros(len(dry) - len(wet))])
    return sosfilt(butter(2, 30, "highpass", fs=RATE, output="sos"), dry * (1 - mix) + even(wet) * np.abs(signal).max() * mix)


def tooth(seed, low, high, dies):
    """One tooth meeting the next: a dry tick, over in a few milliseconds, in the box the gears sit in."""
    local = np.random.default_rng(seed)
    t = clock(0.03)
    return even(band(local.standard_normal(len(t)), low, high) * np.exp(-t / dies) * np.clip(t / 0.0002, 0, 1))


def gear(t, per_second, seed, low=500, high=3800, dies=0.0022, teeth=13):
    """A gear turning: per_second (one value per sample) is how many teeth meet. It runs a little out of true, so every turn swells and fades, and no two teeth are alike."""
    local = np.random.default_rng(seed)
    turned = np.cumsum(per_second) / RATE + local.random()
    at = np.flatnonzero(np.diff(np.floor(turned), prepend=np.floor(turned[0])) > 0)
    strength = (1 + 0.45 * np.sin(2 * np.pi * turned[at] / teeth)) * np.clip(local.normal(1, 0.22, len(at)), 0.3, 1.8)
    strength *= np.clip(per_second[at] / (per_second.max() + 1e-9), 0, 1) ** 0.5
    at = np.clip(at + (local.normal(0, 0.0004, len(at)) * RATE).astype(int), 0, len(t) - 1)
    out = np.zeros_like(t)
    for kind in range(5):
        hits = np.zeros_like(t)
        mine = local.integers(0, 5, len(at)) == kind
        np.add.at(hits, at[mine], strength[mine])
        out += fftconvolve(hits, tooth(seed * 100 + kind, low, high, dies))[: len(t)]
    return out


def motor(t, speed, seed, top=950):
    """The small electric motor that drives them: a whirr that climbs with its speed (0 to 1) and is never one clear note."""
    source = np.random.default_rng(seed).standard_normal(len(t))
    at = top * (0.22 + 0.78 * speed) * (1 + 0.012 * drift(t, 9, seed + 1))
    return even(moving_band(source, at, 0.045, 24) + 0.5 * moving_band(source, 2.02 * at, 0.05, 24)) * speed


def seat(t, at, seed, size=1.0):
    """Something heavy comes to rest on steel: a dull knock, the weight behind it, and a second, smaller one as the slack goes out of it."""
    local = np.random.default_rng(seed)
    out = np.zeros_like(t)
    for late, loud in ((0, 1.0), (0.019 + 0.008 * local.random(), 0.5)):
        since = np.clip(t - at - late, 0, None)
        on = t >= at + late
        knock = band(local.standard_normal(len(t)), 90, 700) * np.exp(-since / 0.014) * on
        edge = band(local.standard_normal(len(t)), 900, 4200) * np.exp(-since / 0.0022) * on
        mass = lowpass(local.standard_normal(len(t)), 130, 3) * np.exp(-since / 0.05) * on
        out += loud * (0.9 * even(knock) + 0.28 * even(edge) + 0.8 * even(mass) + 0.7 * thump(t, at + late, top=88, bottom=41, fall=22, decay=15))
    return size * out


def click(t, at, seed, size=1.0):
    """A brake or a pawl lets go: small, dry, near."""
    since = np.clip(t - at, 0, None)
    snap = np.random.default_rng(seed).standard_normal(len(t))
    return size * (t >= at) * (even(band(snap, 1400, 6500) * np.exp(-since / 0.0014) * (t >= at)) + 0.6 * even(band(snap, 260, 900) * np.exp(-since / 0.006) * (t >= at)))


def rotor(t, speed, seed, root=46.3, turns=1.9):
    """Tonnes of iron going round: a deep body that throbs as it turns, over the rumble it gives the floor. speed 1 = at full speed.
    (Its root is the fifth over the hum of a wormhole, so the two lie well together.)"""
    local = np.random.default_rng(seed)
    source = local.standard_normal(len(t))
    speed = np.broadcast_to(speed, t.shape)
    body = np.zeros_like(t)
    for i, (n, gain) in enumerate(((1, 1.0), (2, 0.95), (3, 0.6), (4, 0.38), (6, 0.2))):
        body += gain * even(moving_band(source, np.maximum(24, root * n * speed * (1 + 0.012 * drift(t, 0.3, seed * 10 + i))), 0.045, 12))
    turn = 2 * np.pi * np.cumsum(turns * speed) / RATE
    throb = 0.66 + 0.24 * np.sin(turn) + 0.10 * np.sin(2 * turn + 1)
    floor = lowpass(local.standard_normal(len(t)), 95, 3)
    grit = band(local.standard_normal(len(t)), 160, 620) * np.clip(np.sin(turn + 0.6), 0, 1) ** 3
    heavy = np.tanh(3.2 * (even(body) * throb + 0.4 * even(floor) * speed))        # (overdriven: small speakers let the depth be heard by its overtones)
    return heavy + 0.30 * even(grit) * speed


def pump(t, every, seed):
    """A big pump pushing coolant round: a soft, low stroke, and the valve that shuts behind it."""
    local = np.random.default_rng(seed)
    out = np.zeros_like(t)
    for k in range(int(t[-1] / every) + 1):
        at = k * every + 0.02 * local.normal()
        since = np.clip(t - at, 0, None)
        stroke = np.clip(since / 0.13, 0, 1) * np.exp(-np.clip(since - 0.13, 0, None) / 0.12) * (since > 0)
        wash = band(local.standard_normal(len(t)), 70, 420) * stroke
        out += even(wash) * (0.85 + 0.3 * local.random()) + 0.55 * seat(t, at + 0.34, seed * 50 + k, 0.5)
    return out
