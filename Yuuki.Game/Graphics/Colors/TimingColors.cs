// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using Sakura.Framework.Extensions.ColorExtensions;
using Sakura.Framework.Graphics.Colors;

namespace Yuuki.Game.Graphics.Colors;

/// <summary>
/// Color for early and late judgment
/// </summary>
public static class TimingColors
{
    /// <summary>
    /// Early, on the dark highway.
    /// </summary>
    public static readonly Color EARLY = ColorExtensions.FromHex("#66C2FF");

    /// <summary>
    /// Late, on the dark highway.
    /// </summary>
    public static readonly Color LATE = ColorExtensions.FromHex("#FF6B5C");

    /// <summary>
    /// Early as a bar on the light results panel, where <see cref="EARLY"/> would all but vanish: about 3:1 against it.
    /// </summary>
    public static readonly Color EARLY_DEEP = ColorExtensions.FromHex("#1A56B0");

    /// <summary>
    /// Late as a bar on the light results panel: about 3:1 against it.
    /// </summary>
    public static readonly Color LATE_DEEP = ColorExtensions.FromHex("#A82329");

    /// <summary>
    /// The color for early or late on the highway, with the two swapped when <paramref name="swapped"/>.
    /// </summary>
    public static Color For(bool early, bool swapped = false) => early != swapped ? EARLY : LATE;

    /// <summary>
    /// The color for early or late on the light results panel, with the two swapped when <paramref name="swapped"/>.
    /// </summary>
    public static Color DeepFor(bool early, bool swapped = false) => early != swapped ? EARLY_DEEP : LATE_DEEP;
}
