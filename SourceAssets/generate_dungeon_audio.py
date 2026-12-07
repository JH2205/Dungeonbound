"""Render the original Dungeonbound effects and seamless ambient loops. Requires NumPy."""
from pathlib import Path
import uuid
import wave

import numpy as np


RATE = 24000
TAU = 2 * np.pi
RNG = np.random.default_rng(82421)
OUT = Path(__file__).resolve().parents[1] / "Assets" / "Resources" / "DungeonAudio"


def time(duration):
    return np.arange(round(duration * RATE)) / RATE


def sine(t, frequency, sweep=0):
    return np.sin(TAU * (frequency * t + sweep * t * t / 2))


def envelope(t, attack, decay):
    return np.minimum(t / attack, 1) * np.exp(-t / decay)


def noise(t, low, high):
    frequencies = np.fft.rfftfreq(len(t), 1 / RATE)
    spectrum = np.fft.rfft(RNG.standard_normal(len(t)))
    band = np.minimum(1, frequencies / max(low, 1)) ** 3
    band *= 1 / (1 + (frequencies / high) ** 6)
    signal = np.fft.irfft(spectrum * band, n=len(t))
    return signal / max(np.std(signal), .001) * .34


def finish(t, signal, length=.025):
    return signal * np.clip((t[-1] - t) / length, 0, 1)


def export(name, data, peak, loop=False):
    data = data * (peak / max(np.max(np.abs(data)), .0001))
    pcm = (np.clip(data, -1, 1) * 32767).astype("<i2")
    wav = OUT / f"{name}.wav"
    with wave.open(str(wav), "wb") as file:
        file.setparams((1 if pcm.ndim == 1 else pcm.shape[1], 2, RATE, 0, "NONE", ""))
        file.writeframes(pcm.tobytes())
    meta = wav.with_suffix(".wav.meta")
    if not meta.exists():
        guid = uuid.uuid5(uuid.NAMESPACE_URL, f"Dungeonbound/DungeonAudio/{name}.wav").hex
        meta.write_text(
            f"fileFormatVersion: 2\nguid: {guid}\n"
            "AudioImporter:\n  externalObjects: {}\n  serializedVersion: 8\n"
            "  defaultSettings:\n    serializedVersion: 2\n    loadType: 0\n"
            f"    sampleRateSetting: 0\n    sampleRateOverride: {RATE}\n"
            "    compressionFormat: 0\n    quality: 1\n    conversionMode: 0\n"
            f"    preloadAudioData: 1\n  platformSettingOverrides: {{}}\n  forceToMono: {0 if loop else 1}\n"
            "  normalize: 0\n  loadInBackground: 0\n  ambisonic: 0\n  3D: 1\n",
            encoding="utf-8",
        )


def effect(name, duration, build, peak=.66):
    t = time(duration)
    export(name, finish(t, build(t)), peak)


def note(t, start, frequency, decay=.18, color=.27):
    shifted = np.maximum(t - start, 0)
    tone = sine(shifted, frequency) + color * sine(shifted, frequency * 2.005)
    tone += color * .28 * sine(shifted, frequency * 3.02)
    return tone * envelope(shifted, .009, decay)


def chime(name, notes, length, peak=.63):
    effect(name, length, lambda t: sum(note(t, *values) for values in notes), peak)


def step(t, body_frequency, grit):
    heel = .9 * sine(t, body_frequency, -94) * envelope(t, .005, .050)
    gravel = grit * noise(t, 180, 2900) * envelope(t, .004, .055)
    scrape = .25 * noise(t, 560, 4800) * envelope(np.maximum(t - .061, 0), .008, .035)
    return heel + gravel + scrape


def metal(t, frequency, decay, start=0):
    s = np.maximum(t - start, 0)
    ring = sine(s, frequency) + .34 * sine(s, frequency * 1.81)
    return (ring + .95 * noise(t, 510, 6700)) * envelope(s, .002, decay)


def rush(t, low=170, high=3800):
    swell = np.sin(np.pi * np.minimum(1, t / (t[-1] * .91))) ** 1.6
    return noise(t, low, high) * swell


def blast(t, center, decay):
    crack = noise(t, 130, 5100) * envelope(t, .004, .075)
    thunder = (.88 * sine(t, center, -35) + noise(t, 24, 390)) * envelope(t, .013, decay)
    debris = .6 * noise(t, 220, 2500) * envelope(np.maximum(t - .105, 0), .020, decay * .76)
    return crack + thunder + debris


