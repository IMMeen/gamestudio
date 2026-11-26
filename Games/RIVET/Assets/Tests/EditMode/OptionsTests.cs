using System.Collections.Generic;
using NUnit.Framework;
using Rivet.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Rivet.Tests
{
    // The Options menu and saved settings (v0.9.4), and the canvas scaling that cut the title off on a 21:9 screen.
    public class OptionsTests
    {
        GameObject host;
        RivetUI ui;
        GameSettings savedBefore;
        bool hadSaved;

        [SetUp]
        public void Make()
        {
            // these tests write rivet.options.* in Matt's real PlayerPrefs; keep what was there
            hadSaved = PlayerPrefs.HasKey(GameSettings.Prefix + "volume");
            savedBefore = GameSettings.Load();
            host = new GameObject("Options test");
            ui = RivetUI.Create(host.transform, 3, i => "Test");
            ui.ShowTitle();
        }

        [TearDown]
        public void Clean()
        {
            Object.DestroyImmediate(host);
            var es = Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (es) Object.DestroyImmediate(es.gameObject);
            if (hadSaved) savedBefore.Save(); else GameSettings.DeleteSaved();
            GameSettings.Commit(GameSettings.Load());
        }

        [Test]
        public void Settings_SaveAndLoad_RoundTrip()
        {
            new GameSettings { Width = 2560, Height = 1080, Fullscreen = false, MasterVolume = 0.35f }.Save();
            var s = GameSettings.Load();
            Assert.AreEqual(2560, s.Width); Assert.AreEqual(1080, s.Height);
            Assert.IsFalse(s.Fullscreen);
            Assert.AreEqual(FullScreenMode.Windowed, s.Mode);
            Assert.AreEqual(0.35f, s.MasterVolume, 1e-5f);
            new GameSettings { Width = 1920, Height = 1080, Fullscreen = true, MasterVolume = 1 }.Save();
            Assert.AreEqual(FullScreenMode.FullScreenWindow, GameSettings.Load().Mode, "fullscreen is borderless, as the player settings");
        }

        [Test]
        public void Settings_NeverSaved_KeepTheStartingDisplay()
        {
            GameSettings.DeleteSaved();
            var s = GameSettings.Load();
            Assert.AreEqual(0, s.Width, "no saved size: the player's own start-up size stands");
            Assert.IsTrue(s.Fullscreen);
            Assert.AreEqual(1f, s.MasterVolume);
        }

        [Test]
        public void Resolution_FallsBack_WhenTheMonitorNoLongerOffersIt()
        {
            var offered = new List<(int w, int h)> { (1280, 720), (1920, 1080), (3840, 1600) };
            Assert.AreEqual((1920, 1080), GameSettings.PickResolution(1920, 1080, offered, (1280, 720)), "still offered: kept");
            Assert.AreEqual((1280, 720), GameSettings.PickResolution(5120, 2160, offered, (1280, 720)), "gone: the running size");
            Assert.AreEqual((3840, 1600), GameSettings.PickResolution(5120, 2160, offered, (800, 600)), "gone and running size not offered: the largest");
            Assert.AreEqual((5120, 2160), GameSettings.PickResolution(5120, 2160, new List<(int w, int h)>(), (800, 600)), "nothing listed: trust the save");
        }

        [Test]
        public void Resolutions_AreOnePerSize()
        {
            var r60 = new Resolution { width = 1920, height = 1080 };
            var r144 = new Resolution { width = 1920, height = 1080 };
            var small = new Resolution { width = 1280, height = 720 };
            var list = GameSettings.Dedupe(new[] { r60, r144, small });
            CollectionAssert.AreEqual(new[] { (1280, 720), (1920, 1080) }, list);
        }

        [Test]
        public void Volume_IsPerceptual_AndMuteWins()
        {
            Assert.AreEqual(1f, GameSettings.ListenerVolume(1, false));
            Assert.AreEqual(0.25f, GameSettings.ListenerVolume(0.5f, false), 1e-5f, "half way = -12 dB");
            Assert.AreEqual(0f, GameSettings.ListenerVolume(0.8f, true));
        }

        [Test]
        public void TitleMenu_HasOptions_BeforeQuit()
        {
            Assert.IsTrue(ui.OptionsButton.gameObject.activeInHierarchy);
            Assert.AreEqual("Options", ui.OptionsButton.GetComponentInChildren<TMPro.TextMeshProUGUI>().text);
            Assert.AreEqual(ui.QuitButton.transform.parent, ui.OptionsButton.transform.parent, "in the bottom row");
            Assert.AreEqual(ui.QuitButton.transform.GetSiblingIndex() - 1, ui.OptionsButton.transform.GetSiblingIndex(), "just left of Quit");
            Assert.AreEqual(ui.QuitButton, ui.OptionsButton.navigation.selectOnRight, "right goes to Quit");
            Assert.AreEqual(ui.OptionsButton, ui.QuitButton.navigation.selectOnLeft);
        }

        [Test]
        public void Options_OpensFromTitle_AndBackReturns()
        {
            ui.OptionsButton.onClick.Invoke();
            Assert.IsTrue(ui.Options.Active);
            Assert.IsTrue(ui.MenuOpen);
            Assert.IsFalse(ui.TitleBox.gameObject.activeInHierarchy, "the title is hidden behind it");
            CollectionAssert.AreEqual(new[] { "Resolution", "Display mode", "Master volume", "Save slot 1", "Save slot 2", "Save slot 3" }, Labels());
            ui.Options.Back();
            Assert.IsFalse(ui.Options.Active);
            Assert.IsTrue(ui.TitleBox.gameObject.activeInHierarchy);
        }

        [Test]
        public void Options_DisplayWaitsForApply_VolumeIsLive()
        {
            GameSettings.Commit(new GameSettings { Width = 1920, Height = 1080, Fullscreen = true, MasterVolume = 1 });
            ui.ShowOptions();
            var rows = ui.Options.RowList;
            ((OptionsMenu.ChoiceRow)rows[1]).Set(1);           // Windowed
            ((OptionsMenu.SliderRow)rows[2]).Set(0.4f);
            Assert.AreEqual(0.4f, GameSettings.Current.MasterVolume, 1e-5f, "volume is heard straight away");
            Assert.IsTrue(GameSettings.Current.Fullscreen, "display mode waits for Apply");
            ui.Options.Back();
            Assert.IsTrue(GameSettings.Load().Fullscreen, "Back drops the unapplied display change");
            Assert.AreEqual(0.4f, GameSettings.Load().MasterVolume, 1e-5f, "and keeps the volume");

            ui.ShowOptions();
            ((OptionsMenu.ChoiceRow)ui.Options.RowList[1]).Set(1);
            ui.Options.Apply();
            Assert.IsTrue(ui.Options.Confirming, "a display change asks first");
            Assert.IsFalse(GameSettings.Current.Fullscreen, "tried straight away");
            Assert.IsTrue(GameSettings.Load().Fullscreen, "but not saved yet");
            ui.Options.Keep();
            Assert.IsFalse(ui.Options.Confirming);
            Assert.IsFalse(GameSettings.Load().Fullscreen, "Keep saves");
        }

        [Test]
        public void Confirm_RevertAndTimeout_PutTheOldDisplayBack()
        {
            GameSettings.Commit(new GameSettings { Width = 1920, Height = 1080, Fullscreen = true, MasterVolume = 0.6f });
            ui.ShowOptions();
            ((OptionsMenu.ChoiceRow)ui.Options.RowList[1]).Set(1);
            ui.Options.Apply();
            ui.Options.Revert();
            Assert.IsFalse(ui.Options.Confirming);
            Assert.IsTrue(GameSettings.Current.Fullscreen, "Revert: the old mode is live again");
            Assert.IsTrue(GameSettings.Load().Fullscreen);
            Assert.IsTrue(ui.Options.Pending.Fullscreen, "the menu shows it too");
            Assert.AreEqual(0.6f, GameSettings.Load().MasterVolume, 1e-5f, "the volume isn't touched");

            ((OptionsMenu.ChoiceRow)ui.Options.RowList[1]).Set(1);
            ui.Options.Apply();
            ui.Options.TickConfirm(OptionsMenu.ConfirmSeconds - 0.5f);
            Assert.IsTrue(ui.Options.Confirming, "still waiting just before the countdown ends");
            ui.Options.TickConfirm(1);
            Assert.IsFalse(ui.Options.Confirming, "no answer in time");
            Assert.IsTrue(GameSettings.Current.Fullscreen, "reverted");
            Assert.IsTrue(GameSettings.Load().Fullscreen);
        }

        [Test]
        public void Confirm_NotAsked_WhenOnlyTheVolumeChanged()
        {
            GameSettings.Commit(new GameSettings { Width = 1920, Height = 1080, Fullscreen = true, MasterVolume = 1 });
            ui.ShowOptions();
            ((OptionsMenu.SliderRow)ui.Options.RowList[2]).Set(0.5f);
            ui.Options.Apply();
            Assert.IsFalse(ui.Options.Confirming);
            Assert.AreEqual(0.5f, GameSettings.Load().MasterVolume, 1e-5f);
        }

        [Test]
        public void Letterbox_KeepsSixteenByNine_ThinsOnWideScreens()
        {
            // canvas sizes under Expand with the 960 x 540 reference
            Assert.AreEqual(64f, Cutscenes.LetterboxBar(960, 540), 0.01f, "16:9 as before");
            float ultra = Cutscenes.LetterboxBar(960 * (3840f / 1600f) / (960f / 540f), 540);   // 3840 x 1600 -> 1296 x 540
            Assert.AreEqual(0f, ultra, 0.01f, "2.4:1 is already wider than the letterbox");
            float uw = Cutscenes.LetterboxBar(540 * (2560f / 1080f), 540);                     // 2560 x 1080
            Assert.Less(uw, 64f); Assert.GreaterOrEqual(uw, 0f);
            Assert.Greater(Cutscenes.LetterboxBar(960, 768), 64f, "5:4 gets thicker bars, same picture shape");
        }

        // Every runtime canvas uses Expand, and the biggest menu panels fit the reference canvas, so they fit any screen.
        [Test]
        public void Canvases_FitAnyAspect()
        {
            var cs = ChallengeScreens.Create(host.transform);
            foreach (var scaler in host.GetComponentsInChildren<CanvasScaler>(true))
            {
                Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode, scaler.name);
                Assert.AreEqual(CanvasScaler.ScreenMatchMode.Expand, scaler.screenMatchMode, scaler.name);
            }
            var reference = ui.GetComponent<CanvasScaler>().referenceResolution;
            foreach (var screen in new[] { new Vector2(3840, 1600), new Vector2(1920, 1080), new Vector2(1280, 1024), new Vector2(2560, 1080) })
            {
                // Expand: the scale is the smaller of the two ratios, so the canvas is never smaller than the reference
                float k = Mathf.Min(screen.x / reference.x, screen.y / reference.y);
                var canvas = screen / k;
                Assert.GreaterOrEqual(canvas.y + 0.01f, reference.y, $"{screen}");
                Assert.GreaterOrEqual(canvas.x + 0.01f, reference.x, $"{screen}");
                foreach (var box in new[] { ui.TitleBox, ui.Options.Box })
                {
                    Assert.LessOrEqual(box.sizeDelta.y, canvas.y, $"{box.name} height at {screen}");
                    Assert.LessOrEqual(box.sizeDelta.x, canvas.x, $"{box.name} width at {screen}");
                }
            }
            Object.DestroyImmediate(cs.gameObject);
        }

        List<string> Labels()
        {
            var l = new List<string>();
            foreach (var r in ui.Options.RowList) l.Add(r.Label);
            return l;
        }
    }
}
