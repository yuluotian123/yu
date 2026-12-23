using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Framework;
using GameLogic;
using Godot;

// Exercise the real input map, player graph, attack timeline and sprite clocks.
public partial class ValidateDrawCombo : Node3D
{
    private AnimatedSprite3D _sprite;
    private WeaponEquipmentComponent3D _weapon;
    private AbilityRuntime _attack;
    private int _guardStart, _guardEnd;
    private const int CanvasSize = 640;
    private const string ImageGenDirectory = "res://assets/textures/sprites/amber_fox_style_v2/greatsword_draw/sources/imagegen/";

    public override async void _Ready()
    {
        int result = 1;
        try
        {
            var floor = new StaticBody3D { Position = new Vector3(0, -.1f, 0) };
            floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(40, .2f, 40) } });
            AddChild(floor);
            var actor = GD.Load<PackedScene>("res://assets/scenes/player.tscn").Instantiate<GameObject3D>();
            actor.Position = new Vector3(0, .5f, 0);
            var authored = actor.Components;
            actor.Components = new Godot.Collections.Array<Component3D>(authored.Where(component =>
                component is not CharacterPersistenceComponent3D and not PlayerWorldInteractionComponent3D and not CharacterDataComponent3D));
            actor.GetNodeOrNull("WorldInteractionHUD")?.Free();
            AddChild(actor);
            _sprite = actor.GetNode<AnimatedSprite3D>("VisualRoot/AnimatedSprite3D");
            _weapon = actor.GetComponent<WeaponEquipmentComponent3D>();
            _sprite.AnimationChanged += () => GD.Print($"DRAW_CLIP {_sprite.Animation}");
            await Frames(30);
            _attack = actor.GetComponent<AbilitySystemComponent3D>().GetRuntime("greatsword_attack");
            Check(_attack != null && _weapon.CurrentStance == "rest", "initial equipment");
            Check(!_weapon.RequestStance("special") && !_weapon.RequestStance("mid") &&
                  !_weapon.RequestStance("shoulder"), "no direct stance selection");
            Check(!InputMap.HasAction("player_stance_mid") && !InputMap.HasAction("player_stance_low") &&
                  !InputMap.HasAction("player_stance_high"), "removed manual stance bindings");
            await Click();
            Check(_sprite.Animation == "idle_rest" && !_attack.IsRunning, "stowed attack blocked");
            var manifest = JsonNode.Parse(FileAccess.GetFileAsString(
                "res://assets/resources/sprites/amber_fox_style_v2/greatsword_draw/manifest.json"));
            CheckFrameSources(manifest);
            CheckIdleEntries(manifest);
            var clips = manifest["clips"].AsArray();
            CheckStanceMotion(manifest["cells"].AsArray(), clips);
            int EventFrame(string key, string mark) => clips.Single(c => c["key"].GetValue<string>() == key)
                ["events"].AsArray().Single(e => e["event"].GetValue<string>() == mark)["frame"].GetValue<int>();
            int contact = EventFrame("attack_down", "hit");
            _guardStart = EventFrame("enter_special", "guard");
            _guardEnd = EventFrame("enter_special", "guard_end");
            int plant = EventFrame("enter_special", "plant");
            int pull = EventFrame("enter_special", "pull");
            CheckBranchTiming(clips.Single(c => c["key"].GetValue<string>() == "enter_special"), plant);
            if (OS.GetCmdlineUserArgs().Contains("--motion-check"))
            {
                await CheckTravel(actor);
                result = 0;
                return;
            }
            await Toggle("draw", "idle_ready");
            await CheckShoulderStance(actor);
            await Second();
            Mouse(MouseButton.Right, true);
            await Frames(10);
            Mouse(MouseButton.Right, false);
            await Until("attack_down", contact);
            Mouse(MouseButton.Right, true);
            await Until("recover_down");
            Mouse(MouseButton.Right, false);
            await ExpectAttackIdle("shoulder");
            await RepeatDown();
            await ResumeDown();
            await FinishWithJump();
            await Second();
            await FinishWithJump();
            GD.Print("DRAW_DOWN PASS combo_and_standalone_repeat shoulder_recovery jump_returns_ready");
            await Second();
            Mouse(MouseButton.Right, true);
            await Continue();
            Check(_attack.HasBufferedInput("primary_attack"), "third click buffered before the derived branch");
            await Until("attack_down", contact);
            Mouse(MouseButton.Right, false);
            await Until("enter_special");
            await CheckBranchCombat(actor, manifest, plant, pull, false);
            await CheckSpecialStance(actor);
            await Toggle("draw", "idle_ready");
            await RiseToShoulder();
            actor.GetComponent<CharacterMovementComponent3D>().RestoreFacing(-1);
            await ResumeDown();
            Mouse(MouseButton.Right, true);
            await Until("enter_special");
            Mouse(MouseButton.Right, false);
            await CheckBranchCombat(actor, manifest, plant, pull, true);
            await Toggle("stow_special", "idle_rest");
            int crossing = (EventFrame("enter_special", "dash") + EventFrame("enter_special", "stop")) / 2;
            foreach (string stance in new[] { "ready", "shoulder" })
            {
                await Toggle("draw", "idle_ready");
                if (stance == "shoulder") await RiseToShoulder();
                await CheckBranchCancellation(actor, stance, _guardEnd);
                await CheckBranchCancellation(actor, stance, _guardEnd - 1);
                await CheckBranchCancellation(actor, stance, crossing);
                await Toggle(stance == "shoulder" ? "stow_shoulder" : "stow", "idle_rest");
                await Toggle("draw", "idle_ready");
                if (stance == "shoulder") await RiseToShoulder();
                await CheckQueuedStow(stance, contact);
            }
            foreach (string old in new[] { "high", "mid", "low" })
            {
                _weapon.RestoreDurableState(new System.Text.Json.Nodes.JsonObject { ["stance"] = old });
                Check(_weapon.CurrentStance == "rest", "old saves enter the new default");
            }
            result = 0;
        }
        catch (Exception ex) { GD.PushError($"DRAW_COMBO FAIL {ex}"); }
        finally
        {
            Mouse(MouseButton.Left, false);
            Mouse(MouseButton.Right, false);
            KeyEvent(Key.A, false);
            KeyEvent(Key.D, false);
            KeyEvent(Key.W, false);
            KeyEvent(Key.S, false);
            KeyEvent(Key.R, false);
            KeyEvent(Key.Space, false);
            // Let the actor disconnect its presentation callbacks while the tree is live.
            _sprite = null;
            _weapon = null;
            _attack = null;
            for (int i = 0; i < GetChildCount(); i++) GetChild(i).QueueFree();
            await Frames(2);
            // Finalize temporary Godot collections before native shutdown, as in the stance test.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            await Frames(2);
            if (result == 0) GD.Print("DRAW_COMBO PASS");
            GetTree().Quit(result);
        }
    }

    private async Task HoldShoulder()
    {
        // Watch the loop wrap twice. A frozen final attack drawing must not pass.
        int wraps = 0;
        int last = _sprite.Frame;
        for (int n = 0; n < 6 * Engine.PhysicsTicksPerSecond && wraps < 2; n++)
        {
            await Frames(1);
            Check(_sprite.Animation == "idle_shoulder" && _sprite.IsPlaying() &&
                  _weapon.CurrentStance == "shoulder" && !_weapon.IsBusy && _weapon.CanRequestPrimaryAttack &&
                  !_weapon.IsParryWindowOpen && !_attack.IsInputWindowOpen("primary_attack"),
                  "shoulder stays idle and actionable after the input window closes");
            if (_sprite.Frame < last) wraps++;
            last = _sprite.Frame;
        }
        Check(wraps == 2, "shoulder breathing repeats");
    }

    private async Task ResumeDown()
    {
        Check(_weapon.CurrentStance == "shoulder" && !_attack.IsRunning, "ready to resume from shoulder");
        ulong version = _attack.ActivationVersion;
        await Click();
        await Until("attack_down");
        Check(_attack.IsRunning && _attack.ActivationVersion == version + 1 && _attack.ElapsedTime < .25,
            "a fresh left click starts directly at the second attack");
    }

    private async Task RiseToShoulder()
    {
        await Click();
        await Until("attack_ready");
        await ExpectAttackIdle("shoulder");
    }

    private async Task ExpectAttackIdle(string stance)
    {
        await Until("idle_" + stance);
        Check(_weapon.CurrentStance == stance && !_weapon.IsBusy && _weapon.CanRequestPrimaryAttack &&
              !_attack.IsRunning && !_attack.IsInputWindowOpen("primary_attack") &&
              !_attack.HasBufferedInput("primary_attack") && !_attack.HasBufferedInput("derived_input"),
              $"attack leaves {stance} ready for a fresh click");
    }

    private async Task RecoverDown()
    {
        await Until("recover_down");
        await ExpectAttackIdle("shoulder");
    }

    private async Task RepeatDown()
    {
        await ResumeDown();
        await RecoverDown();
    }

    private async Task ContinueToJump()
    {
        await Continue();
        await Until("attack_jump");
    }

    private async Task FinishWithJump()
    {
        await ContinueToJump();
        await ExpectAttackIdle("ready");
    }

    private void CheckSpecialBlocked(ulong version)
    {
        Check(_weapon.CurrentStance == "special" && !_weapon.CanRequestPrimaryAttack && !_weapon.IsBusy &&
              !_attack.IsRunning && _attack.ActivationVersion == version &&
              !_attack.HasBufferedInput("primary_attack") && !_attack.IsInputWindowOpen("primary_attack") &&
              !_attack.HasBufferedInput("derived_input") && string.IsNullOrEmpty(_weapon.PendingStance),
              "special keeps movement available without an attack or queued input");
    }

    private async Task RejectSpecialClicks()
    {
        ulong version = _attack.ActivationVersion;
        CheckSpecialBlocked(version);
        Check(!_weapon.TryPrimaryAttack(), "special rejects direct primary attack requests");
        for (int i = 0; i < 4; i++)
        {
            await Click();
            CheckSpecialBlocked(version);
            Check(_sprite.Animation == "idle_special" && _sprite.IsPlaying(), "clicks preserve the lifted idle");
        }
    }

    private async Task CheckSpecialStance(GameObject3D actor)
    {
        Check(!_weapon.RequestStance("ready") && !_weapon.RequestStance("shoulder"), "special can only stow");
        await RejectSpecialClicks();
        var saved = _weapon.CaptureDurableState();
        Check(saved["stance"]?.GetValue<string>() == "special", "save lifted stance");
        await Toggle("stow_special", "idle_rest");
        Check(_weapon.CurrentStance == "rest" && !_weapon.IsBusy, "R stows the lifted weapon");

        _weapon.RestoreDurableState(saved);
        await Until("idle_special");
        await RejectSpecialClicks();
        await CheckStanceJump(actor, "special");
        await Toggle("stow_special", "idle_rest");
        Check(_weapon.CurrentStance == "rest" && !_weapon.IsBusy, "R still stows after restoring special");
        GD.Print("DRAW_SPECIAL PASS buffered_left repeated_left save_load jump direct_stow");
    }

    private async Task CheckShoulderStance(GameObject3D actor)
    {
        Check(!_weapon.RequestStance("shoulder"), "shoulder requires a completed rise");
        await RiseToShoulder();
        await HoldShoulder();
        var saved = _weapon.CaptureDurableState();
        Check(saved["stance"]?.GetValue<string>() == "shoulder", "save stable shoulder");

        await RepeatDown();
        await RepeatDown();
        await ResumeDown();
        await FinishWithJump();

        _weapon.RestoreDurableState(saved);
        await Until("idle_shoulder");
        await CheckStanceJump(actor, "shoulder");
        await Toggle("stow_shoulder", "idle_rest");
        await Toggle("draw", "idle_ready");
        await Click();
        await Until("attack_ready", 4);
        KeyEvent(Key.R, true);
        await Frames(3);
        KeyEvent(Key.R, false);
        Check(_weapon.PendingStance == "rest" && !_weapon.CanRequestPrimaryAttack, "queued stow during rise");
        await Until("stow_shoulder");
        await Until("idle_rest");
        Check(_weapon.CurrentStance == "rest" && !_weapon.IsBusy, "queued stow starts at shoulder");
        await Toggle("draw", "idle_ready");
        GD.Print("DRAW_SHOULDER PASS loops=2 delayed_down save_load jump direct_stow queued_stow");
    }

    private async Task CheckStanceJump(GameObject3D actor, string stance)
    {
        var movement = actor.GetComponent<CharacterMovementComponent3D>();
        Check(_weapon.CurrentStance == stance && !_weapon.IsBusy && !movement.JumpLocked &&
              !movement.MovementLocked, $"restored {stance} is mobile");
        ulong version = _attack.ActivationVersion;
        KeyEvent(Key.Space, true);
        var phases = new HashSet<string>();
        for (int i = 0; i < 90; i++)
        {
            if (i == 60) KeyEvent(Key.Space, false);
            await Frames(1);
            string clip = _sprite.Animation.ToString();
            Check(_weapon.CurrentStance == stance && clip.EndsWith("_" + stance, StringComparison.Ordinal),
                $"jump preserves {stance}, observed {clip}");
            if (stance == "special")
            {
                if (clip == "inair_special" && !phases.Contains(clip)) Mouse(MouseButton.Left, true);
                if (clip == "isfalling_special" && !phases.Contains(clip)) Mouse(MouseButton.Left, false);
                CheckSpecialBlocked(version);
            }
            phases.Add(clip);
        }
        foreach (string phase in new[] { "jump_prepare", "jumpup", "inair", "isfalling", "land" })
            Check(phases.Contains(phase + "_" + stance), $"{stance} jump plays {phase}");
        Check(movement.IsOnFloor && _sprite.Animation == "idle_" + stance, $"landing returns to {stance}");
    }

    private async Task BeginDownFrom(string stance)
    {
        Check(_weapon.CurrentStance == stance && !_weapon.IsBusy, $"start down attack from {stance}");
        if (stance == "shoulder") await ResumeDown();
        else await Second();
    }

    private async Task CheckQueuedStow(string stance, int contact)
    {
        await BeginDownFrom(stance);
        Mouse(MouseButton.Right, true);
        await Until("attack_down", 3);
        KeyEvent(Key.R, true);
        await Frames(3);
        KeyEvent(Key.R, false);
        Check(_weapon.PendingStance == "rest" && _sprite.Frame < contact, "queued stow before landing");
        await Until("attack_down", contact);
        await Until("recover_down");
        Mouse(MouseButton.Right, false);
        await Until("stow_shoulder");
        Check(_weapon.CurrentStance == "shoulder" && _weapon.TransitionTarget == "rest",
            $"queued stow after {stance} down attack starts at shoulder");
        await Until("idle_rest");
        Check(_weapon.CurrentStance == "rest" && !_attack.IsRunning, "queued stow overrides held derive");
        GD.Print($"DRAW_QUEUE PASS stow_before_landing from={stance} via=shoulder");
    }

    // Use --motion-check for an unobstructed round trip with only keyboard and mouse input.
    private async Task CheckTravel(GameObject3D actor)
    {
        var movement = actor.GetComponent<CharacterMovementComponent3D>();
        var bodyShape = movement.Body.GetNode<CollisionShape3D>("CollisionShape3D");
        var hurtShape = actor.GetNode<CollisionShape3D>("Hurtbox/Shape");
        var profile = movement.Profile;
        int hz = Engine.PhysicsTicksPerSecond;
        int direction = -1;
        var left = new Dictionary<string, float>();
        var failures = new List<string>();
        const float tolerance = .0001f;
        var origin = actor.GlobalPosition;
        float TravelFor(string nodeId)
        {
            var node = _attack.Resource.Graph.Nodes.OfType<AbilityTimelineNodeData>().Single(n => n.Id == nodeId);
            var samples = node.Tracks.Where(t => t.Enabled).SelectMany(t => t.Clips)
                .Where(c => c.Enabled).Select(c => c.Action).OfType<AbilityRootMotionAction>().Single().DistanceSamples;
            Check(samples[^1] > samples[0], $"forward travel required for {nodeId}");
            return samples[^1] - samples[0];
        }

        async Task Measure(string label, float expected, Func<Task> play, bool fromActivation = false)
        {
            var input = actor.GlobalPosition;
            var start = input;
            bool measuring = !fromActivation;
            bool cleanStart = true;
            float peak = 0, reverse = 0, driftZ = 0, separation = 0;
            void OnActivate(AbilityRuntime ability)
            {
                if (ability != _attack) return;
                start = actor.GlobalPosition;
                measuring = true;
            }
            void Sample()
            {
                if (!measuring) return;
                if (fromActivation && _attack.IsRunning)
                    cleanStart &= movement.MovementLocked && movement.JumpLocked && movement.Facing == direction &&
                        movement.FacingDirection.IsEqualApprox(Vector3.Right * direction) &&
                        Mathf.IsZeroApprox(movement.Velocity.X) && Mathf.IsZeroApprox(movement.Velocity.Z);
                Vector3 position = actor.GlobalPosition;
                float progress = (position.X - start.X) * direction;
                peak = Mathf.Max(peak, progress);
                reverse = Mathf.Max(reverse, peak - progress);
                driftZ = Mathf.Max(driftZ, Mathf.Abs(position.Z - start.Z));
                separation = Mathf.Max(separation, Mathf.Max(position.DistanceTo(bodyShape.GlobalPosition),
                    position.DistanceTo(hurtShape.GlobalPosition)));
            }
            // The attack must claim the next tick before locomotion advances again.
            if (fromActivation) _attack.System.AbilityActivated += OnActivate;
            GetTree().PhysicsFrame += Sample;
            try { await play(); }
            finally
            {
                GetTree().PhysicsFrame -= Sample;
                if (fromActivation) _attack.System.AbilityActivated -= OnActivate;
            }
            Sample();
            var end = actor.GlobalPosition;
            float dx = end.X - start.X;
            if (direction < 0) left.Add(label, dx);
            float asymmetry = direction < 0 ? 0 : Mathf.Abs(left[label] + dx);
            GD.Print($"DRAW_TRAVEL {label} dir={direction} start=({start.X:F7},{start.Z:F7}) end=({end.X:F7},{end.Z:F7}) " +
                     $"dx={dx:F7} expected={direction * expected:F7} reverse={reverse:F7} z={driftZ:F7} " +
                     $"collider={separation:F7} asymmetry={asymmetry:F7} before_activation={start.X - input.X:F7}");
            if (!measuring || !cleanStart || input.DistanceTo(start) > tolerance ||
                Mathf.Abs(dx - direction * expected) > tolerance || reverse > tolerance || driftZ > tolerance ||
                separation > tolerance || asymmetry > tolerance || !movement.IsOnFloor || movement.Facing != direction ||
                !movement.FacingDirection.IsEqualApprox(Vector3.Right * direction) || _sprite.FlipH != (direction < 0))
                failures.Add($"{label}/{direction}");
        }

        async Task RunAndStop(string stance)
        {
            // Integrate the authored acceleration and braking at the physics rate, independent of render FPS.
            float run = 0, brake = 0, speed = 0;
            for (int tick = 0; tick < hz; tick++)
            {
                speed = Mathf.Min(profile.MoveSpeed, speed + profile.Acceleration / hz);
                run += speed / hz;
            }
            int stopTicks = Mathf.CeilToInt(speed * hz / profile.Deceleration) + 3;
            for (int tick = 0; tick < stopTicks; tick++)
            {
                speed = Mathf.Max(0, speed - profile.Deceleration / hz);
                brake += speed / hz;
            }
            Key key = direction < 0 ? Key.A : Key.D;
            // Deliver both edges at physics boundaries, even when a render frame spans several ticks.
            KeyEvent(key, true);
            Input.FlushBufferedEvents();
            await Measure("run_" + stance, run, async () =>
            {
                if (stance != "special")
                {
                    await Frames(hz);
                    return;
                }
                ulong version = _attack.ActivationVersion;
                await Frames(hz / 2);
                Mouse(MouseButton.Left, true);
                await Frames(hz - hz / 2);
                Mouse(MouseButton.Left, false);
                CheckSpecialBlocked(version);
            });
            Check(_weapon.CurrentStance == stance && _sprite.Animation == "run_" + stance &&
                Mathf.IsEqualApprox(movement.Velocity.X, direction * profile.MoveSpeed),
                $"running speed and animation {stance}/{direction}");
            KeyEvent(key, false);
            Input.FlushBufferedEvents();
            await Measure("brake_" + stance, brake, () => Frames(stopTicks));
            Check(Mathf.IsZeroApprox(movement.Velocity.X), "released movement stops");
            await Until("idle_" + stance);
            Check(_weapon.CurrentStance == stance, $"stop preserves {stance}");
        }

        async Task AttackFrom(string label, Key previous, bool stopFirst = false)
        {
            Key key = direction < 0 ? Key.A : Key.D;
            KeyEvent(previous, true);
            Input.FlushBufferedEvents();
            await Frames(hz / 2);
            var approach = previous switch
            {
                Key.A => Vector3.Left, Key.D => Vector3.Right, Key.W => Vector3.Forward, _ => Vector3.Back
            };
            Check(movement.Velocity.IsEqualApprox(approach * profile.MoveSpeed),
                "reach full speed before attacking");
            if (stopFirst)
            {
                KeyEvent(previous, false);
                Input.FlushBufferedEvents();
                await Frames(hz / 4);
                await Until("idle_ready");
                Check(movement.Velocity.IsZeroApprox(), "stand still before turning");
            }
            // Axis values change immediately, but JustPressed belongs to the next physics tick.
            // Submit after movement has run so both inputs are first observed together.
            await ToSignal(GetTree().CreateTimer(0, processInPhysics: true), SceneTreeTimer.SignalName.Timeout);
            await Measure(label, TravelFor("hit_1"), async () =>
            {
                if (!stopFirst && previous != key) KeyEvent(previous, false);
                if (previous != key) KeyEvent(key, true);
                Mouse(MouseButton.Left, true);
                Input.FlushBufferedEvents();
                await Frames(3);
                KeyEvent(key, false);
                Mouse(MouseButton.Left, false);
                Input.FlushBufferedEvents();
                await Until("attack_ready");
                await ExpectAttackIdle("shoulder");
            }, fromActivation: true);
            await Measure(label + "_down", TravelFor("hit_2"), RepeatDown, fromActivation: true);
            // The next approach must again start with a drawn rise, using only the player's inputs.
            await Toggle("stow_shoulder", "idle_rest");
            await Toggle("draw", "idle_ready");
        }

        GD.Print($"DRAW_SPEED physics_hz={hz} speed={profile.MoveSpeed} accel={profile.Acceleration} decel={profile.Deceleration}");
        foreach (int sign in new[] { -1, 1 })
        {
            direction = sign;
            await RunAndStop("rest");
            await Measure("draw", 0, () => Toggle("draw", "idle_ready"));
            await RunAndStop("ready");
            await Measure("attack_ready", TravelFor("hit_1"), Second);
            await Measure("attack_down", TravelFor("hit_2"), ContinueToJump);
            await Measure("attack_jump", TravelFor("hit_3"), () => ExpectAttackIdle("ready"));
            await Measure("rise_for_recovery", TravelFor("hit_1"), Second);
            await Measure("combo_down_recovery", TravelFor("hit_2"), RecoverDown);
            await Measure("repeat_down_recovery", TravelFor("hit_2"), RepeatDown, fromActivation: true);
            await Measure("shoulder_down", TravelFor("hit_2"), async () =>
            {
                await ResumeDown();
                await ContinueToJump();
            }, fromActivation: true);
            await Measure("shoulder_jump", TravelFor("hit_3"), () => ExpectAttackIdle("ready"));
            await Measure("branch_ready", TravelFor("hit_1"), Second);
            Mouse(MouseButton.Right, true);
            await Measure("branch_down", TravelFor("hit_2"), () => Until("enter_special"));
            Mouse(MouseButton.Right, false);
            await Measure("enter_special", TravelFor("enter_special"), () => Until("idle_special"));
            await RunAndStop("special");
            await Measure("blocked_special", 0, RejectSpecialClicks);
            await Measure("stow_special", 0, () => Toggle("stow_special", "idle_rest"));
            await Toggle("draw", "idle_ready");
            await Measure("rise_to_shoulder", TravelFor("hit_1"), RiseToShoulder);
            await Measure("idle_shoulder", 0, HoldShoulder);
            await RunAndStop("shoulder");
            await Measure("stow_shoulder", 0, () => Toggle("stow_shoulder", "idle_rest"));
            await Toggle("draw", "idle_ready");
            Key opposite = direction < 0 ? Key.D : Key.A;
            await AttackFrom("turn_from_idle", opposite, stopFirst: true);
            await AttackFrom("turn_from_run", opposite);
            await AttackFrom("attack_from_run", direction < 0 ? Key.A : Key.D);
            if (movement.MovementSpace == CharacterMovementSpace.Free3D)
            {
                await AttackFrom("turn_from_depth", direction < 0 ? Key.W : Key.S, stopFirst: true);
                await AttackFrom("turn_from_depth_run", direction < 0 ? Key.W : Key.S);
            }
            await Measure("stow", 0, () => Toggle("stow", "idle_rest"));
        }
        Check(failures.Count == 0, "travel mismatch in " + string.Join(", ", failures));
        float closure = origin.DistanceTo(actor.GlobalPosition);
        Check(closure < tolerance, $"round trip drift {closure}");
        GD.Print($"DRAW_TRAVEL PASS pairs={left.Count} round_trip={closure:F7}");
    }

    private void CheckStanceMotion(JsonArray cells, JsonArray clips)
    {
        var weapon = _weapon.CurrentWeapon;
        var index = clips.ToDictionary(c => c["key"].GetValue<string>());
        var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string FrameHash(JsonNode cell) => cells[cell.GetValue<int>()]["rgba_sha256"].GetValue<string>();
        foreach (string stance in new[] { "rest", "ready", "shoulder", "special" })
        {
            Check(weapon.StanceIdleAnimations[stance] == "idle_" + stance &&
                  weapon.StanceMoveAnimations[stance] == "run_" + stance, $"dedicated idle and run for {stance}");
            foreach (string phase in new[] { "idle", "run", "jump_prepare", "jumpup", "inair", "isfalling", "land" })
            {
                string name = phase + "_" + stance;
                var clip = index[name];
                Check(clip["loop"].GetValue<bool>() == (phase is "idle" or "run" or "inair"), $"loop mode for {name}");
                // Compare decoded artwork too, so a renamed copy of the stowed clip cannot pass.
                foreach (var cell in clip["atlas_cells"].AsArray())
                {
                    string hash = FrameHash(cell);
                    if (owners.TryGetValue(hash, out string other))
                        Check(other == stance, $"{name} reuses {other} artwork");
                    else owners.Add(hash, stance);
                }
            }
            string last = FrameHash(index["land_" + stance]["atlas_cells"].AsArray().Last());
            Check(index["idle_" + stance]["atlas_cells"].AsArray().Any(c => FrameHash(c) == last),
                  $"landing ends on a matching idle drawing for {stance}");
        }
        GD.Print($"DRAW_LOCOMOTION PASS stances=4 clips=28 unique_art={owners.Count}");

        var impact = index["attack_down"]["atlas_cells"].AsArray().Last();
        void CheckReturn(string clip, int frames, int duration, string idle, string pose)
        {
            var recovery = index[clip];
            var drawings = recovery["atlas_cells"].AsArray();
            var poses = recovery["poses"].AsArray();
            Check(drawings.Count == frames && recovery["duration_ms"].GetValue<int>() == duration &&
                  recovery["exposures_ms"].AsArray().Sum(ms => ms.GetValue<int>()) == duration,
                  $"duration and drawing count of {clip}");
            Check(poses[0].GetValue<string>() == "D22" && FrameHash(drawings[0]) == FrameHash(impact),
                  $"{clip} starts on the final normal impact");
            Check(poses.Last().GetValue<string>() == pose &&
                  FrameHash(drawings.Last()) == FrameHash(index[idle]["atlas_cells"][0]),
                  $"{clip} ends on the first drawing of {idle}");
        }
        CheckReturn("recover_down", 17, 700, "idle_shoulder", "m0");
        CheckReturn("attack_jump", 50, 2100, "idle_ready", "d0");
        var flight = index["attack_jump"];
        var flightTimes = flight["exposures_ms"].AsArray().Select(x => x.GetValue<int>()).ToArray();
        var finisherHits = flight["events"].AsArray().Where(e => e["event"].GetValue<string>() == "hit").ToArray();
        Check(finisherHits.Length == 1, "one contact in the aerial finisher");
        int contactIndex = finisherHits[0]["frame"].GetValue<int>();
        var contactCell = cells[flight["atlas_cells"][contactIndex].GetValue<int>()];
        var contactBounds = ReadRect(contactCell["ink_bounds"]);
        Check(contactBounds.End.Y - 1 == 475, "sword reaches the floor on the hit frame");
        foreach (var (mark, at) in new[] { ("toe", 820), ("takeoff", 857), ("apex", 997), ("hit", 1170), ("land", 1245) })
        {
            var cue = flight["events"].AsArray().Single(e => e["event"].GetValue<string>() == mark);
            int frame = cue["frame"].GetValue<int>();
            Check(cue["time_ms"].GetValue<int>() == at && flightTimes.Take(frame).Sum() == at,
                  $"attack_jump {mark} at {at} ms");
        }
        GD.Print("DRAW_RECOVERY PASS recover_down=D22..m0 attack_jump=D22..d0");
    }

    private void CheckFrameSources(JsonNode manifest)
    {
        var profile = _weapon.CurrentWeapon.AnimationProfile;
        var cells = manifest["cells"].AsArray();
        var pages = manifest["atlases"].AsArray();
        var clips = manifest["clips"].AsArray();
        var seen = new HashSet<int>();
        var originals = new Dictionary<string, (string Sha, Vector2I Size)>();
        Check(profile.Frames != _sprite.SpriteFrames, "entry poses cannot mutate the shared sprite frames");
        Check(_sprite.SpriteFrames.GetAnimationNames().Length == clips.Count, "no extra fallback animations");
        foreach (var clip in clips.Concat(manifest["entry_variants"].AsArray()))
        {
            bool entry = clip["for_clip"] != null;
            string name = (clip["for_clip"] ?? clip["key"]).GetValue<string>();
            var source = entry ? profile.AttackBreathEntries : _sprite.SpriteFrames;
            var indices = clip["atlas_cells"].AsArray();
            Check(source.HasAnimation(name) && source.GetFrameCount(name) == indices.Count, $"clip length {name}");
            for (int i = 0; i < indices.Count; i++)
            {
                int index = indices[i].GetValue<int>();
                var cell = cells[index];
                var page = pages.First(p => index >= p["first_cell"].GetValue<int>() &&
                    index < p["first_cell"].GetValue<int>() + p["count"].GetValue<int>());
                var texture = source.GetFrameTexture(name, i) as AtlasTexture;
                var region = ReadRect(cell["region"]);
                var bounds = ReadRect(cell["bounds"]);
                Check(texture?.Atlas?.ResourcePath == "res://" + page["file"].GetValue<string>() &&
                    texture.Region == region && texture.Margin.Position == bounds.Position &&
                    texture.GetSize() == new Vector2(CanvasSize, CanvasSize) && texture.Margin.Position.X * 2 == texture.Margin.Size.X,
                    $"unexpected image or asymmetric pivot {name}/{i}");
                float ms = source.GetFrameDuration(name, i) * 1000f / (float)source.GetAnimationSpeed(name);
                Check(Mathf.IsEqualApprox(ms, clip["exposures_ms"][i].GetValue<int>()), $"timing {name}/{i}");
                if (seen.Add(index)) CheckGenerationRecord(cell, originals, $"{name}/{i}");
            }
        }
        Check(seen.Count == cells.Count, "unreferenced motion artwork");
        CheckAtlasPixels(pages, cells);
        GD.Print($"DRAW_SOURCE PASS clips={clips.Count} cels={seen.Count}");
    }

    private static Rect2I ReadRect(JsonNode coords)
    {
        Check(coords is JsonArray { Count: 4 }, $"invalid rectangle {coords}");
        return new Rect2I(coords[0].GetValue<int>(), coords[1].GetValue<int>(), coords[2].GetValue<int>(), coords[3].GetValue<int>());
    }

    private static bool Fits(Rect2I rect, Vector2I size) => rect.HasArea() &&
        rect.Position.X >= 0 && rect.Position.Y >= 0 &&
        rect.Position.X <= size.X - rect.Size.X && rect.Position.Y <= size.Y - rect.Size.Y;

    private static string Sha256(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

    private static void CheckGenerationRecord(JsonNode cell, Dictionary<string, (string Sha, Vector2I Size)> originals, string label)
    {
        int frame = cell["source_frame"]?.GetValue<int>() ?? -1;
        string raw = cell["raw_sha256"]?.GetValue<string>();
        Check(frame >= 0 && raw is { Length: 64 } && raw.All(char.IsAsciiHexDigit), $"missing generation record {label}");
        string source = cell["source"]?.GetValue<string>();
        if (source == "ComfyUI")
        {
            Check(Guid.TryParse(cell["prompt_id"]?.GetValue<string>(), out var id) && id != Guid.Empty,
                $"invalid ComfyUI job {label}");
            return;
        }

        Check(source == "ImageGen", $"unsupported frame source '{source}' at {label}");
        string file = cell["source_file"]?.GetValue<string>();
        Check(file != null && file.StartsWith(ImageGenDirectory, StringComparison.Ordinal) &&
            file.AsSpan(ImageGenDirectory.Length).IndexOfAny('/', '\\', ':') < 0 &&
            file.EndsWith(".png", StringComparison.OrdinalIgnoreCase), $"invalid ImageGen original path {label}");
        if (!originals.TryGetValue(file, out var original))
        {
            byte[] bytes = FileAccess.GetFileAsBytes(file);
            using var image = new Image();
            Check(image.LoadPngFromBuffer(bytes) == Error.Ok, $"unreadable ImageGen original {file}");
            original = (Sha256(bytes), image.GetSize());
            originals.Add(file, original);
        }
        var crop = ReadRect(cell["source_rect"]);
        Check(original.Sha.Equals(raw, StringComparison.OrdinalIgnoreCase) && Fits(crop, original.Size) &&
            (crop.Size != original.Size || frame == 0), $"invalid ImageGen original or crop {label}");
    }

    // Reconstruct each complete canvas from the lossless page, before Godot's texture compression.
    private static void CheckAtlasPixels(JsonArray pages, JsonArray cells)
    {
        var canvas = new byte[CanvasSize * CanvasSize * 4];
        int next = 0;
        foreach (var page in pages)
        {
            string file = "res://" + page["file"].GetValue<string>();
            int count = page["count"].GetValue<int>();
            Check(page["first_cell"].GetValue<int>() == next && count > 0 && count <= cells.Count - next,
                $"invalid atlas range {file}");
            using var image = new Image();
            Check(image.LoadPngFromBuffer(FileAccess.GetFileAsBytes(file)) == Error.Ok, $"unreadable atlas {file}");
            image.Convert(Image.Format.Rgba8);
            var size = image.GetSize();
            byte[] pixels = image.GetData();
            for (int n = 0; n < count; n++, next++)
            {
                var cell = cells[next];
                var region = ReadRect(cell["region"]);
                var bounds = ReadRect(cell["bounds"]);
                Check(cell["index"].GetValue<int>() == next && region.Size == bounds.Size &&
                    Fits(region, size) && Fits(bounds, new Vector2I(CanvasSize, CanvasSize)),
                    $"invalid atlas cell {next}");
                Array.Clear(canvas);
                for (int row = 0; row < region.Size.Y; row++)
                {
                    int from = (region.Position.Y + row) * size.X + region.Position.X;
                    int to = (bounds.Position.Y + row) * CanvasSize + bounds.Position.X;
                    Buffer.BlockCopy(pixels, 4 * from, canvas, 4 * to, 4 * region.Size.X);
                }
                Check(Sha256(canvas).Equals(cell["rgba_sha256"]?.GetValue<string>(), StringComparison.OrdinalIgnoreCase),
                    $"atlas pixel hash mismatch at cell {next}");
            }
        }
        Check(next == cells.Count, "incomplete atlas coverage");
    }

    private void CheckIdleEntries(JsonNode manifest)
    {
        var profile = _weapon.CurrentWeapon.AnimationProfile;
        var testSprite = new AnimatedSprite3D { SpriteFrames = profile.CreatePlaybackFrames() };
        int tested = 0;
        try
        {
            var playback = testSprite.SpriteFrames;
            var variants = manifest["entry_variants"].AsArray().ToDictionary(node => node["for_clip"].GetValue<string>());
            foreach (string clip in variants.Keys.Union(new[] { "attack_down", "stow_shoulder" }))
            {
                // The previous lifted attack remains in the source atlas for reference only.
                if (clip == "attack_special") continue;
                StringName idle = profile.AttackEntryIdles[clip];
                if (clip is "attack_down" or "stow_shoulder")
                    Check(idle == "idle_shoulder", $"{clip} starts from shoulder");
                variants.TryGetValue(clip, out var entry);
                var phases = entry?["idle_phase_frames"].AsArray();
                int count = profile.AttackBreathEntries.HasAnimation(clip) ? profile.AttackBreathEntries.GetFrameCount(clip) : 0;
                Check(count == (entry?["frames"].GetValue<int>() ?? 0), $"entry count for {clip}");
                testSprite.Animation = idle;
                for (int phase = 0; phase < playback.GetFrameCount(idle); phase++)
                {
                    testSprite.SetFrameAndProgress(phase, 0);
                    profile.PrepareAttackEntry(testSprite, clip);
                    bool high = phases != null && phase >= phases[0].GetValue<int>() && phase <= phases[1].GetValue<int>();
                    Check(playback.GetFrameTexture(clip, 0) == playback.GetFrameTexture(idle, phase) &&
                        playback.GetFrameDuration(clip, 0) == profile.Frames.GetFrameDuration(clip, 0),
                        $"first drawing of {clip} follows {idle}/{phase}");
                    for (int i = 1; i <= count; i++)
                    {
                        var expected = high ? profile.AttackBreathEntries.GetFrameTexture(clip, i - 1) :
                            profile.Frames.GetFrameTexture(clip, i);
                        Check(playback.GetFrameTexture(clip, i) == expected &&
                            playback.GetFrameDuration(clip, i) == profile.Frames.GetFrameDuration(clip, i),
                            $"entry drawing or duration for {clip}/{phase}/{i}");
                    }
                    tested++;
                }
                testSprite.SetFrameAndProgress(phases?[0].GetValue<int>() ?? playback.GetFrameCount(idle) / 2, 0);
                profile.PrepareAttackEntry(testSprite, clip);
                testSprite.Animation = "run_rest";
                profile.PrepareAttackEntry(testSprite, clip);
                for (int i = 0; i <= count; i++)
                    Check(playback.GetFrameTexture(clip, i) == profile.Frames.GetFrameTexture(clip, i),
                        $"locomotion resets {clip}/{i}");
            }
        }
        finally { testSprite.Free(); }
        Check(tested > 0, "idle entry coverage");
        GD.Print($"DRAW_ENTRIES PASS samples={tested}");
    }

    private void CheckBranchTiming(JsonNode branch, int plant)
    {
        var exposures = branch["exposures_ms"].AsArray();
        int TimeAt(int frame) => exposures.Take(frame).Sum(ms => ms.GetValue<int>());
        int duration = TimeAt(exposures.Count);
        Check(exposures.Count == 55 && duration == 1558 && branch["duration_ms"].GetValue<int>() == duration,
            "derived attack drawing count and duration");
        var events = branch["events"].AsArray().ToDictionary(e => e["event"].GetValue<string>());
        void Expect(string name, int frame, int ms)
        {
            var mark = events[name];
            Check(mark["frame"].GetValue<int>() == frame && mark["time_ms"].GetValue<int>() == ms && TimeAt(frame) == ms,
                $"derived {name} at frame {frame} / {ms} ms");
        }
        Expect("guard", 8, 208);
        Expect("drive", 8, 208);
        Check(!events.ContainsKey("recoil") && !events.ContainsKey("lift"), "guard and drive share a single motion");
        Expect("guard_end", 12, 362);
        Expect("touch", 16, 488);
        Expect("plant", 17, 509);
        Expect("hit", 17, 509);
        Expect("release", 21, 653);
        Expect("dash", 27, 799);
        Expect("stop", 34, 966);
        Expect("catch", 37, 1047);
        Expect("pull", 42, 1195);
        Expect("clear", 45, 1274);
        Expect("low", 54, 1519);
        var timeline = _attack.Resource.Graph.Nodes.OfType<AbilityTimelineNodeData>().Single(n => n.Id == "enter_special");
        var clips = timeline.Tracks.Where(t => t.Enabled).SelectMany(t => t.Clips).Where(c => c.Enabled).ToArray();
        var animation = clips.Single(c => c.Action is AbilityPlayAnimationAction { AnimationName: "enter_special" });
        Check(Mathf.IsEqualApprox(timeline.Duration, duration / 1000f) && Mathf.IsZeroApprox(animation.StartTime) &&
              Mathf.IsEqualApprox(animation.EndTime, timeline.Duration), "derived animation matches the timeline");
        var dash = clips.Single(c => c.Action is AbilityRootMotionAction);
        Check(Mathf.IsEqualApprox(dash.StartTime, TimeAt(27) / 1000f) &&
              Mathf.IsEqualApprox(dash.EndTime, TimeAt(34) / 1000f), "crossing aligns with drawings");
        var guard = clips.Single(c => c.Action is AbilityGuardWindowAction);
        Check(Mathf.IsEqualApprox(guard.StartTime, TimeAt(_guardStart) / 1000f) &&
              Mathf.IsEqualApprox(guard.EndTime, TimeAt(_guardEnd) / 1000f), "guard aligns with drawings");
        var marker = timeline.Markers.Single(m => m.Enabled && m.Actions.OfType<AbilityMeleeContactAction>().Any());
        var hit = marker.Actions.OfType<AbilityMeleeContactAction>().Single();
        Check(Mathf.IsEqualApprox(marker.Time, TimeAt(plant) / 1000f) && Mathf.IsEqualApprox(hit.Reach, .48f) &&
              hit.Damage == 1, "plant contact time, reach and damage");
        GD.Print($"DRAW_TIMING PASS guard_ms={TimeAt(_guardStart)}..{TimeAt(_guardEnd)} plant_ms={TimeAt(plant)} " +
                 $"reach={hit.Reach} dash_ms={TimeAt(27)}..{TimeAt(34)} duration_ms={duration}");
    }

    private CombatTargetComponent3D AddTarget(GameObject3D actor, float distance, int hurtboxes = 1)
    {
        var movement = actor.GetComponent<CharacterMovementComponent3D>();
        var target = new GameObject3D {
            Position = ToLocal(movement.Body.GlobalPosition + Vector3.Right * movement.Facing * distance)
        };
        // Areas exercise the real overlap query without pushing the actor during the crossing.
        for (int i = 0; i < hurtboxes; i++)
        {
            var area = new Area3D { CollisionLayer = CombatTargetComponent3D.HurtboxLayer, CollisionMask = 0 };
            area.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(.02f, .2f, .02f) } });
            target.AddChild(area);
        }
        AddChild(target);
        return target.AddComponent<CombatTargetComponent3D>();
    }

    private static void CheckIncoming(CombatTargetComponent3D player, CombatTargetComponent3D attacker,
                                      CombatHitResult expected, string phase)
    {
        int health = player.Health;
        var result = player.ReceiveHit(attacker.Owner, 1);
        Check(result == expected && player.Health == health - (expected == CombatHitResult.Hit ? 1 : 0),
            $"{phase} expected {expected}, observed {result} with health {health} -> {player.Health}");
    }

    private async Task CheckBranchCombat(GameObject3D actor, JsonNode manifest, int plant, int pull, bool mirrored)
    {
        var player = actor.GetComponent<CombatTargetComponent3D>();
        var front = AddTarget(actor, .46f, hurtboxes: 2);
        var near = AddTarget(actor, .2f);
        var rear = AddTarget(actor, -.30f);
        var far = AddTarget(actor, .51f);
        int contacts = 0;
        front.Contact += (source, result) => { if (source == actor && result == CombatHitResult.Hit) contacts++; };

        await Until("enter_special", _guardStart - 1);
        Check(!_weapon.IsParryWindowOpen, "guard closed before the drive");
        CheckIncoming(player, front, CombatHitResult.Hit, "early");
        await Until("enter_special", _guardStart);
        Check(_weapon.IsParryWindowOpen, "guard opens at the start of the drive");
        CheckIncoming(player, rear, CombatHitResult.Hit, "rear");
        Check(_weapon.IsParryWindowOpen, "rear hit leaves frontal guard available");
        // Check both edges of the window, with a fresh guard on each activation.
        if (mirrored) await Until("enter_special", _guardEnd - 1);
        CheckIncoming(player, front, CombatHitResult.Parried, "front");
        Check(!_weapon.IsParryWindowOpen, "guard spent");
        CheckIncoming(player, front, CombatHitResult.Hit, "second frontal contact");
        if (!mirrored)
        {
            await Until("enter_special", _guardEnd - 1);
            Check(!_weapon.IsParryWindowOpen, "guard stays spent on subsequent ticks");
        }
        player.RestoreHealth();

        await Until("enter_special", plant - 1);
        Check(contacts == 0 && front.Health == front.MaxHealth && near.Health == near.MaxHealth, "no damage before planting");
        await Until("enter_special", plant);
        Check(contacts == 1 && front.Health == front.MaxHealth - 1, "one hit across two overlapping hurtboxes");
        Check(near.Health == near.MaxHealth - 1, "plant also hits a separate target");
        await CheckGroundContact(actor, manifest, plant, pull, mirrored);
        Check(contacts == 1 && front.Health == front.MaxHealth - 1 && near.Health == near.MaxHealth - 1,
            "no repeat damage during crossing or pull");
        Check(rear.Health == rear.MaxHealth && far.Health == far.MaxHealth, "plant excludes rear and distant targets");
        Check(Mathf.IsEqualApprox(Engine.TimeScale, 1), "plant hit stop released");
        GD.Print($"DRAW_PLANT PASS mirror={mirrored} contacts={contacts} damage={front.MaxHealth - front.Health}");
        front.Owner.QueueFree();
        near.Owner.QueueFree();
        rear.Owner.QueueFree();
        far.Owner.QueueFree();
    }

    private async Task CheckBranchCancellation(GameObject3D actor, string stance, int cancelFrame)
    {
        await BeginDownFrom(stance);
        Mouse(MouseButton.Right, true);
        await Until("enter_special");
        Mouse(MouseButton.Right, false);
        var player = actor.GetComponent<CombatTargetComponent3D>();
        var movement = actor.GetComponent<CharacterMovementComponent3D>();
        var front = AddTarget(actor, .30f);
        await Until("enter_special", _guardEnd - 1);
        Check(_weapon.IsParryWindowOpen, "unspent guard remains open until final guard drawing");
        if (cancelFrame >= _guardEnd)
        {
            await Until("enter_special", _guardEnd);
            Check(!_weapon.IsParryWindowOpen, "unused guard expired");
            CheckIncoming(player, front, CombatHitResult.Hit, "after guard expiry");
        }
        bool duringDash = cancelFrame > _guardEnd;
        if (duringDash)
        {
            KeyEvent(Key.R, true);
            await Frames(3);
            KeyEvent(Key.R, false);
            await Until("enter_special", cancelFrame);
            Check(_weapon.PendingStance == "rest" && front.Health == front.MaxHealth - 1, "stow queued during crossing");
        }
        var stoppedAt = actor.GlobalPosition;
        Check(_attack.System.CancelAbility(_attack.AbilityId), "cancel derived attack");
        Check(!_attack.IsRunning && !_weapon.IsParryWindowOpen && string.IsNullOrEmpty(_weapon.PendingStance),
            "cancel releases guard and queued stance");
        CheckIncoming(player, front, CombatHitResult.Hit, "after cancellation");
        player.RestoreHealth();
        await ExpectAttackIdle(stance);
        // Half a second includes either the cancelled plant marker or the remainder of the dash.
        await Frames(Engine.PhysicsTicksPerSecond / 2);
        Check(front.Health == front.MaxHealth - (duringDash ? 1 : 0), "no plant damage after cancellation");
        Check(!movement.MovementLocked && !movement.JumpLocked && !_weapon.IsBusy && Mathf.IsZeroApprox(_sprite.Offset.X)
            && stoppedAt.DistanceTo(actor.GlobalPosition) < .0001f, "cancel releases controls, ground contact and root motion");
        front.Owner.QueueFree();
        GD.Print($"DRAW_GUARD PASS cancel_frame={cancelFrame} during_dash={duringDash} from={stance}");
    }

    private async Task CheckGroundContact(GameObject3D actor, JsonNode manifest, int plant, int pull, bool mirrored)
    {
        await Until("enter_special", plant);
        Check(_sprite.FlipH == mirrored, "crossing faces the requested direction");
        float? postX = null;
        float maxDrift = 0;
        int observations = 0;
        var branch = manifest["clips"].AsArray().Single(c => c["key"].GetValue<string>() == "enter_special");
        while (_sprite.Animation == "enter_special" && _sprite.Frame < pull && observations < 180)
        {
            // ProcessFrame fires before the actor's presentation update.
            // A zero timer samples the completed frame after the nodes update.
            var endOfFrame = GetTree().CreateTimer(0);
            await ToSignal(endOfFrame, SceneTreeTimer.SignalName.Timeout);
            if (_sprite.Animation != "enter_special" || _sprite.Frame >= pull) break;
            var cell = manifest["cells"][branch["atlas_cells"][_sprite.Frame].GetValue<int>()];
            float guard = cell["guard"][0].GetValue<int>() - manifest["foot_anchor"][0].GetValue<int>();
            float actorX = actor.IsPhysicsInterpolatedAndEnabled()
                ? actor.GetGlobalTransformInterpolated().Origin.X : actor.GlobalPosition.X;
            float x = actorX + (_sprite.Offset.X + (_sprite.FlipH ? -guard : guard)) *
                _sprite.PixelSize * _sprite.GlobalBasis.X.Length();
            postX ??= x;
            maxDrift = Mathf.Max(maxDrift, Mathf.Abs(postX.Value - x));
            Check(maxDrift < .004f, $"planted sword drift at {_sprite.Frame} ({postX} -> {x})");
            observations++;
        }
        GD.Print($"DRAW_CONTACT mirror={mirrored} samples={observations} max_drift={maxDrift}");
        Check(observations > 5, "measured planted contact");
        ulong version = _attack.ActivationVersion;
        if (!mirrored)
        {
            // Hold another click across the return to idle, independent of the earlier buffered third click.
            await Until("enter_special", branch["frames"].GetValue<int>() - 3);
            Mouse(MouseButton.Left, true);
        }
        await Until("idle_special");
        if (!mirrored)
        {
            await Frames(3);
            Mouse(MouseButton.Left, false);
            await Frames(3);
        }
        Check(_attack.LastReturnLabel == "Derived", "held right wins over buffered left at contact");
        CheckSpecialBlocked(version);
        Check(Mathf.IsZeroApprox(_sprite.Offset.X), "release ground contact");
    }

    private async Task Second()
    {
        await Click();
        await Until("attack_ready");
        await Continue();
        await Until("attack_down");
    }

    private async Task Continue()
    {
        for (int n = 0; n < 120 && !_attack.IsInputWindowOpen("primary_attack"); n++) await Frames(1);
        Check(_attack.IsInputWindowOpen("primary_attack"), "input window");
        await Click();
    }

    private async Task Until(string clip, int frame = 0)
    {
        // Allow the full finisher and the transition into the next stance.
        for (int n = 0; n < 240; n++)
        {
            if (_sprite.Animation == clip && _sprite.Frame >= frame) return;
            await Frames(1);
        }
        throw new InvalidOperationException($"Expected {clip}/{frame}, observed {_sprite.Animation}/{_sprite.Frame} ({_weapon.CurrentStance}, {_attack.LastReturnLabel})");
    }

    private async Task Toggle(string transition, string idle)
    {
        KeyEvent(Key.R, true);
        await Frames(3);
        KeyEvent(Key.R, false);
        await Until(transition);
        await Until(idle);
        await Frames(3);
    }

    private static void KeyEvent(Key key, bool pressed) =>
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed });

    private static void Mouse(MouseButton button, bool pressed) =>
        Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = pressed });

    private async Task Click()
    {
        Mouse(MouseButton.Left, true);
        await Frames(3);
        Mouse(MouseButton.Left, false);
        await Frames(3);
    }

    private async Task Frames(int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
