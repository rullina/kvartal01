# Kvartal 01 migration to Unity

[Open the interactive board](unity-board.html), choose **Download raw file** and open the HTML in a browser. Drag the background to pan, zoom and click a card for current stage details.

## Workflow

```mermaid
flowchart LR
    Godot[Original Godot game] --> Gemini[Gemini analyzes the source]
    Gemini --> Check[Gemini checks and corrects its findings]
    Check -. If needed .-> Gemini
    Check --> Packet[Three result files]
    Packet --> Room[Codex ports room 203]
    Room --> Route[Playable route from menu to 203]
    Start[Codex checks cloud Unity in parallel] --> Cloud[Cloud build]
    Start --> PC[One PC session if needed]
```
