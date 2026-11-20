// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using System;
using NUnit.Framework;
using Sakura.Framework.Allocation;
using Sakura.Framework.Graphics.Containers;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Yuuki.Game.Configurations;
using Yuuki.Game.Gameplay.HUD;
using Yuuki.Game.Graphics;
using Yuuki.Game.Graphics.Colors;
using Yuuki.Game.Graphics.Containers;
using Yuuki.Game.Graphics.UserInterface.Overlay;

namespace Yuuki.Game.Tests.Visuals.UserInterface.Overlay;

/// <summary>
/// The Gameplay section's live game: a run playing by itself that shows the gameplay settings as they're changed. On a
/// computer it's in a column left of the rows, held at the panel's top while they scroll by; on a phone it's above them.
/// </summary>
public partial class TestSettingsLiveGame : YuukiManualInputManagerTestScene
{
    private readonly YuukiConfigManager config = new YuukiInMemoryConfigManager();
    private readonly GameLayout layout = new GameLayout();

    private SettingsOverlay overlay = null!;

    [BackgroundDependencyLoader]
    private void load()
    {
        Cache<IYuukiColorProvider>(new DefaultYuukiColorProvider());
        Cache(config);
        Cache(layout);
    }

    [SetUp]
    public void SetUp()
    {
        AddStep("a computer", () => layout.Current.Value = DisplayLayout.Desktop);
        AddStep("add the settings, closed", () => TestContent.Add(overlay = new SettingsOverlay()));
        AddUntilStep("loaded", () => overlay.IsLoaded);
    }

    private void openAtGameplay(float into = 0)
    {
        AddStep("open them", () => overlay.Show());
        AddStep("scroll to Gameplay", () => overlay.ScrollIntoGameplay(into));
        AddUntilStep("the game's made", () => overlay.GameplayLiveGame?.IsLoaded == true);
    }

    /// <summary>
    /// Closed, it isn't made: Sakura updates what's hidden, so it would be from the game's first frame.
    /// </summary>
    [Test]
    public void TestNothingUntilOpened()
    {
        AddWaitStep("a while", 20);
        AddAssert("no game", () => overlay.GameplayLiveGame == null);
        openAtGameplay();
        AddAssert("over the song's background", () => overlay.GameplayLiveGame!.Backdrop != null);
    }

    [Test]
    public void TestBesideTheRowsOnAComputer()
    {
        openAtGameplay();
        AddUntilStep("laid out", () => overlay.GameplayLiveFrame.DrawWidth > 0);
        AddAssert("a 16:9 column", () => Math.Abs(overlay.GameplayLiveFrame.DrawHeight - overlay.GameplayLiveFrame.DrawWidth * 9 / 16) < 1);
        AddAssert("the rows right of it", () => ((FlowContainer)overlay.GameplayRows).Padding.Left > overlay.GameplayLiveFrame.DrawWidth);
        AddAssert("none above it", () => ((FlowContainer)overlay.GameplayRows).Padding.Top == 0);
    }

    /// <summary>
    /// Scrolled into the section, it stays at the panel's top; near the section's end, it goes with it.
    /// </summary>
    [Test]
    public void TestHeldInViewOnAComputer()
    {
        openAtGameplay(600);
        AddUntilStep("held near the panel's top", () =>
        {
            float below = overlay.GameplayLiveFrame.ScreenSpaceDrawQuad.TopLeft.Y - overlay.Panel.ScreenSpaceDrawQuad.TopLeft.Y;
            return below > 0 && below < 60;
        });
        AddAssert("within its section", () => overlay.GameplayLiveFrame.Y + overlay.GameplayLiveFrame.DrawHeight <= overlay.GameplayRows.DrawHeight + 1);
        // Till the rows end half the game's height under the panel's top, so the section still shows: scrolled right off,
        // it's masked away, unseen and not updated.
        AddStep("scroll near its end", () =>
        {
            float scale = (overlay.GameplayRows.ScreenSpaceDrawQuad.BottomLeft.Y - overlay.GameplayRows.ScreenSpaceDrawQuad.TopLeft.Y) / overlay.GameplayRows.DrawHeight;
            float endBelowTop = (overlay.GameplayRows.ScreenSpaceDrawQuad.BottomLeft.Y - overlay.Panel.ScreenSpaceDrawQuad.TopLeft.Y) / scale;
            overlay.ScrollIntoGameplay(600 + endBelowTop - overlay.GameplayLiveFrame.DrawHeight / 2);
        });
        AddUntilStep("left at the section's end", () =>
            Math.Abs(overlay.GameplayLiveFrame.Y + overlay.GameplayLiveFrame.DrawHeight - overlay.GameplayRows.DrawHeight) < 1);
    }

