"""Turn the downloaded CC0 sources (ArtSource/AudioSource/Downloads) into game-ready WAVs in Assets/_Game/Audio/Imported
and write sounds.csv. Run inside Blender:  blender -b --factory-startup --python ArtSource/AudioSource/process_sounds.py
Recordings only, never a synthesized sound (the owner's wish). Every source below was checked on its download page (license field) before use; see SOURCES."""
import sys, pathlib
HERE = pathlib.Path(__file__).parent
sys.path.insert(0, str(HERE))
import numpy as np
import audio_tools as at

DL = HERE / 'Downloads'
ROOT = HERE.parent.parent
OUT = ROOT / 'Assets/_Game/Audio/Imported'
RATE = 44100

SOURCES = {  # folder: (sourceUrl, author, license)
    'kenney_impact': ('https://kenney.nl/assets/impact-sounds', 'Kenney', 'CC0'),
    'kenney_rpg': ('https://kenney.nl/assets/rpg-audio', 'Kenney', 'CC0'),
    'kenney_interface': ('https://kenney.nl/assets/interface-sounds', 'Kenney', 'CC0'),
    'oga_fantozzi': ('https://opengameart.org/content/fantozzis-footsteps-grasssand-stone', 'Fantozzi', 'CC0'),
    'oga_doorset': ('https://opengameart.org/content/door-open-door-close-set', 'qubodup', 'CC0'),
    'oga_woodmetal': ('https://opengameart.org/content/100-cc0-metal-and-wood-sfx', 'rubberduck', 'CC0'),
    'oga_clicks': ('https://opengameart.org/content/10-clicks-and-switches', 'StarNinjas', 'CC0'),
    'oga_breaker': ('https://opengameart.org/content/sfx-circuit-breaker', 'CleytonKauffman', 'CC0'),
    'oga_fan': ('https://opengameart.org/content/sound-effect-large-fan-loop', 'Kresiek The Furry', 'CC0'),
    'oga_ghostbreath': ('https://opengameart.org/content/ghost-breath', 'qubodup', 'CC0'),
    'oga_breathing': ('https://opengameart.org/content/breathing-tired', 'mikeask', 'CC0'),
    'oga_ghostly': ('https://opengameart.org/content/4-atmospheric-ghostly-loops', 'Independent.nu', 'CC0'),
    'oga_crickets': ('https://opengameart.org/content/crickets-ambient-noise-loopable', 'Wolfgang_', 'CC0'),
    'oga_rain': ('https://opengameart.org/content/rain-ambient-not-loopable-2-versions-available', 'OveMelaa', 'CC0'),
    'oga_jumpscare': ('https://opengameart.org/content/jumpscare-sound', 'Orcblood Finegold', 'CC0'),
    'oga_horrorsfx': ('https://opengameart.org/content/horror-sfx', 'TinyWorlds', 'CC0'),
    'oga_horrorhit': ('https://opengameart.org/content/horror-hit-soundpack-1', 'psychhead_', 'CC0'),
    'oga_creature': ('https://opengameart.org/content/80-cc0-creature-sfx', 'rubberduck', 'CC0'),
    'oga_vinrax': ('https://opengameart.org/content/horror-scream1', 'Vinrax', 'CC0'),
    'oga_ghostmoans': ('https://opengameart.org/content/ghost-monster-voice-moaning-growling', 'qubodup', 'CC0'),
    'oga_bones': ('https://opengameart.org/content/deep-bone-crackbreak-sfx', 'Zane Little Music', 'CC0'),
    'oga_heartbeat': ('https://opengameart.org/content/heartbeat-sounds', 'bart', 'CC0'),
    'oga_car': ('https://opengameart.org/content/car-1-1', 'Yaroslav_Novikov', 'CC0'),
    'bsb_phone': ('https://bigsoundbank.com/mobile-phone-vibrator-2-s0023.html', 'Joseph Sardin', 'CC0'),
    'bsb_diesel': ('https://bigsoundbank.com/big-diesel-engine-s0967.html', 'Joseph Sardin', 'CC0'),
    'bsb_chair': ('https://bigsoundbank.com/chair-s0666.html', 'Joseph Sardin', 'CC0'),
    'bsb_steelbars': ('https://bigsoundbank.com/fall-2-sheet-steel-bars-3-s1778.html', 'Joseph Sardin', 'CC0'),
    'bsb_metalgrind': ('https://bigsoundbank.com/small-metal-grinding-1-s0322.html', 'DavidGreck', 'CC0'),
    'bsb_metalbin': ('https://bigsoundbank.com/metal-trash-can-s1266.html', 'Joseph Sardin', 'CC0'),
    'bsb_plasticcup': ('https://bigsoundbank.com/plastic-cup-falling-s0630.html', 'Joseph Sardin', 'CC0'),
    'bsb_plastictube': ('https://bigsoundbank.com/plastic-tube-s0628.html', 'cecilegatina', 'CC0'),
    'bsb_canvasbag': ('https://bigsoundbank.com/canvas-bag-on-floor-s0576.html', 'Joseph Sardin', 'CC0'),
    'bsb_doorslam4': ('https://bigsoundbank.com/door-slamming-4-s1501.html', 'Joseph Sardin', 'CC0'),
    'bsb_doorslam3': ('https://bigsoundbank.com/door-slamming-3-s1339.html', 'Joseph Sardin', 'CC0'),
    'bsb_knock_light_door': ('https://bigsoundbank.com/knock-on-a-light-door-s0374.html', 'Joseph Sardin', 'CC0'),
    'bsb_knock_glass_french': ('https://bigsoundbank.com/striking-at-a-glass-door-s0198.html', 'Joseph Sardin', 'CC0'),
    'bsb_knock_glass_2': ('https://bigsoundbank.com/knock-on-the-glass-door-2-s0320.html', 'DavidGreck', 'CC0'),
    'bsb_oldswitch': ('https://bigsoundbank.com/old-switch-s0540.html', 'Joseph Sardin', 'CC0'),
    'bsb_switch5': ('https://bigsoundbank.com/switch-5-s0321.html', 'DavidGreck', 'CC0'),
    'bsb_desklamp': ('https://bigsoundbank.com/switch-desk-lamp-s0036.html', 'Joseph Sardin', 'CC0'),
    'bsb_rotary': ('https://bigsoundbank.com/rotary-dial-1-s3306.html', 'Joseph Sardin', 'CC0'),
    'bsb_biglock': ('https://bigsoundbank.com/lock-and-big-key-s0378.html', 'Joseph Sardin', 'CC0'),
    'bsb_cassette': ('https://bigsoundbank.com/cassette-player-play-s0565.html', 'Joseph Sardin', 'CC0'),
    'bsb_paper': ('https://bigsoundbank.com/paper-s0785.html', 'Joseph Sardin', 'CC0'),
    'bsb_mobilekey': ('https://bigsoundbank.com/mobile-key-s0176.html', 'Joseph Sardin', 'CC0'),
    'bsb_bronzebell': ('https://bigsoundbank.com/bronze-bell-1-s2703.html', 'Pierre SIBANARCO', 'CC0'),
    'owner_lockdoor': ('supplied by the project owner (lock door.MP3)', 'project owner', 'Owner-supplied (origin not stated)'),
    'owner_music': ('supplied by the project owner (Title.mp3 and End.mp3)', 'project owner', 'Owner-supplied (made with a music generator; its terms are to be confirmed)'),
    'oga_dog': ('https://opengameart.org/content/dog-sounds', 'pauliuw', 'CC0'),
}

