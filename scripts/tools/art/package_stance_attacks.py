"""归档攻击、核对源像素与待机端点，封装带逐帧时间的 APNG；不绘制角色。"""
import argparse
import binascii
import hashlib
import json
import os
import re
import struct
import zlib
from pathlib import Path

if __name__ == '__main__':
    import sys
    from build_sword_forms import route_packager
    if route_packager("attack", sys.argv[1:]):
        raise SystemExit(0)

import av
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[3]
GROUP = 'amber_fox_style_v2/greatsword_stance_attack'
META = ROOT / 'assets/resources/sprites' / GROUP
TEX = ROOT / 'assets/textures/sprites' / GROUP


def write_json(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')


def prepare(config):
    for spec in config['clips']:
        out = TEX / spec.get('key', spec['stance']) / 'source-rgb'
        out.mkdir(parents=True, exist_ok=True)
        (out / '.gdignore').touch()
        wanted = set(spec['indices'])
        with av.open(ROOT / spec['video']) as video:
            for n, frame in enumerate(video.decode(video=0)):
                if n in wanted:
                    frame.to_image().convert('RGB').resize(tuple(config['canvas']), Image.Resampling.NEAREST).save(out / f'{n:03d}.png')
                    wanted.remove(n)
        assert not wanted, f'Missing source frames: {wanted}'


def assemble(config):
    """Join accepted source poses losslessly; never synthesize or repaint pixels."""
    for spec in config['clips']:
        if not spec.get('source_parts'):
            continue
        frames = []
        for part in spec['source_parts']:
            with av.open(ROOT / part['video']) as source:
                decoded = [frame.to_ndarray(format='rgb24') for frame in source.decode(video=0)]
            frames.extend(decoded[index] for index in part['indices'])
        target = ROOT / spec['video']
        with av.open(target, 'w') as output:
            stream = output.add_stream('ffv1', rate=24)
            stream.width, stream.height = frames[0].shape[1], frames[0].shape[0]
            stream.pix_fmt = 'bgr0'
            for pixels in frames:
                for packet in stream.encode(av.VideoFrame.from_ndarray(pixels, format='rgb24')):
                    output.mux(packet)
            for packet in stream.encode():
                output.mux(packet)
        with av.open(target) as check:
            decoded = list(check.decode(video=0))
            assert len(decoded) == len(frames)
            assert all(np.array_equal(frame.to_ndarray(format='rgb24'), expected) for frame, expected in zip(decoded, frames))
        spec['source_video_sha256'] = hashlib.sha256(target.read_bytes()).hexdigest()
        print(f'{spec.get("key", spec["stance"])}: assembled {len(frames)} exact RGB frames')


def pack_apng(path, frames, times):
    def chunk(kind, data):
        return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', binascii.crc32(kind + data) & 0xffffffff)
    w, h = frames[0].size
    data = b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0))
    data += chunk(b'acTL', struct.pack('>II', len(frames), 1))
    seq = 0
    for n, (im, ms) in enumerate(zip(frames, times)):
        data += chunk(b'fcTL', struct.pack('>IIIIIHHBB', seq, w, h, 0, 0, ms, 1000, 0, 0)); seq += 1
        rgba = im.tobytes()
        compressed = zlib.compress(b''.join(b'\x00' + rgba[y*w*4:(y+1)*w*4] for y in range(h)), 9)
        data += chunk(b'IDAT' if n == 0 else b'fdAT', compressed if n == 0 else struct.pack('>I', seq) + compressed)
        if n: seq += 1
    path.write_bytes(data + chunk(b'IEND', b''))
    with Image.open(path) as check:
        assert check.n_frames == len(frames) and check.info['loop'] == 1
        for n, expected in enumerate(frames):
            check.seek(n)
            assert np.array_equal(np.array(check.convert('RGBA')), np.array(expected))
            assert abs(check.info['duration'] - times[n]) < 0.001


