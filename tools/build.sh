#!/bin/sh
# Сборка и скриншот (облако). Godot 4.6.2 в /usr/local/bin/godot, шаблоны в ~/.local/share/godot/export_templates/4.6.2.stable/
# Скриншот через программный Vulkan (lavapipe): apt install mesa-vulkan-drivers xvfb
set -e
cd "$(dirname "$0")/.."
godot --headless --path . --import
export VK_ICD_FILENAMES=/usr/share/vulkan/icd.d/lvp_icd.json
xvfb-run -a -s "-screen 0 1600x900x24" godot --path . --audio-driver Dummy -- --shot=/tmp/shot.png --frames=40 --nomouse
mkdir -p builds/windows
godot --headless --path . --export-release "Windows" builds/windows/Kvartal01.exe
