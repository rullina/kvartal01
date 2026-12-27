"""Write double-click launchers and a Russian test list next to the lab player."""
from pathlib import Path
import sys

# file name, player arguments, Russian description for the owner
ITEMS = [
    ("01-game", "", "Обычная игра. WASD, Shift, пробел, Ctrl. E: сесть в Ниву и выйти, C: камера, R: поставить на колёса. "
                    "1/2/3: пистолет, автомат, нож, R: перезарядка. G/T/H: Ярик. F7: кадры. Esc: пауза и рестарт."),
    ("02-trial-dusk", "-kvTrial dusk", "Сумерки. F8 у Нивы и у входа в школу. Видно ли дверь и цель так же, как днём?"),
    ("03-trial-parking", "-kvTrial parking", "Парковка. Сесть (E), заехать в жёлтое место, тормоз пробелом, постоять секунду."),
    ("04-trial-aim", "-kvTrial aim", "Меткость. 1 или 2, стрелять по оранжевой пластине: верх, низ, верх, низ."),
    ("05-trial-guide", "-kvTrial guide", "G: идти за Яриком в кабинет 203, по сигналу T и вернуть его к Ниве за 30 секунд."),
    ("06-trial-sight", "-kvTrial sight", "Сесть и выйти из Нивы, показаться офицеру, спрятаться за укрытием на 2 секунды."),
    ("07-trial-search", "-kvTrial search", "Выйти из Нивы, выстрелить, показаться и тихо уйти за Нивой. Ищет ли офицер, где видел вас?"),
    ("08-mannequin", "-kvReactionDemo", "Манекен и реакция на удар. 1/2/3: вид, пробел или F: удар, R: сброс, Enter: повтор."),
    ("09-officer-balance", "-kvOfficerLab", "Офицер и равновесие. 1/2: вариант, пробел: запуск, R: повтор, B: блок, T: замедление, C: вид."),
    ("10-fist-fight", "-kvDuel", "Драка. Мышь: удары, E: нога, F/C: защита, пробел: шаг, R: сброс, Esc: настройки."),
    ("11-two-fighters", "-kvDuo", "Два бойца во дворе: ARSA и Open Delirium++. Кнопки на панели: выстрел, удар, машина, смена сторон."),
    ("12-three-trials", "-kvI13", "1: дуэль, 2: пистолет на ходу, 3: Нива. Tab: сменить физику, B: сброс."),
    ("13-enemy-brain", "-kvBrainLab", "Мозг врагов (черновик на условных телах). Кнопки Pause, Step, Restart. Это цифры и полоски, не бой."),
]


def main(folder):
    folder = Path(folder)
    if not (folder / "Kvartal01.exe").is_file():
        raise SystemExit(f"No player in {folder}")
    for name, args, _ in ITEMS:
        command = f'@start "" "%~dp0Kvartal01.exe" {args}'.rstrip()
        (folder / f"{name}.bat").write_bytes(f"{command}\r\n".encode("ascii"))
    lines = ["Тестовая сборка Kvartal 01. Распакуйте весь ZIP и запускайте .bat двойным щелчком.",
             "Alt+F4 закрывает игру. Тексты в игре на английском.", ""]
    for name, _, text in ITEMS:
        lines += [f"{name}.bat", f"    {text}", ""]
    (folder / "README-RU.txt").write_text("\r\n".join(lines), encoding="utf-8-sig", newline="")


if __name__ == "__main__":
    main(sys.argv[1])