def update_ability_timelines(config):
    """Keep authored Timeline clips on the same clock as their source poses."""
    for stance in ('high', 'mid', 'low'):
        specs = [spec for spec in config['clips'] if spec['stance'] == stance]
        base = 'greatsword_attack' + ('' if stance == 'mid' else '_' + stance)
        path = ROOT / 'assets/resources/weapons' / (base + '_timeline.tres')
        header, encoded = path.read_text(encoding='utf-8').split('GraphJson = ', 1)
        graph = json.loads(json.loads(encoded.strip()))
        nodes = {node['Id']: node for node in graph['Nodes']}
        assert nodes['entry']['$type'] == 'yu:GameLogic.AbilityInputNodeData'
        for spec in specs:
            step = spec['step']
            link = spec.get('link_time_ms', spec['duration_ms']) / 1000
            hit = nodes[f'hit_{step}']
            hit['Duration'] = link
            if 'contact_reach' in spec:
                # Repack the marker alongside the drawing that actually makes contact.
                markers = [marker for marker in hit.get('Markers', []) if marker.get('Label') != '普攻触点']
                markers.append({'$type': 'yu:FlowTimelineMarker', 'Label': '普攻触点', 'Enabled': True,
                                'Time': spec['holds']['impact_frame'] / spec['runtime_fps'],
                                'Actions': [{'$type': 'yu:GameLogic.AbilityMeleeContactAction',
                                             'Reach': spec['contact_reach'], 'Damage': 1}]})
                hit['Markers'] = markers
            hit['Tracks'] = [track for track in hit['Tracks'] if not any(
                clip.get('Action', {}).get('$type') == 'yu:GameLogic.AbilityRootMotionAction' for clip in track['Clips'])]
            motion = spec.get('root_motion')
            if motion:
                pixels = motion['forward_pixels']
                assert len(pixels) == len(spec['indices']) and pixels[0] == 0
                assert all(isinstance(value, int) and 0 <= value < config['canvas'][0] for value in pixels)
                assert pixels == sorted(pixels)
                hit['Tracks'].append({'$type': 'yu:FlowTimelineTrack', 'Name': motion.get('track_name', '随挥前移'), 'Enabled': True,
                    'Clips': [{'$type': 'yu:FlowTimelineClip', 'Id': f'root_motion_{step}', 'Name': motion.get('clip_name', '落脚承重'), 'StartTime': 0.0, 'Duration': link,
                        'Enabled': True, 'Action': {'$type': 'yu:GameLogic.AbilityRootMotionAction',
                            'Movement': {'$type': 'yu:GraphActionComponentReference', 'ComponentTypeName': 'GameLogic.CharacterMovementComponent3D', 'ComponentSlot': 0},
                            'DistanceSamples': [round(value * motion['pixel_size'], 9) for value in pixels],
                            'MotionPriority': 100}}]})
            for track in hit['Tracks']:
                for clip in track['Clips']:
                    kind = clip['Action']['$type'].split('.')[-1]
                    if kind == 'AbilityPlayAnimationAction':
                        track['Name'], clip['Name'] = '动画', '完整普攻' if len(specs) == 1 else f'第{step}击'
                        clip['Duration'] = link
                    elif kind == 'AbilityInputWindowAction':
                        track['Name'], clip['Name'] = '续招输入', '缓存下一次普攻'
                        window = min(spec.get('input_window_ms', 320) / 1000, link - .04)
                        clip['StartTime'], clip['Duration'] = round(link - window, 3), window
            if 'link_time_ms' in spec:
                recovery = nodes[f'recover_{step}']
                duration = round(spec['duration_ms'] / 1000 - link, 3)
                assert duration > 0
                recovery['Duration'] = duration
                track = recovery['Tracks'][0]
                track['Name'] = '动画'
                clip = track['Clips'][0]
                clip['Name'], clip['Duration'] = f'第{step}击收招', duration
                assert not clip['Action']['RestartIfPlaying']
        # Return inputs are single-connection ports, including optional combo exits.
        for step in (spec['step'] for spec in specs):
            assert sum(edge['ToNode'] == f'finished_{step}' for edge in graph['Connections']) == 1
        encoded = json.dumps(json.dumps(graph, ensure_ascii=False, separators=(',', ':')), ensure_ascii=False)
        path.write_text(header + 'GraphJson = ' + encoded + '\n', encoding='utf-8')
        ability = path.with_name(base + '.tres')
        text = ability.read_text(encoding='utf-8')
        text = re.sub(r'Cooldown = [^\n]+', f'Cooldown = {specs[0]["duration_ms"] / 1000}', text)
        ability.write_text(text, encoding='utf-8')