rows = []


def src(pattern):
    hits = sorted(DL.rglob(pattern))
    if not hits: raise FileNotFoundError(pattern)
    return hits[0]


def emit(cue, name, data, folder, origin, enabled=True):
    path = OUT / (name + '.wav'); at.write_wav(path, data, RATE)
    url, author, lic = SOURCES[folder]
    s = at.stats(data, RATE)
    print(f'{name:28s} {cue:20s} {s["dur"]:6.2f}s ch{s["ch"]} peak {s["peak"]:6.1f} rms {s["rms"]:6.1f}  <- {origin}')
    rows.append(('' if enabled else '# ') + f'{path.name},{cue},{url},{author},{lic},yes,"{origin}"')


def one_shot(pattern, mono=True, peak=-3, lp=None, trim=True, max_len=None):
    d, r = at.load(src(pattern)); d = at.resample(d, r, RATE)
    if mono: d = at.mono(d)
    if trim: d = at.trim(d, RATE)
    if max_len: d = d[: int(max_len * RATE)]
    if lp: d = at.lowpass_fast(d, RATE, lp)
    # Pad 5 ms of silence first so the fade-in never clips an attack that starts at sample 0 (footsteps, knocks).
    d = np.concatenate([np.zeros((int(.005 * RATE), d.shape[1]), np.float32), d])
    return at.fade(at.normalize_peak(d, peak), RATE)


def bed(pattern, mono=False, rms=-24, lp=None, cross=1.0, start=0.0, length=None):
    d, r = at.load(src(pattern)); d = at.resample(d, r, RATE)
    if mono: d = at.mono(d)
    d = d[int(start * RATE):]
    if length: d = d[: int(length * RATE)]
    if lp: d = at.lowpass_fast(d, RATE, lp)
    return at.loop(at.normalize_rms(d, rms), RATE, cross)


OUT.mkdir(parents=True, exist_ok=True)
SHEET = OUT / 'sounds.csv'; BEGIN, END = '# --- generated by process_sounds.py ---', '# --- end generated ---'
mine, before, after = [], [], []
if SHEET.exists():  # keep rows you added yourself; replace only this script's block and its own files
    part = 0
    for line in SHEET.read_text(encoding='utf-8').splitlines():
        if line == BEGIN: part = 1; continue
        if line == END: part = 2; continue
        (mine if part == 1 else after if part == 2 else before).append(line)
for line in mine:
    name = line.lstrip('# ').split(',')[0]
    if name.endswith('.wav') and (OUT / name).exists(): (OUT / name).unlink()

