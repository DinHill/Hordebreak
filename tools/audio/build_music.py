"""Hordebreak music: every track in the game, composed and synthesised from code (GDD: Audio).

Like build_sfx.py, nothing here is sampled, recorded or downloaded: the notes are written by small seeded composition
rules and played by the same oscillators, plucked strings, bells and noise drums. The music is the project's own work
under the project's own licence.

Style: dark folk with chiptune textures. Each stage has one loop in three stems that play together and sum to the full
arrangement, so the game can build the music in layers as the night goes on (GDD: a calm opening, drums from minute 3,
full intensity from minute 8):

    <Track>_Calm.wav   pad, bass, a sparse plucked melody and the stage's colour voice (bells, organ, bone marimba)
    <Track>_Drums.wav  kick, snare, hats and a frame drum
    <Track>_Full.wav   a square-wave arpeggio, a pulse lead with vibrato and a driving bass

The lobby (also the title screen) has one calm stem; the boss has one full stem. Every file is a seamless loop: the
reverb and note tails that run past the end are folded back onto the start, so the last sample runs into the first.
All stems of a track share one gain, so the three together peak at the track's target level.

Output: Assets/_Project/Audio/Music/<Name>.wav (22050 Hz, mono, 16-bit PCM) and tools/audio/music_manifest.json
(name, seconds, bpm, bars, peak dBFS, description). Deterministic: each track draws its randomness from a generator
seeded with the CRC-32 of its name.

    python tools/audio/build_music.py                 # writes every track and the manifest
    python tools/audio/build_music.py --only Boss

Requires Python 3 with NumPy. Uses the instruments in build_sfx.py.
"""
from __future__ import annotations

import argparse
import json
import zlib
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np

import build_sfx as sfx

SR = 22050
sfx.SR = SR  # the shared instruments read the module's rate when they play

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets" / "_Project" / "Audio" / "Music"
MANIFEST = Path(__file__).resolve().parent / "music_manifest.json"
TAIL_S = 3.0          # rendered past the loop's end, then folded onto its start
PEAK_DB = -3.0        # the full mix of a track peaks here

SCALES = {
    "aeolian": [0, 2, 3, 5, 7, 8, 10],
    "dorian": [0, 2, 3, 5, 7, 9, 10],
    "phrygian": [0, 1, 3, 5, 7, 8, 10],
    "harmonic": [0, 2, 3, 5, 7, 8, 11],
}
NOTE_MIDI = {"C": 48, "C#": 49, "D": 50, "D#": 51, "E": 52, "F": 53, "F#": 54, "G": 55, "G#": 56, "A": 57, "A#": 58, "B": 59}


def mhz(midi: float) -> float:
    return 440.0 * 2.0 ** ((midi - 69.0) / 12.0)


@dataclass
class Track:
    name: str
    bpm: float
    key: str
    scale: str
    progression: list[int]           # one scale degree per bar
    colour: str                      # bell, organ, marimba, glass, choir
    stems: tuple[str, ...] = ("Calm", "Drums", "Full")
    description: str = ""
    swing: float = 0.0
    lead_octave: int = 1
    density: float = 0.55            # chance a melody slot holds a note
    drums: str = "folk"              # folk, heavy, boss, soft
    extra: dict = field(default_factory=dict)


A_PROG = [0, 5, 2, 6, 0, 5, 3, 4]
B_PROG = [3, 0, 6, 2, 3, 5, 4, 4]

TRACKS = [
    Track("Music_GraveyardForest", 92, "D", "aeolian", A_PROG + B_PROG, "bell",
          description="Graveyard Forest: D minor, plucked lute over a slow pad, a bell every other bar."),
    Track("Music_DrownedChapel", 78, "E", "dorian", [0, 3, 0, 6, 5, 3, 4, 4, 0, 3, 5, 6, 3, 4, 0, 4], "organ",
          description="Drowned Chapel: E dorian, a drowned organ and slow bells, the slowest of the stages.", density=0.45),
    Track("Music_OssuaryHills", 104, "A", "phrygian", [0, 1, 0, 6, 5, 1, 0, 4, 3, 1, 0, 6, 5, 6, 1, 0], "marimba",
          description="Ossuary Hills: A phrygian, a bone marimba and a quick lute.", swing=0.12),
    Track("Music_AshenAbbey", 112, "C", "harmonic", [0, 5, 3, 4, 0, 5, 1, 4, 5, 3, 0, 4, 5, 6, 4, 4], "choir",
          description="Ashen Abbey: C harmonic minor, a choir pad, a saw lead and heavier drums.", drums="heavy", density=0.6),
    Track("Music_FrostfellBarrows", 84, "F#", "aeolian", [0, 3, 5, 4, 0, 3, 6, 4, 5, 6, 0, 3, 5, 6, 4, 4], "glass",
          description="Frostfell Barrows: F# minor, glassy bells and a cold triangle melody.", density=0.5),
    Track("Music_Lobby", 70, "A", "aeolian", [0, 5, 3, 4, 0, 5, 6, 4], "bell", stems=("Calm",),
          description="The lobby and title screen: A minor, a quiet lute and pad by the campfire.", density=0.4, drums="soft"),
    Track("Music_Boss", 140, "D", "harmonic", [0, 0, 5, 4, 0, 0, 1, 4, 5, 5, 3, 4, 0, 5, 1, 4], "choir", stems=("Full",),
          description="Boss: D harmonic minor at 140, driving bass, toms and a pulse lead.", drums="boss", density=0.7),
]


