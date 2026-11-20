// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using NUnit.Framework;
using Sakura.Framework.Allocation;
using Sakura.Framework.Extensions.ColorExtensions;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Utilities;
using Yuuki.Game.Configurations;
using Yuuki.Game.Graphics.Colors;
using Yuuki.Game.Graphics.UserInterface.Results;

namespace Yuuki.Game.Tests.Visuals.UserInterface.Results;

/// <summary>
/// The whole run's early and late in one line: early filling the bar from the left, late from the right, meeting where they
/// split, a mark at the middle. Play with the counts and the roll-up.
/// </summary>
public partial class TestTimingBalance : YuukiTestScene
{
    private readonly YuukiConfigManager config = new YuukiInMemoryConfigManager();

    private TimingBalance balance = null!;
    private int early = 292;
    private int late = 408;

    [BackgroundDependencyLoader]
    private void load() => Cache(config);

    [SetUp]
    public void SetUp()
    {
        AddStep("show 292 early, 408 late", () =>
        {
            config.Get<bool>(YuukiSetting.SwapTimingColors).Value = false;
            early = 292;
            late = 408;

            Clear();
            Add(new Box { RelativeSizeAxes = Axes.Both, Color = ColorExtensions.FromHex("#A7A8B8") });
            Add(balance = new TimingBalance(ResultsTestRuns.Palette)
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.None,
                Width = 644
            });
            balance.Set(early, late);
        });
    }

    [Test]
    public void TestPlayWithIt()
    {
        AddSliderStep("early", 0, 1000, 292, v =>
        {
            early = v;
            balance.Set(early, late);
        });
        AddSliderStep("late", 0, 1000, 408, v =>
        {
            late = v;
            balance.Set(early, late);
        });
        AddSliderStep("rolled up", 0f, 1f, 1f, v => balance.Progress = v);
        AddStep("swap the colors", () => config.Get<bool>(YuukiSetting.SwapTimingColors).Value = true);
        AddStep("colors back", () => config.Get<bool>(YuukiSetting.SwapTimingColors).Value = false);
    }

    [Test]
    public void TestTheyMeetWhereTheySplit()
    {
        AddAssert("the words", () => balance.Shown == ("EARLY 292", "408 LATE"));
        AddAssert("292 of 700 from the left, 408 from the right: all of it", () =>
            Precision.AlmostEquals(balance.Fill.Early, 292f / 700) && Precision.AlmostEquals(balance.Fill.Early + balance.Fill.Late, 1));
        AddStep("none at all", () => balance.Set(0, 0));
        AddAssert("empty", () => balance.Fill == (0f, 0f));
    }

    [Test]
    public void TestRollsUp()
    {
        AddStep("halfway", () => balance.Progress = 0.5f);
        AddAssert("half the counts", () => balance.Shown == ("EARLY 146", "204 LATE"));
        AddAssert("each end halfway to the meeting", () => Precision.AlmostEquals(balance.Fill.Early, 0.5f * 292 / 700) && Precision.AlmostEquals(balance.Fill.Late, 0.5f * 408 / 700));
    }

    [Test]
    public void TestColors()
    {
        AddAssert("deep blue early, deep red late", () => balance.Colors == (TimingColors.EARLY_DEEP, TimingColors.LATE_DEEP));
        AddStep("swap them", () => config.Get<bool>(YuukiSetting.SwapTimingColors).Value = true);
        AddAssert("the other way round", () => balance.Colors == (TimingColors.LATE_DEEP, TimingColors.EARLY_DEEP));
    }
}
