"""Build or verify the six directed Aseprite guard changes."""
import argparse
import json
from pathlib import Path
import shutil
import subprocess

if __name__ == '__main__':
    import sys
    from build_sword_forms import route_packager
    if route_packager("transition", sys.argv[1:]):
        raise SystemExit(0)

import numpy as np
from PIL import Image

from package_stance_attacks import pack_apng


def visible_tip(frame):
    """Read the outer edge of the painted blade, including its pale outline."""
    from scipy import ndimage
    r,g,b,a = np.asarray(frame, dtype=np.int16).transpose(2,0,1)
    steel = (a>0) & (b>=r+5) & (b>=g+2) & (g>=r-11)
    components,_ = ndimage.label(ndimage.binary_dilation(steel), np.ones((3,3)))
    main = 1+np.argmax(np.bincount(components.ravel())[1:])
    y,x = np.where(steel & (components==main))
    pixels = np.column_stack((x,y))
    center = pixels.mean(0)
    axis = np.linalg.eigh(np.cov(pixels.T))[1][:,-1]
    distance = (pixels-center)@axis
    ends = center + np.array([distance.min(),distance.max()])[:,None]*axis
    which = np.linalg.norm(ends-[155,225],axis=1).argmax()
    axis = axis*(2*which-1)
    y,x = np.where(a>0)
    around = (x-ends[which,0])**2+(y-ends[which,1])**2 < 16**2
    cap = np.column_stack((x[around],y[around]))
    projected = cap@axis
    return cap[projected >= projected.max()-1].mean(0)


def build(root, aseprite):
    from stance_switch_motion import prepare
    script = root / 'scripts/tools/art/build_stance_transitions.lua'
    def run_aseprite(stage):
        subprocess.run([aseprite, '-b', '--script-param', f'project={root.as_posix()}',
                        '--script-param', f'stage={stage}', '--script', str(script)], check=True)
    run_aseprite('keys')
    prepare(root / '.godot/art-validation/stance_switch_authoring')
    run_aseprite('draw')


def package(verify_drawings=False):
    root = Path(__file__).resolve().parents[3]
    group = Path('sprites/amber_fox_style_v2/greatsword_stance_transition')
    tex = root / 'assets/textures' / group
    manifest = json.loads((root / 'assets/resources' / group / 'manifest.json').read_text('utf8'))
    width, height = manifest['canvas']
    directions = {}
    checks = {}
    entry_atlas = Image.open(tex / 'breath-entries.png').convert('RGBA')
    entries_checked = 0
    for clip in manifest['clips']:
        folder = tex / clip['pair']
        atlas = np.asarray(Image.open(folder / 'transition-atlas.png').convert('RGBA'))
        frames = []
        for n in range(clip['frames']):
            frame = Image.open(folder / 'frames' / f'{clip["prefix"]}_{n:03d}.png').convert('RGBA')
            rgba = np.asarray(frame)
            assert np.isin(rgba[:, :, 3], (0, 255)).all()
            slot = n + (clip['frames'] if clip['prefix'] == 'return' else 0)
            x, y = (slot % 8) * width, (slot // 8) * height
            assert np.array_equal(rgba, atlas[y:y+height, x:x+width]), (clip['name'], n)
            frames.append(frame)
        for frame, guard in ((frames[0], clip['from']), (frames[-1], clip['to'])):
            idle = Image.open(tex.parent / 'greatsword_stance_idle' / guard / 'frames/idle_000.png')
            assert np.array_equal(np.asarray(frame), np.asarray(idle.convert('RGBA')))
        direction = clip['from'] + '-' + clip['to']
        for phase, alternate in enumerate(clip['entry_regions'], 1):
            assert len(alternate) == 2
            for n,(x,y,w,h,left,top) in enumerate(alternate, 1):
                entry = Image.new('RGBA',(width,height))
                entry.paste(entry_atlas.crop((x,y,x+w,y+h)),(left,top))
                assert entry.getbbox() == (left,top,left+w,top+h)
                if verify_drawings:
                    work = root / '.godot/art-validation/stance_switch_authoring' / direction
                    expected = np.array(Image.open(work / f'entry-{phase}-{n:02d}.png').convert('RGBA'))
                    expected[expected[:,:,3]==0] = 0
                    assert np.array_equal(np.asarray(entry),expected), (direction,phase,n)
                entries_checked += 1
        if manifest.get('revision',0)>=4:
            positions = np.array([visible_tip(frame) for frame in frames])
            planned = np.array([record['tip'] for record in clip['records']])
            error = np.linalg.norm(positions-planned,axis=1)
            steps = np.diff(positions,axis=0)
            checks[clip['name']] = {
                'max_tip_step_px': round(np.linalg.norm(steps,axis=1).max(),3),
                'max_change_in_tip_step_px': round(np.linalg.norm(np.diff(steps,axis=0),axis=1).max(),3),
                'max_tip_error_vs_authored_arc_px': round(error.max(),3),
            }
            assert error.max()<4, (clip['name'], int(error.argmax()), 'blade left the authored arc', error.max())
        boundaries = [round(i*1000/manifest['fps']) for i in range(len(frames)+1)]
        pack_apng(folder / (clip['prefix'] + '.apng'), frames, np.diff(boundaries).tolist())
        directions[clip['from'], clip['to']] = frames
    assert len(directions) == 6 and entries_checked == 24
    for (a, b), frames in directions.items():
        distinct = sum(left.tobytes() != right.tobytes() for left, right in zip(frames, reversed(directions[b, a])))
        assert distinct >= len(frames) // 2, (a, b, 'opposite direction repeats the same drawings')
    if checks:
        report = root / '.godot/art-validation/greatsword_stance_transition/motion-validation.json'
        report.parent.mkdir(parents=True, exist_ok=True)
        report.write_text(json.dumps(checks,indent=2)+'\n',encoding='utf8')
    print('Verified 96 directed drawings, 24 breathing entries, six lossless APNGs and twelve idle endpoints.')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--build', action='store_true', help='rebuild editable animations before packing')
    parser.add_argument('--aseprite', default=shutil.which('aseprite'), help='Aseprite executable path')
    args = parser.parse_args()
    if args.build:
        if not args.aseprite:
            parser.error('--build requires --aseprite or aseprite on PATH')
        build(Path(__file__).resolve().parents[3], args.aseprite)
    package(verify_drawings=args.build)
