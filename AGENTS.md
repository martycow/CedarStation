---
category: tech
owner: marty
created_at: 2026-12-01
last_verified: 2026-12-13
source_of_truth: what an AI agent must know before it works in this repository
guard: none
---

# AGENTS.md

**Cedar Station** is an indie 3D stealth/puzzle psychological thriller. You play Russell, a nervous opossum who investigates a missing deer. Built in Unity **6000.6.4f1** with URP. Current goal: the vertical slice (`Docs/Milestones/VerticalSlice.md`).

## Layout

| Path                                                            | Contents                                                                                                         |
|-----------------------------------------------------------------|------------------------------------------------------------------------------------------------------------------|
| `Game/`                                                         | Unity project (open this folder in Unity; solution is `Game/Game.sln`)                                           |
| `Game/Assets/Game/Code/`                                        | All game C# code                                                                                                 |
| `Game/Assets/Game/Scenes/`                                      | `Application.unity` (boot), `MainMenu.unity`, `Gameplay.unity`, `Levels/`                                        |
| `Game/Assets/Game/Resources/Levels/`                            | Level prefabs (`Level_Test_*.prefab`)                                                                            |
| `Game/Assets/Game/Settings/`                                    | ScriptableObject settings (`Settings_*`, `Storage_Level`), URP assets                                            |
| `Game/Assets/Game/Russell/`                                     | Main character animator, avatar masks, models, textures                                                          |
| `Game/Assets/LowlyPoly`, `TextMesh Pro`, `Adaptive Performance` | Third-party assets. Don't edit them.                                                                             |
| `Art/`                                                          | Source art in Git LFS: `Characters/<Name>/Blender/` (`.blend`), `Characters/<Name>/Textures/`, `Logo/`           |
| `Docs/Game_Design/`                                             | Design docs (`Russell.md`, `Player_Controller.md`, `Gameplay_Brainstorm.md`)                                     |
| `Docs/Tech/`                                                    | `Code_Style_Guide.md`, `Architecture.md`, `How_To.md`, `Triggers.md`, and the diagram `Code_Design_Graph.drawio` |
| `Docs/Milestones/`                                              | Milestone goals (`VerticalSlice.md`)                                                                             |
| `.gitignore`, `.gitattributes`                                  | Ignore rules and the Git LFS patterns                                                                            |

`PreProduction/` (`References/`, `Concept/`) and `Marketing/` are local-only and gitignored. A cloud agent does not see them. `.claude/` and `.cedarhub/` are also gitignored.

## Code architecture

Assemblies (`.asmdef`). Each one's root namespace matches its name:

- `Game.General`: shared utilities with no references. Contains `CedarLogger`/`LogTag`, `EventBus`/`IGameEvent`, `IInitializable`, `[Inject]`, `[AutoAssign]`, `MonoSingleton`, `Const`, serialization helpers, and volumes.
- `Game.Core`: the custom DI container (`CedarContainer`, `CedarContainerBuilder`, `DependencyLifetime`).
- `Game.Input`: Input System wrapper. Contains `InputManager` plus the state classes `GameplayInputState`, `MenuInputState`, and `NoControlState`. `InputActions.cs` is generated.
- `Game.Gameplay`: scopes, `GameManager`, player, characters, levels, saves, and camera (Cinemachine).
- `Editor`: editor tooling, such as `CharacterModelImporter`, which auto-configures imported models whose path contains `Character_`.

Boot flow: `ApplicationScope` runs in `Application.unity`. It builds the root container (logger, EventBus, input) and then loads `Gameplay.unity`. `GameplayScope` builds a child container (player, save, level, camera, GameManager).

Conventions:

- Register services in the relevant scope's `CreateBuilder` with `builder.Register<T>()`, `Register<IFoo, Foo>()`, or `RegisterInstance(x)`. Prefer plain C# classes with constructor injection.
- MonoBehaviours in a scene get dependencies through a method marked `[Inject]`.
- Logging goes through `CedarLogger` with a `LogTag`, using `Info`, `Warn`, `Error`, or `Success`. Add a new `LogTag` value for each new system. Don't call `Debug.Log` directly.
- Systems talk to each other through `EventBus.Publish/Subscribe` with `IGameEvent` structs or classes.
- Style: `sealed` classes, `_camelCase` private fields, `[SerializeField] private` for inspector fields, and 4-space indent with braces on new lines.

Before you write or change C# code, read `Docs/Tech/Code_Style_Guide.md` and obey it. Its section 15 lists the choices for cases where the old code is not consistent. For the steps to add a service, event, view, level, or input action, read `Docs/Tech/How_To.md`. For how the systems connect, read `Docs/Tech/Architecture.md`. When you change the structure of the code, update these documents and the diagram in the same change.

## Working rules

- Always keep `.meta` files with their assets. When you create, move, or delete an asset, do the same to its `.meta` file. Never hand-edit GUIDs.
- Git LFS tracks binaries (`.png`, `.fbx`, `.blend`, `.psd`, `.tga`, `.wav`, `.exr`, and `.asset`). Don't try to read or diff them as text.
- Unity generates `Library/`, `Temp/`, `Logs/`, `obj/`, `UserSettings/`, `*.csproj`, and `*.sln`. Never edit or commit them.
- Avoid hand-editing `.unity`, `.prefab`, and `.mat` YAML unless the change is trivial. Prefer making the change in Unity.
- The project has no automated tests yet. Unity Test Framework is installed. Verify changes by compiling in Unity or Rider.
- Anchorpoint is also used for source control and asset versioning (`CedarStation.approj`, `.ap/`, `com.anchorpoint.sourcecontrol`).

## What belongs in git

The repository is **public**. Rule of thumb: if a file is needed to build the game or to re-export an asset, it goes in git. If it is only for inspiration or for showing the game, it stays out.

| In git                                                                   | Not in git                                                                                                      |
|--------------------------------------------------------------------------|-----------------------------------------------------------------------------------------------------------------|
| Unity project: `Game/Assets/`, `Game/Packages/`, `Game/ProjectSettings/` | `PreProduction/References/`: other people's copyrighted work                                                    |
| Source art in `Art/` (Git LFS)                                           | `PreProduction/Concept/`: sketches and throwaway concepts, including AI-made ones                               |
| `Docs/`: keep the docs in git so that cloud agents can read them         | `Marketing/`: screenshots, progress shots, promo material                                                       |
| `README.md`, `AGENTS.md`, `.gitignore`, `.gitattributes`                 | Prototypes and experiments                                                                                      |
|                                                                          | Unity output: `Library/`, `Temp/`, `Logs/`, `obj/`, `Build/`, `UserSettings/`, `*.csproj`, `*.sln`, `.DS_Store` |

- Never `git add` a file from a gitignored folder, and never use `git add -f`. If a new top-level folder appears, ask the owner if it belongs in git before you stage it.
- If a file was committed by mistake, untrack it with `git rm -r --cached <path>` and add the path to `.gitignore`. Don't rewrite history unless the owner asks.
- No AI-generated content goes into the game or into `Art/` (see `README.md`). Nothing from `PreProduction/Concept/AI/` is copied into `Game/` or `Art/`.
- A new binary file type needs a Git LFS pattern in `.gitattributes` before the first commit of such a file.

## Rules for this file

- `AGENTS.md` is committed and public. Don't put secrets, tokens, absolute paths from a personal machine, or personal notes in it.
- Personal or machine-specific notes go in `AGENTS.local.md` or `CLAUDE.local.md`. These files must stay gitignored.
- When the folder layout changes, update the tables in this file and in `README.md` in the same change.
