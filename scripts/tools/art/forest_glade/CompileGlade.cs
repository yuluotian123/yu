#if TOOLS
using GameLogic;
using Godot;

[Tool]
public partial class CompileGlade : SceneTree
{
    public override void _Initialize()
    {
        WorldAuthoringCompiler.Compile(ResourceLoader.Load<WorldLevelDefinition>(
            "res://assets/resources/world/levels/forest_town_level.tres"));
        GD.Print("Forest village catalog compiled.");
        Quit();
    }
}
#endif
