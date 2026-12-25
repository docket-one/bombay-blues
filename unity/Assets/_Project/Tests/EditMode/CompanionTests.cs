using BombayBlues.Shell;
using NUnit.Framework;

namespace CardboardXR.Stereo.Tests
{
    public class CompanionTests
    {
        [Test]
        public void MusicRespectsPhoneModeCaptureAndMedia()
        {
            Assert.Zero(BBCompanion.Gain(0,true,false,false));
            Assert.Zero(BBCompanion.Gain(3,true,false,false));
            Assert.Zero(BBCompanion.Gain(2,true,false,true));
            Assert.Zero(BBCompanion.Gain(2,false,false,false));
            float home = BBCompanion.Gain(2,true,false,false);
            Assert.Greater(home,0);
            Assert.Less(BBCompanion.Gain(2,true,true,false),home);
            Assert.Less(BBCompanion.Gain(1,true,false,false),home);
        }
    }
}
