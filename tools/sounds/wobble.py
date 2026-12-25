"""What a wormhole in a globe of glass does to the sound round it: the deep wobble. Used by electric.py; why it sounds as it does: station.md.

It stretches and squeezes the space that sound goes through. So everything near it bends in pitch as it swings, and gets brighter and duller with it.
"""
import numpy as np
from machinery import even
from make_sounds import RATE, band, drift, gliding_lowpass, lowpass, moving_band


def swing(t, rate, seed, uneven=0.3):
    """Where it is in its swing, in radians. rate: swings a second (one number, or one per sample). It never keeps an even pace: that would be a synth."""
    return 2 * np.pi * np.cumsum(np.broadcast_to(rate, t.shape) * (1 + uneven * drift(t, 0.45, seed))) / RATE


def bent(signal, phase, most):
    """The signal as it comes through space that swings: most = how far its pitch goes up and down (0.05: about a semitone; one number, or one per sample)."""
    pitch = np.broadcast_to(most, signal.shape) * np.sin(phase)
    late = np.cumsum(pitch)                                     # (a pitch that is off by so much runs ahead by that much more with every sample)
    late -= np.linspace(late[0], late[-1], len(late))
    n = np.arange(len(signal))
    return np.interp(np.clip(n + late, 0, len(n) - 1), n, signal)


def deep(t, phase, seed, root=41.2, bends=0.06, throbs=0.55, dark=110, bright=800):
    """The wobble itself: a body round its root that bends, throbs and opens up with each swing. root, bends, throbs: one number or one per sample.
    (Overdriven, so that small speakers let its depth be heard by its overtones.)"""
    source = np.random.default_rng(seed).standard_normal(len(t))
    up = 0.5 + 0.5 * np.sin(phase)
    pitch = np.broadcast_to(root, t.shape) * (1 + np.broadcast_to(bends, t.shape) * np.sin(phase))
    body = np.zeros_like(t)
    for i, (n, gain) in enumerate(((1, 0.8), (1.5, 0.45), (2, 1.0), (3, 0.7), (4, 0.6), (6, 0.42), (8, 0.3), (12, 0.2))):
        body += gain * even(moving_band(source, np.maximum(24, pitch * n * (1 + 0.006 * drift(t, 0.3, seed * 10 + i))), 0.04, 14))
    depth = np.broadcast_to(throbs, t.shape)
    pushed = np.tanh(2.6 * even(body) + 0.25) - np.tanh(0.25)
    opened = gliding_lowpass(pushed, dark * (bright / dark) ** up, order=2)
    return (opened + 0.9 * band(opened, 130, 700)) * (1 - depth * (1 - up ** 1.2))


def glass(t, phase, seed, base=212.0):
    """The globe, bent by it: a faint bowed moan on the strongest swings. Its tones are blurred and lie at no interval, as those of a hollow ball do, so it can't be taken for a bell."""
    source = np.random.default_rng(seed).standard_normal(len(t))
    out = np.zeros_like(t)
    for i, (n, gain) in enumerate(((1, 1.0), (1.43, 0.8), (2.07, 0.5), (2.71, 0.35), (3.3, 0.2))):
        out += gain * even(moving_band(source, base * n * (1 + 0.035 * np.sin(phase - 0.5 * i) + 0.02 * drift(t, 0.5, seed * 10 + i)), 0.035, 12))
    pressed = np.clip(np.sin(phase - 0.7), 0, 1) ** 2 * np.clip(0.6 + 0.8 * drift(t, 0.4, seed + 3), 0, 1)
    return lowpass(even(out) * pressed, 1500)
