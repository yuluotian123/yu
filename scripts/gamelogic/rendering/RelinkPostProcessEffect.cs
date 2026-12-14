using System;
using Godot;
using Godot.Collections;

namespace GameLogic;

/// <summary>渲染资源，不是独立的游戏节点。LUT 在透明之前，电影曲线和泛光在透明之后。</summary>
[Tool, GlobalClass]
public partial class RelinkPostProcessEffect : CompositorEffect, ISerializationListener
{
    public enum PassKind { ColorGrade, FilmAndBloom }
    private PassKind _pass = PassKind.FilmAndBloom;
    [Export] public PassKind Pass
    {
        get => _pass;
        set
        {
            _pass = value;
            EffectCallbackType = value == PassKind.ColorGrade ? EffectCallbackTypeEnum.PreTransparent : EffectCallbackTypeEnum.PostTransparent;
            AccessResolvedDepth = value == PassKind.ColorGrade || _pixelGridHeight > 0 || IsGlade;
            ResourceName = value == PassKind.ColorGrade ? "Relink · HDR LUT (Before Transparency)" : "Relink · Film + Bloom (After Transparency)";
        }
    }
    [Export] public RelinkPostProcessProfile Profile { get; set; }
    /// <summary>森林画面的目标逻辑高度。0 使用逐像素电影曲线。</summary>
    private int _pixelGridHeight;
    [Export(PropertyHint.Range, "0,1080,1")] public int PixelGridHeight
    {
        get => _pixelGridHeight;
        set
        {
            _pixelGridHeight = value;
            AccessResolvedDepth = _pass == PassKind.ColorGrade || value > 0 || IsGlade;
        }
    }
    // Only the glade level supplies both maps. Other worlds keep the standard Relink passes.
    [Export] public Texture2D GladeSun { get; set; }
    [Export] public Texture2D GladeNoise { get; set; }
    internal volatile float GladeTime;
    internal volatile float GladeNight;
    internal volatile float GladeCloud;
    internal volatile float GladeTwilight;
    internal volatile float GladeSunX = .52f;
    internal volatile float GladeFocus = 9.1f;
    private bool IsGlade => GladeSun != null && GladeNoise != null;

    internal const string CharacterSpriteGroup = "relink_character_sprites";
    internal const string DetailParticleGroup = "relink_detail_particles";
    internal const string DetailMeshGroup = "relink_detail_meshes";
    private readonly record struct SpriteQuad(Vector3 Origin, Vector3 Up, Rect2 Bounds, float DepthPadding = 0);
    private volatile SpriteQuad[] _sprites = System.Array.Empty<SpriteQuad>();
    private Rid _spriteBuffer;
    private int _spriteCapacity;
    private RenderingDevice _rd;
    private RefCounted _gpuCleanup;
    private Rid _gradeShader, _gradePipeline, _bloomShader, _bloomPipeline, _filmShader, _filmPipeline, _sampler;
    private Rid _copyShader;
    private readonly System.Collections.Generic.Dictionary<long, Rid> _copyPipelines = new();
    private bool _failed;
    private long _renderCount;
    private string _renderStatus = "尚未执行";
    private StringName _context;
    private readonly System.Collections.Generic.Dictionary<ulong, WeakRef> _viewports = new();

    public bool HasShaderError => _failed;
    public long GetRenderCount() => System.Threading.Interlocked.Read(ref _renderCount);
    public string GetRenderStatus() => _renderStatus;

