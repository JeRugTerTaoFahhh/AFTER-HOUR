"""Audio helpers run inside Blender (its `aud` module decodes ogg/flac/mp3/wav; numpy does the processing).
Used by analyze_sounds.py and process_sounds.py. Downloaded audio is only decoded as data, never executed."""
import aud, wave, numpy as np


def load(path):
    """Return (samples float32 [n, channels], rate)."""
    s = aud.Sound(str(path))
    rate = int(s.specs[0])
    data = np.asarray(s.data(), dtype=np.float32)
    if data.ndim == 1: data = data[:, None]
    return data, rate


def db(x): return 20 * np.log10(max(float(x), 1e-9))


def stats(data, rate):
    mono = data.mean(1)
    env = np.sqrt(np.convolve(mono ** 2, np.ones(441) / 441, 'same'))
    loud = np.where(env > 10 ** (-45 / 20))[0]
    spec = np.abs(np.fft.rfft(mono[: rate * 4] * np.hanning(min(len(mono), rate * 4))))
    freqs = np.fft.rfftfreq(min(len(mono), rate * 4), 1 / rate)
    centroid = float((spec * freqs).sum() / max(spec.sum(), 1e-9))
    return dict(dur=len(mono) / rate, ch=data.shape[1], rate=rate, peak=db(np.abs(data).max()), rms=db(np.sqrt((mono ** 2).mean())),
                lead=(loud[0] / rate if len(loud) else 0), tail=((len(mono) - loud[-1]) / rate if len(loud) else 0), centroid=centroid)


def resample(data, rate, target=44100):
    if rate == target: return data
    n = int(round(len(data) * target / rate)); t = np.linspace(0, len(data) - 1, n)
    return np.stack([np.interp(t, np.arange(len(data)), data[:, c]) for c in range(data.shape[1])], 1).astype(np.float32)


def trim(data, rate, threshold_db=-48, pad=.02):
    mono = np.abs(data).max(1)
    env = np.convolve(mono, np.ones(int(rate * .005)) / int(rate * .005), 'same')
    loud = np.where(env > 10 ** (threshold_db / 20))[0]
    if not len(loud): return data
    a = max(0, loud[0] - int(pad * rate)); b = min(len(data), loud[-1] + int(pad * 4 * rate))
    return data[a:b]


def fade(data, rate, fin=.004, fout=.03):
    out = data.copy(); n_in, n_out = int(fin * rate), int(fout * rate)
    if n_in: out[:n_in] *= np.linspace(0, 1, n_in)[:, None]
    if n_out: out[-n_out:] *= np.linspace(1, 0, n_out)[:, None]
    return out


def normalize_peak(data, target_db=-3):
    p = np.abs(data).max()
    return data * (10 ** (target_db / 20) / p) if p > 0 else data


def normalize_rms(data, target_db=-20, ceiling_db=-1):
    r = np.sqrt((data ** 2).mean())
    out = data * (10 ** (target_db / 20) / max(r, 1e-9))
    p = np.abs(out).max(); ceiling = 10 ** (ceiling_db / 20)
    return out * (ceiling / p) if p > ceiling else out


def lowpass(data, rate, cutoff):
    """One-pole low-pass, run twice (12 dB/oct): distant sounds lose their highs."""
    a = np.exp(-2 * np.pi * cutoff / rate); out = data.copy()
    for _ in range(2):
        y = np.zeros(data.shape[1], np.float32)
        for i in range(len(out)): y = (1 - a) * out[i] + a * y; out[i] = y
    return out


def lowpass_fast(data, rate, cutoff):
    """FFT brick-ish low-pass with a soft knee (fast for long files)."""
    spec = np.fft.rfft(data, axis=0); f = np.fft.rfftfreq(len(data), 1 / rate)
    gain = 1 / np.sqrt(1 + (f / cutoff) ** 4)
    return np.fft.irfft(spec * gain[:, None], n=len(data), axis=0).astype(np.float32)


def loop(data, rate, cross=.6):
    """Seamless loop: the tail is cross-faded into the head (equal power), so the end flows into the start."""
    n = int(cross * rate)
    if len(data) < 3 * n: return data
    head, tail = data[:n], data[-n:]
    t = np.linspace(0, np.pi / 2, n)[:, None]
    joined = tail * np.cos(t) + head * np.sin(t)
    return np.concatenate([joined, data[n:-n]], 0)


def mono(data): return data.mean(1, keepdims=True)


def write_wav(path, data, rate):
    data = np.clip(data, -1, 1)
    pcm = (data * 32767).astype('<i2')
    with wave.open(str(path), 'wb') as w:
        w.setnchannels(data.shape[1]); w.setsampwidth(2); w.setframerate(rate); w.writeframes(pcm.tobytes())
