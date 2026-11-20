// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using NUnit.Framework;
using Sakura.Framework.Allocation;
using Sakura.Framework.Extensions.ColorExtensions;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Maths;
using Sakura.Framework.Utilities;
using Yuuki.Game.Configurations;
using Yuuki.Game.Graphics.Colors;
using Yuuki.Game.Graphics.UserInterface.Results;

namespace Yuuki.Game.Tests.Visuals.UserInterface.Results;

public partial class TestTimingSplitBar : YuukiTestScene
{
    private readonly YuukiConfigManager config = new YuukiInMemoryConfigManager();

    private TimingSplitBar bar = null!;
    private int early = 60;
    private int late = 127;

    [BackgroundDependencyLoader]
    private void load() => Cache(config);

    [SetUp]
    public void SetUp()
    {
        AddStep("show 60 early, 127 late", () =>
        {
            config.Get<bool>(YuukiSetting.SwapTimingColors).Value = false;
            early = 60;
            late = 127;

            Clear();
            Add(new Box { RelativeSizeAxes = Axes.Both, Color = ColorExtensions.FromHex("#A7A8B8") });
            Add(bar = new TimingSplitBar(ResultsTestRuns.Palette)
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Scale = new Vector2(3)
            });
            bar.Set(early, late);
        });
    }

    [Test]
    public void TestPlayWithIt()
    {
        AddSliderStep("early", 0, 500, 60, v =>
        {
            early = v;
            bar.Set(early, late);
        });
        AddSliderStep("late", 0, 500, 127, v =>
        {
            late = v;
            bar.Set(early, late);
        });
        AddSliderStep("rolled up", 0f, 1f, 1f, v => bar.Progress = v);
        AddStep("swap the colors", () => config.Get<bool>(YuukiSetting.SwapTimingColors).Value = true);
        AddStep("colors back", () => config.Get<bool>(YuukiSetting.SwapTimingColors).Value = false);
    }

    [Test]
    public void TestEachSideIsItsShare()
    {
        AddAssert("the counts", () => bar.Shown == ("60", "127"));
        AddAssert("60 of 187 left, 127 of 187 right, of a half each", () =>
            Precision.AlmostEquals(bar.Fill.Early, 0.5f * 60 / 187) && Precision.AlmostEquals(bar.Fill.Late, 0.5f * 127 / 187));
        AddStep("all late", () => bar.Set(0, 40));
        AddAssert("the late side all the way out, none early", () => bar.Fill == (0f, 0.5f));
        AddStep("none at all", () => bar.Set(0, 0));
        AddAssert("empty", () => bar.Fill == (0f, 0f) && bar.Shown == ("0", "0"));
    }

    [Test]
    public void TestRollsUp()
    {
        AddStep("halfway", () => bar.Progress = 0.5f);
        AddAssert("half the counts", () => bar.Shown == ("30", "64"));
        AddAssert("half the bar", () => Precision.AlmostEquals(bar.Fill.Late, 0.25f * 127 / 187));
    }

    [Test]
    public void TestColors()
    {
        AddAssert("deep blue early, deep red late", () => bar.Colors == (TimingColors.EARLY_DEEP, TimingColors.LATE_DEEP));
        AddStep("swap them", () => config.Get<bool>(YuukiSetting.SwapTimingColors).Value = true);
        AddAssert("the other way round", () => bar.Colors == (TimingColors.LATE_DEEP, TimingColors.EARLY_DEEP));
    }
}
