import unittest
from check_cinema_return import analyze, update_events, playback_stats, thermal_steps


def cycle(index):
    return f"""[Demos] Entering cinema: 3DoF
[Cinema] Decoder 1920x1080 frame=12
[ReturnQA] advancing=True
[Demos] Exit requested app=cinema budget=2
[Demos] Resumed Home
[Demos] Transition coveredMs=140.0 budget=2
[ReturnQA] run={index} home=True exitMs=450.0 snapBusy=False
"""


class CinemaReturnTests(unittest.TestCase):
    def setUp(self):
        self.log = cycle(1)+cycle(2)+"[ReturnQA] Complete"

    def test_separate_each_playback_and_exit(self):
        self.assertIsNone(analyze(cycle(1)))
        self.assertEqual(analyze(self.log)[1]["covered_ms"],140)
        with self.assertRaises(RuntimeError):
            analyze(self.log.replace("advancing=True","advancing=False",1))

    def test_sustained_requires_five_checks_per_run(self):
        log = "".join(cycle(i+1) for i in range(4)).replace(
            "[ReturnQA] advancing=True", "[ReturnQA] advancing=True\n"*5) + "[ReturnQA] Complete"
        self.assertEqual(len(analyze(log,sustained=True)),4)
        with self.assertRaises(RuntimeError):
            analyze(log.replace("[ReturnQA] advancing=True","",1), sustained=True)

    def test_rollover_and_camera_filter(self):
        events = {}
        update_events(events, "1 [Cinema] Decoder 1920x1080\n2 [Frames] 56.4 fps")
        update_events(events, "2 [Frames] 56.4 fps\n3 [Frames] 59.6 fps\nunrelated")
        self.assertEqual(len(events),3)
        stats = playback_stats("\n".join(events) +
            "\n[Hands] 5.0 images/s from the phone camera (7.4 frames/s), placed 0 (0 hands)"
            "\n[Hands] 22.0 images/s from the phone camera (30.0 frames/s), placed 80 (1 hand)")
        self.assertEqual(stats,dict(median_fps=58,idle_camera_hz=7.4))

    def test_thermal_changes_separate_forecast_and_real_pressure(self):
        data = """[Thermal] status=1 saver=False battery=80% Discharging budget=2 forecast=0.90 allocatedMB=90
[Thermal] Applied fps=60 scale=0.76 samples=1
[Thermal] status=2 saver=False battery=80% Discharging budget=2 forecast=0.94 allocatedMB=91
[Thermal] status=3 saver=False battery=80% Discharging budget=3 forecast=NaN allocatedMB=92
[Thermal] Applied fps=30 scale=0.69 samples=1"""
        self.assertEqual(thermal_steps(data),[
            dict(status=1,budget=2,forecast=.9,target_fps=60,scale=.76,samples=1),
            dict(status=3,budget=3,forecast=None,target_fps=30,scale=.69,samples=1)])

    def test_reject_capture_errors_and_missing_reduction(self):
        for text in ("[Snap] Rendered 12","FATAL EXCEPTION","NullReferenceException:"):
            with self.assertRaises(RuntimeError):
                analyze(text+self.log)
        with self.assertRaises(RuntimeError):
            analyze(self.log,True)


if __name__ == "__main__":
    unittest.main()
