# 🎲 Unity Ludo

A complete, playable 4-player Ludo game built in **Unity 6 (6000.3.31f1)** by **Muhammad Rashid**.
Red vs Green vs Yellow vs Blue — play against the CPU or pass-and-play with friends on one device.

![Board preview](Screenshots/board-preview.png)

*Board preview render using the same layout and colours as the in-game board.*

## Features
- Full classic Ludo rules: roll a **6** to leave base, race around the 52-cell track,
  enter your colour's home column, and finish with an **exact roll**.
- **Capture** opponent pawns to send them back to base.
- **Safe (star) cells** — pawns there cannot be captured.
- **Extra turn** on rolling a 6, capturing, or bringing a pawn home.
  Three 6s in a row forfeits the turn.
- Each colour can be **Human or CPU** (toggle in-game) — 1–4 human players.
- Smart CPU: leaves base, captures, seeks safe cells, avoids danger, finishes pawns.
- Animated dice roll, hopping pawn movement, glowing movable pawns, sound effects.
- Responsive HUD that scales to phone and desktop screens.
- Everything (board, pawns, dice, UI) is generated in code — no external assets.

## How to play
1. Press **ROLL DICE** (or Space) on your turn.
2. Tap/click one of your glowing pawns to move it.
3. First player to bring all 4 pawns home wins.

## Project structure
- `Assets/Scripts/LudoGame.cs` — the whole game (rules, CPU, board, HUD).
- `Assets/Editor/BuildLudo.cs` — one-click scene setup + builds
  (`BuildLudo.BuildWindows`, `BuildLinux`, `BuildAndroid`).
- `Assets/Scenes/Main.unity` — main scene.

## Builds
- **Windows**: `Builds/Windows/UnityLudo.exe`
- **Linux**: `Builds/Linux/UnityLudo.x86_64`
- **Android**: `Builds/Android/UnityLudo.apk` (debug-signed, direct install; min Android 7.1)

Build from the editor via the `BuildLudo` menu methods, or batch mode:
```bash
Unity -batchmode -nographics -projectPath . -executeMethod BuildLudo.BuildWindows -quit
```

## Testing
- Built player logic self-test (`-autotest`): 30 full simulated CPU games plus
  rule checks (base needs 6, exact finish) — **passed**.
- Windows, Linux and Android builds compile with Unity 6000.3.31f1.
- Real-device play test (phone/PC) still recommended for final confirmation.

## Author
Muhammad Rashid — Unity Game Developer | Lab Instructor, University of South Asia
- GitHub: https://github.com/M-Rashid6264
- Portfolio: https://m-rashid6264.github.io/portfolio/