def warning(t, start, sweep, gritty=.24):
    contour = np.minimum(1, t * 19) * (1 - .64 * (t / t[-1]) ** 3)
    layer = sine(t, start, sweep) + .24 * sine(t, start * 2.32, sweep * 1.92)
    return contour * (layer + gritty * noise(t, 95, 1350)) * (.78 + .22 * sine(t, 15))


def ambience(name, duration, root, scale, mode):
    t = time(duration)
    phase = TAU * t / duration

    def loop_tone(hz, phase_offset=0):
        return np.sin(round(hz * duration) * phase + phase_offset)

    base = np.zeros_like(t)
    wide = np.zeros_like(t)
    for index, interval in enumerate(scale):
        hertz = root * (2 ** (interval / 12))
        breathing = .64 + .36 * np.sin((index + 1) * phase + index * 1.8)
        base += (.21 / (1 + index * .35)) * breathing * loop_tone(hertz, index * 1.2)
        wide += (.10 / (1 + index * .48)) * breathing * loop_tone(hertz * 1.992, -index * .8)
    air = noise(t, 35 if mode == "dungeon" else 100, 430 if mode == "dungeon" else 880)
    base += .12 * air * (.68 + .32 * loop_tone(2 / duration))
    wide += .06 * noise(t, 70, 780)

    if mode == "hub":
        for i, interval in enumerate((19, 24, 26, 31, 24, 21, 19, 16)):
            shifted = (t - .55 - i * duration / 8) % duration
            pitch = root * 2 ** (interval / 12)
            wide += .115 * note(shifted, 0, pitch, .77, .17)
    elif mode == "dungeon":
        base += .085 * loop_tone(root / 2) * (.45 + .55 * loop_tone(1 / duration))
        for i in range(4):
            shifted = (t - i * duration / 4 - .4) % duration
            wide += .075 * note(shifted, 0, root * (3.01 if i % 2 else 2.02), .63, .36)
    else:
        period = duration / 32
        for i in range(32):
            shifted = (t - i * period) % duration
            pulse = sine(shifted, 56, -31) * envelope(shifted, .009, .13)
            base += (.145 if i % 4 == 0 else .077 if i % 2 == 0 else .033) * pulse
            if i % 4 == 2:
                wide += .13 * note(shifted, 0, root * 2, .27, .54)
        wide += .083 * loop_tone(root * 4 * (2 ** (1 / 12))) * (.5 + .5 * loop_tone(4 / duration))
    export(name, np.column_stack((base + wide, base + np.roll(wide, 233) * .75)), .62, loop=True)