# Player footsteps on hard floor; stairs on stone.
for i in range(5): emit('step', f'step_concrete_{i + 1}', one_shot(f'footstep_concrete_00{i}.ogg', peak=-4), 'kenney_impact', f'footstep_concrete_00{i}.ogg')
for i, n in enumerate(('StoneL1', 'StoneL2', 'StoneL3', 'StoneR1', 'StoneR2', 'StoneR3')):
    emit('stairs', f'stairs_stone_{i + 1}', one_shot(f'Fantozzi-{n}.flac', peak=-4), 'oga_fantozzi', f'Fantozzi-{n}.flac')
# The professor: heavier leather-soled steps; far away they lose their highs; running steps are cut short.
for i, n in enumerate(('00', '01', '02', '03', '06', '07', '08')):
    emit('ghost_close_step', f'ghost_step_{i + 1}', one_shot(f'footstep{n}.ogg', peak=-3), 'kenney_rpg', f'footstep{n}.ogg')
    emit('ghost_distant_step', f'ghost_step_far_{i + 1}', one_shot(f'footstep{n}.ogg', peak=-9, lp=900), 'kenney_rpg', f'footstep{n}.ogg (low-passed 900 Hz)')
    emit('ghost_run', f'ghost_run_{i + 1}', one_shot(f'footstep{n}.ogg', peak=-2, max_len=.2), 'kenney_rpg', f'footstep{n}.ogg (shortened)')
# Doors: Kenney wooden doors plus the duller (wooden) takes from qubodup's set; the bright squeaky/metal takes are left out.
for i, n in enumerate(('doorOpen_1', 'doorOpen_2')): emit('door_open', f'door_open_k{i + 1}', one_shot(n + '.ogg'), 'kenney_rpg', n + '.ogg')
for i, n in enumerate(('01', '05', '07', '08')): emit('door_open', f'door_open_q{i + 1}', one_shot(f'qubodup-DoorOpen{n}.flac'), 'oga_doorset', f'qubodup-DoorOpen{n}.flac')
for i, n in enumerate(('doorClose_1', 'doorClose_3', 'doorClose_4')): emit('door_close', f'door_close_k{i + 1}', one_shot(n + '.ogg'), 'kenney_rpg', n + '.ogg')
for i, n in enumerate(('06', '07', '08', '09')): emit('door_close', f'door_close_q{i + 1}', one_shot(f'qubodup-DoorClose{n}.flac'), 'oga_doorset', f'qubodup-DoorClose{n}.flac')
emit('door', 'door_generic_1', one_shot('qubodup-DoorOpen07.flac'), 'oga_doorset', 'qubodup-DoorOpen07.flac')

# A chair or old furniture creaking in an empty room.
for i, n in enumerate(('wood_squeak_01', 'wood_squeak_02')): emit('chair', f'chair_creak_{i + 1}', one_shot(n + '.ogg', peak=-5), 'oga_woodmetal', n + '.ogg')
for i, n in enumerate(('creak1', 'creak2')): emit('chair', f'chair_creak_k{i + 1}', one_shot(n + '.ogg', peak=-5), 'kenney_rpg', n + '.ogg')
# Keys picked up; light switch.
for i, n in enumerate(('keys_02', 'keys_03')): emit('pickup', f'pickup_keys_{i + 1}', one_shot(n + '.ogg', mono=False, peak=-6), 'oga_woodmetal', n + '.ogg')
for i, n in enumerate(('switch on', 'switch off')): emit('click', f'click_switch_{i + 1}', one_shot(n + '.wav', peak=-4), 'oga_breaker', n + '.wav')
emit('click', 'click_3', one_shot('click.4.ogg', peak=-5), 'oga_clicks', 'click.4.ogg')
# Breathing: slowed breath for patrol, tired breathing when it closes in.
gb = one_shot('ghostbreath.flac', peak=-3)
emit('ghost_patrol_breath', 'ghost_breath_slow', gb, 'oga_ghostbreath', 'ghostbreath.flac')
emit('breath', 'breath_1', gb, 'oga_ghostbreath', 'ghostbreath.flac')
emit('ghost_heavy_breath', 'ghost_breath_heavy', one_shot('breathing tired.wav', peak=-3, lp=7000), 'oga_breathing', 'breathing tired.wav (low-passed 7 kHz to tame hiss)')
# A locked door tried from outside: the owner's own recording. Silence before and after is cut so the rattle answers the key press.
d, r = at.load(src('lock_door.mp3')); d = at.mono(at.resample(d, r, RATE))[int(.44 * RATE): int(1.28 * RATE)]
emit('door_locked', 'door_locked_rattle', at.fade(at.normalize_peak(d, -2), RATE, fin=.003, fout=.12), 'owner_lockdoor', 'lock door.MP3 (silence trimmed, level raised)')


# Jumpscares. A scare works when it is instant, loud, and sounds like a throat rather than like music: a human-range scream
# doubled by the same scream slowed into a monster's voice, over an orchestral-style hit and a cluster of strings that will not
# resolve, all of it ringing in a concrete corridor. 'impact' is the body-felt half (sub drop and slam) stacked under it.
def layer(pattern, pitch=1.0, gain=1.0, start=0.0, length=None, hp=None):
    d, r = at.load(src(pattern)); d = at.mono(at.resample(d, r, RATE))
    d = d[int(start * RATE):] if start or length else at.trim(d, RATE, pad=.002)
    if length: d = d[: int(length * RATE)]
    if pitch != 1: d = at.resample(d, RATE, int(RATE / pitch))
    if hp: d = d - at.lowpass_fast(d, RATE, hp)
    return at.normalize_peak(at.fade(d, RATE, fin=.001, fout=.04 if len(d) > .1 * RATE else len(d) / RATE / 3), 0) * gain


