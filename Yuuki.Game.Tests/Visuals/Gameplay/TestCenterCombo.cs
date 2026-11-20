// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using NUnit.Framework;
using Sakura.Framework.Extensions.ColorExtensions;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Yuuki.Game.Beatmaps;
using Yuuki.Game.Gameplay.HUD;
using Yuuki.Game.Gameplay.Scoring;

namespace Yuuki.Game.Tests.Visuals.Gameplay;

/// <summary>
/// The Center layout's combo on its own: up only with a combo, see-through, gone when it breaks; and the early/late line
/// above it, which always speaks for the latest judgement.
/// </summary>
public partial class TestCenterCombo : YuukiTestScene
{
    private CenterCombo combo = null!;

    [SetUp]
    public void SetUp()
    {
        AddStep("add the combo", () =>
        {
            Clear();
            Add(new Box { RelativeSizeAxes = Axes.Both, Color = ColorExtensions.FromHex("#1A1826") });
            Add(combo = new CenterCombo { Anchor = Anchor.Centre });
        });
    }

    private static JudgementResult judgement(HitResult result, double error) => new JudgementResult(new BeatmapNote { Type = NoteType.Tap }, result, error);

    [Test]
    public void TestUpOnlyWithACombo()
    {
        AddAssert("hidden at 0", () => !combo.Shown);
        AddStep("hit 12", () => combo.Current.Value = 12);
        AddAssert("shows 12", () => combo.Shown && combo.Text == "12");
        AddAssert("see-through", () => combo.NumberAlpha == CenterCombo.NUMBER_ALPHA);
        AddStep("break it", () => combo.Current.Value = 0);
        AddAssert("still there as it breaks", () => combo.Shown && combo.Text == "12");
        AddUntilStep("then gone", () => !combo.Shown);
        AddStep("hit 1", () => combo.Current.Value = 1);
        AddAssert("straight back", () => combo.Shown && combo.Text == "1" && combo.NumberAlpha == CenterCombo.NUMBER_ALPHA);
    }

    [Test]
    public void TestTheLineAbove()
    {
        AddStep("a Break 57.6 ms early", () => combo.ShowTiming(judgement(HitResult.Break, -57.6)));
        AddAssert("EARLY −57.6ms", () => combo.TimingShown && combo.Timing.ShownText == "EARLY −57.6ms");
        AddUntilStep("then it goes", () => !combo.TimingShown);
        AddStep("a Hit 104.3 ms late", () => combo.ShowTiming(judgement(HitResult.Hit, 104.3)));
        AddStep("then a Bloom", () => combo.ShowTiming(judgement(HitResult.Bloom, 3)));
        AddAssert("the Bloom's: nothing", () => !combo.TimingShown);
    }

    [Test]
    public void TestResetShowsItAsItIs()
    {
        AddStep("hit 30, a Break showing", () =>
        {
            combo.Current.Value = 30;
            combo.ShowTiming(judgement(HitResult.Break, -50));
        });
        AddStep("reset", () => combo.ResetDisplay());
        AddAssert("30, still", () => combo.Shown && combo.Text == "30");
        AddAssert("no line", () => !combo.TimingShown);
    }
}
