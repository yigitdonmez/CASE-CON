"""
Builds the game's sound effects from downloaded CC0 packs.

    python -I tools/import_sfx.py            (run from the repo root; needs ffmpeg on PATH and numpy)

Sources (put them in ./sounds, not committed with the app):
  * Kenney zips as downloaded: kenney_interface-sounds.zip, kenney_ui-audio.zip, kenney_impact-sounds.zip,
    kenney_casino-audio.zip  (all CC0, kenney.nl)
  * Freesound CC0 files in ./sounds/freesound/<id>_<anything>.(wav|mp3|ogg|flac)  (the id is the number in the
    sound's URL, e.g. https://freesound.org/people/BMacZero/sounds/160678/ -> 160678_typewriter.wav)

Every output goes to src/ProjectTrust.App/Resources/Raw/sfx/<name>.wav as 16-bit mono 44.1 kHz: silence trimmed,
a short fade-out, loudness evened out (RMS target, peak capped at -1 dBFS). A cue whose source is missing keeps its
current (synthesized) file. CREDITS.txt is rewritten with the source and license of every file.
"""
import glob
import io
import os
import subprocess
import sys
import wave
import zipfile

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, 'sounds')
OUT = os.path.join(ROOT, 'src', 'ProjectTrust.App', 'Resources', 'Raw', 'sfx')
RATE = 44100

# name -> (source, description, options). Source: "kenney:<pack>:<file stem>" or "freesound:<id>";
# "a + b" plays a, then b (short gap) — e.g. a switch click followed by a beep.
# Options: rms (target RMS dBFS, louder = closer to 0), pitch (semitones), max_ms (hard cut), start_ms (skip),
#          focus_ms (keep only this much around the loudest hit: for long recordings with several hits/silence).
PLAN = {
    # --- Kenney (CC0) ---
    'tap1':   ('kenney:ui-audio:click3', 'soft button click', {'rms': -24}),
    'tap2':   ('kenney:ui-audio:click5', 'soft button click (variant)', {'rms': -24}),
    'count1': ('kenney:interface-sounds:select_001', 'score count blip', {'rms': -22}),
    'count2': ('kenney:interface-sounds:select_002', 'score count blip (variant)', {'rms': -22}),
    'tick':   ('kenney:interface-sounds:tick_002', 'last-seconds tick', {'rms': -20}),
    'good':   ('kenney:interface-sounds:confirmation_002', 'positive reveal', {'rms': -20}),
    'bad':    ('kenney:interface-sounds:error_005', 'negative reveal', {'rms': -20}),
    'paper1': ('kenney:casino-audio:card-shove-2', 'paper/folder slide', {'rms': -22, 'start_ms': 140, 'max_ms': 520}),
    'paper2': ('kenney:casino-audio:card-shove-4', 'paper/folder slide (variant)', {'rms': -22, 'start_ms': 140, 'max_ms': 520}),
    'gavel':  ('kenney:impact-sounds:impactWood_medium_002', 'gavel strike', {'rms': -15}),
    'lamp':   ('kenney:interface-sounds:switch_002', 'lamp switch (Parmak İzi)', {'rms': -18}),
    'toggle': ('kenney:interface-sounds:toggle_002', 'settings switch (sound on/off)', {'rms': -22}),
    'open':   ('kenney:interface-sounds:maximize_001', 'sheet opens (in-game rules)', {'rms': -24}),
    'package1': ('kenney:impact-sounds:impactPlank_medium_001', 'parcel lands (Sıcak Paket)', {'rms': -18}),
    'package2': ('kenney:impact-sounds:impactPlank_medium_003', 'parcel lands (variant)', {'rms': -18}),
    'polygraph': ('kenney:interface-sounds:switch_002 + kenney:interface-sounds:question_003',
                  'polygraph switched on (Sahte Dedektör)', {'rms': -20}),
    # --- Freesound (CC0, verified on each sound page) ---
    'type1':  ('freesound:160678', 'typewriter key', {'rms': -20}),
    'type2':  ('freesound:160678', 'typewriter key (pitched variant)', {'rms': -20, 'pitch': 1.5}),
    'type3':  ('freesound:160678', 'typewriter key (pitched variant)', {'rms': -20, 'pitch': -1.5}),
    'alarm':  ('freesound:54047', 'time-up buzzer', {'rms': -22, 'max_ms': 900}),
    'boom':   ('freesound:335152', 'explosion (El Bombası, Sıcak Paket)', {'rms': -14, 'max_ms': 1800}),
    # Real rubber stamp replaces the Kenney thud when present (stamp2 = same hit, a bit lower).
    'stamp1': ('freesound:448474', 'rubber stamp', {'rms': -16, 'focus_ms': 380}),
    'stamp2': ('freesound:448474', 'rubber stamp (lower variant)', {'rms': -16, 'focus_ms': 380, 'pitch': -1.5}),
    'click':  ('freesound:460852', 'dry fire click (Son Tetik)', {'rms': -15, 'focus_ms': 260}),
    'bell':   ('freesound:444813', 'typewriter bell (new case page)', {'rms': -20, 'focus_ms': 1200}),
    'bang':   ('freesound:844540', 'gunshot (Son Tetik)', {'rms': -13}),
}

