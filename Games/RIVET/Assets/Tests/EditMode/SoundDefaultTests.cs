using NUnit.Framework;
using Rivet.Game;

namespace Rivet.Tests
{
    // v0.13.2: sound is on at every launch whatever an older build saved. Pure checks, no PlayerPrefs are touched.
    public class SoundDefaultTests
    {
        [Test] public void LaunchStartsWithSoundOn() => Assert.IsFalse(RivetAudio.StartsMuted);
        [Test] public void FullSliderIsAudible() => Assert.Greater(GameSettings.ListenerVolume(1f, false), 0.99f);
        [Test] public void MuteSilencesTheListener() => Assert.AreEqual(0f, GameSettings.ListenerVolume(1f, true));
    }
}
