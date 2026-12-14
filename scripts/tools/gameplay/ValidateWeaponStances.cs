using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Framework;
using GameLogic;
using Godot;

// Integration check against the real player scene, input graph, weapon and animations.
public partial class ValidateWeaponStances : Node3D
{
    private GameObject3D _player;
    private WeaponEquipmentComponent3D _equipment;
    private AbilitySystemComponent3D _abilities;
    private CharacterAnimationComponent3D _animation;
    private WorldEnvironment _previewWorld;
    private readonly Dictionary<string, WeaponSlashProfile> _slashProfiles = new();

    public override void _Process(double delta) => RelinkPostProcessEffect.CaptureCharacterSprites(_previewWorld);

    public override async void _Ready()
    {
        try
        {
            // Keep path-loaded resources alive across scene recycling and verify the
            // effect player uses the same authored profile on every activation.
            foreach (var combo in Combos)
            for (int n = 1; n <= 3; n++)
                _slashProfiles.Add(combo.Name(n), GD.Load<WeaponSlashProfile>(
                    $"res://assets/resources/weapons/greatsword_slash_{combo.Stance}_{n}.tres"));
            if (DisplayServer.GetName() == "headless") Engine.MaxFps = 120;
            bool forestIdles = OS.GetCmdlineUserArgs().Contains("--forest-idles-capture");
            var forestCombo = Combos.FirstOrDefault(c => OS.GetCmdlineUserArgs().Contains($"--forest-{c.Stance}-combo-capture"));
            if (forestIdles || forestCombo != null || OS.GetCmdlineUserArgs().Contains("--forest-high-capture"))
            {
                await CaptureForestStances(forestIdles, forestCombo);
                await ReleaseCaptureScene();
                GD.Print(forestCombo != null ? $"FOREST_{forestCombo.Tag}_CAPTURE: PASS" : forestIdles ? "FOREST_IDLES_CAPTURE: PASS" : "FOREST_HIGH_CAPTURE: PASS");
                GetTree().Quit();
                return;
            }
            var floor = new StaticBody3D { Position = new Vector3(0, -0.1f, 0) };
            floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(40, 0.2f, 40) } });
            AddChild(floor);
            _player = CreatePlayer("StancePlayer", Vector3.Zero);
            _equipment = _player.GetComponent<WeaponEquipmentComponent3D>();
            _abilities = _player.GetComponent<AbilitySystemComponent3D>();
            _animation = _player.GetComponent<CharacterAnimationComponent3D>();
            await Frames(30);
            if (OS.GetCmdlineUserArgs().Contains("--capture") || OS.GetCmdlineUserArgs().Contains("--forest-capture") ||
                OS.GetCmdlineUserArgs().Contains("--movement-capture") || OS.GetCmdlineUserArgs().Contains("--attack-capture") ||
                OS.GetCmdlineUserArgs().Contains("--idle-capture"))
            {
                // Fixed-fps capture uses simulation time; ability cooldown checks below use the live clock.
                var previewOther = CreatePlayer("PreviewPlaceholder", new Vector3(8, 0, 0));
                if (OS.GetCmdlineUserArgs().Contains("--forest-capture")) await CaptureForestPreview(previewOther);
                else await CapturePreview(previewOther);
                await ReleaseCaptureScene();
                GD.Print("STANCE_CAPTURE: PASS");
                GetTree().Quit();
                return;
            }
            Check(_player.InitializationError == string.Empty, "player initializes");
            ExpectIdle("mid");
            CheckVariableDurationPlayback();
            CheckSlashExpiry();
            if (OS.GetCmdlineUserArgs().Contains("--training-check"))
            {
                await CheckGameFeel();
                await CheckCombos();
                await CheckTrainingDummy();
                GetTree().Quit();
                return;
            }
            await CheckCombos();
            SpriteFrames frames = _animation.Sprite.SpriteFrames;
            Check(!frames.HasAnimation("idle") && !_equipment.CurrentWeapon.AnimationProfile.Frames.HasAnimation("idle"), "legacy idle is removed");
            Check(frames.HasAnimation("run") && frames.HasAnimation("attack"), "locomotion and attack survive composition");
            foreach (string stance in new[] { "high", "mid", "low" })
            {
                string idle = "idle_" + stance;
                const int count = 38;
                Check(frames.GetFrameCount(idle) == count && frames.GetAnimationSpeed(idle) == 24 &&
                    frames.GetAnimationLoopMode(idle) == SpriteFrames.LoopMode.Linear &&
                    Enumerable.Range(0, count).All(i => frames.GetFrameDuration(idle, i) == 1),
                    stance + " loops the complete 24 fps idle");
                Check(_equipment.CurrentWeapon.StanceMoveAnimations[stance] == "run_" + stance &&
                    frames.GetAnimationLoopMode("run_" + stance) == SpriteFrames.LoopMode.Linear,
                    stance + " has its own looping movement");
            }
            var sizes = _equipment.CurrentWeapon.AnimationProfile;
            Check(sizes.IsValid() && sizes.PixelSize == 0.004137931f && sizes.AnimationPixelSizes.Count == 18,
                "valid profile and eighteen scale overrides");
            foreach (var combo in Combos)
            {
                Check(sizes.PixelSizeFor("idle_" + combo.Stance) == .0035776f, combo.Stance + " idle pixel scale");
                for (int i = 0; i < combo.Hits.Length; i++)
                {
                    var name = combo.Name(i + 1);
                    int count = combo.Hits[i].Frames, ms = combo.Hits[i].Total;
                    Check(sizes.PixelSizeFor(name) == .0035776f, name + " native pixel scale");
                    Check(frames.GetFrameCount(name) == count && frames.GetAnimationSpeed(name) == 24 &&
                        frames.GetAnimationLoopMode(name) == SpriteFrames.LoopMode.None && sizes.FootAnchorFor(name) == new Vector2I(256,347),
                        name + " one-shot and foot pivot");
                    double total = Enumerable.Range(0, count).Sum(i => (double)frames.GetFrameDuration(name, i)) / 24;
                    Check(Math.Abs(total * 1000 - ms) < .001, name + " millisecond exposure clock");
                }
            }
            CheckGuardAttackEntries();
            await CheckMovementLeadIns();
            if (OS.GetCmdlineUserArgs().Contains("--movement-check"))
            {
                GD.Print("MOVEMENT_START_CHECK: PASS"); GetTree().Quit(); return;
            }
            await CheckStanceAttacks();
            await CheckAttackFacing();
            await CheckAttackMotionCollision();
            CheckSingleAttacks();
            await CheckComboFramework();

            await MouseTap(MouseButton.WheelUp);
            ExpectIdle("mid");
            KeyInput(Key.Shift, true);
            await Frames(2);
            await MouseTap(MouseButton.WheelUp, true);
            Check(_equipment.IsTransitioning && _equipment.CurrentStance == "mid" && _equipment.TransitionTarget == "high", "switch plays an edge before committing stance");
            Check(_animation.ActiveAnimation == "stance_mid_to_high", "correct directed transition plays");
            var effect = _abilities.Effects;
            Check(effect.IsScenePlaying("stance-switch") && _player.GetNode<Node3D>("AbilityEffect_stance-switch").Visible, "switch starts the external full-body effect");
            Check(_animation.Sprite.MaterialOverlay == null && _animation.Sprite.MaterialOverride == null,
                "external effect never modifies the character material");
            Check(!_equipment.TryPrimaryAttack(), "transition cannot leak an attack");
            await SettleStance();
            ExpectIdle("high");
            _animation.Sprite.SetFrameAndProgress(0, 0.25f);
            _equipment.RequestStance("high");
            Check(_animation.Sprite.Frame == 0 && _animation.Sprite.FrameProgress == 0.25f, "same stance does not restart idle");
            Check(!_equipment.RequestStance("missing"), "unknown stance rejected");

            await MouseTap(MouseButton.WheelDown, true);
            await SettleStance();
            ExpectIdle("low");
            await MouseTap(MouseButton.WheelDown, true);
            ExpectIdle("low");
            Check(!_equipment.IsTransitioning, "reselecting low guard is a no-op");
            await MouseTap(MouseButton.Left, true);
            await SettleStance();
            ExpectIdle("mid");
            Check(!_equipment.IsBusy, "Shift-click reaches middle guard without attacking");
            KeyInput(Key.Shift, false);
            await Frames(2);

            await MouseTap(MouseButton.Left);
            AbilityRuntime attack = _abilities.GetRuntime(_equipment.CurrentPrimaryAttack.AbilityId);
            Check(attack.IsRunning && _animation.ActiveAnimation == "attack_mid_1", "plain click attacks from the current guard");
            double cooldown = attack.CooldownReadyTime;
            ulong version = attack.ActivationVersion;
            KeyInput(Key.Shift, true);
            await Frames(2);
            await MouseTap(MouseButton.WheelUp, true);
            await MouseTap(MouseButton.Left, true);
            Check(_equipment.PendingStance == string.Empty, "selecting current stance cancels queued target");
            await MouseTap(MouseButton.WheelDown, true);
            Check(_equipment.CurrentStance == "mid" && _equipment.PendingStance == "low", "attack queues last stance");
            Check(_animation.ActiveAnimation == "attack_mid_1" && attack.IsRunning, "stance input preserves active attack");
            KeyInput(Key.Shift, false);
            await WaitForAttack(attack);
            await SettleStance();
            ExpectIdle("low");
            Check(attack.CooldownReadyTime == cooldown && attack.ActivationVersion == version, "switch preserves skill cooldown and activation");
            Check(ReferenceEquals(frames, _animation.Sprite.SpriteFrames), "switch does not replace playback frames");

            Check(_equipment.TryPrimaryAttack(), "attack available after cooldown");
            string interruptedAttackId = _equipment.CurrentPrimaryAttack.AbilityId;
            _equipment.RequestStance("high");
            _equipment.RequestStance("low");
            Check(_equipment.PendingStance == string.Empty, "requesting current stance clears pending switch");
            _equipment.RequestStance("high");
            _abilities.CancelAbility(interruptedAttackId, "Validation");
            await Frames(3);
            ExpectIdle("low");
            Check(_equipment.PendingStance == string.Empty, "interrupt clears pending switch");

            GD.Print("STANCE_CHECK: keyboard and mouse chords passed");

            // Windows sends the wheel press and release back-to-back in the same frame.
            KeyInput(Key.Shift, true);
            await Frames(2);
            foreach (var (wheel, stance) in new[] {
                (MouseButton.WheelUp, "high"), (MouseButton.Left, "mid"), (MouseButton.WheelUp, "high"),
                (MouseButton.WheelDown, "low"), (MouseButton.WheelDown, "low") })
            {
                MouseInput(wheel, true, true);
                MouseInput(wheel, false, true);
                Input.FlushBufferedEvents(); // Dispatch both synthetic OS edges before the next physics tick.
                await Frames(3);
                await SettleStance();
                ExpectIdle(stance);
            }
            KeyInput(Key.Shift, false);
            await Frames(2);
            GD.Print("STANCE_CHECK: native Nioh mouse chords passed");

            // A second selection waits until the first switch's start-to-start interval has elapsed.
            await Frames(30);
            ulong firstSwitch = 0, secondSwitch = 0;
            void TrackSwitch(string stance)
            {
                if (firstSwitch == 0) firstSwitch = Engine.GetPhysicsFrames();
                else secondSwitch = Engine.GetPhysicsFrames();
            }
            _equipment.StanceSwitchStarted += TrackSwitch;
            KeyInput(Key.Shift, true);
            MouseInput(MouseButton.WheelUp, true, true);
            MouseInput(MouseButton.WheelUp, false, true);
            Input.FlushBufferedEvents();
            await Frames(2);
            MouseInput(MouseButton.WheelDown, true, true);
            MouseInput(MouseButton.WheelDown, false, true);
            Input.FlushBufferedEvents();
            await Frames(2);
            Check(_equipment.TransitionTarget == "high" && _equipment.PendingStance == "low", "fast input retains the latest direct target");
            await SettleStance();
            ExpectIdle("low");
            _equipment.StanceSwitchStarted -= TrackSwitch;
            Check(secondSwitch > firstSwitch && secondSwitch - firstSwitch is >= 29 and <= 32,
                "consecutive switches start half a second apart at 60 Hz");
            await Frames(20);
            Check(!effect.IsScenePlaying("stance-switch") && !_player.GetNode<Node3D>("AbilityEffect_stance-switch").Visible, "external effect stops after its lifetime");
            _equipment.RequestStance("low");
            Check(!effect.IsScenePlaying("stance-switch"), "same stance does not flash");
            KeyInput(Key.Shift, false);
            await Frames(2);

            // A native mouse chord must survive releasing Shift before the next physics tick.
            _equipment.RequestStance("mid");
            await SettleStance();
            KeyInput(Key.Shift, true);
            MouseInput(MouseButton.WheelDown, true, true);
            MouseInput(MouseButton.WheelDown, false, true);
            KeyInput(Key.Shift, false);
            Input.FlushBufferedEvents();
            await Frames(3);
            await SettleStance();
            ExpectIdle("low");
            GD.Print("STANCE_CHECK: quick-release Shift-wheel chord passed");

            KeyInput(Key.Shift, true);
            MouseInput(MouseButton.Left, true, true);
            MouseInput(MouseButton.Left, false, true);
            KeyInput(Key.Shift, false);
            Input.FlushBufferedEvents();
            await Frames(3);
            await SettleStance();
            Check(!attack.IsRunning, "quick-release Shift-click does not leak an attack");
            ExpectIdle("mid");
            await MouseTap(MouseButton.WheelUp);
            ExpectIdle("mid");

            var inputProvider = _player.GetComponent<PlayerCharacterInputComponent3D>();
            inputProvider.GameplayBlocked = true;
            KeyInput(Key.Shift, true);
            await Frames(2);
            await MouseTap(MouseButton.WheelUp, true);
            Check(_equipment.CurrentStance == "mid", "gameplay input lock blocks stance");
            KeyInput(Key.Shift, false);
            await Frames(2);
            inputProvider.GameplayBlocked = false;
            KeyInput(Key.Shift, true);
            MouseInput(MouseButton.WheelUp, true, true);
            var input = ModuleSystem.GetModule<IInputModule>();
            input.TryConsumeJustPressed("player_stance_high", "UI");
            var node = new CharacterInputActionNodeData { ActionName = "player_stance_high", HandlerLayer = "Combat", BufferTime = 0 };
            Check(!node.IsTriggered(inputProvider), "UI-consumed chord is filtered");
            MouseInput(MouseButton.WheelUp, false, true);
            KeyInput(Key.Shift, false);
            await Frames(2);

            foreach (string stance in new[] { "high", "mid", "low" })
            {
                KeyInput(Key.D, true);
                _equipment.RequestStance(stance);
                await SettleStance();
                await WaitForMovementLoop(stance);
                Check(_animation.ActiveAnimation == "run_" + stance, "moving switch resumes target guard locomotion");
                int previousFrame = _animation.Sprite.Frame;
                await Frames(8);
                Check(_animation.Sprite.Frame != previousFrame, "stance movement advances");
                ExpectFootBaseline();
                KeyInput(Key.D, false);
                await Frames(12);
                ExpectIdle(stance);
            }

            KeyInput(Key.D, true);
            await Frames(5);
            Check(_animation.ActiveAnimation == "run_low", "low guard movement resolves through the run alias");
            _equipment.RequestStance("high");
            Check(_equipment.IsTransitioning, "ground switching plays a transition while running");
            await Frames(3);
            Check(_player.GetComponent<CharacterMovementComponent3D>().MovementLocked, "feet are planted during transition");
            KeyInput(Key.D, false);
            await SettleStance();
            await Frames(3);
            ExpectIdle("high");
            KeyInput(Key.Space, true);
            await Frames(6);
            _equipment.RequestStance("low");
            Check(!_equipment.IsTransitioning && _equipment.PendingStance == "low", "airborne switch waits for landing");
            KeyInput(Key.Space, false);
            await Frames(60);
            await SettleStance();
            ExpectIdle("low");

            // A visible edge completes before following the most recent request.
            _equipment.RequestStance("high");
            _equipment.RequestStance("mid");
            _equipment.RequestStance("low");
            Check(_equipment.TransitionTarget == "high" && _equipment.PendingStance == "low", "in-flight input keeps only latest target, including return to source");
            await SettleStance();
            ExpectIdle("low");
            _equipment.RequestStance("high");
            await SettleStance();
            JsonObject saved = _equipment.CaptureDurableState();
            _equipment.RequestStance("low");
            _equipment.RestoreDurableState(saved);
            ExpectIdle("high");
            Check(!_equipment.IsTransitioning && _equipment.PendingStance == string.Empty, "load clears transition and queued target");
            Check(!effect.IsScenePlaying("stance-switch") && _animation.Sprite.MaterialOverlay == null, "loading clears the flash");
            saved["stance"] = "unknown";
            _equipment.RestoreDurableState(saved);
            ExpectIdle("mid");
            saved.Remove("stance");
            _equipment.RequestStance("low");
            _equipment.RestoreDurableState(saved);
            ExpectIdle("mid");

            GameObject3D other = CreatePlayer("OtherStancePlayer", new Vector3(3, 0, 0));
            other.GetComponent<PlayerCharacterInputComponent3D>().GameplayBlocked = true;
            await Frames(30);
            _equipment.RequestStance("high");
            Check(other.GetComponent<WeaponEquipmentComponent3D>().CurrentStance == "mid", "instances have independent stances");
            Check(!other.GetComponent<AbilitySystemComponent3D>().Effects.IsScenePlaying("stance-switch") &&
                other.GetComponent<CharacterAnimationComponent3D>().Sprite.MaterialOverlay == null, "flash is local to the switching character");
            Check(!ReferenceEquals(_abilities.Effects, other.GetComponent<AbilitySystemComponent3D>().Effects),
                "effect state belongs to individual actors");
            Check(_equipment.CurrentWeapon.AnimationProfile.AdditionalFrames.GetAnimationNames().Length == 3, "shared art remains unchanged");
            Check(!_equipment.CurrentWeapon.AnimationProfile.Frames.HasAnimation("idle_high"), "base frames are not mutated");
            Check(!_equipment.CurrentWeapon.AnimationProfile.Frames.HasAnimation("run_high") &&
                _equipment.CurrentWeapon.AnimationProfile.ActionFrames.GetAnimationNames().Length == 5,
                "stance movement composition leaves shared base and action resources unchanged");
            Check(!_equipment.CurrentWeapon.AnimationProfile.Frames.HasAnimation("attack_high_1") &&
                _equipment.CurrentWeapon.AnimationProfile.AttackFrames.GetAnimationNames().Length == 9,
                "stance attacks leave shared base resources unchanged");
            foreach (var definition in _equipment.CurrentWeapon.StancePrimaryAttacks.Values)
                Check(!ReferenceEquals(_abilities.GetRuntime(definition.AbilityId),
                    other.GetComponent<AbilitySystemComponent3D>().GetRuntime(definition.AbilityId)),
                    "stance attack runtimes belong to individual actors");
            _player.OnRecycle();
            _player.OnSpawn();
            await Frames(10);
            ExpectIdle("mid");
            Check(_equipment.PendingStance == string.Empty, "recycle clears transient stance");
            Check(!_equipment.IsTransitioning && !_player.GetComponent<CharacterMovementComponent3D>().MovementLocked, "recycle releases transition lock");
            Check(!effect.IsScenePlaying("stance-switch") && _animation.Sprite.MaterialOverlay == null, "recycle clears the flash");
            var children = _player.GetChildren();
            using (var childrenOwner = (Godot.Collections.Array)children)
                Check(children.Count(child => child.Name == "AbilityEffect_stance-switch") == 0,
                    "recycle frees the lazily created particle scene");
            foreach (string source in new[] { "high", "mid", "low" })
                foreach (string target in new[] { "high", "mid", "low" })
                {
                    if (source == target) continue;
                    _equipment.RequestStance(source);
                    await SettleStance();
                    await Frames(Mathf.CeilToInt((float)_equipment.CurrentWeapon.StanceSwitchInterval * 60) + 1);
                    var sprite = _animation.Sprite;
                    int sample = 0;
                    sprite.SetFrameAndProgress(sample, 0);
                    Texture2D before = sprite.SpriteFrames.GetFrameTexture(sprite.Animation, sample);
                    _equipment.RequestStance(target);
                    string clip = "stance_" + source + "_to_" + target;
                    Check(_animation.ActiveAnimation == clip, "all six directed transitions are wired");
                    Check(sprite.SpriteFrames.GetFrameTexture(clip, 0) == before, "switch starts on the visible idle drawing");
                    var profile = _equipment.CurrentWeapon.AnimationProfile;
                    Check(profile.PixelSizeFor(clip) == .0035776f && sprite.PixelSize == .0035776f,
                        clip + " keeps the idle and attack pixel scale");
                    for (int n = 1; n <= 2; n++)
                    {
                        Texture2D expected = profile.TransitionFrames.GetFrameTexture(clip, n);
                        Check(sprite.SpriteFrames.GetFrameTexture(clip, n) == expected, "breathing blends into the authored entry");
                    }
                    await SettleStance();
                    ExpectIdle(target);
                }
            GD.Print("STANCE_CHECK: attack, locomotion, geometry, persistence and instance isolation passed");

            GD.Print("STANCE_CHECK: PASS");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError("STANCE_CHECK: FAIL " + error);
            GetTree().Quit(1);
        }
    }

    private GameObject3D CreatePlayer(string name, Vector3 position)
    {
        var player = GD.Load<PackedScene>("res://assets/scenes/player.tscn").Instantiate<GameObject3D>();
        player.Name = name;
        player.Position = position + new Vector3(0, 0.5f, 0);
        // Do not register test actors in the user's save or world session.
        var authoredComponents = player.Components;
        using var authoredComponentsOwner = (Godot.Collections.Array)authoredComponents;
        player.Components = new Godot.Collections.Array<Component3D>(authoredComponents.Where(component =>
            component is not CharacterPersistenceComponent3D and not PlayerWorldInteractionComponent3D and not CharacterDataComponent3D));
        player.GetNodeOrNull("WorldInteractionHUD")?.Free();
        AddChild(player);
        return player;
    }

    private async Task CheckGameFeel()
    {
        var rig = new GameObject3D { Name = "HitStopProbeRig" };
        rig.Components.Add(new SceneCameraComponent3D());
        var camera = new Camera3D { Name = "Camera3D", Position = Vector3.Back * 4 };
        rig.AddChild(camera);
        AddChild(rig);
        var module = ModuleSystem.GetModule<ICameraModule>();
        module.Activate(rig, rig, _player);
        module.Focus(Vector3.Zero, true);
        var rest = camera.GlobalTransform;
        var profile = GD.Load<CameraShakeProfile>("res://assets/resources/camera_shakes/greatsword_heavy_slam.tres");
        // Finish scene setup and JIT work before measuring wall-clock intervals.
        await Frames(12);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        module.Shake(profile);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        CombatHitStop.Start(rig, .065f, .06f);
        while (clock.Elapsed.TotalMilliseconds < 30)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        double secondAt = clock.Elapsed.TotalMilliseconds;
        Check(secondAt >= 30 && secondAt < 50 && Engine.TimeScale == (double).06f, "second trigger follows the first by 30 ms within one render frame");
        CombatHitStop.Start(rig, .120f, .06f);
        await RealDelay(.055);
        double overlapAt = clock.Elapsed.TotalMilliseconds;
        Check(overlapAt > 65 && Engine.TimeScale == (double).06f, "expired first timer cannot release the second hit");
        float offset = camera.GlobalPosition.DistanceTo(rest.Origin);
        Check(offset > 0f && camera.GlobalBasis != rest.Basis, "camera moves and rolls during hit-stop");
        while (Engine.TimeScale != 1.0 && clock.ElapsedMilliseconds < 500)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        double restoredAt = clock.Elapsed.TotalMilliseconds;
        Check(Engine.TimeScale == 1.0 && restoredAt >= secondAt + 100, "longer stop completes in real time");
        while (camera.GlobalTransform != rest && clock.ElapsedMilliseconds < 280)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(clock.ElapsedMilliseconds is >= 190 and < 280 && camera.GlobalTransform == rest, "translation and roll return exactly to baseline during unscaled decay");
        GD.Print($"GAME_FEEL_CHECK: second_ms={secondAt:F2} overlap_sample_ms={overlapAt:F2} overlap_scale={.06f} offset_m={offset:F6} restored_ms={restoredAt:F2} shake_zero_ms={clock.Elapsed.TotalMilliseconds:F2} final_scale={Engine.TimeScale} residual_m=0 residual_roll=0");
        CombatHitStop.Start(rig, .120f, .06f);
        rig.Free();
        Check(Engine.TimeScale == 1.0, "exiting owner immediately restores full speed");
    }

    private async Task RealDelay(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds, true, false, true), SceneTreeTimer.SignalName.Timeout);

    private async Task CheckTrainingDummy()
    {
        var movement = _player.GetComponent<CharacterMovementComponent3D>();
        var playerHealth = _player.GetComponent<CombatTargetComponent3D>();
        var dummy = GD.Load<PackedScene>("res://assets/scenes/levels/training_dummy.tscn").Instantiate<GameObject3D>();
        dummy.Position = movement.Body.GlobalPosition + new Vector3(0.79f, -movement.HalfHeight, 0);
        AddChild(dummy);
        await Frames(4);
        var practice = dummy.GetComponent<TrainingDummyComponent3D>();
        var wood = dummy.GetComponent<CombatTargetComponent3D>();
        Check(wood.Health == wood.MaxHealth && playerHealth != null, "practice targets start ready");

        // Drive the actual keyboard graph, Timeline marker and 3D hurtbox.
        foreach (string stance in new[] { "high", "mid", "low" })
        {
            _equipment.RequestStance(stance);
            await SettleStance();
            movement.RestoreFacing(1);
            int before = practice.HitsTaken;
            var attack = _abilities.GetRuntime(_equipment.CurrentPrimaryAttack.AbilityId);
            double contactSeconds = -1;
            void RecordContact(GameObject3D attacker, CombatHitResult result)
            {
                if (attacker == _player && result == CombatHitResult.Hit)
                    contactSeconds = attack.ElapsedTime;
            }
            wood.Contact += RecordContact;
            await MouseTap(MouseButton.Left);
            Check(attack.IsRunning && _animation.ActiveAnimation == $"attack_{stance}_1", "practice attack starts");
            _equipment.RequestStance(stance == "low" ? "mid" : "low");
            bool slowed = false;
            int attackBudget = AttackPhysicsBudget(attack);
            for (int tick = 0; attack.IsRunning && tick < attackBudget; tick++)
            {
                slowed |= Engine.TimeScale < 1.0;
                Check(!_equipment.IsParryWindowOpen, "a queued switch cannot parry during attack recovery");
                await Frames(1);
            }
            wood.Contact -= RecordContact;
            Check(!attack.IsRunning, "practice attack completes its full recovery");
            double impact = Combos.Single(c => c.Stance == stance).Hits[0].Contact / 1000.0;
            GD.Print($"{stance.ToUpperInvariant()}_CONTACT: target_hit_elapsed={contactSeconds:F6}");
            Check(contactSeconds >= impact - .00001 && contactSeconds < impact + 1.0 / Engine.PhysicsTicksPerSecond,
                stance + " contact on first physics tick crossing the impact cel");
            Check(slowed && Engine.TimeScale == 1.0, "confirmed hit stops and restores time");
            Check(practice.HitsTaken == before + 1, stance + " registers one contact");
            await SettleStance();
        }
        Check(wood.Health == wood.MaxHealth - 3, "three contacts apply damage once each");
        _equipment.RequestStance("high");
        await SettleStance();
        movement.RestoreFacing(-1);
        var away = _abilities.GetRuntime(_equipment.CurrentPrimaryAttack.AbilityId);
        await MouseTap(MouseButton.Left);
        for (int i = 0; away.IsRunning && i < AttackPhysicsBudget(away); i++)
        {
            Check(Engine.TimeScale == 1.0, "a missed slam never stops time");
            await Frames(1);
        }
        Check(!away.IsRunning, "miss recovers");
        Check(practice.HitsTaken == 3, "facing away misses the dummy");

        // Use incoming hits on the exact first and last eligible drawing of every directed edge.
        var saved = _equipment.CaptureDurableState();
        int parryFramesChecked = 0;
        foreach (string from in new[] { "high", "mid", "low" })
            foreach (string to in new[] { "high", "mid", "low" })
            {
                if (from == to) continue;
                saved["stance"] = from;
                _equipment.RestoreDurableState(saved);
                _equipment.RequestStance(from);
                Check(!_equipment.TryParry(), "same guard has no parry window");
                _equipment.RequestStance(to);
                var sprite = _animation.Sprite;
                Check(sprite.Animation == $"stance_{from}_to_{to}", $"parry test plays {from}>{to}");
                int frameCount = sprite.SpriteFrames.GetFrameCount(sprite.Animation);
                for (int frame = 0; frame < frameCount; frame++)
                {
                    sprite.SetFrameAndProgress(frame, 0f);
                    Check(_equipment.IsParryWindowOpen == (frame is >= 5 and < 12),
                        $"parry window {from}>{to}, frame {frame}");
                    parryFramesChecked++;
                }
                sprite.SetFrameAndProgress(11, 0f);
                int hp = playerHealth.Health;
                Check(playerHealth.ReceiveHit(dummy, 1, true) == CombatHitResult.Parried && playerHealth.Health == hp,
                    "timed switch parries an incoming contact");
                Check(!_equipment.TryParry(), "one parry per actual switch");
            }
        _equipment.RestoreDurableState(saved);
        int parries = practice.Parries;
        var readout = dummy.GetNode<Label>("Feedback/Readout");
        int ticks = 0;
        while (readout.Text.StartsWith("木桩蓄势") && ticks++ < 160) await Frames(1);
        ticks = 0;
        while (!readout.Text.StartsWith("木桩蓄势") && ticks++ < 160) await Frames(1);
        Check(ticks < 160, "nearby dummy telegraphs the next swing");
        await Frames(30);
        _equipment.RequestStance(_equipment.CurrentStance == "high" ? "low" : "high");
        await Frames(17);
        Check(practice.Parries == parries + 1 && practice.Misses > 0, "dummy distinguishes a live timed parry from a missed window");
        Check(playerHealth.Health >= 1, "practice swings are nonlethal");
        dummy.QueueFree();
        var opponent = CreatePlayer("IncomingStrike", _player.Position - new Vector3(0.79f, 0.5f, 0));
        opponent.GetComponent<PlayerCharacterInputComponent3D>().GameplayBlocked = true;
        await Frames(4);
        var incomingWeapon = opponent.GetComponent<WeaponEquipmentComponent3D>();
        playerHealth.RestoreHealth();
        Check(incomingWeapon.TryPrimaryAttack(), "opponent starts an ordinary melee ability");
        await WaitForAttack(opponent.GetComponent<AbilitySystemComponent3D>().GetRuntime(incomingWeapon.CurrentPrimaryAttack.AbilityId));
        Check(playerHealth.Health == playerHealth.MaxHealth - 1, "player hurtbox receives one ordinary melee contact");
        opponent.QueueFree();
        GD.Print($"TRAINING_DUMMY_CHECK: PASS (three attacks, facing, recovery, six parry windows across {parryFramesChecked} frames, live return swing and player hurtbox)");
    }

    private void ExpectIdle(string stance)
    {
        Check(_equipment.CurrentStance == stance, $"expected {stance}, got {_equipment.CurrentStance}");
        Check(_animation.ActiveAnimation == "idle_" + stance, $"expected idle_{stance}, got {_animation.ActiveAnimation}");
        ExpectFootBaseline();
    }

    private void ExpectFootBaseline()
    {
        var profile = _equipment.CurrentWeapon.AnimationProfile;
        Vector2I size = profile.FrameSizeFor(_animation.Sprite.Animation);
        Vector2I anchor = profile.FootAnchorFor(_animation.Sprite.Animation);
        float foot = _animation.Sprite.Position.Y + (size.Y * 0.5f - anchor.Y) * _animation.Sprite.PixelSize * _animation.Sprite.Scale.Y;
        float expected = -_player.GetComponent<CharacterMovementComponent3D>().HalfHeight;
        if (_previewWorld?.GetParent() is GameObject3D rig && rig.GetComponent<ForestGladeComponent3D>() != null)
        {
            // The glade scales the whole pose about a fixed foot pivot, then lifts it.
            const float pivot = -.468f;
            const float unit = ForestGladeComponent3D.Unit;
            float reference = profile.PixelSizeFor("idle_mid") * profile.VisualScale;
            float ratio = reference > 0 ? .0061f * unit / reference : 1f;
            expected = pivot + (expected - pivot) * ratio + (.048f * unit - .035f);
        }
        Check(Mathf.IsEqualApprox(foot, expected), $"foot baseline expected {expected}, got {foot}");
    }

    private async Task ReleaseCaptureScene()
    {
        SetProcess(false);
        var effects = _previewWorld.Compositor?.CompositorEffects ?? new Godot.Collections.Array<CompositorEffect>();
        using var effectsOwner = (Godot.Collections.Array)effects;
        _previewWorld.Compositor = null;
        _previewWorld = null;
        _player = null;
        _equipment = null;
        _abilities = null;
        _animation = null;
        for (int i = 0; i < GetChildCount(); i++) GetChild(i).QueueFree();
        await Frames(2);

        // Release GPU resources while the renderer can still process its cleanup queue.
        foreach (var effect in effects)
        {
            if (effect is RelinkPostProcessEffect relink) relink.ReleaseGpuResources();
            if (effect is DdgiEffect gi) gi.ReleaseResources();
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        await Frames(2);
    }

    private async Task CapturePreview(GameObject3D other)
    {
        other.QueueFree();
        _player.QueueFree();
        await Frames(2);
        var profile = GD.Load<RelinkPostProcessProfile>("res://assets/resources/rendering/relink_post/profile.tres");
        _previewWorld = new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.08f, 0.09f, 0.12f),
                BackgroundIntensity = 1,
                TonemapMode = Godot.Environment.ToneMapper.Linear
            },
            Compositor = new Compositor { CompositorEffects = new Godot.Collections.Array<CompositorEffect>
            {
                new RelinkPostProcessEffect { Pass = RelinkPostProcessEffect.PassKind.ColorGrade, Profile = profile },
                new RelinkPostProcessEffect { Profile = profile, PixelGridHeight = 270 }
            } }
        };
        AddChild(_previewWorld);
        bool captureAttacks = OS.GetCmdlineUserArgs().Contains("--attack-capture");
        bool captureIdle = OS.GetCmdlineUserArgs().Contains("--idle-capture");
        var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = captureAttacks ? 4.2f : 2.3f, Position = new Vector3(0, 1.0f, 7), Current = true };
        AddChild(camera);
        var overlay = new CanvasLayer();
        AddChild(overlay);
        string[] names = { "high", "mid", "low" };
        string[] attackLabels = { "HIGH / OVERHEAD SLAM", "MID / OBLIQUE SWEEP", "LOW / THRUST" };
        var actors = new GameObject3D[names.Length];
        var labels = new Label[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            GameObject3D actor = CreatePlayer("Preview" + i, new Vector3((i - 1) * (captureAttacks ? 1.8f : 1.15f), 0, 0));
            actors[i] = actor;
            actor.GetComponent<PlayerCharacterInputComponent3D>().GameplayBlocked = true;
            actor.GetComponent<WeaponEquipmentComponent3D>().RequestStance(names[i]);
            AnimatedSprite3D sprite = actor.GetComponent<CharacterAnimationComponent3D>().Sprite;
            sprite.Shaded = false;
            sprite.Modulate = Colors.White;
            Vector2 viewportSize = GetViewport().GetVisibleRect().Size;
            float columnWidth = 1.8f / camera.Size * viewportSize.Y;
            float labelX = captureAttacks ? viewportSize.X * .5f + (i - 1.5f) * columnWidth : 130 + i * 365;
            var label = new Label { Text = captureAttacks ? attackLabels[i] : names[i].ToUpperInvariant(), Position = new Vector2(labelX, 28) };
            label.Visible = !captureIdle;
            if (captureAttacks)
            {
                label.Size = new Vector2(columnWidth, 28);
                label.HorizontalAlignment = HorizontalAlignment.Center;
            }
            labels[i] = label;
            label.AddThemeFontSizeOverride("font_size", captureAttacks ? 18 : 24);
            label.AddThemeColorOverride("font_color", captureAttacks ? new Color(.70f, .72f, .74f) : new Color(.28f, .3f, .35f));
            overlay.AddChild(label);
        }
        await Frames(30);
        if (captureAttacks || captureIdle)
        {
            string captureFolder = captureIdle ? "res://.godot/stance-actions/runtime-idles" : "res://.godot/stance-actions/runtime-attacks";
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(captureFolder));
            var trace = new JsonArray();
            bool leftFacing = OS.GetCmdlineUserArgs().Contains("--left-facing");
            if (leftFacing)
                foreach (var actor in actors) actor.GetComponent<CharacterMovementComponent3D>().RestoreFacing(-1);
            double longestAttack = actors.Max(actor => actor.GetComponent<WeaponEquipmentComponent3D>()
                .CurrentPrimaryAttack.Graph.Nodes.OfType<AbilityTimelineNodeData>()
                .Where(node => node.Id.StartsWith("hit_", StringComparison.Ordinal)).Sum(node => node.Duration));
            int attackFrames = (int)Math.Ceiling(longestAttack * 60);
            int secondAttack = 15 + attackFrames + 30;
            int captureFrames = captureIdle ? 181 : secondAttack + attackFrames + 30;
            if (captureIdle)
                foreach (var actor in actors)
                    actor.GetComponent<CharacterAnimationComponent3D>().Sprite.SetFrameAndProgress(0, 0);
            for (int frame = 0; frame < captureFrames; frame++)
            {
                if (captureAttacks && (frame == 15 || frame == secondAttack))
                    foreach (var actor in actors)
                        Check(actor.GetComponent<WeaponEquipmentComponent3D>().TryPrimaryAttack(), "preview starts the stance ability");
                await Frames(1);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                Check(image.SavePng(captureFolder + $"/frame-{frame:D3}.png") == Error.Ok, "stance preview frame saved");
                var actorFrames = new JsonArray();
                foreach (var actor in actors)
                {
                    var animation = actor.GetComponent<CharacterAnimationComponent3D>();
                    var movement = actor.GetComponent<CharacterMovementComponent3D>();
                    actorFrames.Add(new JsonObject { ["animation"] = animation.ActiveAnimation.ToString(),
                        ["frame"] = animation.Sprite.Frame, ["progress"] = animation.Sprite.FrameProgress,
                        ["facing"] = movement.Facing,
                        ["position"] = new JsonArray(actor.GlobalPosition.X, actor.GlobalPosition.Y, actor.GlobalPosition.Z),
                        ["velocity"] = new JsonArray(movement.Velocity.X, movement.Velocity.Y, movement.Velocity.Z) });
                }
                trace.Add(new JsonObject { ["capture_frame"] = frame, ["actors"] = actorFrames });
            }
            using var traceFile = FileAccess.Open(captureFolder + "/frames.json", FileAccess.ModeFlags.Write);
            traceFile.StoreString(trace.ToJsonString());
            GD.Print("STANCE_CHECK: recorded " + ProjectSettings.GlobalizePath(captureFolder));
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--movement-capture"))
        {
            string movementFolder = "res://.godot/stance-actions/runtime-movement";
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(movementFolder));
            for (int frame = 0; frame < 150; frame++)
            {
                if (frame == 15)
                    foreach (var actor in actors)
                        actor.GetComponent<CharacterAnimationComponent3D>().RequestAnimation("MovementPreview", "run", 30);
                if (frame == 135)
                    foreach (var actor in actors)
                        actor.GetComponent<CharacterAnimationComponent3D>().ClearAnimationRequest("MovementPreview");
                await Frames(1);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = GetViewport().GetTexture().GetImage();
                Check(image.SavePng(movementFolder + $"/frame-{frame:D3}.png") == Error.Ok, "movement preview frame saved");
            }
            GD.Print("STANCE_CHECK: movement capture " + ProjectSettings.GlobalizePath(movementFolder));
            return;
        }
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        string path = "res://.godot/stance-switch/runtime-preview.png";
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://.godot/stance-switch"));
        Check(GetViewport().GetTexture().GetImage().SavePng(path) == Error.Ok, "runtime screenshot saved");
        GD.Print("STANCE_CHECK: preview " + ProjectSettings.GlobalizePath(path));

        string[] sources = { "high", "mid", "high" };
        string[] targets = { "mid", "low", "low" };
        for (int i = 0; i < actors.Length; i++)
        {
            actors[i].GetComponent<WeaponEquipmentComponent3D>().RequestStance(sources[i]);
            labels[i].Text = sources[i].ToUpperInvariant() + " / " + targets[i].ToUpperInvariant();
        }
        await Frames(30);
        string folder = "res://.godot/stance-switch/effect-preview-relink";
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(folder));
        var switchTrace = new JsonArray();
        for (int frame = 0; frame < 90; frame++)
        {
            if (frame == 12 || frame == 54)
                for (int i = 0; i < actors.Length; i++)
                {
                    var sprite = actors[i].GetComponent<CharacterAnimationComponent3D>().Sprite;
                    Texture2D before = sprite.SpriteFrames.GetFrameTexture(sprite.Animation, sprite.Frame);
                    actors[i].GetComponent<WeaponEquipmentComponent3D>().RequestStance(frame == 12 ? targets[i] : sources[i]);
                    Check(sprite.Frame == 0 && sprite.SpriteFrames.GetFrameTexture(sprite.Animation, 0) == before,
                        "the first visible switch drawing matches the previous idle frame");
                }
            await Frames(1);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var capture = GetViewport().GetTexture().GetImage();
            Check(capture.SavePng(folder + $"/frame-{frame:D3}.png") == Error.Ok, "effect preview frame saved");
            var visible = new JsonArray();
            foreach (var actor in actors)
            {
                var sprite = actor.GetComponent<CharacterAnimationComponent3D>().Sprite;
                visible.Add(new JsonObject
                {
                    ["clip"] = sprite.Animation.ToString(), ["frame"] = sprite.Frame,
                    ["position"] = new JsonArray(actor.GlobalPosition.X, actor.GlobalPosition.Y, actor.GlobalPosition.Z)
                });
            }
            switchTrace.Add(visible);
        }
        using var switchFile = FileAccess.Open(folder + "/switch-frames.json", FileAccess.ModeFlags.Write);
        switchFile.StoreString(switchTrace.ToJsonString());
        GD.Print("STANCE_CHECK: six-way flash capture " + ProjectSettings.GlobalizePath(folder));
    }

    private async Task CaptureForestStances(bool idlesOnly, ComboSpec combo)
    {
        var forest = GD.Load<PackedScene>("res://assets/scenes/levels/forest_town_level.tscn").Instantiate<Node3D>();
        const float practiceDistance = .98f;
        int facing = OS.GetCmdlineUserArgs().Contains("--left-facing") ? -1 : 1;
        var dummy = forest.GetNode<GameObject3D>("TrainingDummy");
        // Keep both starts on the same patch of path. Bushes hide the feet east of the prop.
        if (combo != null && facing < 0 && OS.GetCmdlineUserArgs().Contains("--pose-review"))
            dummy.Position += Vector3.Left * (2 * practiceDistance);
        AddChild(forest);
        var world = ModuleSystem.GetModule<IWorldModule>();
        for (int i = 0; i < 600 && world.Player == null; i++) await Frames(1);
        _player = world.Player;
        Check(_player != null, "forest spawned its player");
        _equipment = _player.GetComponent<WeaponEquipmentComponent3D>();
        _abilities = _player.GetComponent<AbilitySystemComponent3D>();
        _animation = _player.GetComponent<CharacterAnimationComponent3D>();
        var target = dummy.GetComponent<CombatTargetComponent3D>();
        var practice = dummy.GetComponent<TrainingDummyComponent3D>();
        var rig = forest.GetNode<GameObject3D>("CameraRig");
        var controller = rig.GetComponent<SceneCameraComponent3D>();
        var environment = forest.GetNode<Node3D>("EnvironmentRig");
        _previewWorld = environment.GetNode<WorldEnvironment>("WorldEnvironment");
        environment.GetMeta("time_of_day").As<GodotObject>().Call("SetPaused", true);
        environment.GetMeta("time_of_day").As<GodotObject>().Call("SetTimeOfDay", 12f);
        environment.GetMeta("weather").As<GodotObject>().Call("SetAutomatic", false);
        environment.GetMeta("weather").As<GodotObject>().Call("SetWeather", 0, true);
        _player.GetComponent<PlayerCharacterInputComponent3D>().GameplayBlocked = combo == null;
        var movement = _player.GetComponent<CharacterMovementComponent3D>();
        _player.GlobalPosition = dummy.GlobalPosition + new Vector3(-practiceDistance * facing, movement.HalfHeight + .04f, .32f);
        movement.Body.GlobalPosition = _player.GlobalPosition;
        movement.RestoreFacing(facing);
        _equipment.RequestStance(combo?.Stance ?? "high");
        await SettleStance();
        var module = ModuleSystem.GetModule<ICameraModule>();
        module.Activate(rig, rig, _player, controller.Profile);
        module.Focus(_player.GlobalPosition + new Vector3(.40f * facing, .34f, 0), true);
        module.Camera.Fov = 17f;
        await Frames(4);
        var rest = module.Camera.GlobalTransform;
        var runtime = _abilities.GetRuntime(_equipment.CurrentPrimaryAttack.AbilityId);
        if (combo != null)
        {
            await CaptureCombo(combo, runtime, target, module.Camera, rest, facing);
            return;
        }
        int hp = target.Health;
        bool review = idlesOnly && OS.GetCmdlineUserArgs().Contains("--all-switches");
        string folder = review ? "res://.godot/fxreview/switch" : "res://.godot/animation-overhaul-v2/v7-24fps-godot-capture/" + (idlesOnly ? "idles" : "attack");
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(folder));
        using var trace = FileAccess.Open(folder + "/runtime.csv", FileAccess.ModeFlags.Write);
        trace.StoreLine("index,animation,frame,elapsed,scale,hp,hits,shake_m,roll_rad");
        int firstContactFrame = -1;
        bool sawStop = false, sawShake = false;
        for (int i = 0; i < (idlesOnly ? 365 : 340); i++)
        {
            if (review && i >= 30 && (i - 30) % 45 == 0 && i < 300)
                _equipment.RequestStance(new[] { "mid", "high", "low", "mid", "low", "high" }[(i - 30) / 45]);
            if (!review && idlesOnly && i == 106) _equipment.RequestStance("mid");
            if (!review && idlesOnly && i == 235) _equipment.RequestStance("low");
            if (!idlesOnly && i == 102) Check(_equipment.TryPrimaryAttack(), "forest upper attack starts");
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var sprite = _animation.Sprite;
            float offset = module.Camera.GlobalPosition.DistanceTo(rest.Origin);
            float roll = module.Camera.GlobalBasis.GetRotationQuaternion().AngleTo(rest.Basis.GetRotationQuaternion());
            sawShake |= offset > .0001f;
            sawStop |= Engine.TimeScale < 1;
            if (practice.HitsTaken == 1 && firstContactFrame < 0) firstContactFrame = sprite.Frame;
            trace.StoreLine(FormattableString.Invariant($"{i},{sprite.Animation},{sprite.Frame},{runtime.ElapsedTime:F6},{Engine.TimeScale:F4},{target.Health},{practice.HitsTaken},{offset:F6},{roll:F6}"));
            using var image = GetViewport().GetTexture().GetImage();
            Check(image.SavePng(folder + $"/frame-{i:D3}.png") == Error.Ok, "forest GPU readback");
        }
        if (idlesOnly)
        {
            ExpectIdle(review ? "high" : "low");
            Check(practice.HitsTaken == 0 && hp == target.Health, "three-stance demonstration remains idle");
            GD.Print($"FOREST_IDLES_CAPTURE: frames=365 fps=60 HP={hp}->{target.Health} hits={practice.HitsTaken} GPU={RenderingServer.GetVideoAdapterName()}");
            return;
        }
        Check(practice.HitsTaken == 1 && target.Health == hp - 1 && firstContactFrame == 12, "F12 hits forest dummy once");
        Check(sawStop && sawShake && Engine.TimeScale == 1.0 && module.Camera.GlobalTransform == rest, "forest impact and camera settle");
        ExpectIdle("high");
        GD.Print($"FOREST_HIGH_CAPTURE: hp={hp}->{target.Health} first_hit=F{firstContactFrame:D2} GPU={RenderingServer.GetVideoAdapterName()}");
    }

    private async Task CaptureCombo(ComboSpec combo, AbilityRuntime runtime, CombatTargetComponent3D dummy, Camera3D camera, Transform3D rest, int facing)
    {
        string folder = OS.GetCmdlineUserArgs().Contains("--review") ? $"res://.godot/fxreview/{combo.Stance}" : $"res://.godot/animation-overhaul-v2/{combo.Stance}-combo-{combo.Revision}-godot-capture";
        if (OS.GetCmdlineUserArgs().Contains("--pose-review"))
            folder = $"res://.godot/pose-review/{(facing < 0 ? "left" : "right")}/{combo.Stance}";
        else if (facing < 0)
            folder += "-left";
        // A chain bypasses the authored returns for hits one and two. Exercise those
        // separately, sampling a different guard phase in each recording.
        var args = OS.GetCmdlineUserArgs();
        int chain = args.Contains("--stop-after-1") ? 1 : args.Contains("--stop-after-2") ? 2 : 3;
        int pressAt = chain switch { 1 => 10, 2 => 43, _ => 24 };
        int frames = chain switch { 1 => 160, 2 => 220, _ => 300 };
        if (chain < 3) folder += $"-stop-{chain}";
        Check(RenderingServer.GetCurrentRenderingMethod() == "forward_plus" &&
            RenderingServer.GetCurrentRenderingDriverName().ToLowerInvariant().Contains("vulkan"), "forest capture requires Vulkan Forward+");
        Check(_previewWorld.Compositor.CompositorEffects.OfType<RelinkPostProcessEffect>().Any(
            e => e.Pass == RelinkPostProcessEffect.PassKind.FilmAndBloom && e.PixelGridHeight >= 270), "forest film and bloom pass with at least 270 lines");
        Check(dummy.Health == 5, "forest dummy starts at five HP");
        // VillageCharacterLighting binds the glade shader before the first attack.
        var lighting = _animation.Sprite.MaterialOverride;
        if (lighting != null)
            Check(_previewWorld.GetParent() is GameObject3D rig && rig.GetComponent<ForestGladeComponent3D>() != null &&
                lighting is ShaderMaterial paint && paint.Shader?.ResourcePath == "res://assets/shaders/town/village_character.gdshader",
                "only the glade character shader may be bound before combat");
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(folder));
        using var csv = FileAccess.Open(folder + "/runtime.csv", FileAccess.ModeFlags.Write);
        using var clock = new ComboClock(combo, _abilities, runtime, _player, _animation.Sprite, dummy);
        var movement = _player.GetComponent<CharacterMovementComponent3D>();
        csv.StoreLine("index,seconds,input,animation,frame,progress,ability_s,scale,hp,hit,slash_s,facing,impact_flash,shake_m,roll_rad,node,clip_s,sprite_s,drift_ms");
        var hp = new List<int> { dummy.Health };
        var lit = new HashSet<StringName>();
        var stops = new HashSet<int>();
        var shakes = new HashSet<int>();
        bool sawFlash = false;
        int inputs = 0, releaseAt = -1;
        Texture2D openingPose = null;
        for (int i = 0; i < frames; i++)
        {
            string edge = "";
            if (i == pressAt)
            {
                var guard = _animation.Sprite;
                Check(guard.Animation == "idle_" + combo.Stance, "forest starts from the selected guard");
                openingPose = guard.SpriteFrames.GetFrameTexture(guard.Animation, guard.Frame);
            }
            if (i == pressAt || (inputs > 0 && inputs < chain && _animation.Sprite.Animation == combo.Name(inputs) && runtime.IsInputWindowOpen(AttackInput)))
            {
                MouseInput(MouseButton.Left, true);
                inputs++;
                releaseAt = i + 2;
                edge = "press";
            }
            else if (i == releaseAt)
            {
                MouseInput(MouseButton.Left, false);
                edge = "release";
            }
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var sprite = _animation.Sprite;
            var slash = _abilities.Effects.GetSlashEffect(SlashKey);
            var timing = clock.Sample();
            if (i == pressAt)
                Check(sprite.Animation == combo.Name(1) && sprite.Frame == 0 &&
                    sprite.SpriteFrames.GetFrameTexture(sprite.Animation, 0) == openingPose,
                    $"forest {combo.Stance} inherits the last visible guard on frame zero");
            Check(movement.Facing == facing && sprite.FlipH == (facing < 0), $"forest {combo.Stance} facing at {i}");
            bool flash = slash?.Profile.ImpactFlashEnabled == true &&
                slash.TimeSeconds >= slash.Profile.ResolvedImpactFlashStartSeconds &&
                slash.TimeSeconds < slash.Profile.ResolvedImpactFlashStartSeconds + slash.Profile.ImpactFlashDurationSeconds;
            sawFlash |= flash;
            if (slash != null)
            {
                CheckPlayingSlash(slash, facing, lighting);
                lit.Add(slash.Profile.Animation);
            }
            else Check(sprite.MaterialOverride == lighting && sprite.MaterialOverlay == null, "forest lighting stays intact between slashes");
            if (hp[^1] != dummy.Health) hp.Add(dummy.Health);
            int hit = hp.Count - 1;
            float offset = camera.GlobalPosition.DistanceTo(rest.Origin);
            float roll = camera.GlobalBasis.GetRotationQuaternion().AngleTo(rest.Basis.GetRotationQuaternion());
            if (Engine.TimeScale == (double).06f)
            {
                stops.Add(hit);
                if (offset > .0001f && (roll > .0001f || combo.Stance != "high")) shakes.Add(hit);
            }
            csv.StoreLine(FormattableString.Invariant($"{i},{i / 60.0:F6},{edge},{sprite.Animation},{sprite.Frame},{sprite.FrameProgress:F7},{runtime.ElapsedTime:F6},{Engine.TimeScale:F4},{dummy.Health},{hit},{slash?.TimeSeconds:F6},{_player.GetComponent<CharacterMovementComponent3D>().Facing},{(flash ? 1 : 0)},{offset:F6},{roll:F6},{clock.NodeId},{timing?.Timeline:F9},{timing?.Sprite:F9},{(timing?.Sprite - timing?.Timeline) * 1000:F6}"));
            using var image = GetViewport().GetTexture().GetImage();
            Check(image.SavePng(folder + $"/frame-{i:D3}.png") == Error.Ok, "forest combo GPU readback");
        }
        var expectedHits = Enumerable.Range(1, chain);
        bool expectsFlash = chain == 3 || combo.Stance == "low";
        Check(inputs == chain && hp.SequenceEqual(new[] {5,4,3,1}.Take(chain + 1)) && lit.Count == chain &&
            sawFlash == expectsFlash && stops.SetEquals(expectedHits) && shakes.SetEquals(expectedHits),
            $"{chain} forest contacts, flashes and camera feedback (HP {string.Join(",", hp)})");
        Check(runtime.LastReturnLabel == $"Finished_{chain}" && !runtime.IsRunning && Engine.TimeScale == 1 &&
            camera.GlobalTransform == rest && !_abilities.Effects.IsSlashPlaying(SlashKey), "forest finisher settles");
        ExpectIdle(combo.Stance);
        clock.CheckContacts(chain);
        string impacts = string.Join(",", combo.Hits.Take(chain).Select(h => h.ImpactFrame));
        GD.Print($"FOREST_{combo.Tag}_CAPTURE: frames={frames} fps=60 HP={string.Join("->", hp)} impact_frames={impacts} max_drift_ms={clock.MaxErrorMs:F6} GPU={RenderingServer.GetVideoAdapterName()}");
    }

    private async Task CaptureForestPreview(GameObject3D other)
    {
        other.QueueFree(); _player.QueueFree();
        await Frames(2);
        Node3D authored = GD.Load<PackedScene>("res://assets/scenes/levels/forest_town_level.tscn").Instantiate<Node3D>();
        var rig = authored.GetNode<Node3D>("EnvironmentRig");
        var camera = (Camera3D)authored.GetNode<Camera3D>("CameraRig/Camera3D").Duplicate();
        Vector3 spawn = authored.GetNode<Node3D>("EntryDefault/Arrival").Position;
        foreach (string name in new[] { "EnvironmentRig", "Village" })
        {
            Node child = authored.GetNode(name);
            child.Owner = null; authored.RemoveChild(child); AddChild(child);
        }
        AddChild(camera); camera.MakeCurrent();
        authored.Free();
        var actor = CreatePlayer("ForestStancePreview", spawn - new Vector3(0, .5f, 0));
        actor.GetComponent<PlayerCharacterInputComponent3D>().GameplayBlocked = true;
        var weapon = actor.GetComponent<WeaponEquipmentComponent3D>();
        _previewWorld = rig.GetNode<WorldEnvironment>("WorldEnvironment");
        rig.GetMeta("time_of_day").As<GodotObject>().Call("SetPaused", true);
        rig.GetMeta("time_of_day").As<GodotObject>().Call("SetTimeOfDay", 12f);
        rig.GetMeta("weather").As<GodotObject>().Call("SetAutomatic", false);
        rig.GetMeta("weather").As<GodotObject>().Call("SetWeather", 0, true);
        weapon.RequestStance("high");
        await Frames(120);
        string folder = "res://.godot/stance-switch/forest-particles";
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(folder));
        for (int frame = 0; frame < 180; frame++)
        {
            if (frame == 12) weapon.RequestStance("mid");
            if (frame == 48) weapon.RequestStance("low");
            if (frame == 84) weapon.RequestStance("high");
            await Frames(1);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            Check(image.SavePng(folder + $"/frame-{frame:D3}.png") == Error.Ok, "forest preview saved");
        }
        GD.Print("STANCE_CHECK: authored forest particle capture " + ProjectSettings.GlobalizePath(folder));
    }

    private void CheckGuardAttackEntries()
    {
        const string request = "GuardEntryCheck";
        var profile = _equipment.CurrentWeapon.AnimationProfile;
        var sprite = _animation.Sprite;
        var playback = sprite.SpriteFrames;
        void Show(string animation)
        {
            _animation.RequestAnimation(request, animation, 999);
            _animation.AnimationInstance.RefreshPlayback();
            Check(sprite.Animation == animation, "guard entry test selects " + animation);
        }
        int samples = 0;
        foreach (var combo in Combos)
        {
            string idle = "idle_" + combo.Stance;
            string first = combo.Name(1);
            int extra = combo.Stance switch { "low" => 2, "high" => 1, _ => 0 };
            var master = profile.AttackFrames;
            var original = master.GetFrameTexture(first, 0);
            for (int frame = 0; frame < playback.GetFrameCount(idle); frame++)
            {
                Show(idle);
                sprite.SetFrameAndProgress(frame, .5f);
                var visible = playback.GetFrameTexture(idle, frame);
                Show(first);
                Check(sprite.Frame == 0 && playback.GetFrameTexture(first, 0) == visible,
                    $"{idle} frame {frame} is the opening pose");
                for (int i = 0; i <= extra + 1; i++)
                {
                    Check(playback.GetFrameDuration(first, i) == master.GetFrameDuration(first, i), "entry keeps exposure");
                    if (i == 0) continue;
                    var expected = i <= extra && frame is >= 10 and <= 28
                        ? profile.AttackBreathEntries.GetFrameTexture(first, i - 1) : master.GetFrameTexture(first, i);
                    Check(playback.GetFrameTexture(first, i) == expected, $"{idle} frame {frame} follow-through {i}");
                }
                samples++;
            }
            Show("run_" + combo.Stance);
            Show(first);
            Check(playback.GetFrameTexture(first, 0) == original && master.GetFrameTexture(first, 0) == original,
                "locomotion and shared attack art retain the authored start");
        }
        _animation.ClearAnimationRequest(request);
        _animation.AnimationInstance.RefreshPlayback();
        Check(samples == 114, "all idle phases sampled");
        GD.Print($"GUARD_ENTRY_CHECK: PASS ({samples} idle phases)");
    }

    private async Task CheckStanceAttacks()
    {
        var weapon = _equipment.CurrentWeapon;
        Check(weapon.StancePrimaryAttacks.Count == 3, "weapon supplies an ability for every stance");
        Check(weapon.StancePrimaryAttacks.Values.Select(ability => ability.AbilityId).Distinct().Count() == 3,
            "stance abilities have independent stable IDs");
        foreach (string stance in new[] { "high", "mid", "low" })
        {
            _equipment.RequestStance(stance);
            await SettleStance();
            AbilityResource definition = weapon.StancePrimaryAttacks[stance];
            AbilityRuntime runtime = _abilities.GetRuntime(definition.AbilityId);
            Check(runtime != null && ReferenceEquals(_equipment.CurrentPrimaryAttack, definition),
                stance + " selects the already granted skill");
            Check(weapon.AnimationProfile.IsOneShot("attack_" + stance + "_1"), stance + " attack is a one-shot");
            await MouseTap(MouseButton.Left);
            Check(runtime.IsRunning && _animation.ActiveAnimation == ("attack_" + stance + "_1"),
                stance + " click plays its own attack through the ability system");
            Check(_player.GetComponent<CharacterMovementComponent3D>().MovementLocked, "attack holds movement until recovery");
            ExpectFootBaseline();
            double cooldown = runtime.CooldownReadyTime;
            await WaitForAttack(runtime);
            ExpectIdle(stance);
            Check(!_player.GetComponent<CharacterMovementComponent3D>().MovementLocked, "recovery releases movement");
            Check(runtime.CooldownReadyTime == cooldown, "finishing the skill does not reset its cooldown");
            Check(ReferenceEquals(runtime, _abilities.GetRuntime(definition.AbilityId)), "skill runtime survives stance use");
        }
        _equipment.RequestStance("mid");
        await SettleStance();
        GD.Print("STANCE_ATTACK_CHECK: PASS (high, mid, low; selection, animation, recovery, locking, runtime identity)");
    }

    private static int AttackPhysicsBudget(AbilityRuntime runtime)
    {
        double seconds = runtime.Resource.Graph.Nodes.OfType<AbilityTimelineNodeData>().Sum(n => n.Duration);
        return (int)Math.Ceiling(seconds * Engine.PhysicsTicksPerSecond) + 12;
    }

    private async Task WaitForAttack(AbilityRuntime runtime)
    {
        int budget = AttackPhysicsBudget(runtime);
        for (int i = 0; i < budget && runtime.IsRunning; i++) await Frames(1);
        Check(!runtime.IsRunning, "attack completes in its authored timeline");
        await Frames(2);
    }

    private void CheckSingleAttacks()
    {
        var graph = _player.GetComponent<CharacterGraphComponent3D>().CharacterGraph;
        Check(graph.Validate(out var characterValidation), characterValidation.ToDisplayText());
        Check(graph.Nodes.OfType<CharacterRegisterAbilityNodeData>().Count() == 1 &&
            graph.Nodes.OfType<CharacterInputActionNodeData>().Count() == 7,
            "one weapon registration retains stance, movement and jump input");
        Check(!graph.Nodes.Any(node => node.Id.EndsWith("_pad", StringComparison.Ordinal)) &&
            !InputMap.HasAction("player_stance_high_pad") && !InputMap.HasAction("player_stance_modifier"),
            "controller stance branches and dedicated bindings are removed");
        Check(_equipment.CurrentWeapon.StanceEffectGraph.Validate(out var effectValidation), effectValidation.ToDisplayText());
        foreach (var registration in graph.Nodes.OfType<CharacterRegisterAbilityNodeData>())
        {
            var abilities = registration.GetAbilities().ToArray();
            Check(abilities.Length == 3 && abilities.All(ability => _equipment.CurrentWeapon.GetPrimaryAttacks().Contains(ability)),
                "one weapon source expands the three stance skills");
            foreach (var ability in abilities)
            {
                Check(ability.Graph.Validate(out var validation), ability.AbilityId + ": " + validation.ToDisplayText());
                Check(ability.Graph.Nodes.OfType<AbilityInputNodeData>().Any(), "registered skill owns its input");
                Check(ability.Graph.Nodes.Count == 11 && ability.Graph.Nodes.OfType<AbilityTimelineNodeData>().Count() == 5,
                    "each stance owns three hits and two recoveries");
            }
        }
        GD.Print("STANCE_GRAPH_CHECK: PASS (character bindings, three 11-node attack graphs)");
    }

    // Independent expected times in milliseconds, relative to each attack's first cel.
    private sealed record HitSpec(int Frames, int Total, int ImpactFrame, int Contact, int Duration,
        int Window, int MoveStart, int MoveEnd, float Step, float Reach, int Stop, int SlashStart, int SlashEnd, int Fade);

    private sealed record ComboSpec(string Stance, string Revision, WeaponSlashProfile.SlashStyle Style, HitSpec[] Hits)
    {
        public string Name(int stage) => $"attack_{Stance}_{stage}";
        public string Tag => Stance.ToUpperInvariant() + "_COMBO";
        public string Impacts => string.Join(",", Hits.Select(h => h.ImpactFrame));
    }

    private static readonly ComboSpec[] Combos =
    {
        new("high", "v4", WeaponSlashProfile.SlashStyle.Arc, new HitSpec[]
        {
            new(49, 1908, 12, 440, 1130, 560, 312, 440, .20f, .82f, 65, 312, 440, 510),
            new(36, 1397,  9, 313,  556, 343, 223, 313, .10f, .86f, 60, 223, 313, 398),
            new(48, 1903, 11, 421, 1903,   0, 331, 421, .08f, .92f, 90, 331, 421, 541)
        }),
        new("mid", "v7", WeaponSlashProfile.SlashStyle.ObliqueRing, new HitSpec[]
        {
            new(32, 1675,  7, 390,  735, 390, 315, 495, .14f,  .92f, 65, 350, 545, 720),
            new(19, 1114,  7, 405,  710, 405, 280, 460, .12f,  .94f, 65, 355, 530, 695),
            new(35, 1993, 11, 618, 1993,   0, 533, 733, .18f, 1.02f, 95, 573, 775, 955)
        }),
        new("low", "v5", WeaponSlashProfile.SlashStyle.Thrust, new HitSpec[]
        {
            new(27, 1374, 10, 457,  687, 457, 425, 542, .18f,  .98f, 65, 425, 457, 685),
            new(24, 1296,  7, 367,  607, 367, 335, 457, .18f,  .96f, 65, 335, 367, 605),
            new(29, 1786, 11, 613, 1786,   0, 578, 733, .24f, 1.08f, 95, 578, 613, 910)
        })
    };

    private const string SlashKey = "weapon-slash";
    private const string AttackInput = "primary_attack";

    private void CheckSlashExpiry()
    {
        // Sample the exact clip endpoint without a render tick to advance a leftover fade.
        var effects = _abilities.Effects;
        var profile = _slashProfiles["attack_low_3"];
        const float duration = .332f;
        Check(profile.StartTimeSeconds + duration == MathF.BitDecrement(profile.TotalDurationSeconds()),
            "Low 3 clip ends one ULP below its authored fade end");
        effects.PlaySlash(SlashKey, profile, this);
        effects.SyncSlash(SlashKey, this, duration - .001f);
        var slash = effects.GetSlashEffect(SlashKey);
        Check(slash != null, "Low 3 slash survives until its last millisecond");
        effects.SyncSlash(SlashKey, this, duration);
        effects.StopSlash(SlashKey, this, immediate: false);
        Check(effects.GetSlashEffect(SlashKey) == null && !GodotObject.IsInstanceValid(slash),
            "Low 3 slash retires synchronously at clip completion");
        GD.Print("SLASH_EXPIRY_CHECK: PASS (Low 3, one ULP short, no render tick)");
    }

    private void CheckVariableDurationPlayback()
    {
        using var frames = new SpriteFrames();
        const string clip = "default";
        frames.SetAnimationSpeed(clip, 1000);
        frames.SetAnimationLoopMode(clip, SpriteFrames.LoopMode.None);
        Texture2D texture = _animation.Sprite.SpriteFrames.GetFrameTexture("idle_mid", 0);
        foreach (int ms in new[] {32, 105, 180}) frames.AddFrame(clip, texture, ms);
        var sprite = new AnimatedSprite3D { SpriteFrames = frames, Visible = false };
        AddChild(sprite);
        var backend = new AnimatedSprite3DPlaybackBackend(sprite);
        int finished = 0;
        sprite.AnimationFinished += () => finished++;
        void Pose(int frame, double progress) => Check(sprite.Frame == frame && Math.Abs(sprite.FrameProgress - progress) < .000002,
            $"weighted clock expected F{frame}/{progress:F6}, got F{sprite.Frame}/{sprite.FrameProgress:F6}");
        try
        {
            backend.Play(clip, 1, false, true);
            backend.Advance(.040);
            Pose(1, .008 / .105);
            backend.Advance(.110);
            Pose(2, .013 / .180);
            backend.Advance(.200);
            Pose(2, 1);
            Check(!backend.IsPlaying && finished == 1, "one-shot pauses and publishes its native finish signal once");
            backend.Play(clip, -2, true, true);
            Pose(2, 1);
            backend.Advance(.095);
            Pose(1, .095 / .105);
            backend.Play(clip, 0, true, false);
            backend.Advance(1);
            Pose(1, .095 / .105);
            frames.SetAnimationLoopMode(clip, SpriteFrames.LoopMode.Linear);
            backend.Play(clip, 1, false, true);
            backend.Advance(.333);
            Pose(0, .5);
            sprite.SetFrameAndProgress(1, .5f);
            backend.Advance(.0105);
            Pose(1, .6);
            frames.SetAnimationLoopMode(clip, SpriteFrames.LoopMode.Pingpong);
            backend.Play(clip, 1, false, true);
            backend.Seek(.357);
            Pose(1, 1 - .040 / .105);
            backend.Advance(.081);
            Pose(0, .5);

            sprite.SpriteFrames = _animation.Sprite.SpriteFrames;
            foreach (var combo in Combos)
            for (int i = 0; i < combo.Hits.Length; i++)
            {
                string animation = combo.Name(i + 1);
                int impactFrame = combo.Hits[i].ImpactFrame;
                double impactSeconds = combo.Hits[i].Contact / 1000.0;
                backend.Play(animation, 1, false, true);
                backend.Seek(0);
                Pose(0, 0);
                backend.Seek(MathF.BitDecrement((float)impactSeconds));
                Check(sprite.Frame == impactFrame - 1, $"{animation} showed the impact cel before contact");
                backend.Seek(impactSeconds);
                Pose(impactFrame, 0);
            }
            backend.Play("attack_high_3", 1, false, true);
            foreach (double time in new[] { .400, 25.0 / 60 })
            {
                backend.Seek(time);
                Check(sprite.Frame == 10, $"finisher at {time:F6}s should still show F10");
            }
        }
        finally
        {
            backend.Stop();
            sprite.Free();
        }
        GD.Print("SPRITE_CLOCK_CHECK: PASS (variable durations, reverse 2x, pause, external seek, linear and ping-pong loops; " +
            "all nine impact boundaries; high finisher F10 at 0.400000/0.416667 s, F11 at 0.421000 s)");
    }

    // Independent clocks: elapsed physics time since the graph entered this node,
    // and seconds reconstructed from the actual cel, its exposure and native progress.
    private sealed class ComboClock : IDisposable
    {
        private readonly ComboSpec _combo;
        public int Stage => _stage;
        private readonly AbilitySystemComponent3D _system;
        private readonly AbilityRuntime _runtime;
        private readonly GameObject3D _actor;
        private readonly AnimatedSprite3D _sprite;
        private readonly CombatTargetComponent3D _target;
        private readonly List<int> _contactFrames = new();
        private FlowGraphRuntime _flow;
        private int _stage;
        private double _nodeStart, _offset;
        private string _contactError;
        public string NodeId { get; private set; }
        public double MaxErrorMs { get; private set; }

        public ComboClock(ComboSpec combo, AbilitySystemComponent3D system, AbilityRuntime runtime, GameObject3D actor,
            AnimatedSprite3D sprite, CombatTargetComponent3D target)
        {
            _combo = combo;
            _system = system;
            _runtime = runtime;
            _actor = actor;
            _sprite = sprite;
            _target = target;
            system.AbilityActivated += OnActivated;
            target.Contact += OnContact;
        }

        private void OnActivated(AbilityRuntime ability)
        {
            if (ability != _runtime) return;
            if (_flow != null) _flow.NodeEntered -= OnNodeEntered;
            _flow = ability.FlowRuntime;
            _flow.NodeEntered += OnNodeEntered;
            _contactFrames.Clear();
            _contactError = null;
            Enter("hit_1"); // Activation is published after entry and before the first tick.
        }

        private void OnNodeEntered(FlowGraphRuntime flow, GraphNodeData node) => Enter(node.Id);

        private void Enter(string id)
        {
            NodeId = id;
            _nodeStart = _runtime.ElapsedTime;
            _stage = id switch { "hit_1" or "recover_1" => 1, "hit_2" or "recover_2" => 2, "hit_3" => 3, _ => 0 };
            _offset = id is "recover_1" or "recover_2" ? _combo.Hits[_stage - 1].Duration / 1000.0 : 0;
        }

        private double TimelineSeconds => _runtime.ElapsedTime - _nodeStart + _offset;

        private void OnContact(GameObject3D source, CombatHitResult result)
        {
            if (source != _actor || result != CombatHitResult.Hit || !_runtime.IsRunning) return;
            _contactFrames.Add(_sprite.Frame);
            if (_stage != _contactFrames.Count || _sprite.Animation != _combo.Name(_stage) ||
                _sprite.Frame != _combo.Hits[_stage - 1].ImpactFrame || (float)TimelineSeconds < (float)(_combo.Hits[_stage - 1].Contact / 1000.0) ||
                TimelineSeconds >= (_combo.Hits[_stage - 1].Contact / 1000.0) + 1.0 / Engine.PhysicsTicksPerSecond + 1e-7)
                _contactError = $"contact {NodeId}, {_sprite.Animation} F{_sprite.Frame:D2} at {TimelineSeconds:F9}s";
        }

        public (double Timeline, double Sprite)? Sample()
        {
            Check(_contactError == null, _contactError);
            if (!_runtime.IsRunning || _stage == 0) return null;
            double timeline = TimelineSeconds;
            var name = _sprite.Animation;
            Check(name == _combo.Name(_stage), $"{NodeId} displays {name}");
            var frames = _sprite.SpriteFrames;
            double weight = (double)frames.GetFrameDuration(name, _sprite.Frame) * _sprite.FrameProgress;
            for (int f = 0; f < _sprite.Frame; f++) weight += frames.GetFrameDuration(name, f);
            double artwork = weight / frames.GetAnimationSpeed(name);
            double errorMs = Math.Abs(artwork - timeline) * 1000;
            MaxErrorMs = Math.Max(MaxErrorMs, errorMs);
            Check(errorMs < .0005, $"{NodeId} F{_sprite.Frame:D2} native={artwork:F9}s timeline={timeline:F9}s drift={errorMs:F6}ms");
            if (_sprite.Frame >= _combo.Hits[_stage - 1].ImpactFrame)
                Check((float)timeline >= (float)(_combo.Hits[_stage - 1].Contact / 1000.0) && _contactFrames.Count >= _stage,
                    $"{NodeId} reached its impact cel before the marker or the target contact");
            if (_system.Effects.GetSlashEffect(SlashKey) is { } slash)
                Check(Math.Abs(slash.TimeSeconds - timeline) < .0000005, $"{NodeId} slash={slash.TimeSeconds:F9}s timeline={timeline:F9}s");
            return (timeline, artwork);
        }

        public void CheckContacts(int count)
        {
            Check(_contactError == null && _contactFrames.SequenceEqual(_combo.Hits.Take(count).Select(h => h.ImpactFrame)),
                _contactError ?? $"contact cels {string.Join(",", _contactFrames)} for {count} inputs");
        }

        public void Dispose()
        {
            _system.AbilityActivated -= OnActivated;
            _target.Contact -= OnContact;
            if (_flow != null) _flow.NodeEntered -= OnNodeEntered;
        }
    }

    private static void CheckComboGraph(ComboSpec combo, AbilityResource ability)
    {
        var graph = ability.Graph;
        Check(graph.Validate(out var result), result.ToDisplayText());
        Check(ability.Cooldown == combo.Hits[0].Total / 1000f && graph.Nodes.Count == 11 && graph.Connections.Count == 10,
            combo.Stance + " cooldown and graph layout");
        void Edge(string from, int port, string to) => Check(graph.Connections.Any(e =>
            e.FromNode == from && e.FromPort == port && e.ToNode == to && e.ToPort == 0), $"{from}[{port}] -> {to}");
        Edge("entry", 0, "hit_1");
        Edge("hit_3", 0, "finished_3");
        string[] shakes = { "greatsword_heavy_slam", "light_hit", "greatsword_finisher_slam" };
        var timelines = graph.Nodes.OfType<AbilityTimelineNodeData>().ToDictionary(node => node.Id);
        for (int i = 0; i < combo.Hits.Length; i++)
        {
            int n = i + 1;
            string name = combo.Name(n);
            var spec = combo.Hits[i];
            Check(graph.Nodes.OfType<FlowReturnNodeData>().Single(node => node.Id == "finished_" + n).Label == "Finished_" + n,
                name + " return label");
            var hit = timelines["hit_" + n];
            var clips = hit.Tracks.Where(t => t.Enabled).SelectMany(t => t.Clips).Where(c => c.Enabled).ToArray();
            var animation = clips.Single(c => c.Action is AbilityPlayAnimationAction);
            var motion = clips.Single(c => c.Action is AbilityRootMotionAction);
            var slash = clips.Single(c => c.Action is AbilityPlaySlashAction);
            var marker = hit.Markers.Single(m => m.Enabled);
            var melee = marker.Actions.OfType<AbilityMeleeContactAction>().Single();
            var path = marker.Actions.OfType<AbilityCameraShakeAction>().Single().ShakeProfilePath;
            var samples = ((AbilityRootMotionAction)motion.Action).DistanceSamples;
            Check(hit.Duration == spec.Duration / 1000f && animation.StartTime == 0 && animation.Duration == spec.Duration / 1000f &&
                animation.Action is AbilityPlayAnimationAction { RestartIfPlaying: true } draw && draw.AnimationName == name, name + " animation");
            Check(motion.StartTime == spec.MoveStart / 1000f && Mathf.IsEqualApprox(motion.EndTime, spec.MoveEnd / 1000f) && samples.Count == 32 &&
                samples[0] == 0 && samples[^1] == spec.Step && samples.SequenceEqual(samples.Order()), name + " forward step");
            for (int k = 0; k < samples.Count; k++)
            {
                float t = k / 31f;
                Check(Mathf.Abs(samples[k] - spec.Step * t * t * (3 - 2 * t)) < .000001f, name + " smooth step");
            }
            Check(marker.Time == spec.Contact / 1000f && melee.Reach == spec.Reach && melee.Damage == (n == 3 ? 2 : 1) &&
                melee.HitStopDuration == spec.Stop / 1000f && melee.HitStopTimeScale == .06f &&
                path == $"res://assets/resources/camera_shakes/{shakes[i]}.tres", name + " contact feedback");
            var action = (AbilityPlaySlashAction)slash.Action;
            var profile = GD.Load<WeaponSlashProfile>(action.SlashProfilePath);
            Check(slash.StartTime == spec.SlashStart / 1000f && Mathf.IsEqualApprox(slash.EndTime, spec.Fade / 1000f) && profile.IsValid &&
                profile.Animation == name && profile.StartTimeSeconds == spec.SlashStart / 1000f && profile.EndTimeSeconds == spec.SlashEnd / 1000f &&
                profile.FadeEndTimeSeconds == spec.Fade / 1000f && profile.Style == combo.Style &&
                profile.TraceFractions.Length == (combo.Stance == "high" ? (n == 1 ? 5 : 4) : 0) &&
                action.SlashProfilePath == $"res://assets/resources/weapons/greatsword_slash_{combo.Stance}_{n}.tres" &&
                hit.CancelActions.Single() is AbilityPlaySlashAction cancel && cancel.SlashProfilePath == action.SlashProfilePath &&
                cancel.EffectKey == SlashKey && action.EffectKey == SlashKey &&
                profile.ImpactFlashEnabled == (n == 3 || combo.Stance == "low"), name + " slash profile");
            if (combo.Stance == "mid")
                Check(profile.ThicknessPx == (n == 1 ? 30 : n == 2 ? 32 : 40), name + " ring thickness");
            Check(profile.ImpactFlashStartTimeSeconds == (name == "attack_mid_3" ? .618f : -1f),
                name + " flash start override");
            if (n == 3)
            {
                var shake = GD.Load<CameraShakeProfile>(path);
                var flashPoint = combo.Stance switch { "high" => new Vector2(444,347), "mid" => new Vector2(458,260), _ => new Vector2(704,267) };
                Check(!clips.Any(c => c.Action is AbilityInputWindowAction) && profile.ImpactFlashPointPx == flashPoint &&
                    profile.ImpactFlashDurationSeconds == (combo.Stance == "low" ? .155f : .12f) &&
                    shake.Duration == .28f && shake.Amplitude == new Vector2(.28f,.22f) && shake.Frequency == 36 &&
                    shake.RotationAmplitudeDegrees == .65f && shake.DecayPower == 1.35f, "finisher flash and shake");
                continue;
            }
            Edge("hit_" + n, 0, "continue_" + n);
            Edge("continue_" + n, 0, "hit_" + (n + 1));
            Edge("continue_" + n, 1, "recover_" + n);
            Edge("recover_" + n, 0, "finished_" + n);
            var branch = graph.Nodes.OfType<FlowConditionNodeData>().Single(node => node.Id == "continue_" + n);
            Check(branch.Conditions.Single() is AbilityConsumeInputCondition { InputName: AttackInput }, name + " consumes one press");
            var window = clips.Single(c => c.Action is AbilityInputWindowAction);
            var recovery = timelines["recover_" + n];
            var recoverClip = recovery.Tracks.Single().Clips.Single();
            Check(((AbilityInputWindowAction)window.Action).InputName == AttackInput && window.StartTime == spec.Window / 1000f &&
                Mathf.IsEqualApprox(window.EndTime, spec.Duration / 1000f), name + " input window");
            Check(recovery.Duration == (spec.Total - spec.Duration) / 1000f && recoverClip.StartTime == 0 &&
                recoverClip.Duration == recovery.Duration && recoverClip.Action is AbilityPlayAnimationAction { RestartIfPlaying: false } recover &&
                recover.AnimationName == name, name + " uninterrupted recovery");
        }
    }

    private async Task WaitForAttackReady(AbilityRuntime runtime)
    {
        for (int i = 0; i < 240 && _abilities.CanActivateAbility(runtime.AbilityId) != AbilityActivationResult.Activated; i++)
            await Frames(1);
        Check(_abilities.CanActivateAbility(runtime.AbilityId) == AbilityActivationResult.Activated, "attack is ready");
    }

    private void CheckPlayingSlash(WeaponSlashEffect3D slash, int facing, Material expectedMaterial = null)
    {
        var sprite = _animation.Sprite;
        var player = _abilities.Effects;
        var quad = (QuadMesh)slash.Ribbon.Mesh;
        var material = (ShaderMaterial)slash.Ribbon.MaterialOverride;
        Check(slash.GetParent() == player && player.GetParent() == _player && player.IsSlashPlaying(SlashKey) &&
            slash.Ribbon.IsInGroup(RelinkPostProcessEffect.DetailMeshGroup), "ability-owned visible detail mesh");
        Check(sprite.MaterialOverride == expectedMaterial && sprite.MaterialOverlay == null, "slash preserves the character material");
        Check(slash.Facing == facing && material.GetShaderParameter("facing").AsSingle() == facing &&
            sprite.FlipH == (facing < 0), "synchronized slash and sprite facing");
        Check(quad.CenterOffset.IsZeroApprox() && quad.Size.IsEqualApprox((Vector2)slash.Profile.CanvasSizePx * sprite.PixelSize) &&
            slash.GlobalBasis.Scale.IsEqualApprox(sprite.GlobalBasis.Scale), "aligned canvas, scale and foot pivot");
        var profile = slash.Profile;
        Check(profile == _slashProfiles[sprite.Animation], "active slash matches the current cel sequence");
        bool ring = profile.Style == WeaponSlashProfile.SlashStyle.ObliqueRing;
        Check(material.GetShaderParameter("style").AsInt32() == (int)profile.Style &&
            material.GetShaderParameter("impact_flash_start_s").AsSingle() ==
                (profile.Animation == "attack_mid_3" ? .618f : profile.EndTimeSeconds) &&
            material.GetShaderParameter("time_s").AsSingle() == slash.TimeSeconds &&
            material.GetShaderParameter("depth_pass").AsInt32() == (ring ? 1 : 0) &&
            material.GetShaderParameter("z_bias").AsSingle() == .015f, "front pass and timeline clock");
        if (ring)
        {
            var back = slash.BackRibbon;
            Check(back != null && back.IsVisibleInTree() && back.Mesh == quad && back.Layers == sprite.Layers &&
                back.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off && back.IsInGroup(RelinkPostProcessEffect.DetailMeshGroup) &&
                back.MaterialOverride is ShaderMaterial other && other != material &&
                other.GetShaderParameter("depth_pass").AsInt32() == -1 && other.GetShaderParameter("z_bias").AsSingle() == -.015f &&
                other.GetShaderParameter("plane_scale_y").AsSingle() == profile.PlaneScaleY &&
                other.GetShaderParameter("plane_tilt_deg").AsSingle() == profile.PlaneTiltDegrees &&
                other.GetShaderParameter("facing").AsSingle() == facing &&
                other.GetShaderParameter("time_s").AsSingle() == slash.TimeSeconds, "synchronized oblique back half");
        }
        else Check(slash.BackRibbon == null, "only the ring has a second pass");
        if (profile.Style == WeaponSlashProfile.SlashStyle.Thrust)
            Check(profile.CanvasSizePx == new Vector2I(768,384) && profile.PivotPx == new Vector2I(384,347) &&
                material.GetShaderParameter("sonic_ring_count").AsInt32() == (profile.Animation == "attack_low_3" ? 3 : 2) &&
                material.GetShaderParameter("sonic_ring_radius_px").AsSingle() == profile.SonicRingRadiusPx,
                "symmetric thrust and sonic rings");
    }

    private async Task CheckCombos()
    {
        foreach (var combo in Combos) await CheckCombo(combo);
    }

    private async Task CheckCombo(ComboSpec combo)
    {
        _equipment.RequestStance(combo.Stance);
        await SettleStance();
        var move = _player.GetComponent<CharacterMovementComponent3D>();
        var runtime = _abilities.GetRuntime(_equipment.CurrentPrimaryAttack.AbilityId);
        CheckComboGraph(combo, runtime.Resource);
        var dummy = GD.Load<PackedScene>("res://assets/scenes/levels/training_dummy.tscn").Instantiate<GameObject3D>();
        AddChild(dummy);
        var target = dummy.GetComponent<CombatTargetComponent3D>();
        var hp = new List<int>();
        void OnHit(GameObject3D source, CombatHitResult result) { if (source == _player && result == CombatHitResult.Hit) hp.Add(target.Health); }
        target.Contact += OnHit;
        using var clock = new ComboClock(combo, _abilities, runtime, _player, _animation.Sprite, target);
        foreach (int facing in new[] { 1, -1 })
        foreach (var (inputs, spam) in new[] { (1,false), (2,false), (3,false), (1,true) })
        {
            await WaitForAttackReady(runtime);
            move.RestoreFacing(facing);
            dummy.GlobalPosition = move.Body.GlobalPosition + new Vector3(.83f * facing, -move.HalfHeight, 0);
            target.RestoreHealth();
            Check(target.Health == 5, "dummy resets to five HP");
            hp.Clear();
            await Frames(3);
            ulong activation = runtime.ActivationVersion + 1;
            MouseInput(MouseButton.Left, true);
            // A render frame can span both physics ticks before buffered input is dispatched.
            Input.FlushBufferedEvents();
            await Frames(2);
            Check(runtime.IsRunning && runtime.ActivationVersion == activation, "physical press starts stance attack");
            if (inputs != 1 || spam)
            {
                MouseInput(MouseButton.Left, false);
                await Frames(2);
            }
            if (spam)
            {
                for (int i = 0; i < 3; i++)
                {
                    Check(!runtime.IsInputWindowOpen(AttackInput), "spam occurs before the first input window");
                    await MouseTap(MouseButton.Left);
                }
            }
            int presses = 1, lastStage = 0, lastFrame = -1;
            var slashes = new HashSet<StringName>();
            var hitStops = new HashSet<int>();
            int budget = AttackPhysicsBudget(runtime);
            for (int i = 0; runtime.IsRunning && i < budget; i++)
            {
                clock.Sample();
                var sprite = _animation.Sprite;
                int stage = clock.Stage;
                Check(stage > 0 && (stage == lastStage || stage == lastStage + 1), "continuous attack and recovery playback");
                Check(stage != lastStage || sprite.Frame >= lastFrame, "recovery continues the existing animation clock");
                lastStage = stage;
                lastFrame = sprite.Frame;
                var slash = _abilities.Effects.GetSlashEffect(SlashKey);
                if (slash != null)
                {
                    CheckPlayingSlash(slash, facing);
                    slashes.Add(slash.Profile.Animation);
                }
                if (Engine.TimeScale == (double).06f) hitStops.Add(hp.Count);
                if (presses < inputs && stage == presses && runtime.IsInputWindowOpen(AttackInput))
                {
                    presses++;
                    await MouseTap(MouseButton.Left);
                }
                else await Frames(1);
            }
            await Frames(10); // Keep the single initiating press held through return to idle.
            MouseInput(MouseButton.Left, false);
            await Frames(2);
            Check(runtime.ActivationVersion == activation && runtime.LastReturnLabel == $"Finished_{inputs}" &&
                !runtime.IsRunning && !runtime.HasBufferedInput(AttackInput), "exact input count and no held-button restart");
            Check(lastStage == inputs && slashes.Count == inputs && hp.SequenceEqual(new[] {4,3,1}.Take(inputs)) &&
                hitStops.SetEquals(Enumerable.Range(1,inputs)), $"contacts, damage and hit-stop for {inputs} inputs (HP {string.Join(",", hp)})");
            Check(_player.FindChild("AbilityEffect_slash_*", true, false) == null, "completion retires all slash nodes");
            clock.CheckContacts(inputs);
            Check(!move.MovementLocked && !runtime.IsInputWindowOpen(AttackInput), "recovery releases movement and input");
            ExpectIdle(combo.Stance);
        }
        target.Contact -= OnHit;
        dummy.Free();
        move.RestoreFacing(1);
        foreach (bool recycle in new[] { false, true })
        {
            await WaitForAttackReady(runtime);
            await MouseTap(MouseButton.Left);
            for (int i = 0; i < 36 && !_abilities.Effects.IsSlashPlaying(SlashKey); i++) await Frames(1);
            var effect = _abilities.Effects.GetSlashEffect(SlashKey);
            Check(effect != null, "interrupt a live slash");
            move.RestoreFacing(-1);
            await Frames(2);
            CheckPlayingSlash(effect, -1);
            var front = effect.Ribbon;
            var back = effect.BackRibbon;
            if (recycle) _player.OnRecycle();
            else Check(_abilities.CancelAbility(runtime.AbilityId, "LiveSlashCheck"), "interrupt stance attack");
            Check(_player.FindChild("AbilityEffect_slash_*", true, false) == null, "slash detached synchronously");
            Check(!GodotObject.IsInstanceValid(effect) && !GodotObject.IsInstanceValid(front) &&
                !GodotObject.IsInstanceValid(back), "both ribbons freed synchronously on interruption or recycle");
            await Frames(2);
            if (recycle) _player.OnSpawn();
            move.RestoreFacing(1);
        }
        await Frames(4);
        _equipment.RequestStance("mid");
        await SettleStance();
        GD.Print($"{combo.Tag}_CHECK: PASS (1/2/3 inputs, damage 1/2/4, impact {combo.Impacts}, hit-stops {string.Join("/", combo.Hits.Select(h => h.Stop))} ms, hold, spam, mirrored meshes, cancel and recycle) max_drift_ms={clock.MaxErrorMs:F6}");
    }

    // Exercise reusable combo branching without keeping unused production animations or graph assets.
    private async Task CheckComboFramework()
    {
        var graph = new AbilityFlowGraphAsset();
        graph.Nodes.Add(new FlowEntryNodeData { Id = "entry" });
        for (int step = 1; step <= 3; step++)
        {
            var hit = new AbilityTimelineNodeData { Id = "hit_" + step, Duration = .2f };
            if (step < 3)
                hit.Tracks.Add(new FlowTimelineTrack { Clips = new()
                {
                    new FlowTimelineClip { StartTime = .03f, Duration = .17f,
                        Action = new AbilityInputWindowAction { InputName = "primary_attack" } }
                } });
            graph.Nodes.Add(hit);
            graph.Nodes.Add(new FlowReturnNodeData { Id = "finished_" + step, Label = "Finished_" + step });
            if (step < 3)
                graph.Nodes.Add(new FlowConditionNodeData { Id = "continue_" + step,
                    Conditions = new() { new AbilityConsumeInputCondition { InputName = "primary_attack" } } });
        }
        graph.Connections.Add(new FlowConnection { FromNode = "entry", ToNode = "hit_1" });
        for (int step = 1; step <= 3; step++)
        {
            graph.Connections.Add(new FlowConnection { FromNode = "hit_" + step,
                ToNode = (step < 3 ? "continue_" : "finished_") + step });
            if (step == 3) continue;
            graph.Connections.Add(new FlowConnection { FromNode = "continue_" + step, ToNode = "hit_" + (step + 1) });
            graph.Connections.Add(new FlowConnection { FromNode = "continue_" + step, FromPort = 1, ToNode = "finished_" + step });
        }
        Check(graph.Validate(out var validation), "combo probe: " + validation.ToDisplayText());
        var resource = new AbilityResource { AbilityId = "combo_framework_probe", Graph = graph,
            ActivationPolicy = new AbilityActivationPolicy { BlocksMovement = true, BlocksJump = true } };
        Check(_abilities.GrantAbility(resource), "grant in-memory combo probe");
        var runtime = _abilities.GetRuntime(resource.AbilityId);
        foreach (int hits in new[] { 1, 2, 3 })
        {
            Check(_abilities.TryActivateAbility(resource.AbilityId) == AbilityActivationResult.Activated, "start combo probe");
            ulong version = runtime.ActivationVersion;
            int enteredHits = 1;
            runtime.FlowRuntime.NodeEntered += (_, node) => { if (node.Id.StartsWith("hit_", StringComparison.Ordinal)) enteredHits++; };
            Check(!runtime.TryBufferInput("primary_attack"), "input outside a combo window is rejected");
            for (int step = 1; step < hits; step++)
            {
                for (int i = 0; i < 40 && !runtime.IsInputWindowOpen("primary_attack"); i++) await Frames(1);
                Check(runtime.TryBufferInput("primary_attack"), "Timeline opens the continuation window");
                Check(runtime.TryBufferInput("primary_attack"), "same-window repeated click remains one buffered input");
                for (int i = 0; i < 40 && enteredHits == step && runtime.IsRunning; i++) await Frames(1);
                Check(enteredHits == step + 1, "consume condition advances exactly one stage");
            }
            await WaitForAttack(runtime);
            Check(enteredHits == hits && runtime.LastReturnLabel == "Finished_" + hits,
                "combo probe exits after exactly " + hits + " stages");
            Check(runtime.ActivationVersion == version && !runtime.HasBufferedInput("primary_attack") &&
                !runtime.IsInputWindowOpen("primary_attack"), "combo completion clears input without restarting the runtime");
            Check(!_player.GetComponent<CharacterMovementComponent3D>().MovementLocked, "combo completion releases movement");
        }
        Check(_abilities.TryActivateAbility(resource.AbilityId) == AbilityActivationResult.Activated, "restart probe for cancellation");
        for (int i = 0; i < 40 && !runtime.IsInputWindowOpen("primary_attack"); i++) await Frames(1);
        Check(runtime.TryBufferInput("primary_attack"), "buffer exists before cancellation");
        Check(_abilities.CancelAbility(resource.AbilityId, "ComboCancellationCheck"), "cancel combo probe");
        Check(!runtime.HasBufferedInput("primary_attack") && !runtime.IsInputWindowOpen("primary_attack"),
            "cancellation immediately clears combo input");
        await Frames(2);
        Check(!_player.GetComponent<CharacterMovementComponent3D>().MovementLocked, "movement update observes the released lock");
        GD.Print("COMBO_FRAMEWORK_CHECK: PASS (in-memory graph, 1/2/3 stages, one input per window, cancellation)");
    }

    private async Task CheckAttackFacing()
    {
        var movement = _player.GetComponent<CharacterMovementComponent3D>();
        foreach (string stance in new[] { "high", "mid", "low" })
        foreach (int facing in new[] { 1, -1 })
        {
            _equipment.RequestStance(stance);
            await SettleStance();
            movement.RestoreFacing(facing);
            AbilityRuntime runtime = _abilities.GetRuntime(_equipment.CurrentPrimaryAttack.AbilityId);
            for (int i = 0; i < 180 && _abilities.CanActivateAbility(runtime.AbilityId) != AbilityActivationResult.Activated; i++)
                await Frames(1);
            Vector3 start = _player.GlobalPosition;
            var motion = runtime.Resource.Graph.Nodes.OfType<AbilityTimelineNodeData>()
                .Single(node => node.Id == "hit_1").Tracks.SelectMany(track => track.Clips)
                .Select(clip => clip.Action).OfType<AbilityRootMotionAction>().SingleOrDefault();
            Check(_equipment.TryPrimaryAttack(), "facing check starts " + stance);
            KeyInput(facing > 0 ? Key.A : Key.D, true);
            bool interruptHighStep = stance == "high" && facing < 0;
            if (interruptHighStep)
            {
                // Interrupt the first moving physics tick of the authored cut.
                int attackBudget = AttackPhysicsBudget(runtime);
                for (int tick = 0; tick < attackBudget && (_player.GlobalPosition.X - start.X) * facing <= .005f; tick++)
                    await Frames(1);
            }
            else
            {
                await Frames(30);
            }
            KeyInput(facing > 0 ? Key.A : Key.D, false);
            Check(movement.Facing == facing, "attack direction remains locked through the strike");
            Check(_animation.Sprite.MaterialOverride == null && _animation.Sprite.MaterialOverlay == null, "sprite materials stay clear");
            if (interruptHighStep)
            {
                float advance = (_player.GlobalPosition.X - start.X) * facing;
                Check(motion != null && advance > .005f && advance < motion.DistanceSamples[^1] - .005f,
                    "high cancellation interrupts actual movement during the downward cut");
            }
            if (facing < 0)
            {
                _abilities.CancelAbility(runtime.AbilityId, "FacingCancellationCheck");
                Check(!runtime.IsRunning, "attack cancellation stops the Timeline");
                await Frames(3);
                Check(!movement.MovementLocked, "cancellation releases movement");
                Vector3 stopped = _player.GlobalPosition;
                await Frames(6);
                Check(Mathf.Abs(_player.GlobalPosition.X - stopped.X) < .0001f, "cancelled root motion leaves no residual slide");
            }
            else
            {
                await WaitForAttack(runtime);
                float expected = motion == null ? 0f : motion.DistanceSamples[^1];
                Check(Mathf.Abs((_player.GlobalPosition.X - start.X) * facing - expected) < .002f,
                    stance + " collision body receives the full authored step");
                Vector3 stopped = _player.GlobalPosition;
                await Frames(6);
                Check(Mathf.Abs(_player.GlobalPosition.X - stopped.X) < .0001f, "completed recovery keeps its new position");
            }
        }
        movement.RestoreFacing(1);
        _equipment.RequestStance("mid");
        await SettleStance();
        GD.Print("ATTACK_FACING_CHECK: PASS (all stances, both facings, cancellation, independent effects)");
    }

    private async Task CheckAttackMotionCollision()
    {
        var actor = CreatePlayer("MotionCollisionProbe", new Vector3(8, 0, 0));
        var movement = actor.GetComponent<CharacterMovementComponent3D>();
        var equipment = actor.GetComponent<WeaponEquipmentComponent3D>();
        var abilities = actor.GetComponent<AbilitySystemComponent3D>();
        actor.GetComponent<PlayerCharacterInputComponent3D>().GameplayBlocked = true;
        await Frames(10);
        foreach (string stance in new[] { "high", "mid", "low" })
        {
            equipment.RequestStance(stance);
            for (int i = 0; i < 120 && equipment.IsTransitioning; i++) await Frames(1);
            movement.RestoreFacing(1);
            Vector3 start = actor.GlobalPosition;
            var wall = new StaticBody3D { Position = start + new Vector3(movement.HalfWidth + .10f, 0, 0) };
            wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(.1f, 3f, 3f) } });
            AddChild(wall);
            await Frames(3);
            Check(equipment.TryPrimaryAttack(), "start wall-constrained " + stance);
            var runtime = abilities.GetRuntime(equipment.CurrentPrimaryAttack.AbilityId);
            await WaitForAttack(runtime);
            Check(!runtime.IsRunning, "wall does not prevent recovery completing");
            float advance = actor.GlobalPosition.X - start.X;
            var motion = runtime.Resource.Graph.Nodes.OfType<AbilityTimelineNodeData>()
                .Single(node => node.Id == "hit_1").Tracks.SelectMany(track => track.Clips)
                .Select(clip => clip.Action).OfType<AbilityRootMotionAction>().SingleOrDefault();
            if (motion == null)
                Check(Mathf.Abs(advance) < .0001f, "in-place recovery introduces no sliding step");
            else
                Check(advance > .015f && advance < .055f, "authored step stops at collision wall");
            wall.QueueFree();
            Vector3 stopped = actor.GlobalPosition;
            await Frames(8);
            Check(Mathf.Abs(actor.GlobalPosition.X - stopped.X) < .0001f, "blocked motion is discarded, not released after removing wall");
        }
        actor.QueueFree();
        await Frames(2);
        GD.Print("ATTACK_ROOT_MOTION_CHECK: PASS (all stance collisions, no delayed movement)");
    }

    private async Task CheckMovementLeadIns()
    {
        const string request = "MovementStartCheck";
        foreach (string stance in new[] { "high", "mid" })
        {
            _equipment.RequestStance(stance);
            await SettleStance();
            string start = _equipment.CurrentWeapon.StanceMoveStartAnimations[stance];
            Check(_equipment.CurrentWeapon.AnimationProfile.IsOneShot(start), "movement start is a one-shot");
            _animation.RequestAnimation(request, "run", 30);
            await Frames(2);
            Check(_animation.ActiveAnimation == start, stance + " turns before walking");
            await WaitForMovementLoop(stance);
            for (int frame = 0; frame < 100; frame++)
            {
                await Frames(1);
                Check(_animation.ActiveAnimation == "run_" + stance, "walking does not repeat the turn");
            }
            _animation.ClearAnimationRequest(request);
            await Frames(3);
            ExpectIdle(stance);
            _animation.RequestAnimation(request, "run", 30);
            await Frames(2);
            Check(_animation.ActiveAnimation == start, "new movement replays the start");
            _animation.RequestAnimation("MovementInterruptCheck", "attack", 100);
            await Frames(2);
            Check(_animation.ActiveAnimation == "attack", "higher-priority ability interrupts movement start");
            _animation.ClearAnimationRequest("MovementInterruptCheck");
            await Frames(2);
            Check(_animation.ActiveAnimation == start, "movement can resume after interruption");
            _animation.ClearAnimationRequest(request);
            await Frames(3);
            ExpectIdle(stance);
        }
        _equipment.RequestStance("low");
        await SettleStance();
        _animation.RequestAnimation(request, "run", 30);
        await Frames(2);
        Check(_animation.ActiveAnimation == "run_low", "stance without a start plays its loop directly");
        _animation.ClearAnimationRequest(request);
        _equipment.RequestStance("mid");
        await SettleStance();
        ExpectIdle("mid");
    }

    private async Task WaitForMovementLoop(string stance)
    {
        for (int frame = 0; frame < 180 && _animation.ActiveAnimation != "run_" + stance; frame++)
            await Frames(1);
        Check(_animation.ActiveAnimation == "run_" + stance, "movement start finishes into the correct stance loop");
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private async Task SettleStance()
    {
        for (int i = 0; i < 150 && (_equipment.IsTransitioning || !string.IsNullOrEmpty(_equipment.PendingStance)); i++)
            await Frames(1);
        Check(!_equipment.IsTransitioning && string.IsNullOrEmpty(_equipment.PendingStance), "transition finishes within 2.5 seconds");
        await Frames(2);
    }

    private async Task MouseTap(MouseButton button, bool shift = false)
    {
        MouseInput(button, true, shift);
        Input.FlushBufferedEvents();
        await Frames(2);
        MouseInput(button, false, shift);
        Input.FlushBufferedEvents();
        await Frames(2);
    }

    private static void MouseInput(MouseButton button, bool pressed, bool shift = false) =>
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = pressed, ShiftPressed = shift });
    private static void KeyInput(Key key, bool pressed) =>
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = pressed, ShiftPressed = key == Key.Shift && pressed });
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