# Kenney fallbacks for cues that prefer a Freesound recording (used until that file is downloaded).
FALLBACK = {
    'stamp1': ('kenney:impact-sounds:impactPunch_medium_000', 'rubber stamp thud', {'rms': -16}),
    'stamp2': ('kenney:impact-sounds:impactPunch_medium_003', 'rubber stamp thud (variant)', {'rms': -16}),
    'click':  ('kenney:impact-sounds:impactMetal_light_002', 'revolver dry click', {'rms': -16}),
}

FREESOUND = {  # id -> (title, author, url) — license verified as "Creative Commons 0" on the sound page
    '160678': ('typewriter.wav', 'BMacZero', 'https://freesound.org/people/BMacZero/sounds/160678/'),
    '54047': ('buzzer.wav', 'guitarguy1985', 'https://freesound.org/people/guitarguy1985/sounds/54047/'),
    '335152': ('Explosion Test', 'Apenguin73', 'https://freesound.org/people/Apenguin73/sounds/335152/'),
    '448474': ('es-stamp.wav', 'eddies2000', 'https://freesound.org/people/eddies2000/sounds/448474/'),
    '460852': ('GUNRif_M1 GARAND DRY FIRE_MP.wav', 'MPierluissi', 'https://freesound.org/people/MPierluissi/sounds/460852/'),
    '444813': ('typewriter bell', 'MasterNavigator', 'https://freesound.org/people/MasterNavigator/sounds/444813/'),
    '844540': ('Gun (Pistol) Shot', 'synth2', 'https://freesound.org/people/synth2/sounds/844540/'),
}


def decode(data: bytes) -> np.ndarray:
    p = subprocess.run(['ffmpeg', '-v', 'error', '-i', 'pipe:0', '-ac', '1', '-ar', str(RATE), '-f', 'f32le', 'pipe:1'],
                       input=data, capture_output=True, check=True)
    return np.frombuffer(p.stdout, np.float32).astype(np.float64)


def kenney_bytes(pack: str, stem: str):
    z = os.path.join(SRC, f'kenney_{pack}.zip')
    if not os.path.exists(z):
        return None
    with zipfile.ZipFile(z) as zf:
        for n in zf.namelist():
            if os.path.splitext(os.path.basename(n))[0] == stem:
                return zf.read(n)
    return None


def freesound_bytes(sid: str):
    for f in glob.glob(os.path.join(SRC, 'freesound', f'{sid}_*')) + glob.glob(os.path.join(SRC, 'freesound', f'{sid}.*')):
        with open(f, 'rb') as fh:
            return fh.read()
    return None


