# Cedar Station

This is my personal project. I want to make something unique, put a part of myself
into it, find my own voice as an author, and learn every side of making a game,
not just code.

## AI usage disclaimer

> **No AI-generated content.** Every model, texture, animation, sound, and line of text
> in the game is made by a human.

## What is it?

**Cedar Station** is a psychological thriller with stealth and puzzle mechanics,
in 3D low-poly with a PS2/Wii/Xbox 360-era look.

It tells the story of **Russell**, an anthropomorphic opossum who passes through
a small town in a region like the Pacific Northwest (inspired especially by Portland),
where he runs into frightening and mysterious events.

## Tech

| Purpose         | Name                            |
|-----------------|---------------------------------|
| Engine          | Unity **6000.6.4f1**            |
| Render Pipeline | URP                             |
| Packages        | Unity Input System, Cinemachine |
| Tools           | Rider, Blender, Anchorpoint     |

## Repository layout

| Path                     | Contents                                                     |
|--------------------------|--------------------------------------------------------------|
| `Game/`                  | Unity project (`Assets/`, `Packages/`, `ProjectSettings/`)   |
| `Game/Assets/Game/Code/` | Game code (`Core`, `General`, `Input`, `Gameplay`, `Editor`) |
| `Art/`                   | Source art (`.blend` files, textures, logo), stored in Git LFS |
| `Docs/Game_Design/`      | Game design docs                                             |
| `Docs/Tech/`             | Architecture, code style guide, how-tos, and the code diagram |
| `Docs/Milestones/`       | Milestone goals                                              |
| `AGENTS.md`              | Rules for AI coding agents that work in this repository      |

## What is in git and what is not

Rule of thumb: if a file is needed to build the game or to re-export an asset,
it goes in git. If it is only for inspiration or for showing the game, it stays
in local or cloud storage.

| In git                                       | Not in git (gitignored)                                   |
|----------------------------------------------|-----------------------------------------------------------|
| Unity project (`Game/`)                      | `PreProduction/References/` (other people's copyrighted work) |
| Source art (`Art/`, via Git LFS)             | `PreProduction/Concept/` (sketches and throwaway concepts, never shipped) |
| Docs (`Docs/`)                               | `Marketing/` (screenshots, progress shots, promo material) |
| `README.md`, `AGENTS.md`                     | Prototypes and experiments                                |
| `.gitignore`, `.gitattributes`               | Unity output: `Library/`, `Temp/`, `Logs/`, `obj/`, `Build/`, `UserSettings/`, `*.csproj`, `*.sln` |

Binary files (`.png`, `.psd`, `.tga`, `.exr`, `.blend`, `.fbx`, `.wav`, `.asset`)
are stored with Git LFS. Anchorpoint is the git client for art files.