class Song:
    """One track's timing, harmony and buffers."""

    def __init__(self, track: Track):
        self.t = track
        self.rng = np.random.default_rng(zlib.crc32(track.name.encode()))
        self.beat = 60.0 / track.bpm
        self.bar = 4 * self.beat
        self.bars = len(track.progression)
        self.length = self.bars * self.bar
        self.root = NOTE_MIDI[track.key]
        self.scale = SCALES[track.scale]

    def buf(self) -> np.ndarray:
        return np.zeros(sfx.ns(self.length + TAIL_S))

    def degree(self, d: int, octave: int = 0) -> int:
        """Scale degree (any integer) to a MIDI note."""
        o, i = divmod(d, 7)
        return self.root + 12 * (o + octave) + self.scale[i]

    def chord(self, bar: int) -> list[int]:
        d = self.t.progression[bar % self.bars]
        return [d, d + 2, d + 4]

    def at(self, bar: int, beat: float) -> float:
        swing = self.t.swing * self.beat if (beat * 2) % 2 == 1 else 0.0  # pushes the off-beat eighths
        return bar * self.bar + beat * self.beat + swing


# ----------------------------------------------------------------------------------------------------------------------
# Voices
# ----------------------------------------------------------------------------------------------------------------------


def pad(song: Song) -> np.ndarray:
    """Held chords: two detuned waves per note, slow attack and release, darkened."""
    out = song.buf()
    shape = {"organ": "square", "choir": "saw"}.get(song.t.colour, "triangle")
    for bar in range(song.bars):
        dur = song.bar + 0.4
        for d in song.chord(bar):
            f = mhz(song.degree(d, 0))
            n = sfx.ns(dur)
            v = 0.5 * (sfx.osc(shape, f * 0.997, n, 0.5) + sfx.osc(shape, f * 1.003, n, 0.5))
            v *= sfx.env_adsr(n, 0.35, 0.3, 0.8, 0.45)
            sfx.add(out, v, song.at(bar, 0), 0.16)
    cutoff = {"organ": 900.0, "choir": 1400.0, "glass": 1800.0}.get(song.t.colour, 1100.0)
    return sfx.lowpass(out, cutoff)


def bass(song: Song, driving: bool) -> np.ndarray:
    """Roots on beats 1 and 3, or driving eighths with the fifth on the off-beats."""
    out = song.buf()
    for bar in range(song.bars):
        root = song.chord(bar)[0]
        if driving:
            for e in range(8):
                d = root if e % 2 == 0 or e == 7 else root + 4
                v = sfx.tone("pulse", mhz(song.degree(d, -2)), song.beat * 0.5, decay=0.12, duty=0.25)
                sfx.add(out, v, song.at(bar, e * 0.5), 0.22)
        else:
            for beat in (0, 2):
                v = sfx.tone("triangle", mhz(song.degree(root, -1)), song.beat * 1.9, decay=0.9, attack=0.01)
                sfx.add(out, v, song.at(bar, beat), 0.4)
    return out


def motif(song: Song, bars: int = 2) -> list[tuple[float, float, int]]:
    """A phrase: (beat from the phrase start, length in beats, step from the chord's root in scale degrees)."""
    notes = []
    beat = 0.0
    step = 0
    while beat < 4 * bars:
        length = song.rng.choice([0.5, 0.5, 1.0, 1.0, 1.5, 2.0])
        if song.rng.random() < song.t.density:
            step = int(np.clip(step + song.rng.choice([-2, -1, -1, 0, 1, 1, 2, 3]), -2, 7))
            notes.append((beat, float(length), step))
        beat += length
    return notes


