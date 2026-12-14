using System;
using System.Collections.Generic;
using Framework;
using Godot;

namespace GameLogic
{
    /// <summary>
    /// Runtime equivalent of an Unreal AnimInstance for a sprite character.
    /// Locomotion owns the state-machine requests while ability requests act as
    /// a higher-priority overlay before the selected clip reaches the backend.
    /// </summary>
    public sealed class CharacterAnimationInstance
    {
        private sealed class AnimationRequest
        {
            public string Key;
            public string Animation;
            public int Priority;
            public float Speed;
            public bool FromEnd;
            public bool RestartIfPlaying;
            public ulong Sequence;
        }

        private readonly Dictionary<string, AnimationRequest> _animationRequests = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _animationAliases = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _animationLeadIns = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _leadInSkipAfter = new(StringComparer.Ordinal);
        private readonly Dictionary<string, object> _variables = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _variableSources = new(StringComparer.Ordinal);
        private readonly HashSet<string> _missingAnimationWarnings = new(StringComparer.Ordinal);
        private ulong _requestSequence;
        private bool _backendWarningShown;
        private string _activeRequestKey = string.Empty;
        private string _activeAnimation = string.Empty;
        private string _activeResolvedAnimation = string.Empty;
        private int _activeRequestPriority;
        private ulong _sampledPhysicsTick = ulong.MaxValue;

        public IGameObject Owner { get; private set; }
        public HfsmGraphAsset LocomotionGraph { get; private set; }
        public HfsmRuntime LocomotionRuntime { get; private set; }
        public IAnimationPlaybackBackend PlaybackBackend { get; private set; }
        // The outgoing drawing is still available here, before Play resets the frame.
        internal event Action<string> AnimationStarting;
        public IReadOnlyDictionary<string, object> Variables => _variables;
        public IReadOnlyDictionary<string, string> VariableSources => _variableSources;
        public string ActiveRequestKey => _activeRequestKey;
        public string ActiveAnimation => _activeAnimation;
        public int ActiveRequestPriority => _activeRequestPriority;

        public string CurrentStatePath => LocomotionRuntime?.CurrentStatePath ?? string.Empty;
        public int ActiveRequestCount => _animationRequests.Count;

        public void Initialize(IGameObject owner, HfsmGraphAsset graph, IAnimationPlaybackBackend backend)
        {
            if (LocomotionRuntime != null || PlaybackBackend != null)
                Dispose();

            Owner = owner;
            LocomotionGraph = graph;
            PlaybackBackend = backend;
            if (PlaybackBackend?.IsValid != true && !_backendWarningShown)
            {
                _backendWarningShown = true;
                Debugger.Warn("[CharacterAnimationInstance] No valid animation playback backend is attached.");
            }

            if (graph == null)
                return;

            LocomotionRuntime = new HfsmRuntime(graph);
            LocomotionRuntime.Context.UserData.Add(this);
            if (owner != null)
                LocomotionRuntime.Context.UserData.Add(owner);

            if (!LocomotionRuntime.Start())
                Debugger.Warn("[CharacterAnimationInstance] Failed to start LocomotionGraph.");
        }

        public void Update(double delta)
        {
            // The ability component evaluates clips and contacts before animation on each
            // physics tick. A branch or recovery entered on that tick has already been sampled.
            if (_sampledPhysicsTick != Engine.GetPhysicsFrames()) PlaybackBackend?.Advance(delta);
            if (LocomotionRuntime == null)
            {
                ApplyBestAnimationRequest();
                return;
            }

            GraphComponentBindingRuntime.SyncFromComponents(LocomotionRuntime.Context);
            CaptureVariables();
            LocomotionRuntime.Update(delta);
            GraphComponentBindingRuntime.SyncToComponents(LocomotionRuntime.Context);
            ApplyBestAnimationRequest();
        }

        public void Dispose()
        {
            AnimationStarting = null;
            LocomotionRuntime?.Stop();
            LocomotionRuntime = null;
            LocomotionGraph = null;
            PlaybackBackend?.Stop();
            PlaybackBackend = null;
            _sampledPhysicsTick = ulong.MaxValue;
            Owner = null;
            _animationRequests.Clear();
            _animationAliases.Clear();
            _animationLeadIns.Clear();
            _leadInSkipAfter.Clear();
            _variables.Clear();
            _variableSources.Clear();
            _missingAnimationWarnings.Clear();
            _requestSequence = 0;
            _backendWarningShown = false;
            _activeRequestKey = string.Empty;
            _activeAnimation = string.Empty;
            _activeResolvedAnimation = string.Empty;
            _activeRequestPriority = 0;
        }

        public bool TryGetAnimationVariable(string key, out object value)
        {
            if (!string.IsNullOrWhiteSpace(key) && _variables.TryGetValue(key.Trim(), out value))
                return true;
            value = null;
            return false;
        }

        public void RequestAnimation(
            string key,
            string animation,
            int priority,
            float speed = 1f,
            bool fromEnd = false,
            bool restartIfPlaying = true)
        {
            if (string.IsNullOrWhiteSpace(animation))
                return;

            key = NormalizeRequestKey(key, animation);
            _animationRequests[key] = new AnimationRequest
            {
                Key = key,
                Animation = animation.Trim(),
                Priority = priority,
                Speed = speed,
                FromEnd = fromEnd,
                RestartIfPlaying = restartIfPlaying,
                Sequence = ++_requestSequence
            };
        }