def process(x: np.ndarray, opts: dict) -> np.ndarray:
    if opts.get('start_ms'):
        x = x[int(RATE * opts['start_ms'] / 1000):]
    if opts.get('focus_ms') and len(x):
        hit = int(np.argmax(np.abs(x)))
        start = max(0, hit - int(RATE * 0.04))
        x = x[start: start + int(RATE * opts['focus_ms'] / 1000)].copy()
    if opts.get('pitch'):
        factor = 2 ** (opts['pitch'] / 12)  # resample: higher pitch = shorter
        idx = np.arange(0, len(x) - 1, factor)
        x = np.interp(idx, np.arange(len(x)), x)
    peak = np.abs(x).max() or 1.0
    on = np.where(np.abs(x) > peak * 10 ** (-45 / 20))[0]  # trim below -45 dB of the peak
    if len(on):
        x = x[max(0, on[0] - int(RATE * 0.002)): on[-1] + int(RATE * 0.03)]
    if opts.get('max_ms'):
        x = x[:int(RATE * opts['max_ms'] / 1000)]
    fade = min(len(x) // 4, int(RATE * 0.012))
    if fade > 0:
        x[-fade:] *= np.linspace(1, 0, fade)
    # Loudness: RMS over the active part to the target, then cap the peak at -1 dBFS.
    active = x[np.abs(x) > np.abs(x).max() * 0.05] if len(x) else x
    rms = np.sqrt(np.mean(active ** 2)) if len(active) else 1.0
    x = x * (10 ** (opts.get('rms', -20) / 20) / max(rms, 1e-9))
    cap = 10 ** (-1 / 20)
    if np.abs(x).max() > cap:
        x = x * (cap / np.abs(x).max())
    return x


def write_wav(path: str, x: np.ndarray):
    pcm = (np.clip(x, -1, 1) * 32767).astype('<i2')
    with wave.open(path, 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(pcm.tobytes())


def main():
    rows, missing = [], []
    for name, (source, desc, opts) in PLAN.items():
        if ' + ' in source:  # sequence of Kenney sounds
            parts = [p.strip().split(':') for p in source.split(' + ')]
            datas = [kenney_bytes(p[1], p[2]) for p in parts]
            if any(d is None for d in datas):
                missing.append((name, source))
                continue
            gap = np.zeros(int(RATE * 0.06))
            seq = []
            for d in datas:
                seq += [process(decode(d), {'rms': opts.get('rms', -20)}), gap]
            x = process(np.concatenate(seq[:-1]), dict(opts))
            write_wav(os.path.join(OUT, f'{name}.wav'), x)
            rows.append((f'{name}.wav', desc, ' + '.join(f'Kenney "{p[1]}" pack, {p[2]}.ogg' for p in parts) + ' (kenney.nl)',
                         len(x) / RATE * 1000))
            print(f'{name:8s} {len(x) / RATE * 1000:6.0f} ms  <- {source}')
            continue
        kind, *rest = source.split(':')
        data = kenney_bytes(rest[0], rest[1]) if kind == 'kenney' else freesound_bytes(rest[0])
        if data is None and name in FALLBACK:
            source, desc, opts = FALLBACK[name]
            kind, *rest = source.split(':')
            data = kenney_bytes(rest[0], rest[1])
        if data is None:
            missing.append((name, source))
            continue
        x = process(decode(data), dict(opts))
        write_wav(os.path.join(OUT, f'{name}.wav'), x)
        if kind == 'kenney':
            credit = f'Kenney "{rest[0]}" pack, {rest[1]}.ogg (kenney.nl)'
        else:
            title, author, url = FREESOUND[rest[0]]
            credit = f'Freesound #{rest[0]} "{title}" by {author} ({url})'
        rows.append((f'{name}.wav', desc, credit, len(x) / RATE * 1000))
        print(f'{name:8s} {len(x) / RATE * 1000:6.0f} ms  <- {source}')

    present = {r[0] for r in rows}
    synth = sorted(f for f in os.listdir(OUT) if f.endswith('.wav') and f not in present)
    with open(os.path.join(OUT, 'CREDITS.txt'), 'w', encoding='utf-8', newline='\n') as fh:
        fh.write('CASE:CON - sound effect credits\n============================\n\n')
        fh.write('Built by tools/import_sfx.py. Every source below is CC0 1.0 (public domain dedication):\n')
        fh.write('no attribution is required; sources are listed so their origin can always be shown.\n')
        fh.write('Format: 16-bit PCM WAV, mono, 44.1 kHz, trimmed, loudness evened out (peak <= -1 dBFS).\n\n')
        for f, desc, credit, ms in rows:
            fh.write(f'{f:11s} {desc:36s} {credit}\n')
        if synth:
            fh.write('\nProcedurally synthesized for this project (Python + numpy, tools/synth_sfx.py), CC0:\n')
            for f in synth:
                fh.write(f'{f}\n')
    if missing:
        print('\nstill synthesized (source not found):', ', '.join(f'{n} ({s})' for n, s in missing))


if __name__ == '__main__':
    sys.exit(main())
