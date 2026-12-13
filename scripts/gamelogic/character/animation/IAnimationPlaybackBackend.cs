using System;
using System.Collections.Generic;
using Godot;

namespace GameLogic
{
    /// <summary>
    /// Playback abstraction used by the sprite animation instance. This keeps the
    /// animation graph independent from a concrete visual node.
    /// </summary>
    public interface IAnimationPlaybackBackend
    {
        bool IsValid { get; }
        string CurrentAnimation { get; }
        bool IsPlaying { get; }
        bool HasAnimation(string animation);
        void Play(string animation, float speed, bool fromEnd, bool restartIfPlaying);
        void Advance(double delta);
        void Seek(double clipSeconds);
        void Stop();
    }

    public sealed class AnimatedSprite3DPlaybackBackend : IAnimationPlaybackBackend
    {
        // Timeline markers are stored as floats. Compare boundaries at the same precision,
        // but keep every exposure, elapsed time and interpolation calculation in doubles.
        private static readonly Comparer<double> MarkerOrder =
            Comparer<double>.Create((a, b) => ((float)a).CompareTo((float)b));
        private readonly AnimatedSprite3D _sprite;
        private SpriteFrames _frames;
        private StringName _clip;
        private double[] _edges = Array.Empty<double>();
        private int _count;
        private SpriteFrames.LoopMode _loop;
        private double _position;
        private float _speed;
        private bool _fromEnd;
        private bool _timingDirty;
        private int _sample;
        private float _progress;

        public AnimatedSprite3DPlaybackBackend(AnimatedSprite3D sprite)
        {
            _sprite = sprite;
        }

        public bool IsValid => _sprite != null && GodotObject.IsInstanceValid(_sprite);
        public string CurrentAnimation => IsValid ? _sprite.Animation.ToString() : string.Empty;
        public bool IsPlaying => IsValid && _sprite.IsPlaying();

        public bool HasAnimation(string animation)
        {
            return IsValid && _sprite.SpriteFrames != null &&
                   !string.IsNullOrWhiteSpace(animation) &&
                   _sprite.SpriteFrames.HasAnimation(animation);
        }

        public void Play(string animation, float speed, bool fromEnd, bool restartIfPlaying)
        {
            if (!HasAnimation(animation))
                return;

            _speed = speed;
            _sprite.SpeedScale = 0f;
            if (_frames == _sprite.SpriteFrames && _clip == animation && CurrentAnimation == animation && !restartIfPlaying)
            {
                if (_timingDirty)
                {
                    BuildTiming();
                    ReadSpritePosition();
                }
                return;
            }

            if (_frames != null) _frames.Changed -= InvalidateTiming;
            _frames = _sprite.SpriteFrames;
            _frames.Changed += InvalidateTiming;
            _clip = animation;
            _fromEnd = fromEnd;
            BuildTiming();
            _sprite.Stop();
            _sprite.Play(_clip, 1f, fromEnd);
            _position = fromEnd ? _edges[_count] : 0;
            SetPose(fromEnd ? Math.Max(0, _count - 1) : 0, fromEnd ? 1f : 0f);
        }

        private void InvalidateTiming() => _timingDirty = true;

        private void BuildTiming()
        {
            _count = _frames.GetFrameCount(_clip);
            _loop = _frames.GetAnimationLoopMode(_clip);
            // A ping-pong cycle visits each endpoint once (0,1,2,3,2,1).
            int samples = _loop == SpriteFrames.LoopMode.Pingpong && _count > 1 ? 2 * _count - 2 : _count;
            _edges = new double[samples + 1];
            double fps = _frames.GetAnimationSpeed(_clip);
            if (fps > 0)
                for (int i = 0; i < samples; i++)
                {
                    // Recover integral millisecond exposures only when the authored weight
                    // round-trips exactly. Summed float weights can miss a marker by one ULP.
                    double weight = _frames.GetFrameDuration(_clip, FrameAt(i));
                    double seconds = weight / fps;
                    double ms = Math.Round(seconds * 1000);
                    if (ms > 0 && (float)(ms * fps / 1000) == weight) seconds = ms / 1000;
                    _edges[i + 1] = _edges[i] + seconds;
                }
            _timingDirty = false;
        }

