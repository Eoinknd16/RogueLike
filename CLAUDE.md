# Roguelike project

Unity 6 LTS (URP) 3D action roguelike for Steam, made solo by Eoin.

- **Read `docs/HANDOFF.md` first.** It holds the full design, the content cap and the stage 1 spec. The concept art is in `docs/concept/`.
- Current stage: **stage 1 (toy prototype with plain shapes).** Don't build anything from later stages unless asked.
- New ideas go in `docs/V2_IDEAS.md`, not into the game.
- All tunable numbers live in data assets, never in code.
- Gameplay code goes in `Assets/Game/`. Don't touch the Unity AI package's files.
- Unity batch mode can't run while the editor has the project open. Ask before running command-line builds or tests.
- Git commits are authored only as `Eoinknd16 <42419154+Eoinknd16@users.noreply.github.com>`. No Claude author, no Co-Authored-By or Claude-Session lines, no bot identities.
- Minimum-spec target is a GTX 1080 + i5 8600K at 60fps.
- After each change, tell Eoin exactly what to do in Unity to test it.