    // Snapshot the live billboard frames on the scene thread. Each view uses its own projection.
    internal static void CaptureCharacterSprites(WorldEnvironment world)
    {
        if (world?.Compositor == null) return;
        var effects = world.Compositor.CompositorEffects;
        using var effectsOwner = (Godot.Collections.Array)effects;
        foreach (var effect in effects)
        {
            if (effect is not RelinkPostProcessEffect film || film.Pass != PassKind.FilmAndBloom || film.PixelGridHeight <= 0) continue;
            var quads = new System.Collections.Generic.List<SpriteQuad>();
            var nodes = world.GetTree().GetNodesInGroup(CharacterSpriteGroup);
            var sceneWorld = world.GetViewport().FindWorld3D();
            using var nodesOwner = (Godot.Collections.Array)nodes;
            foreach (var node in nodes)
            {
                if (node is not AnimatedSprite3D sprite || !sprite.IsVisibleInTree() || sprite.GetWorld3D() != sceneWorld
                    || sprite.Billboard != BaseMaterial3D.BillboardModeEnum.FixedY || sprite.Axis != Vector3.Axis.Z) continue;
                Transform3D pose = sprite.IsPhysicsInterpolatedAndEnabled() ? sprite.GetGlobalTransformInterpolated() : sprite.GlobalTransform;
                Aabb box = sprite.GetAabb();
                Vector2 scale = new(pose.Basis.X.Length(), pose.Basis.Y.Length());
                quads.Add(new(pose.Origin, pose.Basis.Y.Normalized(), new Rect2(new Vector2(box.Position.X, box.Position.Y) * scale,
                    new Vector2(box.Size.X, box.Size.Y) * scale)));
            }
            if (film.IsGlade)
            {
                film._sprites = quads.ToArray();
                continue;
            }
            var meshes = world.GetTree().GetNodesInGroup(DetailMeshGroup);
            using var meshesOwner = (Godot.Collections.Array)meshes;
            foreach (var node in meshes)
            {
                if (node is not MeshInstance3D mesh || !mesh.IsVisibleInTree() || mesh.GetWorld3D() != sceneWorld) continue;
                Transform3D pose = mesh.GlobalTransform;
                Aabb box = mesh.GetAabb();
                Vector2 scale = new(pose.Basis.X.Length(), pose.Basis.Y.Length());
                quads.Add(new(pose.Origin, Vector3.Up, new Rect2(new Vector2(box.Position.X, box.Position.Y) * scale,
                    new Vector2(box.Size.X, box.Size.Y) * scale), .02f));
            }
            var particles = world.GetTree().GetNodesInGroup(DetailParticleGroup);
            using var particlesOwner = (Godot.Collections.Array)particles;
            foreach (var node in particles)
            {
                if (node is not CpuParticles3D emitter || !emitter.IsVisibleInTree() || emitter.GetWorld3D() != sceneWorld) continue;
                Aabb box = emitter.CaptureAabb();
                if (box.Size == Vector3.Zero) continue;
                Transform3D pose = emitter.GlobalTransform;
                Vector2 scale = new(pose.Basis.X.Length(), pose.Basis.Y.Length());
                float centerZ = box.GetCenter().Z;
                // Particles move through a shallow volume; only matching written depth is exempt.
                float padding = (box.Size.Z + (emitter.Mesh?.GetAabb().Size.Y ?? 0)) * .5f * pose.Basis.Z.Length();
                quads.Add(new(pose * new Vector3(0, 0, centerZ), pose.Basis.Y.Normalized(),
                    new Rect2(new Vector2(box.Position.X, box.Position.Y) * scale, new Vector2(box.Size.X, box.Size.Y) * scale), padding));
            }
            film._sprites = quads.ToArray();
        }
    }

    /// <summary>运行时隔离当前合成器的可变参数，同时保留两个阶段对同一 Profile 的共享。</summary>
    public static void MakeProfilesLocal(Compositor compositor)
    {
        if (compositor == null) return;
        const string ownerKey = "yu_relink_profile_owner";
        using var owner = compositor.GetMeta(ownerKey, 0UL);
        ulong id = compositor.GetInstanceId();
        if (owner.AsUInt64() == id) return;
        // C# 导出资源在场景实例化后仍可能引用外部 Profile；仅靠 Local To Scene 不足以隔离。
        var copies = new System.Collections.Generic.Dictionary<ulong, RelinkPostProcessProfile>();
        var effects = compositor.CompositorEffects;
        using var effectsOwner = (Godot.Collections.Array)effects;
        foreach (CompositorEffect effect in effects)
        {
            if (effect is not RelinkPostProcessEffect relink || relink.Profile == null) continue;
            ulong profileId = relink.Profile.GetInstanceId();
            if (!copies.TryGetValue(profileId, out var copy))
            {
                copy = (RelinkPostProcessProfile)relink.Profile.Duplicate();
                copies.Add(profileId, copy);
            }
            relink.Profile = copy;
        }
        compositor.SetMeta(ownerKey, id);
    }

