// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using System.Linq;
using NUnit.Framework;
using Sakura.Framework.Allocation;
using Sakura.Framework.Graphics.Containers;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Maths;
using Yuuki.Game.Beatmaps;
using Yuuki.Game.Configurations;
using Yuuki.Game.Gameplay;
using Yuuki.Game.Gameplay.HUD;

namespace Yuuki.Game.Tests.Visuals.Gameplay;

/// <summary>
/// The Center layout in a run: the combo in the middle of the highway behind the notes, see-through, with EARLY or LATE
/// above it, and each judgement in the lane it was hit in, none in the middle. Classic is today's: the combo beside the
/// highway and the judgement in the middle. A run follows the setting, even while it's going.
/// </summary>
public partial class TestCenterHud : YuukiTestScene
{
    private readonly YuukiConfigManager config = new YuukiInMemoryConfigManager();

    private GameplayContainer gameplay = null!;

    [BackgroundDependencyLoader]
    private void load() => Cache(config);

    /// <summary>
    /// A run of the settings preview's chart, hit by its own presses, in <paramref name="layout"/> (null: the setting's).
    /// </summary>
    private void play(HudLayout? layout)
    {
        AddStep($"play in {layout?.ToString() ?? "the setting's layout"}", () =>
        {
            Clear();
            PlayableBeatmap chart = HudPreview.Chart();

            Add(new DrawSizePreservingFillContainer
            {
                RelativeSizeAxes = Axes.Both,
                TargetDrawSize = new Vector2(1920, 1080),
                Child = gameplay = new GameplayContainer(chart)
                {
                    Replay = HudPreview.Replay(chart),
                    Layout = layout,
                    Muted = true,
                    LeadInTime = 500
                }
            });
        });
        AddUntilStep("loaded", () => gameplay.IsLoaded);
        AddStep("start", () => gameplay.Restart());
    }

    [Test]
    public void TestTheComboInTheMiddle()
    {
        play(HudLayout.Center);
        AddUntilStep("a combo going", () => gameplay.Score.Combo.Value >= 3, 20_000);
        AddAssert("shown in the middle of the highway", () => gameplay.Playfield.CenterCombo.Shown
                                                             && gameplay.Playfield.CenterCombo.Text == gameplay.Score.Combo.Value.ToString());
        AddAssert("see-through", () => gameplay.Playfield.CenterCombo.NumberAlpha < 0.75f);
        AddAssert("not beside it too", () => !gameplay.Hud.ComboShown);
        AddAssert("a little below the field's middle", () => gameplay.Playfield.CenterCombo.Y > gameplay.Playfield.DrawSize.Y * 0.6f
                                                             && gameplay.Playfield.CenterCombo.Y < gameplay.Playfield.DrawSize.Y * 0.7f);
    }

    [Test]
    public void TestEarlyOrLateAboveTheCombo()
    {
        play(HudLayout.Center);
        AddUntilStep("EARLY or LATE above the combo", () => gameplay.Playfield.CenterCombo.TimingShown, 20_000);
        AddAssert("with how much", () => gameplay.Playfield.CenterCombo.Timing.ShownText!.EndsWith("ms"));
    }

    [Test]
    public void TestEachJudgementInItsLane()
    {
        play(HudLayout.Center);
        AddUntilStep("a word in a lane", () => gameplay.Playfield.LaneJudgements.Any(p => p.ShownWord != null), 20_000);
        AddAssert("and none in the middle", () => gameplay.Playfield.Judgement.ShownWord == null);
        AddAssert("no early/late under a lane's word", () => gameplay.Playfield.LaneJudgements.All(p => p.Timing.ShownText == null));
        AddAssert("smaller than the middle one", () => gameplay.Playfield.LaneJudgements.All(p => p.Scale.X <= 0.72f));
    }

    /// <summary>
    /// Each lane's word sits over its own lane, left to right across the highway.
    /// </summary>
    [Test]
    public void TestTheLaneWordsSitOverTheirLanes()
    {
        play(HudLayout.Center);
        AddUntilStep("laid out", () => gameplay.Playfield.LaneWordRoom.All(room => room > 0));
        AddAssert("left to right", () =>
        {
            var lanes = gameplay.Playfield.LaneJudgements;
            return Enumerable.Range(1, lanes.Count - 1).All(i => lanes[i].X > lanes[i - 1].X);
        });
        AddAssert("about the middle", () =>
        {
            var lanes = gameplay.Playfield.LaneJudgements;
            float middle = (lanes[0].X + lanes[^1].X) / 2;
            return System.Math.Abs(middle - gameplay.Playfield.CenterCombo.X) < 1;
        });
        AddAssert("the same height, below the combo", () => gameplay.Playfield.LaneJudgements.All(p => p.Y > gameplay.Playfield.CenterCombo.Y + 100));
        AddAssert("room for a word in each lane: most of the lane", () => gameplay.Playfield.LaneWordRoom.All(room => room > 200 && room < 300));
    }

    [Test]
    public void TestClassicIsTodays()
    {
        play(HudLayout.Classic);
        AddUntilStep("a combo going", () => gameplay.Score.Combo.Value >= 3, 20_000);
        AddAssert("beside the highway", () => gameplay.Hud.ComboShown);
        AddAssert("not in the middle", () => !gameplay.Playfield.CenterCombo.Shown || gameplay.Playfield.CenterCombo.Alpha == 0);
        AddUntilStep("the judgement in the middle", () => gameplay.Playfield.Judgement.ShownWord != null, 20_000);
        AddAssert("none in the lanes", () => gameplay.Playfield.LaneJudgements.All(p => p.ShownWord == null));
    }

    /// <summary>
    /// Changed while playing (from the settings over a paused song), it changes at once.
    /// </summary>
    [Test]
    public void TestItFollowsTheSetting()
    {
        AddStep("set Classic", () => config.Get<HudLayout>(YuukiSetting.HudLayout).Value = HudLayout.Classic);
        play(null);
        AddUntilStep("a combo going", () => gameplay.Score.Combo.Value >= 3, 20_000);
        AddAssert("Classic", () => gameplay.Playfield.Layout == HudLayout.Classic && gameplay.Hud.ComboShown);
        AddStep("set Center", () => config.Get<HudLayout>(YuukiSetting.HudLayout).Value = HudLayout.Center);
        AddAssert("Center now", () => gameplay.Playfield.Layout == HudLayout.Center && !gameplay.Hud.ComboShown);
        AddAssert("with the combo in the middle", () => gameplay.Playfield.CenterCombo.Shown);
    }

    [Test]
    public void TestCenterUnlessChanged() => AddAssert("Center", () => new YuukiInMemoryConfigManager().Get<HudLayout>(YuukiSetting.HudLayout).Value == HudLayout.Center);
}
