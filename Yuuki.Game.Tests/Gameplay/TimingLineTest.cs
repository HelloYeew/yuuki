// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using NUnit.Framework;
using Yuuki.Game.Gameplay;

namespace Yuuki.Game.Tests.Gameplay;

/// <summary>
/// How the timing line writes a press's error: minus for early, to a tenth of a ms.
/// </summary>
[TestFixture]
public class TimingLineTest
{
    [TestCase(-57.6, "−57.6")]
    [TestCase(31.24, "+31.2")]
    [TestCase(-12.25, "−12.3")]
    [TestCase(89.96, "+90.0")]
    [TestCase(-134.0, "−134.0")]
    public void AnError(double error, string expected) => Assert.That(TimingLine.FormatMs(error), Is.EqualTo(expected));

    /// <summary>
    /// The word beside it already says which way, and "0.0" would say neither.
    /// </summary>
    [TestCase(0.02, "+0.1")]
    [TestCase(-0.04, "−0.1")]
    public void NeverZero(double error, string expected) => Assert.That(TimingLine.FormatMs(error), Is.EqualTo(expected));

    /// <summary>
    /// The real minus sign, as the results screen writes it, not a hyphen.
    /// </summary>
    [Test]
    public void ATrueMinus() => Assert.That(TimingLine.FormatMs(-5)[0], Is.EqualTo('−'));
}