    public static bool HasActiveFilm(Compositor compositor)
    {
        if (compositor == null) return false;
        var effects = compositor.CompositorEffects;
        using var effectsOwner = (Godot.Collections.Array)effects;
        foreach (CompositorEffect effect in effects)
            if (effect is RelinkPostProcessEffect relink && relink.Enabled && !relink.HasShaderError
                && relink.Pass == PassKind.FilmAndBloom && relink.Profile?.Active == true) return true;
        return false;
    }

    public RelinkPostProcessEffect()
    {
        Pass = PassKind.FilmAndBloom;
        AccessResolvedColor = true;
    }

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        System.Threading.Interlocked.Increment(ref _renderCount);
        if (effectCallbackType != (int)EffectCallbackType || Profile == null || !Profile.Active || _failed) return;
        // Drop the managed reference on the render thread, before a viewport can be destroyed.
        // Otherwise the GC finalizer may become the last owner and free its GPU RIDs off-thread.
        using var sceneBuffers = renderData.GetRenderSceneBuffers();
        if (sceneBuffers is not RenderSceneBuffersRD buffers) return;
        Vector2I size = buffers.GetInternalSize();
        if (size.X < 1 || size.Y < 1 || !Initialize()) return;
        // 两个阶段都登记，包括关闭 Bloom 或只启用 LUT 的情况。
        ulong id = buffers.GetInstanceId();
        if (!_viewports.ContainsKey(id)) _viewports[id] = GodotObject.WeakRef(buffers);
        for (uint view = 0; view < buffers.GetViewCount(); view++)
        {
            Rid color = buffers.GetColorLayer(view, false);
            using var format = _rd.TextureGetFormat(color);
            if ((format.UsageBits & RenderingDevice.TextureUsageBits.StorageBit) == 0)
            {
                // Reflection/probe viewports may not expose writable HDR color.
                _renderStatus = $"颜色缓冲不可写 ({format.Format} / {format.UsageBits})";
                return;
            }
            if (Pass == PassKind.ColorGrade)
            {
                if (Grade(color, buffers.GetDepthLayer(view, false), size, renderData.GetRenderSceneData().GetViewProjection(view))
                    && buffers.GetMsaa3D() != RenderingServer.ViewportMsaa.Disabled)
                    CopyToMsaa(color, buffers.GetColorLayer(view, true));
            }
            else
                FilmAndBloom(buffers, color, size, view, renderData.GetRenderSceneData());
        }
    }

    private bool Initialize()
    {
        _rd ??= RenderingServer.GetRenderingDevice();
        if (_rd == null) return false;
        if (_sampler.IsValid) return true;
        // Prepare the native cleanup callback while the loader is alive. Editor
        // shutdown may dispose ResourceLoader before this effect's Dispose runs.
        using var cleanupScript = ResourceLoader.Load<GDScript>("res://scripts/gamelogic/rendering/relink_gpu_cleanup.gd");
        using var cleanupInstance = cleanupScript.New();
        _gpuCleanup = cleanupInstance.As<RefCounted>();
        _context = new StringName($"relink_post_{GetInstanceId()}");
        using var sampler = new RDSamplerState
        {
            MinFilter = RenderingDevice.SamplerFilter.Linear,
            MagFilter = RenderingDevice.SamplerFilter.Linear,
            RepeatU = RenderingDevice.SamplerRepeatMode.ClampToEdge,
            RepeatV = RenderingDevice.SamplerRepeatMode.ClampToEdge,
            RepeatW = RenderingDevice.SamplerRepeatMode.ClampToEdge
        };
        _sampler = _rd.SamplerCreate(sampler);
        if (Pass == PassKind.ColorGrade) CreatePipeline("grade", out _gradeShader, out _gradePipeline);
        else
        {
            CreatePipeline(IsGlade ? "glade_finish" : "bloom", out _bloomShader, out _bloomPipeline);
            CreatePipeline(IsGlade ? "glade_grid" : "film", out _filmShader, out _filmPipeline);
        }
        return !_failed;
    }

    private void CreatePipeline(string name, out Rid shader, out Rid pipeline)
    {
        using var file = ResourceLoader.Load<RDShaderFile>($"res://assets/shaders/rendering/relink_post/{name}.glsl");
        using var spirv = file?.GetSpirV();
        string error = spirv?.GetStageCompileError(RenderingDevice.ShaderStage.Compute);
        shader = default;
        pipeline = default;
        if (spirv == null || !string.IsNullOrEmpty(error))
        {
            GD.PushError($"[RelinkPost] {name}: {error ?? "missing compute shader"}");
            _failed = true;
            return;
        }
        shader = _rd.ShaderCreateFromSpirV(spirv);
        pipeline = _rd.ComputePipelineCreate(shader);
        if (!pipeline.IsValid) _failed = true;
    }

    private bool Grade(Rid color, Rid depth, Vector2I size, Projection projection)
    {
        if (Profile.NearLut == null || Profile.FarLut == null || Profile.LutStrength <= 0)
        {
            _renderStatus = Profile.LutStrength <= 0 ? "LUT 强度为 0" : "缺少 LUT";
            return false;
        }
        Rid near = RenderingServer.TextureGetRdTexture(Profile.NearLut.GetRid());
        Rid far = RenderingServer.TextureGetRdTexture(Profile.FarLut.GetRid());
        if (!near.IsValid || !far.IsValid || !depth.IsValid)
        {
            _renderStatus = "LUT 或深度缓冲无效";
            return false;
        }
        var uniforms = new Array<RDUniform> { ImageUniform(0, color), SampleUniform(1, depth), SampleUniform(2, near), SampleUniform(3, far) };
        Vector4 ranges = Profile.DepthRanges;
        Projection inverse = projection.Inverse();
        float[] data = { size.X, size.Y, Mathf.Max(.01f, Profile.Exposure), Mathf.Max(.01f, Profile.CapturedExposure),
            ranges.X, Mathf.Max(ranges.X + .001f, ranges.Y), ranges.Z, Mathf.Max(ranges.Z + .001f, ranges.W),
            Mathf.Clamp(Profile.LutStrength, 0, 1), Profile.GradeSky ? 1 : 0, 0, 0,
            inverse.X.X, inverse.X.Y, inverse.X.Z, inverse.X.W,
            inverse.Y.X, inverse.Y.Y, inverse.Y.Z, inverse.Y.W,
            inverse.Z.X, inverse.Z.Y, inverse.Z.Z, inverse.Z.W,
            inverse.W.X, inverse.W.Y, inverse.W.Z, inverse.W.W };
        Dispatch(_gradeShader, _gradePipeline, uniforms, size, data);
        return true;
    }

    private void CopyToMsaa(Rid source, Rid destination)
    {
        if (!_copyShader.IsValid)
        {
            using var file = ResourceLoader.Load<RDShaderFile>("res://assets/shaders/rendering/relink_post/copy_msaa.glsl");
            using var spirv = file?.GetSpirV();
            if (spirv == null) { _failed = true; return; }
            _copyShader = _rd.ShaderCreateFromSpirV(spirv);
        }
        var textures = new Array<Rid> { destination };
        using var texturesOwner = (Godot.Collections.Array)textures;
        using var pass = new RDFramebufferPass { ColorAttachments = new[] { 0 } };
        var passes = new Array<RDFramebufferPass> { pass };
        using var passesOwner = (Godot.Collections.Array)passes;
        Rid framebuffer = FramebufferCacheRD.GetCacheMultipass(textures, passes, 1);
        long format = _rd.FramebufferGetFormat(framebuffer);
        if (!_copyPipelines.TryGetValue(format, out Rid pipeline))
        {
            using var textureFormat = _rd.TextureGetFormat(destination);
            using var raster = new RDPipelineRasterizationState();
            using var samples = new RDPipelineMultisampleState { SampleCount = textureFormat.Samples };
            using var depth = new RDPipelineDepthStencilState();
            using var attachment = new RDPipelineColorBlendStateAttachment();
            var attachments = new Array<RDPipelineColorBlendStateAttachment> { attachment };
            using var attachmentsOwner = (Godot.Collections.Array)attachments;
            using var blend = new RDPipelineColorBlendState { Attachments = attachments };
            pipeline = _rd.RenderPipelineCreate(_copyShader, format, -1, RenderingDevice.RenderPrimitive.Triangles,
                raster, samples, depth, blend);
            if (!pipeline.IsValid) { _failed = true; return; }
            _copyPipelines[format] = pipeline;
        }
        var uniforms = new Array<RDUniform> { SampleUniform(0, source) };
        using var uniformsOwner = (Godot.Collections.Array)uniforms;
        Rid set = UniformSetCacheRD.GetCache(_copyShader, 0, uniforms);
        foreach (RDUniform uniform in uniforms) uniform.Dispose();
        long list = _rd.DrawListBegin(framebuffer);
        _rd.DrawListBindRenderPipeline(list, pipeline);
        _rd.DrawListBindUniformSet(list, set, 0);
        _rd.DrawListDraw(list, false, 1, 3);
        _rd.DrawListEnd();
        _renderStatus = "已执行（MSAA 写回）";
    }

    private Rid Buffer(RenderSceneBuffersRD buffers, string name, Vector2I size, uint view)
    {
        // Viewport owns these buffers and clears them on resize / destruction.
        buffers.CreateTexture(_context, name, RenderingDevice.DataFormat.R16G16B16A16Sfloat,
            (uint)(RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.StorageBit),
            RenderingDevice.TextureSamples.Samples1, size, buffers.GetViewCount(), 1, true, false);
        return buffers.GetTextureSlice(_context, name, view, 0, 1, 1);
    }

    private static Vector2I PixelGridStart(RenderSceneData scene, uint view, Vector2I size, int block, Vector3 anchor = default)
    {
        if (block == 1) return Vector2I.Zero;
        Projection projection = scene.GetViewProjection(view);
        // Anchor block edges to the projected world origin. A sideways pan then carries the
        // same samples with the canopy instead of re-binning it against the screen border.
        Transform3D camera = scene.GetCamTransform();
        Vector3 origin = camera.AffineInverse() * anchor;
        Vector4 clip = projection * new Vector4(origin.X, origin.Y, origin.Z, 1);
        float depth = clip.W;
        // The village floor is at Y=0. Track a plane a fifth of the way up to
        // the camera: near actor height at street level, within the crown layer overhead.
        if (!projection.IsOrthogonal() && camera.Origin.Y > 0 && camera.Basis.Z.Y > .05f)
            depth = .8f * camera.Origin.Y / camera.Basis.Z.Y;
        if (depth <= .1f) return Vector2I.Zero;
        int x = Mathf.RoundToInt((clip.X / depth * .5f + .5f) * size.X);
        int y = Mathf.RoundToInt((clip.Y / depth * .5f + .5f) * size.Y);
        return new Vector2I(-Mathf.PosMod(-x, block), -Mathf.PosMod(-y, block));
    }

    private void FilmAndBloom(RenderSceneBuffersRD buffers, Rid color, Vector2I size, uint view, RenderSceneData scene)
    {
        if (IsGlade)
        {
            GladeFilm(buffers, color, size, view, scene);
            return;
        }
        Rid[] levels = new Rid[5];
        Rid source = color;
        Vector2I levelSize = size;
        bool bloomEnabled = Profile.BloomEnabled && Profile.BloomIntensity > 0;
        for (int level = 0; level < levels.Length; level++)
        {
            // The shader's glow multiplier is zero; binding the scene sampler avoids blur dispatches.
            if (!bloomEnabled) { levels[level] = color; continue; }
            levelSize = new Vector2I(Math.Max(1, (levelSize.X + 1) / 2), Math.Max(1, (levelSize.Y + 1) / 2));
            Rid down = Buffer(buffers, $"down{level}", levelSize, view);
            Rid ping = Buffer(buffers, $"ping{level}", levelSize, view);
            Rid blur = Buffer(buffers, $"blur{level}", levelSize, view);
            BloomPass(source, down, levelSize, level == 0 ? 0 : 1);
            BloomPass(down, ping, levelSize, 2);
            BloomPass(ping, blur, levelSize, 3);
            source = down;
            levels[level] = blur;
        }
        var uniforms = new Array<RDUniform> { ImageUniform(0, color) };
        for (int i = 0; i < levels.Length; i++) uniforms.Add(SampleUniform(i + 1, levels[i]));
        int block = PixelGridHeight > 0 ? Math.Clamp(Mathf.RoundToInt((float)size.Y / PixelGridHeight), 1, 12) : 1;
        Rid depth = block > 1 ? buffers.GetDepthLayer(view, false) : default;
        int spriteCount = BindCharacterPlanes(uniforms, scene, view, depth.IsValid);
        uniforms.Add(SampleUniform(6, depth.IsValid ? depth : color));
        Vector2I start = PixelGridStart(scene, view, size, block);
        var grid = new Vector2I((size.X - start.X + block - 1) / block, (size.Y - start.Y + block - 1) / block);
        Dispatch(_filmShader, _filmPipeline, uniforms, grid,
            new float[] { size.X, size.Y, Mathf.Max(.01f, Profile.Exposure), bloomEnabled ? Mathf.Clamp(Profile.BloomIntensity, 0, 1) : 0,
                block, start.X, start.Y, spriteCount });
    }

    private void GladeFilm(RenderSceneBuffersRD buffers, Rid color, Vector2I size, uint view, RenderSceneData scene)
    {
        Rid depth = buffers.GetDepthLayer(view, false);
        if (!depth.IsValid) return;
        Rid painted = Buffer(buffers, "glade", size, view);
        var finish = new Array<RDUniform>
        {
            ImageUniform(0, painted), SampleUniform(1, color), SampleUniform(2, depth),
            SampleUniform(3, RenderingServer.TextureGetRdTexture(GladeNoise.GetRid())),
            SampleUniform(4, RenderingServer.TextureGetRdTexture(GladeSun.GetRid()))
        };
        int spriteCount = BindCharacterPlanes(finish, scene, view, true);
        // Map reverse-Z device coordinates directly back into the painter's frame.
        var camera = scene.GetCamTransform();
        camera.Origin = (camera * scene.GetViewEyeOffset(view) - ForestGladeComponent3D.Origin) / ForestGladeComponent3D.Unit;
        camera.Basis = camera.Basis.Scaled(Vector3.One / ForestGladeComponent3D.Unit);
        Projection m = new Projection(camera) * scene.GetViewProjection(view).Inverse();
        Dispatch(_bloomShader, _bloomPipeline, finish, size, new float[] {
            m.X.X, m.X.Y, m.X.Z, m.X.W, m.Y.X, m.Y.Y, m.Y.Z, m.Y.W,
            m.Z.X, m.Z.Y, m.Z.Z, m.Z.W, m.W.X, m.W.Y, m.W.Z, m.W.W,
            camera.Origin.X, camera.Origin.Y, camera.Origin.Z, GladeFocus,
            size.X, size.Y, GladeTime, GladeNight,
            GladeCloud, GladeTwilight, GladeSunX, spriteCount
        });

        int height = PixelGridHeight;
        int block = height > 0 ? Math.Clamp((int)MathF.Floor((float)size.Y / height + .5f), 2, 12) : 1;
        var uniforms = new Array<RDUniform> { ImageUniform(0, color), SampleUniform(1, painted) };
        Vector2I start = PixelGridStart(scene, view, size, block, ForestGladeComponent3D.Origin);
        var grid = new Vector2I((size.X - start.X + block - 1) / block, (size.Y - start.Y + block - 1) / block);
        float strength = (height >= 540 ? .57f : 1f) * MathF.Min(1, size.Y / (1.7f * Math.Max(1, height)));
        Dispatch(_filmShader, _filmPipeline, uniforms, grid,
            new float[] { size.X, size.Y, strength, height, block, start.X, start.Y, 0 });
    }

    private int BindCharacterPlanes(Array<RDUniform> uniforms, RenderSceneData scene, uint view, bool needPlanes)
    {
        var quads = needPlanes ? _sprites : System.Array.Empty<SpriteQuad>();
        float[] data = new float[quads.Length * 8];
        var camera = scene.GetCamTransform();
        var inverse = camera.AffineInverse();
        var eye = scene.GetViewEyeOffset(view);
        var projection = scene.GetViewProjection(view);
        int count = 0;
        foreach (var quad in quads)
        {
            Vector3 right = quad.Up.Cross(camera.Basis.X.Cross(quad.Up)).Normalized();
            Vector4 Project(Vector2 xy)
            {
                Vector3 p = inverse * (quad.Origin + right * xy.X + quad.Up * xy.Y) - eye;
                return projection * new Vector4(p.X, p.Y, p.Z, 1);
            }
            Vector2 start = quad.Bounds.Position, end = quad.Bounds.End;
            Vector4 a = Project(start), b = Project(new(end.X, start.Y)), c = Project(new(start.X, end.Y)), d = Project(end);
            if (Mathf.Min(Mathf.Min(a.W, b.W), Mathf.Min(c.W, d.W)) <= 0.0001f) continue;
            a /= a.W;
            b /= b.W;
            c /= c.W;
            d /= d.W;
            Vector3 u = new(b.X - a.X, b.Y - a.Y, b.Z - a.Z);
            Vector3 v = new(c.X - a.X, c.Y - a.Y, c.Z - a.Z);
            Vector3 plane = u.Cross(v);
            if (Mathf.Abs(plane.Z) < 1e-9f) continue;
            // Device depth is affine in screen x/y over the sprite quad.
            float dx = -plane.X / plane.Z, dy = -plane.Y / plane.Z;
            int i = count * 8;
            data[i] = Mathf.Min(Mathf.Min(a.X, b.X), Mathf.Min(c.X, d.X));
            data[i + 1] = Mathf.Min(Mathf.Min(a.Y, b.Y), Mathf.Min(c.Y, d.Y));
            data[i + 2] = Mathf.Max(Mathf.Max(a.X, b.X), Mathf.Max(c.X, d.X));
            data[i + 3] = Mathf.Max(Mathf.Max(a.Y, b.Y), Mathf.Max(c.Y, d.Y));
            data[i + 4] = dx;
            data[i + 5] = dy;
            data[i + 6] = a.Z - dx * a.X - dy * a.Y;
            if (quad.DepthPadding > 0)
            {
                Vector3 center = inverse * quad.Origin - eye;
                Vector4 near = projection * new Vector4(center.X, center.Y, center.Z + quad.DepthPadding, 1);
                Vector4 far = projection * new Vector4(center.X, center.Y, center.Z - quad.DepthPadding, 1);
                if (near.W > 0 && far.W > 0) data[i + 7] = Mathf.Abs(near.Z / near.W - far.Z / far.W);
            }
            count++;
        }
        int byteCount = Math.Max(32, count * 32);
        if (!_spriteBuffer.IsValid || _spriteCapacity < byteCount)
        {
            if (_spriteBuffer.IsValid) _rd.FreeRid(_spriteBuffer);
            _spriteBuffer = _rd.StorageBufferCreate((uint)byteCount);
            _spriteCapacity = byteCount;
        }
        if (count > 0)
        {
            byte[] bytes = new byte[byteCount];
            System.Buffer.BlockCopy(data, 0, bytes, 0, byteCount);
            _rd.BufferUpdate(_spriteBuffer, 0, (uint)byteCount, bytes);
        }
        var planes = new RDUniform { UniformType = RenderingDevice.UniformType.StorageBuffer, Binding = 7 };
        planes.AddId(_spriteBuffer);
        uniforms.Add(planes);
        return count;
    }

    private void BloomPass(Rid source, Rid destination, Vector2I size, int mode)
    {
        Dispatch(_bloomShader, _bloomPipeline, new Array<RDUniform> { SampleUniform(0, source), ImageUniform(1, destination) }, size,
            new float[] { size.X, size.Y, mode, Mathf.Max(.01f, Profile.Exposure), Mathf.Max(.1f, Profile.BloomThreshold), Mathf.Clamp(Profile.BloomFloor, 0, .2f), 0, 0 });
    }

    private static RDUniform ImageUniform(int binding, Rid texture)
    {
        var uniform = new RDUniform { UniformType = RenderingDevice.UniformType.Image, Binding = binding };
        uniform.AddId(texture);
        return uniform;
    }

    private RDUniform SampleUniform(int binding, Rid texture)
    {
        var uniform = new RDUniform { UniformType = RenderingDevice.UniformType.SamplerWithTexture, Binding = binding };
        uniform.AddId(_sampler);
        uniform.AddId(texture);
        return uniform;
    }

    private void Dispatch(Rid shader, Rid pipeline, Array<RDUniform> uniforms, Vector2I size, float[] constants)
    {
        using var ownedUniforms = (Godot.Collections.Array)uniforms;
        Rid set = UniformSetCacheRD.GetCache(shader, 0, uniforms);
        foreach (RDUniform uniform in uniforms) uniform.Dispose();
        if (!set.IsValid) return;
        byte[] bytes = new byte[constants.Length * sizeof(float)];
        System.Buffer.BlockCopy(constants, 0, bytes, 0, bytes.Length);
        long list = _rd.ComputeListBegin();
        _rd.ComputeListBindComputePipeline(list, pipeline);
        _rd.ComputeListBindUniformSet(list, set, 0);
        _rd.ComputeListSetPushConstant(list, bytes, (uint)bytes.Length);
        _rd.ComputeListDispatch(list, (uint)((size.X + 7) / 8), (uint)((size.Y + 7) / 8), 1);
        _rd.ComputeListEnd();
        _renderStatus = "已执行";
        // RenderingDevice inserts write/read barriers between these lists.
    }

    public void ReleaseGpuResources()
    {
        if (!_sampler.IsValid && _viewports.Count == 0) return;
        using var cleanup = _gpuCleanup;
        _gpuCleanup = null;
        if (!GodotObject.IsInstanceValid(cleanup) || !GodotObject.IsInstanceValid(_rd)) return;
        var owned = new System.Collections.Generic.List<Rid>(_copyPipelines.Values);
        owned.Add(_spriteBuffer);
        _spriteBuffer = default;
        owned.AddRange(new[] { _gradePipeline, _bloomPipeline, _filmPipeline, _gradeShader, _bloomShader, _filmShader, _copyShader, _sampler });
        _copyPipelines.Clear();
        WeakRef[] viewports = new WeakRef[_viewports.Count];
        _viewports.Values.CopyTo(viewports, 0);
        _viewports.Clear();
        StringName context = _context;
        _gradePipeline = _bloomPipeline = _filmPipeline = _gradeShader = _bloomShader = _filmShader = _sampler = default;
        _copyShader = default;
        _failed = false;
        cleanup.Set("device", _rd);
        cleanup.Set("context", context);
        // 属性保留原生数组；C# 包装器在入队前释放，避免终结器在退出后持有 GPU 缓冲。
        using (var nativeBuffers = new Godot.Collections.Array())
        {
            foreach (WeakRef weak in viewports)
            {
                // Shutdown can dispose weak wrappers before their owning effect.
                if (!GodotObject.IsInstanceValid(weak)) continue;
                using var reference = weak.GetRef();
                if (reference.AsGodotObject() is RenderSceneBuffersRD buffers)
                {
                    nativeBuffers.Add(buffers);
                    buffers.Dispose();
                }
                weak.Dispose();
            }
            cleanup.Set("buffers", nativeBuffers);
        }
        using (var nativeOwned = new Godot.Collections.Array())
        {
            foreach (Rid rid in owned) nativeOwned.Add(rid);
            cleanup.Set("owned", nativeOwned);
        }
        // GDScript 绑定自身保持回调存活，避开 C# 热重载时失效的托管委托。
        // 执行后清空数组，后续终结器不再持有 GPU 资源。
        cleanup.Call("schedule");
    }

    public override void _Notification(int what)
    {
        if (what == NotificationPredelete) ReleaseGpuResources();
    }

    // 在热重载保存托管字段之前清空 RIDs，避免恢复已释放的 shader / pipeline。
    public void OnBeforeSerialize()
    {
        ReleaseGpuResources();
    }
    public void OnAfterDeserialize()
    {
        // GPU 资源只属于旧托管实例；不得使用热重载恢复的 RID 数值。
        _gradePipeline = _bloomPipeline = _filmPipeline = _gradeShader = _bloomShader = _filmShader = _sampler = default;
        _copyShader = default;
        _copyPipelines.Clear();
        _viewports.Clear();
        _rd = null;
        _gpuCleanup = null;
        _spriteBuffer = default;
        _failed = false;
    }

    protected override void Dispose(bool disposing)
    {
        // C# 热重载会先释放托管实例，原生 Resource 此时仍被场景引用。
        if (disposing) ReleaseGpuResources();
        base.Dispose(disposing);
    }
}