    /// <summary>
    /// A search can leave the section a row or two, shorter than the game beside them: the section stays as tall as the
    /// game, so it never hangs past the section's end under what follows.
    /// </summary>
    [Test]
    public void TestASearchLeavingOneRow()
    {
        openAtGameplay();
        AddStep("search \"dim\"", () => overlay.SearchText = "dim");
        // Headless text has no width, so here a row is taller than it would be on screen: what's checked is the floor.
        AddUntilStep("the section is never shorter than the game", () =>
            ((Container)overlay.GameplayRows.Parent!).AutoSizeMinimum.Y >= overlay.GameplayLiveFrame.DrawHeight - 1
            && overlay.GameplayRows.Parent!.DrawHeight >= overlay.GameplayLiveFrame.DrawHeight - 1);
        AddAssert("and holds all of it", () => overlay.GameplayLiveFrame.Y + overlay.GameplayLiveFrame.DrawHeight <= overlay.GameplayRows.Parent!.DrawHeight + 1);
    }

    [Test]
    public void TestAboveTheRowsOnAPhone()
    {
        AddStep("a phone", () => layout.Current.Value = DisplayLayout.Phone);
        openAtGameplay();
        AddUntilStep("the rows under it", () => ((FlowContainer)overlay.GameplayRows).Padding.Top > overlay.GameplayLiveFrame.DrawHeight
                                                 && ((FlowContainer)overlay.GameplayRows).Padding.Left == 0);
        AddAssert("smaller than the panel's width, in the middle", () =>
        {
            float row = overlay.GameplayRows.DrawWidth;
            return overlay.GameplayLiveFrame.DrawWidth < row * 0.5f
                   && Math.Abs(overlay.GameplayLiveFrame.X + overlay.GameplayLiveFrame.DrawWidth / 2 - row / 2) < 1;
        });
        AddAssert("at the section's top, scrolling with it", () => overlay.GameplayLiveFrame.Y == 0);
    }

    [Test]
    public void TestShowsTheSettings()
    {
        openAtGameplay();

        AddStep("dim 30%", () => config.Get<int>(YuukiSetting.BackgroundDim).Value = 30);
        AddAssert("dimmed as play would be", () => Math.Abs(backdrop().DimAlpha - YuukiBackground.PerceivedDimAlpha(0.3f)) < 0.001f);
        AddStep("blur 60%", () => config.Get<int>(YuukiSetting.BackgroundBlur).Value = 60);
        AddUntilStep("blurred", () => backdrop().BlurStrength > 0);
        AddStep("blur 0%", () => config.Get<int>(YuukiSetting.BackgroundBlur).Value = 0);
        AddUntilStep("sharp", () => backdrop().BlurStrength == 0);

        AddStep("scroll speed 400 ms", () => config.Get<int>(YuukiSetting.ScrollSpeed).Value = 400);
        AddAssert("its notes take 400 ms", () => overlay.GameplayLiveGame!.Gameplay.Preempt == 400);

        AddStep("Classic", () => config.Get<HudLayout>(YuukiSetting.HudLayout).Value = HudLayout.Classic);
        AddAssert("played in Classic", () => overlay.GameplayLiveGame!.Gameplay.Playfield.Layout == HudLayout.Classic);
        AddStep("Center", () => config.Get<HudLayout>(YuukiSetting.HudLayout).Value = HudLayout.Center);
        AddAssert("played in Center", () => overlay.GameplayLiveGame!.Gameplay.Playfield.Layout == HudLayout.Center);
    }

    /// <summary>
    /// Closed again, it stops, and starts over when they're opened.
    /// </summary>
    [Test]
    public void TestStopsWhenClosed()
    {
        openAtGameplay();
        AddStep("close them", () => overlay.Hide());
        AddUntilStep("stopped", () => overlay.GameplayLiveGame!.Stopped);
        AddStep("open them", () => overlay.Show());
        AddUntilStep("playing", () => !overlay.GameplayLiveGame!.Stopped);
    }

    private PlayBackdrop backdrop() => overlay.GameplayLiveGame!.Backdrop!;
}
