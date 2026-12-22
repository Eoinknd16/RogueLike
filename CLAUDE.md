# Roguelike project

Unity 6 LTS (URP) 3D action roguelike for Steam, made solo by Eoin.

- **Read `docs/HANDOFF.md` first.** It holds the full design, the content cap and the stage 1 spec. The concept art is in `docs/concept/`.
- **Main track: the campaign** (`docs/Living_Arsenal_Campaign.pdf`, decided 2026-12-22; see HANDOFF section 0). Follow its milestone order. Don't build later milestones unless asked.
- The roguelike is now the separate **Survival** mode. Keep it working, and never let campaign power leak into it. Its stage 1 rules and 12-family cap apply to Survival only.
- Co-op is solo-first but net-ready: campaign state lives in plain records with stable IDs and changes only through `CampaignSession`. Networking, when it comes, is Netcode for GameObjects plus Steam P2P.
- New ideas go in `docs/V2_IDEAS.md`, not into the game.
- All tunable numbers live in data assets, never in code.
- Gameplay code goes in `Assets/Game/`. Don't touch the Unity AI package's files.
- Unity batch mode can't run while the editor has the project open. Ask before running command-line builds or tests.
- Git commits are authored only as `Eoinknd16 <42419154+Eoinknd16@users.noreply.github.com>`. No Claude author, no Co-Authored-By or Claude-Session lines, no bot identities.
- Minimum-spec target is a GTX 1080 + i5 8600K at 60fps.
- After each change, tell Eoin exactly what to do in Unity to test it.