def pose_coordinates(width, height, track, pose):
    """Reconstruct the Aseprite nearest-neighbour sampling map in source pixels."""
    x, y = np.meshgrid(np.arange(width), np.arange(height))
    cx, cy = track['pivot']
    dx, dy, degrees = pose
    top = cy + 6 + np.maximum(0, x - cx - 9) * .82
    bottom = np.maximum(track['ankle'], top + 14)
    weight = np.clip((bottom - y) / (bottom - top), 0, 1)
    weight *= weight * (3 - 2 * weight)
    angle = np.deg2rad(degrees)
    tx, ty = x - dx - cx, y - dy - cy
    sx = np.floor(x + weight * (cx + np.cos(angle)*tx + np.sin(angle)*ty - x) + .5).astype(int)
    sy = np.floor(y + weight * (cy - np.sin(angle)*tx + np.cos(angle)*ty - y) + .5).astype(int)
    valid = (sx >= 0) & (sx < width) & (sy >= 0) & (sy < height)
    return np.clip(sy, 0, height - 1), np.clip(sx, 0, width - 1), valid


def package(config):
    manifest = json.loads((META / 'manifest.json').read_text(encoding='utf-8'))
    identity_guides = None
    if config.get('character_stability'):
        import stance_identity
        identity_guides = stance_identity.guides(ROOT / config['character_stability'])
        manifest['character_stability'] = config['character_stability']
    manifest['authoring_mode'] = config.get('authoring_mode', 'comfyui')
    manifest['authoring_steps'] = config.get('authoring_steps', [])
    manifest['art_revision'] = config.get('art_revision', config['revision'])
    manifest['authoring_sources'] = config.get('authoring_sources', [])
    if config.get('stability_revision'):
        manifest['stability_revision'] = config['stability_revision']
    manifest['alpha'] = (f"Green chroma dominance > {config['chroma_dominance']}. "
                         'Recorded matte and steel repairs precede the body pose and optional character detail layers. '
                         'Visible colours and alpha are verified after compositing. Canonical idle endpoints are exact.')
    corrections = json.loads((ROOT / config['pixel_corrections']).read_text(encoding='utf-8'))['clips'] if config.get('pixel_corrections') else {}
    validation = {}
    w, h = config['canvas']; ox, oy = config['idle_offset']
    for spec, clip in zip(config['clips'], manifest['clips']):
        stance = spec['stance']; key = spec.get('key', stance); path = TEX / key
        motion = spec.get('root_motion', {})
        source_curve = motion.get('source_forward_pixels', motion.get('forward_pixels'))
        if source_curve:
            assert len(source_curve) == len(spec['indices'])
            assert clip['root_motion'] == motion, 'Rebuild the manifest after changing root motion'
            assert [record['root_motion_pixels'] for record in clip['records']] == source_curve
            assert [record['runtime_forward_pixels'] for record in clip['records']] == motion['forward_pixels']
        frames = [Image.open(path / 'frames' / f'attack_{n:03d}.png').convert('RGBA') for n in range(len(spec['indices']))]
        atlas = np.array(Image.open(path / 'attack-atlas.png').convert('RGBA'))
        idle = np.array(Image.open(ROOT / spec['idle_frame']).convert('RGBA'))
        endpoint = np.zeros((h, w, 4), dtype=np.uint8)
        endpoint[oy:oy+idle.shape[0], ox:ox+idle.shape[1]] = idle
        startpoint = np.array(Image.open(ROOT / spec['start_frame']).convert('RGBA')) if spec.get('start_frame') else endpoint
        times = [record['duration_ms'] for record in clip['records']]
        assert sum(times) == spec['duration_ms'] and clip['duration'] == sum(times)/1000
        for n, (im, record) in enumerate(zip(frames, clip['records'])):
            rgba = np.array(im); foreground = rgba[:, :, 3] > 0
            assert np.isin(rgba[:, :, 3], [0, 255]).all()
            if record['source_kind'] == 'registered_downstroke':
                from high_downstroke import composite
                expected = composite(n)
                assert np.array_equal(rgba,expected), (key,n,'registered blade and body')
            elif record['source_kind'] != 'video':
                expected = startpoint if n == 0 else endpoint
                assert np.array_equal(rgba[:, :, 3], expected[:, :, 3])
                assert np.array_equal(rgba[foreground], expected[foreground])
            else:
                rgb = np.array(Image.open(path / 'source-rgb' / f"{record['video_frame']:03d}.png").convert('RGB'))
                rgb16 = rgb.astype(np.int16)
                expected_alpha = ~((rgb16[:, :, 1]-rgb16[:, :, 0] > config['chroma_dominance']) & (rgb16[:, :, 1]-rgb16[:, :, 2] > config['chroma_dominance']))
                source_slot = record['video_frame'] if spec.get('pose_track') else n
                edit = corrections.get(key, {}).get(str(source_slot), {})
                for x, y in edit.get('erase', []):
                    expected_alpha[y, x] = False
                expected_rgb = rgb.copy()
                for x, y, r, g, b, a in edit.get('restore', []):
                    expected_alpha[y, x] = a > 0
                    expected_rgb[y, x] = [r, g, b]
                root_x = record.get('root_motion_pixels', 0)
                if root_x:
                    assert not expected_alpha[:, :root_x].any(), 'Root extraction must not clip art'
                    expected_alpha = np.pad(expected_alpha[:, root_x:], ((0, 0), (0, root_x)))
                    expected_rgb = np.pad(expected_rgb[:, root_x:], ((0, 0), (0, root_x), (0, 0)))
                if 'pose' in record:
                    sy, sx, valid = pose_coordinates(w, h, spec['pose_track'], record['pose'])
                    expected_alpha = expected_alpha[sy, sx] & valid
                    expected_rgb = expected_rgb[sy, sx]
                if identity_guides is not None:
                    source = np.dstack((expected_rgb, expected_alpha.astype('uint8')*255))
                    guide = identity_guides[clip['name']][n]
                    stable = stance_identity.raster(source, guide, 13 <= n <= 27, stance)
                    expected_rgb, expected_alpha = stable[:,:,:3], stable[:,:,3] > 0
                assert np.array_equal(foreground, expected_alpha), (key, n, 'alpha')
                assert np.array_equal(rgba[foreground, :3], expected_rgb[foreground]), (key, n, 'visible RGB')
            if spec.get('pose_track'):
                independent = Image.open(path / 'sources/aseprite-export' / f'{n:03d}.png').convert('RGBA')
                assert np.array_equal(np.asarray(independent), rgba), (key, n, 'editable export')
            assert np.array_equal(atlas[n//6*h:(n//6+1)*h, n%6*w:(n%6+1)*w], rgba)
            record['sha256'] = hashlib.sha256((path / 'frames' / f'attack_{n:03d}.png').read_bytes()).hexdigest()
        pack_apng(path / 'attack.apng', frames, times)
        # 中间帧与视频一致；首帧承接待机或上一击落点，末帧回到原始待机。
        audit_path = META / 'audit' / f'{key}.json'
        relative = lambda p: Path(os.path.relpath(p, audit_path.parent)).as_posix()
        selected = [r for r in clip['records'] if r['source_kind'] == 'video']
        regions = {
            'face': [205, 150, 365, 270], 'hair': [180, 130, 370, 270],
            'torso': [180, 190, 370, 315], 'hands_and_weapon': [45, 10, 490, 345],
            'legs': [170, 265, 365, 365], 'tail_and_pouch': [135, 225, 370, 355],
        }
        audit = {
            'authoring_mode': config.get('authoring_mode', 'comfyui'),
            'video': relative(ROOT / spec['video']),
            'frames': [relative(path / 'frames' / f"attack_{r['frame']:03d}.png") for r in selected],
            'source_indices': [r['video_frame'] for r in selected], 'frame_size': config['canvas'],
            'root_translation_x': [-r.get('root_motion_pixels', 0) for r in selected],
            'frame_durations_ms': [r['duration_ms'] for r in selected],
            'binary_alpha': True, 'preserve_inset': 3, 'rgb_tolerance': 0,
            'timing_note': 'Uniform runtime frames; Aseprite/APNG round cumulative boundaries to milliseconds. Full timing is in manifest.json.',
            'validation_note': 'package_stance_attacks.py checks source RGB, recorded matte repairs and root_translation_x exactly over the full canvas. Raw reports go to .godot/art-validation/greatsword_stance_attack/.',
            'regions': spec.get('audit_regions', [{'name': name, 'bounds': bounds} for name, bounds in regions.items()]),
        }
        if spec.get('pose_track'):
            audit.pop('video')
            audit.pop('root_translation_x')
            audit.update(reference_frames=relative(path / 'sources/aseprite-export' / '*.png'),
                         reference_source='RGBA read back from the saved Aseprite animation.',
                         frames=relative(path / 'frames' / 'attack_*.png'), source_indices=list(range(len(frames))),
                         frame_durations_ms=times,
                         validation_note='Source pose, matte repairs, pose sampling and any guided character details are verified against every output pixel by the packer.')
            if spec.get('downstroke_range'):
                audit['expected_masks'] = audit['reference_frames']
                audit['expected_mask_source'] = 'Alpha exported independently from the saved layered high-guard Aseprite file.'
        write_json(audit_path, audit)
        validation[key] = {'frames': len(frames), 'duration_seconds': sum(times)/1000,
            'all_video_frames_retained_in_order': spec['indices'] == list(range(len(frames))),
            'source_rgba_exact_after_recorded_repairs_and_pose_sampling': True,
            'recorded_rgb_repair_pixels': sum(len(edit.get('restore', [])) for edit in corrections.get(key, {}).values()),
            'recorded_matte_edits_exact': True, 'binary_alpha': True,
            'root_extraction_pixels': source_curve,
            'runtime_forward_pixels': motion.get('forward_pixels'),
            'start_and_idle_endpoints_alpha_and_visible_rgb_exact': True, 'atlas_rgba_exact': True,
            'apng_rgba_and_frame_times_exact': True, 'independent_full_silhouette_mask': False}
    write_json(META / 'manifest.json', manifest)
    write_json(ROOT / '.godot/art-validation/greatsword_stance_attack/media-validation.json', validation)
    update_ability_timelines(config)
    print(json.dumps(validation, ensure_ascii=False))


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--config', type=Path, default=META / 'production.json')
    parser.add_argument('--prepare', action='store_true')
    parser.add_argument('--assemble', action='store_true')
    args = parser.parse_args()
    config = json.loads(args.config.read_text(encoding='utf-8'))
    if args.assemble:
        assemble(config)
        write_json(args.config, config)
    elif args.prepare:
        prepare(config)
    else:
        package(config)
