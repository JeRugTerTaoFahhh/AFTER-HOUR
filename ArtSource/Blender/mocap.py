"""Reads the recorded walks of ArtSource/Downloads/cmu_mocap (BVH, see CHARACTER_CREDITS.md) for build_professor.py.

Frame 0 of these files is a T-pose, so every joint's turn can be given relative to it: whatever skeleton it is put on only needs its own
rest pose laid over the same T-pose first. Axes are turned into Blender's: +X his left, -Y forward, +Z up."""
import pathlib
import numpy as np

FOLDER = pathlib.Path(__file__).parent.parent / 'Downloads/cmu_mocap'
TURN = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float)   # BVH (Y up, faces +Z) to Blender (Z up, faces -Y)


def axis(name, a):
    c, s = np.cos(a), np.sin(a); z, o = np.zeros_like(a), np.ones_like(a)
    rows = {'X': ((o, z, z), (z, c, -s), (z, s, c)), 'Y': ((c, z, s), (z, o, z), (-s, z, c)), 'Z': ((c, -s, z), (s, c, z), (z, z, o))}[name]
    return np.stack([np.stack(r, -1) for r in rows], -2)


class Take:
    """names, parent, rot[joint] (frames, 3, 3) and pos[joint] (frames, 3), both in the world and in Blender's axes; rest_* is the T-pose."""

    def __init__(self, name):
        lines = (FOLDER / (name + '.bvh')).read_text().split('\n'); self.names, self.parent, offset, channels, stack, i = [], {}, {}, {}, [], 0
        while not lines[i].startswith('MOTION'):
            w = lines[i].split(); i += 1
            if not w: continue
            if w[0] in ('ROOT', 'JOINT'): stack.append(w[1]); self.names.append(w[1]); self.parent[w[1]] = stack[-2] if len(stack) > 1 else None
            elif w[0] == 'End': stack.append(stack[-1] + '_end'); self.parent[stack[-1]] = stack[-2]; self.names.append(stack[-1]); channels[stack[-1]] = []
            elif w[0] == 'OFFSET': offset[stack[-1]] = np.array([float(x) for x in w[1:4]])
            elif w[0] == 'CHANNELS': channels[stack[-1]] = w[2:]
            elif w[0] == '}': stack.pop()
        dt = float(lines[i + 2].split()[-1]); self.fps = round(1 / dt)
        data = np.array([[float(x) for x in l.split()] for l in lines[i + 3:] if l.strip()]); rot, pos, k = {}, {}, 0
        for n in self.names:
            own = np.repeat(np.eye(3)[None], len(data), 0); at = np.repeat(offset[n][None], len(data), 0)
            for c in channels[n]:
                v = data[:, k]; k += 1
                if c.endswith('position'): at[:, 'XYZ'.index(c[0])] = v
                else: own = own @ axis(c[0], np.radians(v))
            p = self.parent[n]
            rot[n] = own if p is None else rot[p] @ own
            pos[n] = at if p is None else pos[p] + np.einsum('fij,fj->fi', rot[p], at)
        self.rest_pos = {n: TURN @ pos[n][0] for n in self.names}
        self.rot = {n: TURN @ (rot[n][1:] @ rot[n][0].T) @ TURN.T for n in self.names}   # the turn away from the T-pose
        self.pos = {n: pos[n][1:] @ TURN.T for n in self.names}
        self.leg = np.linalg.norm(self.rest_pos['LeftUpLeg'] - self.rest_pos['LeftLeg']) + np.linalg.norm(self.rest_pos['LeftLeg'] - self.rest_pos['LeftFoot'])
        self.frames = len(data) - 1


def smooth(a, n):
    if n < 2: return a
    k = np.hanning(n + 2)[1:-1]; k /= k.sum(); pad = np.pad(a, ((n // 2, n - 1 - n // 2),) + ((0, 0),) * (a.ndim - 1), mode='edge')
    return np.apply_along_axis(lambda c: np.convolve(c, k, 'valid'), 0, pad)


def strikes(take, side='Left'):
    """Frames at which the heel comes to the ground: where the foot is farthest ahead of the hips."""
    hips = smooth(take.pos['Hips'], take.fps); way = np.gradient(hips, axis=0); way[:, 2] = 0; speed = np.linalg.norm(way, axis=1)
    way /= np.maximum(speed, 1e-6)[:, None]; ahead = smooth(((take.pos[side + 'Foot'] - take.pos['Hips']) * way).sum(1)[:, None], 13)[:, 0]
    w = take.fps // 3; return [f for f in range(w, take.frames - w) if ahead[f] == ahead[f - w:f + w + 1].max() and ahead[f] > 0]