def decay(d, rate, tremolo=0.0):
    t = np.arange(len(d))[:, None] / RATE
    return d * np.exp(-t * rate) * (1 - tremolo * .5 * (1 + np.sin(2 * np.pi * 13 * t)))


def corridor(d, seconds=1.7, wet=.32, seed=5):
    """Concrete corridor: a dense, darkening noise tail convolved with the hit."""
    n = int(seconds * RATE); rng = np.random.default_rng(seed); t = np.arange(n) / RATE
    ir = rng.standard_normal(n) * np.exp(-t * 3.6); ir = at.lowpass_fast(ir[:, None].astype(np.float32), RATE, 4200)[:, 0]
    ir[: int(.012 * RATE)] = 0; size = 1 << int(np.ceil(np.log2(len(d) + n)))
    tail = np.fft.irfft(np.fft.rfft(d[:, 0], size) * np.fft.rfft(ir, size), size)[: len(d)]
    return d + (tail / max(np.abs(tail).max(), 1e-9) * np.abs(d).max() * wet)[:, None].astype(np.float32)


def scare(parts, length, drive=2.4, peak=-.5, wet=.32, seed=5):
    out = np.zeros((int(length * RATE), 1), np.float32)
    for start, d in parts:
        a = int((start + .002) * RATE); n = min(len(d), len(out) - a); out[a:a + n] += d[:n]
    out = np.tanh(corridor(out, wet=wet, seed=seed) * drive) / np.tanh(drive)
    return at.fade(at.normalize_peak(out, peak), RATE, fin=.0015, fout=min(.6, length * .7))


HIT = dict(start=.14, length=2.6)  # the recorded jumpscare from the moment it strikes
STRINGS = (('horror_effect1.wav', 6.4), ('horror_effect2.wav', 4.9))
VOICES = (  # (file, pitch, gain, start): the scream, its slowed double, and a second throat
    (('scream_01.ogg', .86, 1.0, 0), ('scream_01.ogg', .58, .8, .02), ('roar_03.ogg', .6, .5, .05)),
    (('scream_02.ogg', .95, 1.0, 0), ('scream_02.ogg', .52, .85, .015), ('scream_01.ogg', .72, .5, .18)),
    (('scream_01.ogg', 1.12, .8, 0), ('scream_02.ogg', .7, 1.0, .03), ('scream_01.ogg', .46, .7, .06)),
    (('scream_02.ogg', .62, 1.0, 0), ('scream_01.ogg', .64, .9, .05), ('monster_06.ogg', .5, .6, .02)))
for i, throats in enumerate(VOICES):
    strings, at_s = STRINGS[i % 2]
    parts = [(0, layer('jumpscare.wav', 1 - .06 * i, .8, **HIT))]
    parts += [(start, layer(f, pitch, gain)) for f, pitch, gain, start in throats]
    parts += [(0, decay(layer(strings, p, g, at_s, 2.6, hp=300), 1.5, .35)) for p, g in ((2.0, .5), (2.13, .42), (2.9, .22))]
    emit('sting', f'scare_scream_{i + 1}', scare(parts, 2.8), 'oga_creature',
         f'{" + ".join(sorted({v[0] for v in throats}))} (rubberduck) with jumpscare.wav (Orcblood Finegold, opengameart.org/content/jumpscare-sound) and {strings} (TinyWorlds, opengameart.org/content/horror-sfx); layered, pitched, corridor reverb')
for i, (low, slam) in enumerate((('Bassy 5.wav', 'impactMetal_heavy_000.ogg'), ('Very Bassy 3.wav', 'impactPlate_heavy_001.ogg'))):
    parts = [(0, decay(layer(low, 1.0, 1.0, .3, 3.0), .9)), (0, layer(slam, .42, .9)), (0, layer('impactPunch_heavy_001.ogg', .55, 1.0)), (0, layer('jumpscare.wav', .6, .5, **HIT))]
    emit('impact', f'scare_impact_{i + 1}', scare(parts, 2.4, drive=2.0, peak=-3, wet=.2), 'oga_horrorhit',
         f'{low} (Horror Hit Soundpack 1) with jumpscare.wav (Orcblood Finegold, opengameart.org/content/jumpscare-sound) and {slam}, impactPunch_heavy_001 (Kenney Impact Sounds)')
# The thrown chair: a real chair dragged over tiles, slowed until it is heavy, its frame creaking on top. Then the crash: steel and
# shell hitting the floor, bouncing twice.
for i, (at_s, length, creak, pitch) in enumerate(((30.98, .92, 'wood_squeak_01.ogg', .62), (26.16, .84, 'creak3.ogg', .7), (24.34, .8, 'wood_squeak_02.ogg', .55))):
    emit('chair_drag', f'chair_drag_{i + 1}', scare([(0, layer('bsb_chair.wav', .8, 1.0, at_s, length)), (.02, layer(creak, pitch, .3)), (0, layer('impactMetal_light_00%d.ogg' % i, .7, .25))], 1.4, drive=1.7, peak=-5, wet=.2), 'bsb_chair',
         f'bsb_chair.wav from {at_s} s with {creak} (rubberduck / Kenney RPG) and impactMetal_light (Kenney); layered, pitched, corridor reverb')
