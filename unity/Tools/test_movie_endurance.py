import unittest
from movie_endurance import report


def trace(seconds=360):
    lines=[f"[MovieQA] ready={seconds} size=1920x1080", "[MovieQA] unplugged"]
    for t in range(0,seconds+1,5):
        lines.append(f"[MovieQA] ms={t*1000} uah={6000000-t*200} pct=95 deciC=332 heat=1 "
                     f"budget=2 pss=562123 heap=128 frames={t*60} movie={t*24%1200}")
    return "\n".join(lines+["[MovieQA] end=complete"])


class MovieTests(unittest.TestCase):
    def test_three_hours(self):
        result=report(trace(10800))
        self.assertTrue(result["complete"])
        self.assertEqual(result["device_mah"],2160)
        self.assertEqual(result["median_fps"],60)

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
