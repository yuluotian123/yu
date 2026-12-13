using System;
using System.Collections.Generic;
using Godot;

namespace GameLogic
{
    public sealed partial class AbilityEffectPlayer3D : Node3D
    {
        private readonly Dictionary<string, ParticleScene> _scenes = new(StringComparer.Ordinal);
        private readonly Dictionary<string, WeaponSlashEffect3D> _slashes = new(StringComparer.Ordinal);

        public WeaponSlashEffect3D GetSlashEffect(string key) => _slashes.GetValueOrDefault(key);

        public bool IsSlashPlaying(string key) => GetSlashEffect(key)?.IsVisibleInTree() == true;

        public void PlaySlash(string key, WeaponSlashProfile profile, object ownerKey)
        {
            if (string.IsNullOrWhiteSpace(key) || profile?.IsValid != true || GetParent() is not GameObject3D actor ||
                actor.GetComponent<CharacterAnimationComponent3D>()?.Sprite == null ||
                actor.GetComponent<CharacterMovementComponent3D>() == null ||
                actor.GetComponent<WeaponEquipmentComponent3D>()?.CurrentWeapon?.AnimationProfile == null) return;
            if (_slashes.Remove(key, out var previous)) previous.Dispose();
            var slash = new WeaponSlashEffect3D { Name = "AbilityEffect_slash_" + key };
            _slashes.Add(key, slash);
            slash.Finished += () =>
            {
                _slashes.Remove(key);
                slash.Dispose();
            };
            AddChild(slash);
            slash.Play(actor, profile, ownerKey);
        }

        public void SyncSlash(string key, object ownerKey, float clipSeconds)
        {
            if (_slashes.TryGetValue(key, out var slash) && slash.OwnerKey == ownerKey) slash.Sync(clipSeconds);
        }

        public void StopSlash(string key, object ownerKey, bool immediate)
        {
            if (_slashes.TryGetValue(key, out var slash) && slash.OwnerKey == ownerKey) slash.Stop(immediate);
        }

        public bool IsScenePlaying(string key) => _scenes.TryGetValue(key, out var scene) && scene.Root.Visible;

        public void PlayParticles(string key, PackedScene packedScene, object ownerKey, double duration)
        {
            if (packedScene == null || string.IsNullOrWhiteSpace(key)) return;
            if (!_scenes.TryGetValue(key, out ParticleScene scene) || scene.Path != packedScene.ResourcePath)
            {
                scene?.Dispose();
                scene = new ParticleScene(packedScene.Instantiate<Node3D>(), packedScene.ResourcePath);
                scene.Root.Name = "AbilityEffect_" + key;
                GetParent().AddChild(scene.Root);
                _scenes[key] = scene;
            }
            scene.OwnerKey = ownerKey;
            scene.Root.Visible = true;
            foreach (CpuParticles3D particles in scene.Particles)
            {
                particles.Lifetime = Math.Max(.01, duration);
                particles.Restart();
                particles.Emitting = true;
            }
        }

        public void StopParticles(string key, object ownerKey)
        {
            if (_scenes.TryGetValue(key, out ParticleScene scene) && scene.OwnerKey == ownerKey) scene.Stop();
        }

        public void Clear()
        {
            foreach (ParticleScene scene in _scenes.Values) scene.Stop();
            foreach (var slash in _slashes.Values) slash.Dispose();
            _slashes.Clear();
        }

        public new void Dispose()
        {
            Clear();
            foreach (ParticleScene scene in _scenes.Values) scene.Dispose();
            _scenes.Clear();
            GetParent()?.RemoveChild(this);
            QueueFree();
        }

        private sealed class ParticleScene : IDisposable
        {
            public Node3D Root { get; }
            public string Path { get; }
            public object OwnerKey { get; set; }
            public List<CpuParticles3D> Particles { get; } = new();
            public ParticleScene(Node3D root, string path)
            {
                Root = root; Path = path;
                Collect(root);
            }
            private void Collect(Node root)
            {
                if (root is CpuParticles3D particles) Particles.Add(particles);
                foreach (Node child in root.GetChildren()) Collect(child);
            }
            public void Stop()
            {
                if (!GodotObject.IsInstanceValid(Root)) return;
                Root.Visible = false;
                foreach (CpuParticles3D particles in Particles) particles.Emitting = false;
            }
            public void Dispose()
            {
                if (!GodotObject.IsInstanceValid(Root)) return;
                Stop();
                Root.GetParent()?.RemoveChild(Root);
                Root.QueueFree();
            }
        }
    }
}
