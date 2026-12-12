import struct
import unittest
import zlib

import check_screenshot


def png(width, height, odd_pixel=False, bands=()):
    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))

    rows = [bytearray(b"\x00" + b"\x10\x20\x30" * width) for _ in range(height)]
    for row, colour in enumerate(bands):
        rows[row] = bytearray(b"\x00" + colour.to_bytes(3, "big") * width)
    if odd_pixel:
        rows[-1][-3:] = b"\xff\xff\xff"
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(b"".join(rows))) + chunk(b"IEND", b""))


class ScreenshotCheckTests(unittest.TestCase):
    def test_DLV_011_accepts_a_non_blank_layout_sized_png(self):
        self.assertIsNone(check_screenshot.problem(png(1280, 720, odd_pixel=True)))

    def test_DLV_011_accepts_a_retina_multiple(self):
        self.assertIsNone(check_screenshot.problem(png(2560, 1440, odd_pixel=True)))

    def test_DLV_011_rejects_a_blank_png(self):
        self.assertIn("blank", check_screenshot.problem(png(1280, 720)))

    def test_DLV_011_rejects_the_wrong_size(self):
        self.assertIn("size", check_screenshot.problem(png(1920, 1080, odd_pixel=True)))

    def test_DLV_011_rejects_something_that_is_not_a_png(self):
        self.assertEqual("not a PNG", check_screenshot.problem(b"nope"))

    def test_SCR_017_rejects_a_screen_without_the_bars_and_palette(self):
        self.assertIn("expected", check_screenshot.frame_problem(png(1280, 720, odd_pixel=True)))

    def test_SCR_007_rejects_a_screen_without_the_result_forms_frame(self):
        blank = png(1280, 720, odd_pixel=True)
        self.assertIn("expected", check_screenshot.frame_problem(blank, check_screenshot.RESULT_POINTS))

    def test_FOW_011_accepts_a_battle_picture_showing_both_sides_and_both_covers(self):
        colours = check_screenshot.BATTLE_COLOURS.values()
        self.assertIsNone(check_screenshot.battle_problem(png(1280, 720, bands=tuple(colours))))

    def test_FOW_011_rejects_a_battle_picture_without_the_enemy(self):
        colours = [c for n, c in check_screenshot.BATTLE_COLOURS.items() if n != "enemy Units"]
        self.assertIn("enemy Units", check_screenshot.battle_problem(png(1280, 720, bands=tuple(colours))))

    def test_PCH_001_rejects_a_third_person_picture_without_the_aim_line(self):
        wanted = check_screenshot.OFFICER_COLOURS
        self.assertIsNone(check_screenshot.battle_problem(png(1280, 720, bands=tuple(wanted.values())), tuple(wanted)))
        without = tuple(c for n, c in wanted.items() if n != "aim line")
        self.assertIn("aim line", check_screenshot.battle_problem(png(1280, 720, bands=without), tuple(wanted)))

    def test_CMD_029_rejects_a_third_person_picture_without_the_ready_indicator(self):
        wanted = check_screenshot.OFFICER_COLOURS
        without = tuple(c for n, c in wanted.items() if n != "ready indicator")
        self.assertIn("ready indicator", check_screenshot.battle_problem(png(1280, 720, bands=without), tuple(wanted)))

    def test_CMD_028_rejects_a_shot_picture_without_the_tracer_or_the_hit_marker(self):
        both = tuple(check_screenshot.SHOT_COLOURS.values())
        self.assertIsNone(check_screenshot.shots_problem(png(1280, 720, bands=both)))
        self.assertIn("hit marker", check_screenshot.shots_problem(png(1280, 720, bands=both[:1])))


if __name__ == "__main__":
    unittest.main()
