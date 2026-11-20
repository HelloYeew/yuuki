// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using NUnit.Framework;
using Sakura.Framework.Extensions.ColorExtensions;
using Sakura.Framework.Graphics.Colors;
using Yuuki.Game.Graphics.Colors;

namespace Yuuki.Game.Tests.Graphics;

/// <summary>
/// EARLY blue and LATE red, readable where they're shown, and swapped on request.
/// </summary>
[TestFixture]
public class TimingColorsTest
{
    /// <summary>
    /// The dark highway under the judgement word, as measured for the proposal.
    /// </summary>
    private static readonly Color highway = ColorExtensions.FromHex("#1A1826");

    /// <summary>
    /// The results panel: the Play palette's surface at 92% over its backdrop.
    /// </summary>
    private static readonly Color panel = ColorExtensions.FromHex("#A7A8B8");

    [Test]
    public void TheyReadOnTheHighway()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ColorContrast.Ratio(TimingColors.EARLY, highway), Is.EqualTo(8.9).Within(0.05));
            Assert.That(ColorContrast.Ratio(TimingColors.LATE, highway), Is.EqualTo(6.2).Within(0.05));
        }
    }

    /// <summary>
    /// A bar wants 3:1 against what it's on; the bright pair would give 1.1–1.3 on the panel.
    /// </summary>
    [Test]
    public void TheDeepPairStandsOutOnTheResultsPanel()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ColorContrast.Ratio(TimingColors.EARLY_DEEP, panel), Is.GreaterThanOrEqualTo(2.95));
            Assert.That(ColorContrast.Ratio(TimingColors.LATE_DEEP, panel), Is.GreaterThanOrEqualTo(2.95));
        }
    }

    [Test]
    public void SwappingTurnsThemRound()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(TimingColors.For(true), Is.EqualTo(TimingColors.EARLY));
            Assert.That(TimingColors.For(false), Is.EqualTo(TimingColors.LATE));
            Assert.That(TimingColors.For(true, swapped: true), Is.EqualTo(TimingColors.LATE));
            Assert.That(TimingColors.For(false, swapped: true), Is.EqualTo(TimingColors.EARLY));
            Assert.That(TimingColors.DeepFor(true), Is.EqualTo(TimingColors.EARLY_DEEP));
            Assert.That(TimingColors.DeepFor(true, swapped: true), Is.EqualTo(TimingColors.LATE_DEEP));
        }
    }

    /// <summary>
    /// Never the judgement colors themselves, which used to say nothing about which way a press missed.
    /// </summary>
    [Test]
    public void TheyreNotBreakOrMiss()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(TimingColors.EARLY, Is.Not.EqualTo(JudgementColors.BREAK));
            Assert.That(TimingColors.LATE, Is.Not.EqualTo(JudgementColors.MISS));
        }
    }
}
