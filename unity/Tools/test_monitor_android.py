"""Offline checks for the QA telemetry filters."""
from io import StringIO
import unittest

from monitor_android import record_frames, temperature
from summarize_android import parse, drain_mah


class TelemetryTests(unittest.TestCase):
    def test_charge_delta_requires_unplugged_foreground_samples(self):
        rows = [dict(elapsed_s=str(i*150), powered="False", foreground="True",
                     charge_uah=str(3000000-i*12345)) for i in range(3)]
        self.assertEqual(drain_mah(rows), 24.69)
        self.assertIsNone(drain_mah(rows[:2]))
        for field, value in (("powered","True"), ("foreground","False"), ("charge_uah","")):
            self.assertIsNone(drain_mah([rows[0], dict(rows[1], **{field:value}), rows[2]]))

    def test_pid_filter_redaction_and_midnight(self):
        def frame(stamp, pid):
            return (f"12-17 {stamp}  {pid} 1001 I Unity   : [Frames] 59.9 fps (target 60), "
                    "worst 23.4 ms, 1.2% late, display 120 Hz; typical cpu 16.7 ms: "
                    "main 6.5, render 0.7, present wait 10.2, gpu 9.7; private path\n")
        data = ["private\n", frame("23:59:50.000", 3000), frame("23:59:59.000", 1000),
                frame("00:00:04.000", 1000)]
        log = StringIO()
        record_frames(data, "1000", log)
        self.assertNotIn("private", log.getvalue())
        self.assertIn("gpu 9.7", log.getvalue())
        self.assertEqual(parse(log.getvalue()), [(0, 59.9, 23.4, 120), (5, 59.9, 23.4, 120)])

    def test_current_hal_max_excludes_cache_and_cooling_devices(self):
        data = """Temperature{mValue=55.0, mType=1, mName=GPU0}
Current temperatures from HAL:
Temperature{mValue=41.5, mType=1, mName=GPU0}
Temperature{mValue=43.7, mType=1, mName=GPU1}
CoolingDevice{mValue=999, mType=1, mName=gpu}"""
        self.assertEqual(temperature(data, 1), 43.7)
        self.assertEqual(temperature(data, 3), "")


if __name__ == "__main__":
    unittest.main()
