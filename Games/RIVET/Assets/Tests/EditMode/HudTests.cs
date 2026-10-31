using System.Collections.Generic;
using NUnit.Framework;
using Rivet.Game;
using UnityEngine;

namespace Rivet.Tests
{
    // The in-game HUD (v0.9.1): the orb count is back on screen under the health hexagons; the rest of the play text stays hidden.
    public class HudTests
    {
        GameObject host;
        RivetUI ui;

        [SetUp]
        public void Make()
        {
            host = new GameObject("HUD test");
            ui = RivetUI.Create(host.transform, 1, i => "Test");
            ui.ShowGame();
        }

        [TearDown]
        public void Clean()
        {
            Object.DestroyImmediate(host);
            var es = Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (es) Object.DestroyImmediate(es.gameObject);
        }

        [Test]
        public void OrbCount_ShowsInPlay_AndTracksTheWallet()
        {
            Assert.IsTrue(RivetUI.NoText, "the rest of the play text is still hidden");
            ui.UpdateHud(7, false, 0, new List<bool>());
            Assert.IsTrue(ui.Wallet.gameObject.activeInHierarchy, "the orb count is on screen");
            Assert.AreEqual("7", ui.WalletText);
            ui.UpdateHud(23, false, 0, new List<bool>());
            Assert.AreEqual("23", ui.WalletText);
            ui.ShowWallet(false);   // a challenge: no orbs, no count
            Assert.IsFalse(ui.Wallet.gameObject.activeInHierarchy);
            ui.ShowWallet(true);
            Assert.IsTrue(ui.Wallet.gameObject.activeInHierarchy);
        }

        [Test]
        public void OrbCount_SitsUnderTheHealthHexagons()
        {
            Assert.AreEqual(RivetUI.WalletUnderHealth, ui.Wallet.anchoredPosition);
            // health row: top at -10, 30 tall; the wallet's plate (2 px taller than the group) starts below it with a gap
            Assert.Less(RivetUI.WalletUnderHealth.y + 2, -40f, "clear of the hexagons");
            Assert.AreEqual(16, RivetUI.WalletUnderHealth.x, "the orb icon lines up with the first hexagon");
        }
    }
}
