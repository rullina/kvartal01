import unittest

from m4_frame_times import stats


class FrameTimeStatisticsTests(unittest.TestCase):
    def test_empty_input(self):
        self.assertEqual(stats([]), {"frames": 0, "total_ms": 0})

    def test_singleton_input(self):
        self.assertEqual(
            stats([{"frame": 73, "ms": 12.5}]),
            {
                "frames": 1,
                "total_ms": 12.5,
                "p50_ms": 12.5,
                "p95_ms": 12.5,
                "p99_ms": 12.5,
                "max_ms": 12.5,
                "max_frame": 73,
                "avg_fps": 80,
            },
        )

    def test_unsorted_trace_with_tied_outliers(self):
        samples = [
            *({"frame": frame, "ms": 12} for frame in range(100, 146)),
            {"frame": 301, "ms": 80},
            *({"frame": frame, "ms": 8} for frame in range(200, 252)),
            {"frame": 42, "ms": 80},
            *({"frame": frame, "ms": 20} for frame in range(400, 404)),
        ]
        original_samples = [sample.copy() for sample in samples]

        result = stats(samples)

        # Sorted durations: 52 at 8 ms, 46 at 12 ms, 4 at 20 ms, 2 at 80 ms.
        # The zero-based ranks are 51.5 (8 to 12), 97.85 (12 to 20),
        # and 101.97 (20 to 80). Two tied maxima still leave p99 interpolated.
        # The durations add up to 1208 ms, so 104 frames / 1.208 s is 86.09 FPS.
        self.assertEqual(
            result,
            {
                "frames": 104,
                "total_ms": 1208,
                "p50_ms": 10,
                "p95_ms": 18.8,
                "p99_ms": 78.2,
                "max_ms": 80,
                "max_frame": 301,  # The first maximum in input order.
                "avg_fps": 86.09,
            },
        )
        self.assertEqual(samples, original_samples)