for i, (metal, wood) in enumerate((('metal_falling_01.ogg', 'wood_falling_05.ogg'), ('metal_falling_02.ogg', 'wood_falling_06.ogg'))):
    parts = [(0, layer('impactMetal_heavy_00%d.ogg' % i, .6, 1.0)), (0, layer('wood_slam_02.ogg', .7, .9)), (.01, layer(metal, .85, .9)), (.05, layer(wood, .8, .7)), (.27, layer('impactMetal_medium_00%d.ogg' % i, .75, .5)), (.43, layer('impactMetal_light_00%d.ogg' % i, .8, .3))]
    emit('chair_crash', f'chair_crash_{i + 1}', scare(parts, 1.9, drive=2.2, peak=-.5, wet=.3), 'oga_woodmetal', f'{metal} + {wood} + wood_slam_02.ogg (rubberduck) with impactMetal (Kenney Impact Sounds); layered, pitched, corridor reverb')
# A body against a locked classroom door: the leaf booms, the latch and the glass rattle a moment later.
for i in range(4):
    parts = [(0, layer('wood_slam_0%d.ogg' % (i + 1), .58 + .04 * i, 1.0)), (0, layer('impactPunch_heavy_00%d.ogg' % i, .5, .9)), (0, layer('impactWood_heavy_00%d.ogg' % i, .45, .8)), (.035, layer('metalLatch.ogg', .85 + .06 * i, .4)), (.05, layer('impactGlass_light_00%d.ogg' % i, .7, .16))]
    emit('door_pound', f'door_pound_{i + 1}', scare(parts, 1.1, drive=2.4, peak=-.5, wet=.26), 'oga_woodmetal', f'wood_slam_0{i + 1}.ogg (rubberduck) with impactPunch, impactWood, impactGlass (Kenney Impact Sounds) and metalLatch.ogg (Kenney RPG Audio); layered, pitched, corridor reverb')
# Knocking on a classroom door, recorded: as somebody knocks (knock), slow and patient (knock_slow), once (knock_once), and a fist hammering
# on the leaf right beside the player, one blow at a time so that the door shakes with it (door_hammer).
DOOR = 'bsb_knock_light_door.wav'; BLOWS = {a: (a - .012, .3) for a in (.02, .31, .64, 2.73, 3.07, 4.04, 5.50, 5.83, 6.15)}
def blow(a, pitch, gain=1.0): return layer(DOOR, pitch, gain, max(BLOWS[a][0], .001), BLOWS[a][1])
for i, (hits, gaps) in enumerate((((.02, .31, .64), (0, .3, .63)), ((2.73, 3.07), (0, .36)), ((5.50, 5.83, 6.15), (0, .34, .66)))):
    emit('knock', f'knock_{i + 1}', scare([(g, blow(a, .88)) for a, g in zip(hits, gaps)], 1.8, drive=1.2, peak=-3, wet=.22), 'bsb_knock_light_door', f'{DOOR} from {hits[0]} s (pitched down a little, corridor reverb)')
for i, (hits, pitch) in enumerate((((4.04, 5.50, .64), .74), ((2.73, 5.83, 4.04), .7))):
    emit('knock_slow', f'knock_slow_{i + 1}', scare([(g, blow(a, pitch, k)) for a, g, k in zip(hits, (0, .78, 1.6), (.8, .9, 1))], 2.8, drive=1.3, peak=-2.5, wet=.34), 'bsb_knock_light_door', f'{DOOR}, three single knocks set apart (pitched down, corridor reverb)')
emit('knock_once', 'knock_once_1', scare([(0, blow(4.04, .78))], 1.3, drive=1.1, peak=-5, wet=.34), 'bsb_knock_light_door', f'{DOOR} from 4.04 s (pitched down, corridor reverb)')
for i, (a, b, slam) in enumerate(((2.26, 6.15, 1), (4.05, 5.83, 2), (8.24, .31, 3), (10.04, 4.04, 4), (.45, 5.50, 1))):
    parts = [(0, layer('bsb_knock_glass_french.wav', .6, 1.0, a - .012, .3)), (0, blow(b, .62, .9)), (0, layer(f'wood_slam_0{slam}.ogg', .6, .55)), (.03, layer('metalLatch.ogg', .9 + .05 * i, .22))]
    emit('door_hammer', f'door_hammer_{i + 1}', scare(parts, .9, drive=2.6, peak=-.5, wet=.24), 'bsb_knock_glass_french', f'bsb_knock_glass_french.wav from {a} s with {DOOR}, wood_slam_0{slam}.ogg (rubberduck) and metalLatch.ogg (Kenney RPG Audio); layered, pitched, corridor reverb')