def render():
    OUT.mkdir(parents=True, exist_ok=True)
    effect("step_stone_a", .21, lambda t: step(t, 121, .94))
    effect("step_stone_b", .20, lambda t: step(t, 106, 1.17))
    effect("step_bone", .19, lambda t: .5 * step(t, 157, .56) + .42 * metal(t, 980, .016))
    effect("step_heavy", .32, lambda t: step(t, 71, 1.1) + .47 * metal(t, 255, .074))
    effect("jump", .20, lambda t: .73 * step(t, 149, .69) + .31 * rush(t, 510, 2700))
    effect("land", .27, lambda t: step(t, 89, 1.10) + .39 * noise(t, 81, 560) * envelope(t, .006, .075))
    effect("dodge", .49, lambda t: .85 * rush(t) + .48 * step(t, 96, .9))
    effect("stance", .19, lambda t: .64 * rush(t, 550, 4600) + .31 * metal(t, 840, .031))
    effect("equip", .25, lambda t: .7 * metal(t, 440, .037) + .65 * metal(t, 940, .036, .111) + .4 * rush(t, 440, 2400))
    effect("dry", .14, lambda t: .72 * metal(t, 790, .022) + .34 * metal(t, 450, .014, .033))
    effect("reload_out", .24, lambda t: .58 * metal(t, 490, .054) + .65 * metal(t, 1025, .038, .092))
    effect("reload_in", .23, lambda t: .86 * metal(t, 610, .042) + .57 * metal(t, 1130, .028, .060))
    effect("armor", .25, lambda t: metal(t, 510, .044) + .7 * metal(t, 1137, .065) + .47 * step(t, 171, .54))
    effect("stone_hit", .22, lambda t: step(t, 189, 1.61) + .42 * metal(t, 2330, .042))
    effect("bones_fall", .68, lambda t: sum(.86 ** i * metal(t, f, .067, delay) for i, (f, delay) in
           enumerate(((520,0), (730,.045), (350,.092), (744,.19), (690,.27), (495,.38)))))
    effect("hurt", .43, lambda t: .84 * blast(t, 99, .10) + .16 * warning(t, 188, -149))
    chime("hit", ((0, 625, .07, .27), (.024, 858, .066, .19)), .21)
    chime("weak_hit", ((0, 690, .11, .43), (.04, 1037, .12, .3), (.08, 1480, .13, .19)), .35)
    effect("snipe_warning", .89, lambda t: warning(t, 740, 770, .12), .57)
    effect("boss_aim", .66, lambda t: .68 * warning(t, 343, 447) + .30 * metal(t, 492, .16))
    effect("boss_charge", .94, lambda t: warning(t, 105, 96, .7) + .62 * sine(t, 48, 13) * rush(t, 37, 530))
    effect("boss_fuse", .80, lambda t: warning(t, 296, -205, .38) + .42 * sine(t, 790, -410) * sine(t, 13))
    effect("boss_wave", 1.08, lambda t: blast(t, 68, .29) + .42 * rush(t, 45, 490))
    effect("boss_blast", 1.05, lambda t: blast(t, 80, .24))
    effect("boss_lob", .47, lambda t: .76 * blast(t, 113, .09) + .62 * warning(t, 562, -570))
    chime("boss_phase", ((0, 98, .68, .56), (.13, 139, .53, .48), (.26, 185, .59, .44)), 1.35)
    chime("boss_intro", ((0, 87, .78, .65), (.24, 131, .71, .4), (.51, 165, .78, .34)), 1.9, .72)
    effect("gate", .66, lambda t: .62 * rush(t, 70, 1620) + .61 * metal(t, 211, .087, .38))
    effect("chest", .44, lambda t: .55 * metal(t, 455, .057) + .43 * note(t, .10, 554, .16) + .55 * note(t, .15, 831, .16))
    chime("supply", ((0, 440, .17, .25), (.085, 554, .17, .24), (.16, 659, .18, .2)), .52)
    chime("gold", ((0, 847, .11, .57), (.043, 1204, .14, .40), (.094, 980, .14, .34)), .38)
    chime("upgrade", ((0, 309, .18, .31), (.086, 461, .21, .31), (.17, 617, .26, .21)), .70)
    chime("relic", ((0, 370, .22, .24), (.094, 554, .23, .27), (.20, 740, .23, .19), (.34, 1108, .28, .15)), .91)
    chime("room_clear", ((0, 330, .20, .19), (.11, 493, .23, .23), (.23, 659, .26, .25)), .79)
    chime("menu_open", ((0, 392, .10, .23), (.041, 588, .085, .19)), .23)
    chime("menu_close", ((0, 494, .10, .23), (.04, 370, .08, .21)), .23)
    chime("denied", ((0, 197, .13, .41), (.12, 146, .14, .45)), .40)
    chime("defeat", ((0, 261, .40, .23), (.20, 196, .5, .29), (.42, 155, .67, .34)), 1.7)
    chime("result", ((0, 261, .28, .19), (.15, 392, .33, .19), (.30, 523, .44, .27), (.49, 659, .58, .21)), 1.75)
    effect("portal_transit", 1.08, lambda t: .76 * rush(t, 100, 2700) + .61 * warning(t, 164, 484, .23) * np.sin(np.pi * t / t[-1]))
    t = time(8)
    portal = (sine(t, 98) + .22 * sine(t, 196.25)) * (.66 + .22 * sine(t, .375) + .12 * sine(t, .5))
    export("portal_hum", portal + .51 * noise(t, 45, 610), .43, loop=True)
    ambience("hub_loop", 24, 130.81, (0, 7, 12, 16), "hub")
    ambience("dungeon_loop", 24, 73.42, (0, 7, 12, 15), "dungeon")
    ambience("boss_loop", 20, 65.41, (0, 7, 12, 13), "boss")


if __name__ == "__main__":
    render()
