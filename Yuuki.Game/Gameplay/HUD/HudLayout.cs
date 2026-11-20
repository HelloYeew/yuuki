// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

namespace Yuuki.Game.Gameplay.HUD;

/// <summary>
/// Where the combo, the judgements and the early/late line go during play.
/// </summary>
public enum HudLayout
{
    /// <summary>
    /// The combo beside the highway, popping with each hit; the judgement in the middle with the early/late line under it.
    /// </summary>
    Classic,

    /// <summary>
    /// A calm combo in the middle of the highway, behind the notes; the early/late line above it, and each judgement in the
    /// lane it was hit in.
    /// </summary>
    Center
}
