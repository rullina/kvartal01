"""Check the first-run log filter against archived and current bootstrap messages."""
from pathlib import Path
import re
import unittest


class FirstRunLogTests(unittest.TestCase):
    def test_bootstrap_filter(self):
        # The filter uses the common subset of Select-String and Python regex syntax.
        script = Path(__file__).with_name("First-Run.ps1").read_text(encoding="utf-8-sig")
        function = script.split("function Get-UnityProblems", 1)[1].split("\n}", 1)[0]
        pattern = re.search(r"\$pat = '([^']+)'", function)
        self.assertIsNotNone(pattern)
        problems = re.compile(pattern[1], re.IGNORECASE)
        for text in (
            "сбой: error", "пакет конвейера не подключён", "нет типа Renderer",
            "не удалось создать Asset", "нет свойства renderingMode",
            "failed: error", "missing render pipeline package", "missing renderer type Renderer",
            "failed to create Asset", "missing writable enum property renderingMode",
        ):
            with self.subTest(text=text):
                self.assertRegex("KVARTAL-BOOT: " + text, problems)
        for line in (
            "KVARTAL-BOOT: OK", "KVARTAL-BOOT: keeping current pipeline (URP)",
            "KVARTAL-BOOT: Player settings: Linear", "KVARTAL-BENCH: missing renderer type",
        ):
            with self.subTest(line=line):
                self.assertNotRegex(line, problems)


if __name__ == "__main__":
    unittest.main()