        public void ClearAnimationRequest(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                _animationRequests.Clear();
            else
                _animationRequests.Remove(key.Trim());
        }

        public void SyncAnimationTime(string requestKey, float clipSeconds)
        {
            requestKey = requestKey?.Trim();
            if (string.IsNullOrEmpty(requestKey) || !_animationRequests.ContainsKey(requestKey)) return;
            ApplyBestAnimationRequest();
            if (_activeRequestKey != requestKey || _activeAnimation != _activeResolvedAnimation) return;
            _sampledPhysicsTick = Engine.GetPhysicsFrames();
            PlaybackBackend?.Seek(clipSeconds);
        }

        public void RefreshPlayback()
        {
            // Same-named clips in a replacement frame set still need an explicit restart.
            _activeRequestKey = string.Empty;
            _activeAnimation = string.Empty;
            _activeResolvedAnimation = string.Empty;
            _missingAnimationWarnings.Clear();
            ApplyBestAnimationRequest();
        }

        public void SetAnimationAlias(string animation, string replacement, bool refreshPlayback = true)
        {
            if (string.IsNullOrWhiteSpace(animation)) return;
            if (string.IsNullOrWhiteSpace(replacement)) _animationAliases.Remove(animation);
            else _animationAliases[animation] = replacement;
            if (refreshPlayback) ApplyBestAnimationRequest();
        }

        private string ResolveAnimation(string animation) => _animationAliases.GetValueOrDefault(animation, animation);

        // An optional one-shot runs once before the requested loop. It uses the same
        // request priority, so stopping, jumping or an ability can interrupt normally.
        public void SetAnimationLeadIn(string animation, string leadIn, string skipAfterAnimation = null)
        {
            if (string.IsNullOrWhiteSpace(animation)) return;
            if (string.IsNullOrWhiteSpace(leadIn)) _animationLeadIns.Remove(animation);
            else _animationLeadIns[animation] = leadIn;
            if (string.IsNullOrWhiteSpace(leadIn) || string.IsNullOrWhiteSpace(skipAfterAnimation))
                _leadInSkipAfter.Remove(animation);
            else
                _leadInSkipAfter[animation] = skipAfterAnimation;
        }

        private void CaptureVariables()
        {
            _variables.Clear();
            _variableSources.Clear();
            if (LocomotionRuntime?.Context?.Graph?.BlackboardEntries == null)
                return;

            foreach (GraphBlackboardEntry entry in LocomotionRuntime.Context.Graph.BlackboardEntries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Key))
                    continue;

                if (LocomotionRuntime.Context.Blackboard.TryGetValue(entry.Key, out object value))
                    _variables[entry.Key] = value;

                GraphComponentBinding binding = entry.Binding;
                _variableSources[entry.Key] = binding == null
                    ? "Local"
                    : $"Component: {binding.ComponentTypeName}.{binding.MemberId}";
            }
        }

        private void ApplyBestAnimationRequest()
        {
            AnimationRequest best = null;
            foreach (AnimationRequest request in _animationRequests.Values)
            {
                if (!CanPlayAnimation(ResolveAnimation(request.Animation)))
                    continue;
                if (best == null || request.Priority > best.Priority ||
                    request.Priority == best.Priority && request.Sequence > best.Sequence)
                    best = request;
            }

            if (best == null)
            {
                _activeRequestKey = string.Empty;
                _activeAnimation = string.Empty;
                _activeResolvedAnimation = string.Empty;
                _activeRequestPriority = 0;
                PlaybackBackend?.Stop();
                return;
            }

            bool sameRequest = _activeRequestKey == best.Key;
            string resolvedAnimation = ResolveAnimation(best.Animation);
            bool sameTarget = _activeResolvedAnimation == resolvedAnimation;
            string previousAnimation = _activeAnimation;
            if (!sameRequest || !sameTarget)
            {
                bool skipLeadIn = _leadInSkipAfter.TryGetValue(best.Animation, out string skipAfter) &&
                    _activeResolvedAnimation == ResolveAnimation(skipAfter);
                _activeAnimation = _animationLeadIns.TryGetValue(best.Animation, out string leadIn) &&
                    !skipLeadIn && CanPlayAnimation(leadIn) ? leadIn : resolvedAnimation;
            }
            else if (_activeAnimation != resolvedAnimation && PlaybackBackend?.IsPlaying == false)
            {
                _activeAnimation = resolvedAnimation;
            }
            bool sameAnimation = previousAnimation == _activeAnimation;
            _activeRequestKey = best.Key;
            _activeResolvedAnimation = resolvedAnimation;
            _activeRequestPriority = best.Priority;
            bool restart = sameRequest && sameAnimation
                ? false
                : !sameAnimation || best.RestartIfPlaying;
            if (restart)
                AnimationStarting?.Invoke(_activeAnimation);
            PlaybackBackend?.Play(_activeAnimation, best.Speed, best.FromEnd, restart);
        }

        private bool CanPlayAnimation(string animation)
        {
            if (PlaybackBackend?.IsValid != true || string.IsNullOrWhiteSpace(animation))
                return false;
            if (PlaybackBackend.HasAnimation(animation))
                return true;
            if (_missingAnimationWarnings.Add(animation))
                Debugger.Warn($"[CharacterAnimationInstance] Missing animation '{animation}'.");
            return false;
        }

        private static string NormalizeRequestKey(string key, string animation) =>
            !string.IsNullOrWhiteSpace(key) ? key.Trim() : animation.Trim();
    }
}
