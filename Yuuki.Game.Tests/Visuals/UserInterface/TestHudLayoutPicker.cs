// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using NUnit.Framework;
using Sakura.Framework.Allocation;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Input;
using Sakura.Framework.Reactive;
using Yuuki.Game.Configurations;
using Yuuki.Game.Gameplay.HUD;
using Yuuki.Game.Graphics.Colors;
using Yuuki.Game.Graphics.UserInterface;

namespace Yuuki.Game.Tests.Visuals.UserInterface;

/// <summary>
/// The HUD layout setting, picked by looking: Classic on the left and Center on the right, each playing live, the picked
/// one marked. A click picks; the setting and the picker follow each other.
/// </summary>
public partial class TestHudLayoutPicker : YuukiManualInputManagerTestScene
{
    private readonly YuukiConfigManager config = new YuukiInMemoryConfigManager();

    private PreviewChoicePicker<HudLayout> picker = null!;
    private Reactive<HudLayout> setting = null!;

    [BackgroundDependencyLoader]
    private void load()
    {
        Cache<IYuukiColorProvider>(new DefaultYuukiColorProvider());
        Cache(config);
    }

    [SetUp]
    public void SetUp()
    {
        AddStep("add the picker", () =>
        {
            setting = config.Get<HudLayout>(YuukiSetting.HudLayout);
            setting.Value = HudLayout.Center;

            picker = new PreviewChoicePicker<HudLayout>(new[]
            {
                new PreviewChoice<HudLayout>(HudLayout.Classic, "Classic", () => new HudPreview(HudLayout.Classic)),
                new PreviewChoice<HudLayout>(HudLayout.Center, "Center", () => new HudPreview(HudLayout.Center))
            })
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.None,
                Width = 900
            };

            picker.Current.BindTo(setting);
            setting.BindTo(picker.Current);
            TestContent.Add(picker);
        });
        AddUntilStep("laid out", () => picker.Cards[0].DrawWidth > 0);
    }

    [Test]
    public void TestSideBySide()
    {
        AddAssert("Classic left of Center", () => picker.Cards[0].X < picker.Cards[1].X);
        AddAssert("the same size", () => picker.Cards[0].DrawSize == picker.Cards[1].DrawSize);
        AddAssert("a 16:9 preview over the name", () =>
            System.Math.Abs(picker.Cards[0].DrawHeight - (picker.Cards[0].DrawWidth * 9 / 16 + PreviewChoicePicker<HudLayout>.LABEL_HEIGHT)) < 1);
    }

    [Test]
    public void TestEachPlaysItsLayout()
    {
        AddUntilStep("previews made", () => picker.PreviewOf(0) != null && picker.PreviewOf(1) != null);
        AddAssert("Classic, then Center", () => ((HudPreview)picker.PreviewOf(0)!).Layout == HudLayout.Classic
                                               && ((HudPreview)picker.PreviewOf(1)!).Layout == HudLayout.Center);
        AddUntilStep("playing", () => ((HudPreview)picker.PreviewOf(1)!).Gameplay.Score.Combo.Value > 0, 20_000);
    }

    [Test]
    public void TestClickToPick()
    {
        AddAssert("Center picked", () => !picker.IsPicked(0) && picker.IsPicked(1));
        AddStep("click Classic", () =>
        {
            InputManager.MoveMouseTo(picker.Cards[0]);
            InputManager.Click(MouseButton.Left);
        });
        AddAssert("the setting is Classic", () => setting.Value == HudLayout.Classic);
        AddAssert("Classic picked", () => picker.IsPicked(0) && !picker.IsPicked(1));
    }

    /// <summary>
    /// Hidden, as when the settings close, the previews stop: Sakura still updates what's hidden. Shown again, they play.
    /// </summary>
    [Test]
    public void TestStopsWhileHidden()
    {
        double time = 0;

        AddUntilStep("playing", () => picker.PreviewOf(1) is HudPreview preview && preview.Gameplay.Score.Combo.Value > 0, 20_000);
        AddStep("hide it", () => picker.Alpha = 0);
        AddUntilStep("both stopped", () => ((HudPreview)picker.PreviewOf(0)!).Stopped && ((HudPreview)picker.PreviewOf(1)!).Stopped);
        AddStep("note the time", () => time = ((HudPreview)picker.PreviewOf(1)!).Gameplay.GameplayClock.CurrentTime);
        AddWaitStep("a while", 20);
        AddAssert("not moving", () => ((HudPreview)picker.PreviewOf(1)!).Gameplay.GameplayClock.CurrentTime == time);
        AddStep("show it", () => picker.Alpha = 1);
        AddUntilStep("playing again", () => !((HudPreview)picker.PreviewOf(1)!).Stopped
                                            && ((HudPreview)picker.PreviewOf(1)!).Gameplay.GameplayClock.CurrentTime != time);
    }

    /// <summary>
    /// A picker hidden from the start (the settings, before they're first opened) makes no previews until it shows.
    /// </summary>
    [Test]
    public void TestMakesNothingWhileHidden()
    {
        AddStep("hide it from the start", () =>
        {
            TestContent.Remove(picker);
            picker = new PreviewChoicePicker<HudLayout>(new[]
            {
                new PreviewChoice<HudLayout>(HudLayout.Classic, "Classic", () => new HudPreview(HudLayout.Classic)),
                new PreviewChoice<HudLayout>(HudLayout.Center, "Center", () => new HudPreview(HudLayout.Center))
            })
            {
                RelativeSizeAxes = Axes.None,
                Width = 900,
                Alpha = 0
            };
            TestContent.Add(picker);
        });
        AddWaitStep("a while", 20);
        AddAssert("no previews", () => picker.PreviewOf(0) == null && picker.PreviewOf(1) == null);
        AddStep("show it", () => picker.Alpha = 1);
        AddUntilStep("made", () => picker.PreviewOf(0) != null && picker.PreviewOf(1) != null);
    }

    [Test]
    public void TestFollowsTheSetting()
    {
        AddStep("set Classic", () => setting.Value = HudLayout.Classic);
        AddAssert("Classic picked", () => picker.IsPicked(0) && !picker.IsPicked(1));
    }
}