def melody(song: Song, voice: str, octave: int, gain: float, sections: int = 2) -> np.ndarray:
    """A phrase per section, played over each two bars with the chord moving under it."""
    out = song.buf()
    phrases = [motif(song) for _ in range(sections)]
    per = max(1, song.bars // sections)
    for start in range(0, song.bars, 2):
        phrase = phrases[min(sections - 1, start // per)]
        for beat, length, step in phrase:
            bar = start + int(beat // 4)
            if bar >= song.bars:
                continue
            d = song.chord(bar)[0] + step
            f = mhz(song.degree(d, octave))
            dur = length * song.beat
            if voice == "lute":
                v = sfx.pluck(f, dur + 0.6, song.rng, decay=0.995)
            elif voice == "lead":
                v = sfx.tone("pulse", f, dur * 0.95, decay=dur * 0.8 + 0.1, attack=0.01, duty=0.25, vib=0.012, vib_delay=0.12)
            elif voice == "saw":
                v = sfx.lowpass(sfx.tone("saw", f, dur * 0.95, decay=dur * 0.7 + 0.1, attack=0.01, vib=0.01, vib_delay=0.1), 2200.0)
            else:  # triangle
                v = sfx.tone("triangle", f, dur, decay=dur * 0.9 + 0.1, attack=0.01, vib=0.008, vib_delay=0.15)
            sfx.add(out, v, song.at(start, beat), gain)
    return out


def colour(song: Song) -> np.ndarray:
    """The stage's own voice: on the first beat of every other bar, or a broken chord for the marimba."""
    out = song.buf()
    c = song.t.colour
    for bar in range(song.bars):
        tones = song.chord(bar)
        if c == "marimba":
            for i, beat in enumerate((0, 0.75, 1.5, 2.5)):
                d = tones[i % 3]
                v = sfx.bell(mhz(song.degree(d, 1)), 0.4, 0.09, ((1.0, 1.0, 1.0), (3.93, 0.3, 0.25)))
                sfx.add(out, v, song.at(bar, beat), 0.18)
        elif bar % 2 == 0:
            if c == "glass":
                for i, d in enumerate(tones):
                    v = sfx.bell(mhz(song.degree(d, 2)), 2.0, 0.7, ((1.0, 1.0, 1.0), (2.76, 0.4, 0.6), (5.4, 0.2, 0.35)))
                    sfx.add(out, v, song.at(bar, i * 0.5), 0.12)
            elif c in ("bell", "organ", "choir"):
                v = sfx.bell(mhz(song.degree(tones[0], 1)), 3.0, 0.9)
                sfx.add(out, v, song.at(bar, 0), 0.16)
    return out


def arp(song: Song) -> np.ndarray:
    """Square-wave arpeggio in sixteenths, up and down the chord an octave over the melody."""
    out = song.buf()
    pattern = [0, 1, 2, 3, 2, 1]
    for bar in range(song.bars):
        tones = song.chord(bar) + [song.chord(bar)[0] + 7]
        for s in range(16):
            d = tones[pattern[s % len(pattern)]]
            v = sfx.tone("pulse", mhz(song.degree(d, 1)), song.beat * 0.25, decay=0.06, duty=0.125)
            sfx.add(out, v, song.at(bar, s * 0.25), 0.08)
    return out


def kick() -> np.ndarray:
    return sfx.thump(115.0, 42.0, 0.32, 0.11)


def snare(rng) -> np.ndarray:
    n = sfx.ns(0.18)
    body = sfx.tone("triangle", 185.0, 0.18, decay=0.04)
    rattle = sfx.svf(sfx.noise(n, rng), 1900.0, 0.8, "bp") * sfx.env_exp(n, 0.06)
    return body * 0.6 + rattle


def hat(rng) -> np.ndarray:
    n = sfx.ns(0.05)
    return sfx.highpass(sfx.noise(n, rng), 5000.0) * sfx.env_exp(n, 0.012)


def frame_drum(rng) -> np.ndarray:
    n = sfx.ns(0.25)
    return sfx.thump(190.0, 120.0, 0.25, 0.08) + 0.25 * sfx.lowpass(sfx.noise(n, rng), 900.0) * sfx.env_exp(n, 0.03)


def tom(f: float) -> np.ndarray:
    return sfx.thump(f, f * 0.6, 0.3, 0.12)


def drums(song: Song) -> np.ndarray:
    out = song.buf()
    rng = song.rng
    style = song.t.drums
    k, sn = kick(), snare(rng)
    for bar in range(song.bars):
        fill = bar % 8 == 7
        if style == "soft":
            sfx.add(out, frame_drum(rng), song.at(bar, 0), 0.25)
            sfx.add(out, frame_drum(rng), song.at(bar, 2.5), 0.15)
            continue
        kicks = [0, 2] if style == "folk" else [0, 1.5, 2, 3.5] if style == "heavy" else [0, 1, 2, 3]
        for b in kicks:
            sfx.add(out, k, song.at(bar, b), 0.55)
        for b in (1, 3):
            sfx.add(out, sn, song.at(bar, b), 0.32 if style == "folk" else 0.4)
        for e in range(8):
            sfx.add(out, hat(rng), song.at(bar, e * 0.5), 0.07 if e % 2 else 0.1)
        if style == "folk":
            sfx.add(out, frame_drum(rng), song.at(bar, 3.5), 0.2)
        if fill:
            for i, b in enumerate((3, 3.25, 3.5, 3.75)):
                sfx.add(out, tom(170.0 - 25.0 * i), song.at(bar, b), 0.35)
        if style == "boss":
            for b in (0.5, 2.5):
                sfx.add(out, tom(110.0), song.at(bar, b), 0.3)
    return out


# ----------------------------------------------------------------------------------------------------------------------
# Arrangement and output
# ----------------------------------------------------------------------------------------------------------------------


def stems(song: Song) -> dict[str, np.ndarray]:
    t = song.t
    calm_lead = "triangle" if t.colour == "glass" else "lute"
    full_lead = "saw" if t.colour == "choir" else "lead"
    parts: dict[str, np.ndarray] = {}
    if "Calm" in t.stems:
        calm = pad(song) + bass(song, False) + colour(song) + melody(song, calm_lead, 1, 0.3)
        parts["Calm"] = sfx.reverb(calm, 0.0, rt60=2.2, mix=0.25)
    if "Drums" in t.stems:
        parts["Drums"] = sfx.reverb(drums(song), 0.0, rt60=0.9, mix=0.12)
    if "Full" in t.stems:
        full = arp(song) + melody(song, full_lead, t.lead_octave + 1, 0.16) + bass(song, True)
        if t.stems == ("Full",):  # the boss carries everything in one stem
            full = full + pad(song) * 0.8 + drums(song) + colour(song)
        parts["Full"] = sfx.reverb(full, 0.0, rt60=1.6, mix=0.18)
    return parts


def fold(x: np.ndarray, loop_n: int) -> np.ndarray:
    """A seamless loop: everything past the loop's end is added back onto its start."""
    out = x[:loop_n].copy()
    tail = x[loop_n:]
    while len(tail):
        m = min(len(tail), loop_n)
        out[:m] += tail[:m]
        tail = tail[m:]
    return out - np.mean(out)


def render(track: Track) -> list[dict]:
    song = Song(track)
    loop_n = sfx.ns(song.length)
    parts = {k: fold(v, loop_n) for k, v in stems(song).items()}
    mix = sum(parts.values())
    gain = 10.0 ** (PEAK_DB / 20.0) / float(np.max(np.abs(mix)))
    OUT.mkdir(parents=True, exist_ok=True)
    rows = []
    for stem, x in parts.items():
        name = f"{track.name}_{stem}"
        data = np.clip(np.round(x * gain * 32767.0), -32767, 32767).astype("<i2")
        sfx.write_wav(OUT / f"{name}.wav", data)
        peak = 20.0 * np.log10(max(1e-9, float(np.max(np.abs(x * gain)))))
        rows.append({"name": name, "seconds": round(song.length, 3), "bpm": track.bpm, "bars": song.bars,
                     "peak_db": round(peak, 2), "description": track.description})
        print(f"  {name}: {song.length:.1f} s, peak {peak:.1f} dBFS")
    return rows


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--only", nargs="*", help="track names, or parts of them (e.g. Boss Lobby)")
    args = parser.parse_args()
    chosen = [t for t in TRACKS if not args.only or any(o.lower() in t.name.lower() for o in args.only)]
    manifest = json.loads(MANIFEST.read_text()) if MANIFEST.exists() and args.only else []
    names = {r["name"] for t in chosen for r in manifest if r["name"].startswith(t.name)}
    manifest = [r for r in manifest if r["name"] not in names]
    for t in chosen:
        print(t.name)
        manifest += render(t)
    manifest.sort(key=lambda r: r["name"])
    MANIFEST.write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    main()