emit('glass_tap', 'glass_tap_1', scare([(0, layer('bsb_knock_glass_2.wav', .95, 1.0, .1, 1.15))], 1.5, drive=1.1, peak=-6, wet=.14), 'bsb_knock_glass_2', 'bsb_knock_glass_2.wav (level raised, corridor reverb)')
# Things that fall by themselves (FallingThing) and the door that slams.
for i, (at_s, length) in enumerate(((.13, .45), (.94, .78))):
    emit('fan_creak', f'fan_creak_{i + 1}', scare([(0, layer('bsb_metalgrind.wav', .55, 1.0, at_s, length))], 1.6, drive=1.8, peak=-4, wet=.22), 'bsb_metalgrind', f'bsb_metalgrind.wav from {at_s} s (pitched down, corridor reverb)')
for i, (pitch, metal) in enumerate(((.62, 'metal_falling_01.ogg'), (.74, 'metal_falling_02.ogg'))):
    parts = [(0, layer('bsb_steelbars.wav', pitch, 1.0, .07, .75)), (0, layer('impactMetal_heavy_00%d.ogg' % i, .5, .9)), (0, layer('wood_slam_02.ogg', .6, .7)), (.2, layer(metal, .8, .6)), (.46, layer('bsb_steelbars.wav', pitch * 1.25, .35, .07, .75))]
    emit('fan_crash', f'fan_crash_{i + 1}', scare(parts, 2.2, drive=2.1, peak=-.5, wet=.3), 'bsb_steelbars', f'bsb_steelbars.wav with {metal} + wood_slam_02.ogg (rubberduck) and impactMetal_heavy (Kenney Impact Sounds); layered, pitched, corridor reverb')
for i, (a, b) in enumerate(((3.31, 4.17), (5.07, 2.51), (6.91, .87))):
    parts = [(0, layer('bsb_canvasbag.wav', .72, 1.0, a, .22)), (0, layer('impactSoft_heavy_00%d.ogg' % i, .6, .7)), (.15, layer('bsb_canvasbag.wav', .85, .45, b, .2))]
    emit('carton_fall', f'carton_fall_{i + 1}', scare(parts, 1.3, drive=1.6, peak=-1.5, wet=.2), 'bsb_canvasbag', f'bsb_canvasbag.wav from {a} and {b} s with impactSoft_heavy (Kenney Impact Sounds); layered, pitched, corridor reverb')
for i, (f, at_s, length, folder) in enumerate((('bsb_plastictube.wav', .03, .36, 'bsb_plastictube'), ('bsb_plastictube.wav', .87, .34, 'bsb_plastictube'), ('bsb_plasticcup.wav', 11.27, .6, 'bsb_plasticcup'), ('bsb_plasticcup.wav', 17.51, .42, 'bsb_plasticcup'))):
    emit('bottle_fall', f'bottle_fall_{i + 1}', scare([(0, layer(f, .9, 1.0, at_s, length))], 1.0, drive=1.2 if 'tube' in f else 2.2, peak=-3, wet=.2), folder, f'{f} from {at_s} s (pitched, stairwell reverb)')
for i, (slam, rattle) in enumerate(((3.63, 5.37), (8.59, .11))):
    parts = [(0, layer('bsb_metalbin.wav', .9, 1.0, slam, .44)), (.14, layer('bsb_metalbin.wav', 1.0, .5, rattle, 1.1))]
    emit('bin_fall', f'bin_fall_{i + 1}', scare(parts, 1.9, drive=1.7, peak=-1, wet=.26), 'bsb_metalbin', f'bsb_metalbin.wav from {slam} and {rattle} s (layered, corridor reverb)')
emit('clock_fall', 'clock_fall_1', scare([(0, layer('bsb_plastictube.wav', 1.1, .9, .03, .36)), (0, layer('impactPlank_medium_001.ogg', 1.1, .8)), (0, layer('impactGlass_medium_001.ogg', .95, .6)), (.17, layer('bsb_plastictube.wav', 1.25, .4, .87, .34)), (.2, layer('impactGlass_light_002.ogg', 1.1, .3))], 1.2, drive=1.5, peak=-2, wet=.2), 'bsb_plastictube', 'bsb_plastictube.wav with impactPlank_medium, impactGlass (Kenney Impact Sounds); layered, pitched, room reverb')
for i, (f, at_s, length) in enumerate((('bsb_doorslam4', .15, .76), ('bsb_doorslam3', .0, .75))):
    emit('door_slam', f'door_slam_{i + 1}', scare([(0, layer(f + '.wav', .84, 1.0, at_s, length)), (0, layer('impactWood_heavy_00%d.ogg' % i, .5, .5))], 1.8, drive=2.2, peak=-.5, wet=.32), f, f'{f}.wav with impactWood_heavy (Kenney Impact Sounds); pitched down, corridor reverb')
