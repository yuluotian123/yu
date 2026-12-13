---
name: yu-godot-project
description: Work effectively in the yu Godot C# repository. Use when Codex is modifying or explaining this project's GameObject/Component EC framework, gameplay, resources, FSM, UI, missions, AI, generated config, build setup, or Godot/C# code under scripts, assets, project.godot, or yu.csproj.
---

# Yu Godot Project

## Overview

Use this skill to get oriented in the yu Godot.NET project before changing code. Prefer existing project patterns, module boundaries, and Godot C# conventions over introducing new structure.

## Entity-Component Architecture

- This project's gameplay uses an entity-component (EC) framework. Keep behavior in `Component2D` or `Component3D` resources attached to `GameObject2D` or `GameObject3D` hosts.
- Do not implement gameplay, presentation synchronization, platform behavior, or camera control as standalone scripts inheriting directly from `Node`, `Node2D`, `Node3D`, `Camera3D`, or physics bodies. Use components to control those native child nodes. Preserve the EC structure during 2D/3D migrations.
- SpaceLevel uses native 3D physics with 2D sprite artwork. Keep SideView and Free3D as movement constraints on the same Component3D implementation; do not restore the former 2D-to-3D projection bridge.
- Before changing a host, component, or gameplay scene, read [EC framework](../../../docs/architecture/ec-framework.md) for lifecycle, ordering, ownership, and scene wiring.
- This rule concerns gameplay behavior. Existing framework infrastructure, editor plugins, test runners, and UI framework classes may retain their required Godot/framework bases.

## Asset Layout

Put game art under one type-first tree; use domain subfolders such as town, environment, weather, rendering, sprites, and ui within each type.

| Directory | Contents |
| --- | --- |
| `assets/shaders/` | `.gdshader`, `.gdshaderinc`, and rendering `.glsl`; includes use the same tree. |
| `assets/materials/` | Reusable ShaderMaterial / StandardMaterial3D `.tres` files. |
| `assets/textures/` | PNG/SVG textures, sprite atlases and source artwork, concept references, and Texture3D LUT `.res` files. |
| `assets/models/` | GLB/FBX sources and saved Mesh `.res` files. |
| `assets/scenes/` | `.tscn` scenes, grouped by town, environment, ui, etc. |
| `assets/resources/` | Non-material definitions: Environment, Sky/Compositor profiles, CameraAttributes, SpriteFrames, timelines, abilities, graphs, camera and framework settings, and art metadata. |

- Classify `.tres` / `.res` by resource type, not extension alone. Scene-local inline subresources may stay in scenes. Do not create feature folders that mix shaders, textures, models, and documentation again.
- Move `.uid` and `.import` sidecars with their source, preserving UIDs and import options. Update serialized references, shader includes, C#/GDScript dynamic load paths, and tooling output paths. Respect relative texture URIs in imported models.
- Keep all project, module, art, rendering, and addon documentation under `docs/`, indexed by `docs/README.md`. Preserve license texts in `docs/licenses/`. This SKILL.md is the tool discovery entry point; supporting guides live in `docs/architecture/`.
- Put disposable captures, logs, and probes under ignored `.godot/<task>/`, not the root or `assets/`. Preserve engine-managed import/build caches and useful source artwork. Recoverable worktree archives belong in ignored `archives/worktrees/`.
- After a migration, rescan/reimport assets and verify references, resource loading, and affected runtime scenes; a C# build alone does not validate Godot paths.

## Workflow

- 涉及主角设定、外观、动作或玩法的任务，先阅读[主角档案](../../../docs/characters/protagonist.md)及其中的新需求。绘制静态主角时，优先使用用户本次指定的原画，默认对照[项目主角原画](../../../assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/sources/maincharacter-optimized-v2.png)。画风与造型依照 `generate-pixel-block-characters`。
- 修改静态设定时，同步受影响的设定图和文字。修改动作资源或玩法时，再同步相应动作预览、参数与改动记录。保留用户未处理的原始需求。主角当前仅使用大剑。跳跃文档只保留完整动作。

- Start by searching with `rg` and reading the nearby implementation before editing.
- Load `../../../docs/architecture/project.md` when you need the project layout, build targets, namespaces, or subsystem entry points.
- Load `../../../docs/architecture/coding-patterns.md` when adding or changing C# code, Godot nodes/resources, generated config, or framework integrations.
- Keep framework code under `Framework` boundaries and gameplay code under `GameLogic` unless existing code shows a more specific pattern.
- Reuse existing modules and helpers before adding new services or abstractions.
- After code changes, run `dotnet build yu.csproj` from the repository root when feasible.

## Editing Guidance

- Do not hand-edit generated config files under `scripts/generated/config`; extend behavior outside generated output.
- Preserve Godot resource paths and serialized exported members unless the task explicitly requires migration.
- Keep comments concise and useful. The project already contains a mix of Chinese and English comments; follow nearby file style.
- For tests or smoke checks, use the maintained validators under `scripts/tools/weather/` and `scripts/tools/rendering/`, plus project-local build commands.
