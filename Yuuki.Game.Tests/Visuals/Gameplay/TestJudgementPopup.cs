// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sakura.Framework.Allocation;
using Sakura.Framework.Extensions.ColorExtensions;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Testing;
using Yuuki.Game.Beatmaps;
using Yuuki.Game.Configurations;
using Yuuki.Game.Gameplay;
using Yuuki.Game.Gameplay.Scoring;
using Yuuki.Game.Graphics.Colors;

namespace Yuuki.Game.Tests.Visuals.Gameplay;

/// <summary>
/// The word above the judgement line, and "EARLY −57.6ms" or "LATE +31.2ms" under it: under a Critical, a Break or a Hit,
/// since a Bloom is what's on time and the rest missed it one way or the other. One setting turns the line off, and
/// another swaps its blue and red.
/// </summary>
public partial class TestJudgementPopup : TestScene
{
    private readonly YuukiConfigManager config = new YuukiInMemoryConfigManager();

    private JudgementPopup popup = null!;

    [BackgroundDependencyLoader]
    private void load() => Cache(config);

    [SetUp]
    public void SetUp()
    {
        AddStep("Show a popup, with the settings at their defaults", () =>
        {
            config.Get<bool>(YuukiSetting.ShowTiming).Value = true;
            config.Get<bool>(YuukiSetting.SwapTimingColors).Value = false;

            Clear();
            Add(new Box { RelativeSizeAxes = Axes.Both, Color = ColorExtensions.FromHex("#151D30") });
            Add(popup = new JudgementPopup { Anchor = Anchor.Centre });
        });
    }

    private void show(HitResult result, double error, NoteType type = NoteType.Tap, bool holdTail = false) =>
        popup.Show(new JudgementResult(new BeatmapNote { Type = type }, result, error, holdTail));

    /// <summary>
    /// What it says under the word, as shown ("EARLY −57.6ms"): a hidden line says nothing.
    /// </summary>
    private string? line => popup.Timing.ShownText;

    /// <summary>
    /// Just which way the line says, EARLY or LATE.
    /// </summary>
    private string? saying => line?.Split(' ')[0];

    private static IEnumerable<Drawable> descendants(Drawable drawable)
    {
        yield return drawable;

        if (drawable is Container container)
        {
            foreach (Drawable child in container.Children)
            {
                foreach (Drawable d in descendants(child))
                    yield return d;
            }
        }
    }

    [Test]
    public void TestACriticalSaysWhichWayItMissed()
    {
        AddStep("A Critical 30 ms early", () => show(HitResult.Critical, -30));
        AddAssert("EARLY", () => saying == "EARLY");
        AddStep("A Critical 30 ms late", () => show(HitResult.Critical, 30));
        AddAssert("LATE", () => saying == "LATE");
    }

    /// <summary>
    /// By how much, to a tenth of a ms, minus for early as on the results screen.
    /// </summary>
    [Test]
    public void TestItSaysByHowMuch()
    {
        AddStep("A Break 57.6 ms early", () => show(HitResult.Break, -57.6));
        AddAssert("EARLY −57.6ms", () => line == "EARLY −57.6ms");
        AddStep("A Hit 31.24 ms late", () => show(HitResult.Hit, 31.24));
        AddAssert("LATE +31.2ms", () => line == "LATE +31.2ms");
    }

    /// <summary>
    /// Off, nothing says early or late, and it counts from the next judgement: a player can change it while paused.
    /// </summary>
    [Test]
    public void TestItsSetting()
    {
        AddStep("Turn it off", () => config.Get<bool>(YuukiSetting.ShowTiming).Value = false);
        AddStep("A Critical 30 ms early", () => show(HitResult.Critical, -30));
        AddAssert("It says nothing", () => saying == null);
        AddStep("A Break 60 ms early", () => show(HitResult.Break, -60));
        AddAssert("Nor does a Break", () => saying == null);
        AddStep("A Hit 100 ms late", () => show(HitResult.Hit, 100));
        AddAssert("Or a Hit", () => saying == null);
        AddAssert("The word still shows", () => descendants(popup).OfType<SpriteText>().Any(t => t.Text == "HIT" && t.Alpha > 0));
        AddStep("Turn it on, with one showing", () =>
        {
            show(HitResult.Critical, -30);
            config.Get<bool>(YuukiSetting.ShowTiming).Value = true;
        });
        AddStep("The next Critical", () => show(HitResult.Critical, 30));
        AddAssert("It says", () => line == "LATE +30.0ms");
    }

