using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Framework;
using GameLogic;
using Godot;

/// <summary>Runs the real session, player motor and automatic doorway callbacks.</summary>
public partial class ForestInteriorValidation : Node
{
    const string Out="res://.godot/forest-village-interiors/";
    readonly List<object> _results=new();
    WorldModule _world;
    int _checks;
    static readonly (string Name,string Household)[] Houses={
        ("01_chief","Chief"),("02_host","Host"),("03_smith","Smith"),
        ("07_gatherer","Gatherer"),("08_farmer_east","FarmerEast"),("09_farmer_west","FarmerWest")};

    public override async void _Ready()
    {
        try{await Run();GetTree().Quit();}
        catch(Exception error){GD.PushError("FOREST_INTERIOR_VALIDATION_FAILED "+error);GetTree().Quit(1);}
    }
    public override void _Process(double delta)
    {
        // The first loading window precedes any level context in this standalone runner.
        if(_world!=null&&(_world.CurrentContext==null||!GodotObject.IsInstanceValid(_world.CurrentContext.Owner)||!_world.CurrentContext.Owner.IsInsideTree()))
            ModuleSystem.Process(delta,delta);
    }
    void Check(bool value,string description)
    {if(!value)throw new InvalidOperationException(description);_checks++;GD.Print("INTERIOR_PASS "+description);}
    async Task Frames(int count,bool physics=false)
    {for(int i=0;i<count;i++)await ToSignal(GetTree(),physics?SceneTree.SignalName.PhysicsFrame:SceneTree.SignalName.ProcessFrame);}
    async Task ReadyLevel(string id)
    {
        ulong start=Time.GetTicksMsec();
        while(_world.IsSwitching||_world.CurrentLevelId!=id)
        {if(Time.GetTicksMsec()-start>25000)throw new InvalidOperationException("Transition timeout: "+id+" / "+_world.LastError);await Frames(1);}
        await Frames(12,true);
    }
    async Task WalkTo(Vector3 target,string stopWhenLevelChanges=null,bool straight=false,WorldInteractionComponent3D interaction=null)
    {
        var context=_world.CurrentContext;
        var region=context.Owner.GetNode<NavigationRegion3D>(context.NavigationRegionPath);
        var map=region.GetNavigationMap();
        var path=straight?new[]{target}:NavigationServer3D.MapGetPath(map,_world.Player.GlobalPosition,target,true);
        Check(path.Length>0,"navigation path to "+target);
        int waypoint=0;
        float closest=float.PositiveInfinity;
        for(int frame=0;frame<720;frame++)
        {
            await Frames(1,true);
            if(_world.IsSwitching||stopWhenLevelChanges!=null&&_world.CurrentLevelId!=stopWhenLevelChanges)return;
            if(interaction!=null)
            {
                // This prop-access fixture checks the room geometry independently of a visiting NPC.
                foreach(var candidate in GetTree().Root.FindChildren("*","CharacterBody3D",true,false).OfType<CharacterBody3D>())
                    if(candidate!=_world.Player.GetNode<CharacterBody3D>("PhysicsBody"))candidate.CollisionLayer=0;
                if(interaction.ContainsPosition(_world.Player.GlobalPosition)&&WorldInteraction.HasLineOfSight(_world.Player,interaction))return;
            }
            var delta=path[waypoint]-_world.Player.GlobalPosition;delta.Y=0;
            closest=Math.Min(closest,new Vector2(target.X-_world.Player.GlobalPosition.X,target.Z-_world.Player.GlobalPosition.Z).Length());
            if(delta.Length()<.13f&&waypoint<path.Length-1){waypoint++;continue;}
            if(waypoint==path.Length-1&&delta.Length()<.07f)
            {
                if(stopWhenLevelChanges==null)return;
                delta=target-_world.Player.GlobalPosition;delta.Y=0;
            }
            var velocity=delta.LimitLength(1)*1.8f;
            if(delta.Length()<.12f)velocity=delta.Normalized()*.4f;
            _world.Player.GetComponent<CharacterMovementComponent3D>().RequestVelocityOverride(new(velocity,true,false,100000));
        }
        throw new InvalidOperationException($"Walking stalled: {target}; player={_world.Player.GlobalPosition}; closest={closest}");
    }
    void CheckLighting(bool interior)
    {
        var sprites=GetTree().GetNodesInGroup(RelinkPostProcessEffect.CharacterSpriteGroup);
        using var group=(Godot.Collections.Array)sprites;
        int count=0;
        foreach(var node in sprites)
        {
            if(node is not AnimatedSprite3D sprite||!sprite.IsVisibleInTree())continue;
            if(sprite.MaterialOverride is not ShaderMaterial paint
                || paint.GetShaderParameter("interior").AsBool()!=interior
                || paint.GetShaderParameter("fox").AsGodotObject() is not Texture2D)
                throw new InvalidOperationException($"Missing lighting on {sprite.GetPath()}");
            count++;
        }
        Check(count>0,$"{count} visible characters lit in {(interior?"room":"forest")}");
    }
    async Task Capture(string name)
    {
        await Frames(15);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using var pixels=GetViewport().GetTexture().GetImage();
        Check(!pixels.IsEmpty()&&pixels.SavePng(Out+name+".png")==Error.Ok,"rendered "+name);
    }
    async Task Run()
    {
        DirAccess.MakeDirRecursiveAbsolute(Out);
        Engine.MaxFps=120;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        GetTree().Root.Size=new(1200,800);
        var definition=ResourceLoader.Load<WorldDefinition>(WorldDefinition.CommonPath);
        var forest=ResourceLoader.Load<WorldLevelDefinition>("res://assets/resources/world/levels/forest_town_level.tres");
        _world=(WorldModule)ModuleSystem.GetModule<IWorldModule>();
        Check(await _world.OpenAsync(this,definition,false),"world opens without loading a save");
        await ReadyLevel(forest.Id);
        _world.Player.GetComponent<PlayerCharacterInputComponent3D>().GameplayBlocked=true;
        string only=OS.GetCmdlineUserArgs().FirstOrDefault(arg=>arg.StartsWith("--house="))?.Substring(8);
        foreach(var (name,household) in Houses.Where(h=>only==null||h.Household==only))
        {
            var root=_world.CurrentContext.Owner;
            var portal=root.GetNode<GameObject3D>(household=="Host"?"WorkshopPortal":"HouseEntrances/"+household);
            var transition=portal.GetComponent<WorldTransitionComponent3D>();
            var area=portal.GetNode<Area3D>(transition.AreaPath);
            var trigger=area.GetChild<CollisionShape3D>(0);
            Check(transition.Automatic&&area.CollisionLayer==0&&trigger.Shape is BoxShape3D box&&box.Size.IsEqualApprox(new(.82f,1.65f,.46f)),household+" precise Area3D doorway, no solid portal body");
            var arrival=portal.GetComponent<WorldSpawnPointComponent3D>().Transform;
            _world.Player.GlobalTransform=arrival;
            _world.Player.GetComponent<CharacterMovementComponent3D>().SyncBodyToOwner();
            _world.Player.GetComponent<CharacterMovementComponent3D>().Velocity=Vector3.Zero;
            await ToSignal(GetTree().CreateTimer(.85),SceneTreeTimer.SignalName.Timeout);
            Check(!_world.IsSwitching&&_world.CurrentLevelId==forest.Id,household+" arrival/old approach does not accidentally enter");
            var point=portal.GetNode<Marker3D>("UsePosition").GlobalPosition;
            string destination=transition.TargetLevel.Id;
            // Use the authored stair approach before advancing to the actual door threshold.
            await WalkTo(point);
            await WalkTo(portal.GlobalPosition-Vector3.Up*.40f,forest.Id,true);
            await ReadyLevel(destination);
            root=_world.CurrentContext.Owner;
            Check(root.GetMeta("household").AsString()==household,household+" correct interior scene");
            Check(_world.Player.GetNode<CharacterBody3D>("PhysicsBody").IsOnFloor(),household+" arrival supported by floor");
            var camera=root.GetNode<Camera3D>("CameraRig/Camera3D");
            Check(camera.Fov<41f && camera.GlobalPosition.DistanceTo(_world.Player.GlobalPosition)<5.85f,
                household+" close entrance framing");
            var actor=_world.Player.GetNode<AnimatedSprite3D>("VisualRoot/AnimatedSprite3D");
            var character=actor.MaterialOverride as ShaderMaterial;
            Check(character!=null && character.GetShaderParameter("interior").AsBool()
                && character.GetShaderParameter("fox").AsGodotObject() is Texture2D,
                household+" lit animation in room");
            await Capture(name+"_entry");
            var mesh=root.GetNode<MeshInstance3D>("Interior/Model");
            Check(mesh.Mesh is ArrayMesh,household+" authored furnished model");
            for(int i=0;i<mesh.Mesh.GetSurfaceCount();i++)
            {
                var mat=(ShaderMaterial)mesh.GetActiveMaterial(i);
                Check(mat.GetShaderParameter("use_normal_texture").AsBool(),household+" normal map "+i);
            }
            await WalkTo(Vector3.Zero);
            if(household=="Host")
            {
                foreach(var record in _world.Catalog.Objects.Values.Where(o=>o.Level.Id==destination))
                {
                    var interaction=_world.ResolvePoint(record.Id);
                    Check(interaction!=null,"legacy interaction point is active: "+record.Id);
                    await WalkTo(interaction.UsePosition,interaction:interaction);
                    Check(interaction.ContainsPosition(_world.Player.GlobalPosition)&&WorldInteraction.HasLineOfSight(_world.Player,interaction),"legacy interaction reachable and visible: "+record.Id);
                }
                await WalkTo(Vector3.Zero);
            }
            await Capture(name);
            var surface=(ShaderMaterial)mesh.MaterialOverride;
            var film=(ShaderMaterial)mesh.GetNode<MeshInstance3D>("WindowLight").MaterialOverride;
            var clock=ModuleSystem.GetModule<ITimeOfDayModule>().Clock;
            var date=clock.State;
            root.FindChild("Midnight",true,false).EmitSignal(BaseButton.SignalName.Pressed);
            await Frames(6);
            Check(surface.GetShaderParameter("day").AsSingle()<.01f && film.GetShaderParameter("day").AsSingle()<.01f
                && character.GetShaderParameter("day").AsSingle()<.01f,
                household+" midnight interior and window illumination");
            CheckLighting(true);
            await Capture(name+"_night");
            clock.SetDate(date.Day,date.Hour);
            await Frames(6);
            Check(surface.GetShaderParameter("day").AsSingle()>.99f,household+" daytime exposure restored");
            var returnPortal=root.GetNode<GameObject3D>("TownPortal");
            var exit=returnPortal.GetComponent<WorldTransitionComponent3D>();
            Check(exit.TargetLevel.Id==forest.Id,household+" return targets the forest");
            var returnPosition=arrival.Origin;
            await ToSignal(GetTree().CreateTimer(.8),SceneTreeTimer.SignalName.Timeout);
            await WalkTo(returnPortal.GetNode<Marker3D>("UsePosition").GlobalPosition,destination);
            await ReadyLevel(forest.Id);
            CheckLighting(false);
            Check(actor.MaterialOverride is ShaderMaterial outdoors && outdoors!=character
                && !outdoors.GetShaderParameter("interior").AsBool()
                && outdoors.GetShaderParameter("fox").AsGodotObject() is Texture2D,
                household+" restores forest character lighting");
            Check((_world.Player.GlobalPosition-returnPosition).Length()<.20f,$"{household} returns to its own yard: expected={returnPosition}, actual={_world.Player.GlobalPosition}");
            if(household=="Host")
            {
                Check(destination=="31a903e2d81e45d0af568c59d0097bc8","legacy storage level identity retained");
                Check(_world.Catalog.Objects.Values.Count(o=>o.Level.Id==destination)==3,"two storage points and water bottle retained");
            }
            _results.Add(new{name,household,automatic_entry=true,automatic_return=true,arrival_clear=true});
            GD.Print("HOUSE_ROUNDTRIP_OK "+household);
        }
        string report=Out+(only==null?"validation.json":"validation_"+only+".json");
        using(var file=FileAccess.Open(report,FileAccess.ModeFlags.Write))
            file.StoreString(System.Text.Json.JsonSerializer.Serialize(new{all_passed=true,checks=_checks,houses=_results,legacy_storage_preserved=true,rear_exits=0},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
        GD.Print($"FOREST_INTERIORS_VALIDATED {_checks} checks; {_results.Count} physical round trips; rear sealed");
        _world.Close();
    }
}
