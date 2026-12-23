using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using GameLogic;
using Godot;

// Real player, HFSM, input and collision checks for the authored jump.
public partial class ValidateProtagonistJump : Node3D
{
    private const string Output = "res://.godot/art-validation/greatsword_jump";
    private static readonly string[] Stances = { "rest", "ready", "shoulder", "special" };
    private static readonly string[] JumpPhases = { "jump_prepare", "jumpup", "inair", "isfalling", "land" };
    private GameObject3D _player;
    private CharacterMovementComponent3D _movement;
    private CharacterAnimationComponent3D _animation;
    private WeaponEquipmentComponent3D _equipment;

    public override async void _Ready()
    {
        try
        {
            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(Output));
            var floor = new StaticBody3D { Position = new Vector3(0, -.1f, 0) };
            floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(40, .2f, 40) } });
            AddChild(floor);
            if (OS.GetCmdlineUserArgs().Contains("--capture"))
            {
                await Capture();
                GD.Print("JUMP_CAPTURE: PASS");
                GetTree().Quit();
                return;
            }

            _player = CreatePlayer("JumpPlayer", Vector3.Zero, false);
            _movement = _player.GetComponent<CharacterMovementComponent3D>();
            _animation = _player.GetComponent<CharacterAnimationComponent3D>();
            _equipment = _player.GetComponent<WeaponEquipmentComponent3D>();
            await Frames(30);
            Check(_player.InitializationError == string.Empty && _movement.IsOnFloor, "player initializes on the floor");
            var full = await JumpWithInput(60, false);
            Check(full.PreparingFrames >= 3 && full.PreparingFrames <= 8, "brief grounded anticipation is visible");
            Check(full.PreparationGrounded, "crouch finishes before the physics impulse");
            CheckJumpPhases(full, "rest", false);
            Check(full.Height > .4f && full.Height < .65f, "full jump retains the existing height");
            Check(_movement.IsOnFloor && _animation.ActiveAnimation == "idle_rest", "full landing returns to idle");

            var shortTap = await JumpWithInput(1, false);
            Check(shortTap.Height > .04f && shortTap.Height < full.Height * .5f, "release during preparation produces a short hop");
            var moving = await JumpWithInput(60, true);
            Check(moving.HorizontalDistance > .5f && moving.Height > .4f, "jump retains horizontal control");

            var guards = new Dictionary<string, JumpResult> { ["rest"] = full };
            foreach (string stance in Stances.Skip(1))
            {
                RestorePose(_equipment, stance);
                await Frames(24);
                var jump = await JumpWithInput(60, false);
                CheckJumpPhases(jump, stance, false);
                Check(_movement.IsOnFloor && CurrentClip(stance) == "idle_" + stance, stance+" returns to its own idle");
                Check(Math.Abs(jump.Height-full.Height)<.002f, "stances share jump physics");
                guards[stance]=jump;
            }
            var walkJumps = new Dictionary<string, JumpResult>();
            foreach (string stance in Stances)
            {
                RestorePose(_equipment, stance);
                await Frames(24);
                walkJumps[stance] = await JumpFromWalk(stance);
                CheckJumpPhases(walkJumps[stance], stance, true);
            }
            RestorePose(_equipment, "rest");
            await Frames(24);

            // A stance request during anticipation is queued through takeoff.
            KeyInput(Key.Space, true);
            await Frames(2);
            Check(_movement.IsJumpPreparing, "stance probe starts during preparation");
            _equipment.ToggleDraw();
            Check(!_equipment.IsTransitioning && _equipment.PendingStance == "ready", "preparation queues drawing the sword");
            await Frames(10);
            Check(!_movement.IsOnFloor && _equipment.CurrentStance == "rest", "queued draw cannot cancel takeoff");
            KeyInput(Key.Space, false);
            await Frames(130);
            Check(_equipment.CurrentStance == "ready" && !_equipment.IsTransitioning, "queued draw completes after landing");

            // A real control lock cancels a prepared jump without a delayed impulse.
            float groundY = _player.Position.Y;
            KeyInput(Key.Space, true);
            await Frames(2);
            Check(_movement.IsJumpPreparing, "cancel probe starts during preparation");
            _movement.SetControlLock("jump-check", false, true);
            await Frames(12);
            Check(!_movement.IsJumpPreparing && _movement.IsOnFloor && Math.Abs(_player.Position.Y-groundY)<.001f,
                "jump lock cancels anticipation");
            KeyInput(Key.Space, false);
            _movement.ClearControlLock("jump-check");
            await Frames(20);
            Check(_movement.IsOnFloor, "unlock cannot launch a stale jump request");

            Write("gameplay.json", new { physicsHz = Engine.PhysicsTicksPerSecond, full, shortTap, moving, guards, walkJumps, queuedStance = true, cancellation = true });
            GD.Print("JUMP_GAMEPLAY: PASS");
            GetTree().Quit();
        }
        catch (Exception exception)
        {
            GD.PushError(exception.ToString());
            GetTree().Quit(1);
        }
    }

    private sealed class JumpResult
    {
        public float Height { get; set; }
        public float HorizontalDistance { get; set; }
        public int PreparingFrames { get; set; }
        public bool PreparationGrounded { get; set; } = true;
        public HashSet<string> Animations { get; } = new();
        public List<PhaseTrace> Trace { get; } = new();
    }

    private sealed class PhaseTrace
    {
        public string Clip { get; init; }
        public int StartTick { get; init; }
        public List<int> Frames { get; } = new();
        public double DurationMs => Math.Round(Frames.Count * 1000.0 / Engine.PhysicsTicksPerSecond, 2);
    }

    private string CurrentClip(string stance)
    {
        string clip = _animation.ActiveAnimation;
        Check(_equipment.CurrentStance == stance && clip.EndsWith("_" + stance, StringComparison.Ordinal) &&
            _animation.Sprite.Animation == clip,
            $"expected {stance}, observed {_equipment.CurrentStance}, HFSM {clip}, sprite {_animation.Sprite.Animation}");
        return clip;
    }

    private string Sample(JumpResult result, string stance, Vector3 start, int tick)
    {
        string clip = CurrentClip(stance);
        result.Animations.Add(clip);
        if (result.Trace.Count == 0 || result.Trace[^1].Clip != clip)
            result.Trace.Add(new PhaseTrace { Clip = clip, StartTick = tick });
        result.Trace[^1].Frames.Add(_animation.Sprite.Frame);
        result.Height = Math.Max(result.Height, _player.Position.Y - start.Y);
        result.HorizontalDistance = Math.Max(result.HorizontalDistance, Math.Abs(_player.Position.X - start.X));
        if (_movement.IsJumpPreparing)
        {
            result.PreparingFrames++;
            result.PreparationGrounded &= _movement.IsOnFloor && Math.Abs(_player.Position.Y - start.Y) < .001f;
        }
        return clip;
    }

    private void CheckJumpPhases(JumpResult jump, string stance, bool running)
    {
        string origin = running ? "run" : "idle";
        string expected = origin + "_" + stance;
        var phases = jump.Trace.SkipWhile(row => row.Clip == expected).ToArray();
        foreach (var row in phases.Take(JumpPhases.Length))
            GD.Print($"JUMP_PHASE start={origin} clip={row.Clip} tick={row.StartTick} ticks={row.Frames.Count} ms={row.DurationMs:F2} frames={string.Join(",", row.Frames)}");
        Check(phases.Select(row => row.Clip).SequenceEqual(JumpPhases.Select(phase => phase + "_" + stance).Append(expected)),
              $"{stance} full jump starts and ends in {origin}, observed {string.Join(",", jump.Trace.Select(row => row.Clip))}");
        if (Engine.PhysicsTicksPerSecond == 60)
        {
            foreach (var row in phases.Take(JumpPhases.Length))
            {
                int count = _animation.Sprite.SpriteFrames.GetFrameCount(row.Clip);
                Check(row.Frames.Distinct().SequenceEqual(Enumerable.Range(0, count)),
                    $"{row.Clip} from {origin} must show all {count} frames at 60 Hz");
            }
        }
        Check(jump.PreparationGrounded && jump.PreparingFrames >= 3 && jump.PreparingFrames <= 8,
              $"{stance} keeps grounded preparation from {origin}");
    }

    private async Task<JumpResult> JumpWithInput(int holdFrames, bool move)
    {
        var result = new JumpResult();
        string stance = _equipment.CurrentStance;
        Check(CurrentClip(stance) == "idle_" + stance, $"standing jump starts at {stance} idle");
        Vector3 start = _player.Position;
        KeyInput(Key.Space, true);
        if (move) KeyInput(Key.D, true);
        for (int i=0;i<90;i++)
        {
            if (i==holdFrames) KeyInput(Key.Space, false);
            if (i==40 && move) KeyInput(Key.D, false);
            await Frames(1);
            Sample(result, stance, start, i);
        }
        KeyInput(Key.Space, false);
        return result;
    }

    private async Task<JumpResult> JumpFromWalk(string stance)
    {
        Check(CurrentClip(stance) == "idle_" + stance, $"start walking from {stance} idle");
        KeyInput(Key.D, true);
        for (int i = 0; i < 30; i++)
        {
            await Frames(1);
            CurrentClip(stance);
        }
        Check(CurrentClip(stance) == "run_" + stance, $"{stance} walking cycle precedes jump");
        var result = new JumpResult();
        Vector3 start = _player.Position;
        bool landed = false;
        bool resumedWalking = false;
        KeyInput(Key.Space, true);
        for (int i=0;i<80;i++)
        {
            if (i==60) KeyInput(Key.Space, false);
            await Frames(1);
            string clip = Sample(result, stance, start, i);
            if (clip == "land_"+stance) landed = true;
            if (!landed) continue;
            Check(!clip.StartsWith("idle") && !clip.StartsWith("run_start"), "landing cannot return through standing poses while moving");
            if (clip == "run_"+stance) resumedWalking = true;
        }
        Check(landed && resumedWalking && result.HorizontalDistance > 1.5f, "walking jump lands directly into the walking cycle");
        KeyInput(Key.Space, false);
        KeyInput(Key.D, false);
        for (int i = 0; i < 24; i++)
        {
            await Frames(1);
            CurrentClip(stance);
        }
        Check(_movement.IsOnFloor && CurrentClip(stance) == "idle_" + stance, $"stopping restores {stance} idle");
        return result;
    }

    // Load an already earned pose for the physics probes. ValidateDrawCombo covers earning it.
    private static void RestorePose(WeaponEquipmentComponent3D equipment, string stance)
    {
        equipment.RestoreDurableState(new System.Text.Json.Nodes.JsonObject { ["stance"] = stance });
        Check(equipment.CurrentStance == stance, "restored " + stance);
    }

    private async Task Capture()
    {
        AddChild(new WorldEnvironment { Environment = new Godot.Environment {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(.085f,.095f,.12f),
            TonemapMode = Godot.Environment.ToneMapper.Linear } });
        Vector2 view = GetViewport().GetVisibleRect().Size;
        const float spacing = 1.85f;
        float width = spacing * (Stances.Length - 1) + 2.6f;
        var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = Math.Max(2.8f, width * view.Y / view.X),
            Position = new Vector3(0,1.05f,7), Current = true };
        AddChild(camera);
        var groundMaterial = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(.72f,.74f,.77f) };
        for (int x=-15;x<=15;x++)
            AddChild(new MeshInstance3D { Position = new Vector3(x,.005f,0),
                Mesh = new BoxMesh { Size = new Vector3(.012f,.025f,.04f), Material = groundMaterial } });
        var actors = Stances.Select((stance, i) =>
            CreatePlayer(stance, new Vector3((i - .5f * (Stances.Length - 1)) * spacing, 0, 0), true)).ToArray();
        var labels = new CanvasLayer(); AddChild(labels);
        string[] names = { "背剑", "拖剑", "扛肩中段", "下段" };
        float labelWidth = spacing * view.Y / camera.Size;
        for (int i=0;i<actors.Length;i++)
        {
            var sprite = actors[i].GetComponent<CharacterAnimationComponent3D>().Sprite;
            sprite.Shaded=false; sprite.Modulate=Colors.White;
            var label = new Label { Text = names[i], HorizontalAlignment = HorizontalAlignment.Center,
                Size = new Vector2(labelWidth, 48), Position = new Vector2(
                    view.X * .5f + (i - actors.Length * .5f) * labelWidth, view.Y * .12f) };
            label.AddThemeFontSizeOverride("font_size", Math.Max(18, (int)(view.Y * .036f)));
            label.AddThemeColorOverride("font_color",new Color(.95f,.88f,.74f));
            labels.AddChild(label);
        }
        await Frames(30);
        for(int i=0;i<actors.Length;i++)
            RestorePose(actors[i].GetComponent<WeaponEquipmentComponent3D>(), Stances[i]);
        await Frames(24);
        string folder=Output+"/runtime";
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(folder));
        var trace=new List<object>();
        for(int frame=0;frame<180;frame++)
        {
            for(int i=0;i<actors.Length;i++)
            {
                var movement=actors[i].GetComponent<CharacterMovementComponent3D>();
                int cycleFrame=frame%90;
                float direction=frame<90?1:-1;
                movement.SubmitCommand(new CharacterCommand3D(direction,cycleFrame==24,cycleFrame>=24 && cycleFrame<80));
            }
            await Frames(1);
            camera.Position=new Vector3((actors[0].Position.X + actors[^1].Position.X) * .5f,1.05f,7);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var rows=actors.Select((actor, i)=> {
                var m=actor.GetComponent<CharacterMovementComponent3D>();
                var a=actor.GetComponent<CharacterAnimationComponent3D>();
                var sprite = a.Sprite;
                Check(a.ActiveAnimation.EndsWith("_" + Stances[i], StringComparison.Ordinal) && sprite.Animation == a.ActiveAnimation,
                    $"unexpected {a.ActiveAnimation} during capture of {Stances[i]} at frame {frame}");
                var texture = (AtlasTexture)sprite.SpriteFrames.GetFrameTexture(sprite.Animation, sprite.Frame);
                Vector2 center = camera.UnprojectPosition(sprite.GlobalPosition);
                float scale = sprite.PixelSize * sprite.GlobalBasis.X.Length() * view.Y / camera.Size;
                float halfWidth = texture.Region.Size.X * .5f * scale;
                float top = center.Y + (texture.Margin.Position.Y - texture.GetHeight() * .5f) * scale;
                Check(center.X - halfWidth >= 0 && center.X + halfWidth <= view.X && top >= 0 &&
                    top + texture.Region.Size.Y * scale <= view.Y, $"cropped {Stances[i]} at frame {frame}");
                return new { stance=Stances[i], animation=a.ActiveAnimation, frame=a.Sprite.Frame, progress=a.Sprite.FrameProgress,
                    position=new[]{actor.Position.X,actor.Position.Y,actor.Position.Z}, velocity=m.VelocityY,
                    grounded=m.IsOnFloor, preparing=m.IsJumpPreparing, facing=m.Facing };
            }).ToArray();
            trace.Add(new { frame, actors=rows });
            using var image=GetViewport().GetTexture().GetImage();
            Check(image.SavePng(folder+$"/frame-{frame:000}.png") == Error.Ok, $"saving frame {frame}");
        }
        Write("runtime/frames.json",trace);
    }

    private GameObject3D CreatePlayer(string name,Vector3 position,bool blockInput)
    {
        var actor=GD.Load<PackedScene>("res://assets/scenes/player.tscn").Instantiate<GameObject3D>();
        actor.Name=name;actor.Position=position+new Vector3(0,.5f,0);
        actor.Components=new Godot.Collections.Array<Component3D>(actor.Components.Where(component=>
            component is not CharacterPersistenceComponent3D and not PlayerWorldInteractionComponent3D and not CharacterDataComponent3D));
        actor.GetNodeOrNull("WorldInteractionHUD")?.Free();
        AddChild(actor);
        actor.GetComponent<PlayerCharacterInputComponent3D>().GameplayBlocked=blockInput;
        return actor;
    }

    private async Task Frames(int count)
    {
        for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
    }
    private static void Write(string name,object data) => System.IO.File.WriteAllText(
        ProjectSettings.GlobalizePath(Output+"/"+name),JsonSerializer.Serialize(data,new JsonSerializerOptions { WriteIndented=true }));
    private static void KeyInput(Key key,bool pressed) => Input.ParseInputEvent(new InputEventKey {
        PhysicalKeycode=key,Keycode=key,Pressed=pressed });
    private static void Check(bool value,string message)
    {
        if(!value) throw new InvalidOperationException(message);
    }
}