    /// <summary>
    /// Blue early and red late in their own tones, never the judgement's color, which said nothing about which way; swapped
    /// on request.
    /// </summary>
    [Test]
    public void TestItsColors()
    {
        AddStep("A Break early", () => show(HitResult.Break, -40));
        AddAssert("Blue, not Break's blue", () => popup.Timing.ShownColor == TimingColors.EARLY && popup.Timing.ShownColor != JudgementColors.BREAK);
        AddStep("A Hit late", () => show(HitResult.Hit, 110));
        AddAssert("Red", () => popup.Timing.ShownColor == TimingColors.LATE);
        AddStep("Swap them", () => config.Get<bool>(YuukiSetting.SwapTimingColors).Value = true);
        AddStep("A Break early", () => show(HitResult.Break, -40));
        AddAssert("Red now", () => popup.Timing.ShownColor == TimingColors.LATE);
        AddStep("A Hit late", () => show(HitResult.Hit, 110));
        AddAssert("And blue", () => popup.Timing.ShownColor == TimingColors.EARLY);
    }

    [Test]
    public void TestWhatNeverSays()
    {
        AddStep("A Bloom a little early", () => show(HitResult.Bloom, -5));
        AddAssert("A Bloom is on time", () => saying == null);
        AddStep("A Miss", () => show(HitResult.Miss, -150));
        AddAssert("A Miss has nothing to time", () => saying == null);
        AddStep("A Pass note's Critical", () => show(HitResult.Critical, 100, NoteType.Pass));
        AddAssert("A Pass isn't pressed", () => saying == null);
        AddStep("A Touch note's Critical", () => show(HitResult.Critical, 30, NoteType.Touch));
        AddAssert("Nor a Touch", () => saying == null);
        AddStep("A Critical right on time", () => show(HitResult.Critical, 0));
        AddAssert("Neither early nor late", () => saying == null);
    }

    /// <summary>
    /// The word left over from a Critical that said something doesn't carry on under one that doesn't.
    /// </summary>
    [Test]
    public void TestOneThatSaysThenOneThatDoesnt()
    {
        AddStep("A Critical 30 ms early", () => show(HitResult.Critical, -30));
        AddStep("A Bloom", () => show(HitResult.Bloom, 2));
        AddAssert("It's gone", () => saying == null);
        AddAssert("Not just hidden", () => descendants(popup).OfType<SpriteText>().All(t => t.Text != "EARLY"));
        AddAssert("And out of the way, leaving the word alone to set the size", () => popup.Timing.Alpha == 0);
    }

    /// <summary>
    /// It's what BLOOM is for, so a player who hasn't asked for less gets it, in blue for early.
    /// </summary>
    [Test]
    public void TestItsOnUnlessTurnedOff()
    {
        AddAssert("On", () => new YuukiInMemoryConfigManager().Get<bool>(YuukiSetting.ShowTiming).Value);
        AddAssert("Not swapped", () => !new YuukiInMemoryConfigManager().Get<bool>(YuukiSetting.SwapTimingColors).Value);
    }

    /// <summary>
    /// A hold's release is timed against the hold's end and says its real error (the release windows are wider, the error
    /// isn't scaled), and a Break the skill made a Critical is still as far off as it was.
    /// </summary>
    [Test]
    public void TestOtherCriticals()
    {
        AddStep("A hold let go 50 ms late", () => show(HitResult.Critical, 50, NoteType.Hold, holdTail: true));
        AddAssert("LATE +50.0ms", () => line == "LATE +50.0ms");
        AddStep("A Break the skill made a Critical", () => show(HitResult.Critical, -70));
        AddAssert("EARLY −70.0ms", () => line == "EARLY −70.0ms");
    }
}
