import unittest
from check_cinema_return import analyze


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

    def test_reject_capture_errors_and_missing_reduction(self):
        for text in ("[Snap] Rendered 12","FATAL EXCEPTION","NullReferenceException:"):
            with self.assertRaises(RuntimeError):
                analyze(text+self.log)
        with self.assertRaises(RuntimeError):
            analyze(self.log,True)


if __name__ == "__main__":
    unittest.main()