# He has seen the player. Not the hit of a jumpscare but a throat opening: a moan that is there at once and a shriek swelling over it.
for i, (moan, at_s, low, high) in enumerate((('qubodup-GhostMoan03.wav', .08, .8, .92), ('qubodup-GhostMoan04.wav', .72, .86, 1.06), ('qubodup-GhostMoan02.wav', 1.1, .74, .8))):
    parts = [(0, layer(moan, low, 1.0, at_s, 2.6)), (.04, layer('scream_horror1_0.mp3', high, .95, .62, 2.6)), (.1, layer('scream_horror1_0.mp3', high * .56, .5, .9, 2.0)),
             (0, decay(layer(STRINGS[i % 2][0], 2.1 + .09 * i, .3, STRINGS[i % 2][1], 2.4, hp=300), 1.2, .4))]
    emit('ghost_spotted', f'ghost_spotted_{i + 1}', scare(parts, 2.9, drive=1.9, peak=-.8, wet=.4, seed=9 + i), 'oga_ghostmoans',
         f'{moan} (qubodup) with scream_horror1 (Vinrax, opengameart.org/content/horror-scream1) and {STRINGS[i % 2][0]} (TinyWorlds, opengameart.org/content/horror-sfx); layered, pitched, corridor reverb')
# The kill: his voice at arm's length, the neck, a body and a phone on terrazzo, the heart in the ears.
for i, (moan, at_s, pitch) in enumerate((('qubodup-GhostMoan01.wav', .55, .66), ('qubodup-GhostMoan03.wav', .05, .58))):
    emit('ghost_growl', f'ghost_growl_{i + 1}', scare([(0, layer(moan, pitch, 1.0, at_s, 2.4)), (.03, layer('roar_03.ogg', .55, .35))], 3.2, drive=1.6, peak=-1.5, wet=.12), 'oga_ghostmoans', f'{moan} (qubodup) with roar_03.ogg (rubberduck, opengameart.org/content/80-cc0-creature-sfx); pitched down')
for i, (a, b) in enumerate(((1, 6), (8, 4))):
    parts = [(0, layer(f'Deep Break {a}.wav', .92, 1.0)), (.035, layer(f'Deep Break {b}.wav', .74, .8)), (0, layer('impactPunch_heavy_002.ogg', .5, .6))]
    emit('bone_crack', f'bone_crack_{i + 1}', scare(parts, 1.5, drive=1.8, peak=-.5, wet=.1), 'oga_bones', f'Deep Break {a} + {b} (Zane Little Music) with impactPunch_heavy (Kenney Impact Sounds); layered, pitched')
emit('body_fall', 'body_fall_1', scare([(0, layer('impactPunch_heavy_003.ogg', .5, 1.0)), (.02, layer('impactSoft_heavy_001.ogg', .6, 1.0)), (.16, layer('impactSoft_medium_002.ogg', .7, .6)), (.3, layer('impactSoft_medium_000.ogg', .8, .3))], 1.4, drive=1.5, peak=-2, wet=.18), 'kenney_impact', 'impactPunch_heavy, impactSoft_heavy, impactSoft_medium (layered)')
emit('phone_drop', 'phone_drop_1', scare([(0, layer('impactGlass_medium_001.ogg', .9, .6)), (0, layer('impactPlank_medium_001.ogg', 1.3, 1.0)), (.13, layer('impactPlank_medium_002.ogg', 1.5, .5)), (.22, layer('impactGlass_light_002.ogg', 1.1, .3))], 1.1, drive=1.3, peak=-4, wet=.16), 'kenney_impact', 'impactPlank_medium, impactGlass (layered)')
d, r = at.load(src('heartbeat_fast_0.wav')); emit('heartbeat', 'heartbeat_loop', at.fade(at.normalize_peak(at.lowpass_fast(at.mono(at.resample(d, r, RATE)), RATE, 420), -1), RATE, fin=.002, fout=.01), 'oga_heartbeat', 'heartbeat_fast_0.wav (low-passed 420 Hz, loops as recorded)')
# The car of the ending: the recorded approach, cut where it would pass; then a diesel engine ticking over.
emit('car_arrive', 'car_arrive', at.normalize_peak(at.fade(at.mono(at.resample(*at.load(src('car1.wav')), RATE))[int(2.6 * RATE): int(8.3 * RATE)], RATE, fin=.4, fout=1.1), -2), 'oga_car', 'car1.wav (the approach only)')


emit('car_idle', 'car_idle_loop', bed('bsb_diesel.wav', mono=True, rms=-14.6, lp=5000, cross=1.0, start=18, length=12), 'bsb_diesel', 'bsb_diesel.wav (12 s of the steady idle, low-passed 5 kHz, looped)')
for i, at_s in enumerate((.24, 5.22)):
    emit('phone_buzz', f'phone_buzz_{i + 1}', layer('bsb_phone.wav', 1, 10 ** (-4 / 20), at_s, 1.68), 'bsb_phone', f'bsb_phone.wav from {at_s} s')
# The screens. Every one is a real switch, dial, lock, key or sheet of paper, kept short and dry enough to hear many times: moving
# the choice, pressing, going back, a setting switched, a slider or a lock wheel clicking over, starting the game, keys, paper.
def touch(cue, folder, cuts, peak, pitch=1.0, lp=None, wet=.08, tail=.12, note=''):
    for i, (at_s, length) in enumerate(cuts):
        d = layer(folder + '.wav', pitch, 1.0, at_s, length)
        if lp: d = at.lowpass_fast(d, RATE, lp)
        emit(cue, f'{cue}_{i + 1}', scare([(0, d)], length / pitch + tail, drive=.4, peak=peak, wet=wet, seed=21 + i), folder, f'{folder}.wav from {at_s} s{note}')
