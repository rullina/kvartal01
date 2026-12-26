"""Check PM scene detection without starting the player or sending input."""
from io import StringIO
import unittest
from unittest.mock import patch

from check_input import Player


class ResetTest(unittest.TestCase):
    @patch.object(Player, "xdo")
    def test_wait_for_selected_engine_scene_and_draw(self, xdo):
        for engine, other in (("ARSA", "Open Delirium++"), ("Open Delirium++", "ARSA")):
            for title in ("PM on the move", "ПМ на ходу"):
                with self.subTest(engine=engine, title=title):
                    log = StringIO(
                        f"I13 START {other} {title} repeat=False\n"
                        f"I13 START {engine} Niva repeat=False\n"
                        f"I13 START {engine} {title}ment repeat=False\n"
                        "I13 PM TICK drawn=True tick=1\n"
                        f"I13 START {engine} {title} repeat=False\n"
                        "I13 PM TICK drawn=False tick=2\n"
                        "I13 PM TICK drawn=True tick=3\n"
                    )
                    player = Player(log, "test")
                    player.reset("b", engine)
                    self.assertEqual(player.tick["tick"], "3")
                    xdo.assert_called_with("keyup", "b")


if __name__ == "__main__":
    unittest.main()