        private int FrameAt(int sample) => sample < _count ? sample : 2 * _count - 2 - sample;

        private void SetPose(int sample, float progress)
        {
            if (_count == 0) return;
            _sample = sample;
            _progress = progress;
            _sprite.SetFrameAndProgress(FrameAt(sample), progress);
        }

        private void ReadSpritePosition()
        {
            if (_count == 0) return;
            int frame = Math.Clamp(_sprite.Frame, 0, _count - 1);
            int sample = _sample >= _count && frame > 0 && frame < _count - 1 ? 2 * _count - 2 - frame : frame;
            double fraction = sample >= _count ? 1.0 - _sprite.FrameProgress : _sprite.FrameProgress;
            _position = _edges[sample] + fraction * (_edges[sample + 1] - _edges[sample]);
            _sample = sample;
            _progress = _sprite.FrameProgress;
        }

        public void Advance(double delta)
        {
            if (!IsPlaying || _frames == null || _speed == 0 || delta <= 0) return;
            if (_timingDirty) { BuildTiming(); ReadSpritePosition(); }
            if (_edges[^1] <= 0) return;
            // Keep manual frame selection (stance/parry previews) a valid starting point.
            if (_sprite.Frame != FrameAt(_sample) || _sprite.FrameProgress != _progress) ReadSpritePosition();
            Sample(_position + delta * _speed);
        }

        public void Seek(double clipSeconds)
        {
            if (_frames == null) return;
            if (_timingDirty) BuildTiming();
            if (_edges[^1] <= 0) return;
            if (clipSeconds == 0)
            {
                _position = _fromEnd ? _edges[_count] : 0;
                SetPose(_fromEnd ? _count - 1 : 0, _fromEnd ? 1f : 0f);
                return;
            }
            if (_speed == 0) return;
            Sample((_fromEnd ? _edges[_count] : 0) + clipSeconds * _speed);
        }

        private static (double Cycle, double Phase) LoopPosition(double seconds, double duration, bool reverse)
        {
            double cycle = Math.Floor(seconds / duration);
            double phase = seconds - cycle * duration;
            if ((float)phase == (float)duration)
            {
                cycle++;
                phase = 0;
            }
            return reverse && phase == 0 ? (cycle - 1, duration) : (cycle, phase);
        }

        private void Sample(double seconds)
        {
            double duration = _edges[^1];
            bool reverse = _speed < 0;
            bool atEnd = reverse ? seconds <= 0 : (float)seconds >= (float)duration;
            bool looping = _loop != SpriteFrames.LoopMode.None;
            double previous = _position;
            _position = seconds;
            bool wrapped = false;
            if (looping)
            {
                var next = LoopPosition(seconds, duration, reverse);
                wrapped = next.Cycle != LoopPosition(previous, duration, reverse).Cycle;
                seconds = next.Phase;
            }
            else if (atEnd)
                _position = seconds = reverse ? 0 : duration;
            int boundary = Array.BinarySearch(_edges, seconds, MarkerOrder);
            int sample = boundary >= 0 ? boundary - (reverse ? 1 : 0) : ~boundary - 1;
            if (boundary >= 0) seconds = _edges[boundary];
            sample = Math.Clamp(sample, 0, _edges.Length - 2);
            double fraction = Math.Clamp((seconds - _edges[sample]) / (_edges[sample + 1] - _edges[sample]), 0, 1);
            bool turned = (_sample >= _count) != (sample >= _count);
            SetPose(sample, (float)(sample >= _count ? 1 - fraction : fraction));
            if (!looping && atEnd && _sprite.IsPlaying())
            {
                _sprite.Pause();
                _sprite.EmitSignal(AnimatedSprite3D.SignalName.AnimationFinished);
            }
            else if (looping && (wrapped || turned))
                _sprite.EmitSignal(AnimatedSprite3D.SignalName.AnimationLooped);
        }

        public void Stop()
        {
            if (_frames != null) _frames.Changed -= InvalidateTiming;
            _frames = null;
            _count = 0;
            if (IsValid)
                _sprite.Stop();
        }
    }
}