touch('ui_move', 'bsb_switch5', ((.252, .03), (.772, .03), (1.242, .03), (1.742, .03), (2.332, .03)), -12, .8, 2600, note=' (pitched down, low-passed)')
touch('ui_press', 'bsb_oldswitch', ((1.68, .06), (3.066, .05), (6.24, .06), (12.55, .06)), -5, .8, 6500, .12, .2, ' (pitched down, low-passed)')
touch('ui_back', 'bsb_desklamp', ((.068, .045), (.842, .05), (2.9, .05)), -7, .72, 4200, .1, .16, ' (pitched down, low-passed)')
touch('ui_toggle', 'bsb_desklamp', ((.3, .06), (2.27, .08), (3.4, .06)), -6, .9, 7500, .08, .14, ' (low-passed)')
TEETH = ((.626, .06), (.766, .05), (3.206, .075), (14.482, .07), (.852, .05))
touch('ui_slide', 'bsb_rotary', TEETH, -13, .95, 3600, .04, .06, ' (one tooth of the dial, low-passed)')
touch('lock_wheel', 'bsb_rotary', TEETH, -5, .78, 7000, .1, .14, ' (one tooth of the dial, pitched down)')
touch('ui_start', 'bsb_biglock', ((5.95, 1.02),), -4, .84, None, .42, 1.6, ' (a big key turned, pitched down, corridor reverb)')
touch('paper', 'bsb_paper', ((2.62, .44), (8.23, .24), (13.57, .26), (21.19, .27)), -6, 1.0, 9000, .05, .1)
touch('key_press', 'bsb_mobilekey', ((.02, .06), (1.26, .06), (2.51, .06), (3.87, .06), (5.12, .06)), -6, .92, None, .04, .08)
touch('panel_start', 'bsb_cassette', ((11.612, .3),), -5, .72, None, .14, .4, ' (the play key going down, pitched down)')
touch('milestone', 'bsb_bronzebell', ((.03, 1.2),), -9, .45, 3200, .6, 2.6, ' (pitched down, low-passed, corridor reverb)')
# Loops.
emit('chase_tension', 'chase_tension_eerie', bed('atmoseerie01.mp3.flac', rms=-20, cross=1.5), 'oga_ghostly', 'atmoseerie01 (looped)')
emit('night_ambience', 'night_room_tone', bed('atmoseerie04.mp3.flac', rms=-26, cross=1.5), 'oga_ghostly', 'atmoseerie04 (looped)')
emit('fan', 'fan_server_loop', bed('sfx_zonec_largefanloop.wav', mono=True, rms=-20, cross=1.0), 'oga_fan', 'sfx_zonec_largefanloop.wav (mono, looped)')
emit('bed_crickets', 'bed_crickets_outside', bed('crickets.mp3', rms=-26, lp=6000, cross=1.0), 'oga_crickets', 'crickets.mp3 (heard through glass: low-passed 6 kHz, looped)')
# Rain is processed but off by default: December nights in central Thailand are dry. Remove the # in sounds.csv to use it.
emit('bed_rain', 'bed_rain_outside', bed('Rainy Long Version.ogg', rms=-26, lp=5000, cross=3.0, start=3.0, length=90), 'oga_rain', 'Rainy Long Version.ogg (90 s, low-passed, looped)', enabled=False)
# Dogs somewhere outside, far away.
for i, n in enumerate(('Dog 2.wav', 'Dog.wav', 'Dog 1.wav')):
    emit('distant_dog', f'distant_dog_{i + 1}', one_shot(n, peak=-3, lp=2500), 'oga_dog', n + ' (low-passed 2.5 kHz for distance)')

# The owner's two pieces (ArtSource/AudioSource/Music). The title goes round: the piece dies away at its end, and what is left of it rings on
# under its own beginning. The ending is played once, as it was written, and stops on its wrong note.
def piece(name):
    d, r = at.load(HERE / 'Music' / name); return at.resample(d, r, RATE)
d = piece('music_title.mp3')[: -int(.6 * RATE)]; n = int(2.8 * RATE)
emit('music_title', 'music_title_loop', at.normalize_rms(np.concatenate([d[-n:] + at.fade(d[:n], RATE, fin=.4, fout=0), d[n:-n]]), -18), 'owner_music', 'Title.mp3 (its last 2.8 s laid over its beginning so that it loops)')
emit('music_ending', 'music_ending', at.fade(at.normalize_rms(piece('music_ending.mp3'), -18), RATE, fin=.01, fout=.5), 'owner_music', 'End.mp3 (level only)')

before = [l for l in before if l.strip() and not l.startswith('file,')]
block = [BEGIN, '# CC0 sources; license fields checked on each source page on 2026-12-14 (jumpscare set 2026-12-19, spotted, kill, car, falling things and knocking 2026-12-20, menu sounds 2026-12-21). Recordings only: nothing here is synthesized. Rebuilt by process_sounds.py: edit that script, not these rows.'] + rows + [END]
SHEET.write_text('\n'.join(['file,cue,sourceUrl,author,license,checked,origin'] + before + block + [l for l in after if l.strip()]) + '\n', encoding='utf-8')
print('SOUNDS DONE', len(rows))
