import unittest
from movie_endurance import report


def trace(seconds=360, clock=False):
    lines=[f"[MovieQA] ready={seconds} size=1920x1080", "[MovieQA] unplugged"]
    if clock:
        lines[0] += " source=clock"
    for t in range(0,seconds+1,5):
        lines.append(f"[MovieQA] ms={t*1000} uah={6000000-t*200} pct=95 deciC=332 heat=1 "
                     f"budget=2 pss=562123 heap=128 frames={t*60} movie={min(t*24,259199) if clock else t*24%1200}")
    return "\n".join(lines+["[MovieQA] end=complete"])


class MovieTests(unittest.TestCase):
    def test_start_timeout(self):
        result = report("[MovieQA] ready=1800 size=1920x1080 source=clock\n[MovieQA] end=wait_timeout")
        self.assertFalse(result["complete"])
        self.assertEqual(result["end"], "wait_timeout")
        self.assertEqual(result["samples"], 0)
        self.assertIsNone(result["device_mah"])

    def test_sustained_intervals(self):
        data = trace(1800, True).replace("heat=1", "heat=2", 2)
        result = report(data)
        self.assertEqual(result["moderate_first_s"], 0)
        self.assertEqual(result["budget2_first_s"], 0)
        self.assertEqual(len(result["intervals"]), 6)
        self.assertEqual(result["intervals"][-1]["end_s"], 1800)
        self.assertEqual(result["intervals"][-1]["render_fps"], 60)
        self.assertEqual(sum(i["device_mah"] for i in result["intervals"]), 360)
        self.assertEqual(result["intervals"][0]["peak_heat"], 2)
        self.assertEqual(result["intervals"][1]["peak_heat"], 1)
        bad = report(data.replace("end=complete", "end=paused"))
        self.assertTrue(all(i["device_mah"] is None for i in bad["intervals"]))

    def test_three_hours(self):
        result=report(trace(10800))
        self.assertTrue(result["complete"])
        self.assertEqual(result["device_mah"],2160)
        self.assertEqual(result["median_fps"],60)

    def test_clock(self):
        data = trace(10800, True)
        result = report(data)
        self.assertTrue(result["complete"])
        self.assertEqual(result["source"],"clock")
        self.assertEqual(result["max_clock_error_s"],.042)
        for change in ("movie=120", "movie=0", "movie=177"):
            failed = report(data.replace("movie=240\n",change+"\n",1))
            self.assertFalse(failed["complete"])
            self.assertIsNone(failed["device_mah"])

    def test_frozen_telemetry(self):
        for bad in (trace().replace("frames=300 ", "frames=0 "),
                    trace().replace("movie=120\n","movie=0\n",1)):
            self.assertFalse(report(bad)["complete"])

    def test_reject_pressure_partial_and_gap(self):
        example=trace()
        for data in [example.replace("end=complete","end=thermal"),
                     example.replace("heat=1","heat=3",1),
                     example.replace("ready=360","ready=1800"),
                     "\n".join(line for line in example.splitlines() if "ms=5000 " not in line)]:
            self.assertFalse(report(data)["complete"])
            self.assertIsNone(report(data)["device_mah"])

    def test_counter_reversal_and_stale_trace(self):
        self.assertIsNone(report(trace().replace("uah=5999000","uah=6100000"))["device_mah"])
        with self.assertRaises(ValueError):
            report(trace()+"\n"+trace())


if __name__=="__main__":
    unittest.main()
