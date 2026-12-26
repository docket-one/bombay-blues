using NUnit.Framework;

namespace CardboardXR.Stereo.Tests
{
    public class PowerBudgetTests
    {
        // With hands as the controls the picture gives way to them, and a second hand is looked for often only while there are two.
        [Test]
        public void HandsComeBeforeThePicture()
        {
            PowerBudget.HandSeen();
            Assert.AreEqual((0, 60), (PowerBudget.Drawn, PowerBudget.PlaybackRate(60, 0, false)), "only in a game");
            PowerBudget.HandsFirst = true;
            Assert.AreEqual(30, PowerBudget.PlaybackRate(60, 0, false));
            Assert.AreEqual(PowerBudget.Moderate, PowerBudget.Drawn);
            Assert.AreEqual(0f, PowerBudget.HandInterval);
            PowerBudget.HandsFirst = false;
            Assert.AreEqual(0, PowerBudget.Drawn);
            Assert.Less(PowerBudget.SecondHand(1f), 0.15f);
            Assert.Greater(PowerBudget.SecondHand(10f), 0.25f);
        }

        [TestCase(0,false,-1f,true,false,0)]
        [TestCase(0,true,.70f,true,false,1)]
        [TestCase(0,false,.18f,true,false,1)]
        [TestCase(0,false,.07f,false,false,0)]
        [TestCase(0,false,.07f,true,false,3)]
        [TestCase(0,false,.7f,false,true,3)]
        [TestCase(1,false,.7f,false,false,1)]
        [TestCase(2,false,.7f,false,false,2)]
        [TestCase(3,false,.7f,false,false,3)]
        [TestCase(4,true,.7f,false,true,4)]
        public void UsesStrongestSignal(int heat, bool saver, float charge, bool draining, bool memory, int level)
        {
            Assert.AreEqual(level, PowerBudget.Demand(heat, saver, charge, draining, memory));
        }

        [TestCase(1,.87f,1)]
        [TestCase(1,.88f,2)]
        [TestCase(0,.99f,0)]
        [TestCase(1,float.NaN,1)]
        [TestCase(1,float.PositiveInfinity,1)]
        [TestCase(2,float.NaN,2)]
        [TestCase(3,.9f,3)]
        [TestCase(4,.1f,4)]
        public void ForecastOnlyPreemptsModeratePressureWhenAlreadyWarm(int status,float prediction,int level)
        {
            Assert.AreEqual(level,PowerBudget.Demand(status,false,.9f,true,false,prediction));
        }

        [Test]
        public void IdleConversionLeavesTimeForFreshImageAndExcludesActiveHands()
        {
            Assert.AreEqual(148, CardboardXR.Hands.PhoneHandCamera.IdleDelay(.2f, false));
            Assert.AreEqual(0, CardboardXR.Hands.PhoneHandCamera.IdleDelay(.2f, true));
            Assert.AreEqual(0, CardboardXR.Hands.PhoneHandCamera.IdleDelay(.05f, false));
            Assert.AreEqual(0, CardboardXR.Hands.PhoneHandCamera.IdleDelay(-1f, false));
            Assert.AreEqual(280, CardboardXR.Hands.PhoneHandCamera.IdleDelay(2f, false));
        }

        [Test]
        public void FilmPacingRequiresStillnessAndRestoresOnInputOrSlowTurn()
        {
            var pacing = new PowerBudget.FilmPacing();
            var forward = UnityEngine.Quaternion.identity;
            Assert.IsFalse(pacing.Step(true, forward, 0));
            Assert.IsTrue(pacing.Step(true, forward, 2));
            Assert.IsTrue(pacing.Step(true, UnityEngine.Quaternion.Euler(0,.2f,0), 2.1f));
            Assert.IsFalse(pacing.Step(true, UnityEngine.Quaternion.Euler(0,.5f,0), 2.2f));
            Assert.IsFalse(pacing.Step(false, forward, 6));
            Assert.IsFalse(pacing.Step(true, forward, 7));
            Assert.AreEqual(30, PowerBudget.PlaybackRate(60, 2, true));
            Assert.AreEqual(60, PowerBudget.PlaybackRate(60, 2, false));
            Assert.AreEqual(60, PowerBudget.PlaybackRate(60, 1, true));
            Assert.AreEqual(30, PowerBudget.PlaybackRate(60, 3, false));
            Assert.AreEqual(24, PowerBudget.PlaybackRate(24, 2, true));
        }

        [TestCase(30,50f)]
        [TestCase(60,30f)]
        [TestCase(-1,30f)]
        public void NormalThermalFrameIsNotAHitch(int fps, float threshold)
        {
            Assert.AreEqual(threshold, FrameTimingLog.HitchThreshold(30f,fps));
        }

        [Test]
        public void HeatIsImmediateAndRecoveryRequiresContinuousCooling()
        {
            var budget = new PowerBudget();
            Assert.AreEqual(2, budget.Step(2, 0));
            Assert.AreEqual(2, budget.Step(0, 2));
            Assert.AreEqual(2, budget.Step(2, 29));
            Assert.AreEqual(2, budget.Step(0, 32));
            Assert.AreEqual(2, budget.Step(0, 60));
            Assert.AreEqual(1, budget.Step(0, 62));
            Assert.AreEqual(0, budget.Step(0, 92));
            Assert.AreEqual(3, budget.Step(3, 93));
        }

        [Test]
        public void PreservesLowerTargetsAndScalesBothEyesEqually()
        {
            Assert.AreEqual(24, PowerBudget.Fps(24, 3));
            Assert.AreEqual(60, PowerBudget.Fps(60, 1));
            Assert.AreEqual(60, PowerBudget.Fps(60, PowerBudget.Moderate));
            Assert.AreEqual(30, PowerBudget.Fps(60, PowerBudget.Severe));
            Assert.AreEqual(30, PowerBudget.Fps(60, PowerBudget.Critical));
            Assert.AreEqual(1f, PowerBudget.Scale(0));
            for (int i = 1; i <= 4; i++)
                Assert.Less(PowerBudget.Scale(i), PowerBudget.Scale(i-1));
        }
    }
}
