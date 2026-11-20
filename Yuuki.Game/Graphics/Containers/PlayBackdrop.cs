// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using System;
using Sakura.Framework.Allocation;
using Sakura.Framework.Extensions.ColorExtensions;
using Sakura.Framework.Graphics.Colors;
using Sakura.Framework.Graphics.Containers;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Graphics.Textures;
using Sakura.Framework.Graphics.Video;
using Sakura.Framework.Maths;
using Sakura.Framework.Platform;
using Sakura.Framework.Reactive;
using Yuuki.Game.Beatmaps;
using Yuuki.Game.Configurations;
using Yuuki.Game.Graphics.UserInterface;

namespace Yuuki.Game.Graphics.Containers;

/// <summary>
/// The song's background as play shows it, drawn again for a preview of play: the working song's background, its video
/// mirrored from the screen's (unless videos are off during play), blurred and dimmed by the player's settings, all of
/// them followed live.
/// </summary>
public partial class PlayBackdrop : Container
{
    /// <summary>
    /// What the copy is decoded at: a preview is never more than half a screen.
    /// </summary>
    private static readonly Vector2 decode_size = new Vector2(960, 540);

    [Resolved(canBeNull: true)]
    private YuukiBackground? screenBackground { get; set; }

    [Resolved(canBeNull: true)]
    private WorkingBeatmap? workingBeatmap { get; set; }

    [Resolved(canBeNull: true)]
    private Storage? storage { get; set; }

    [Resolved(canBeNull: true)]
    private YuukiConfigManager? config { get; set; }

    private readonly BufferedContainer blur;
    private readonly DelayedLoadCover copy;
    private readonly Container videoCopy;
    private readonly VideoMirror video;
    private readonly Box dim;

    private Reactive<int>? backgroundDim;
    private Reactive<int>? backgroundBlur;
    private Reactive<bool>? disableVideo;
    private Reactive<bool>? disableGameplayVideo;

    public PlayBackdrop()
    {
        RelativeSizeAxes = Axes.Both;

        Children = new Drawable[]
        {
            blur = new BufferedContainer
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    copy = new DelayedLoadCover
                    {
                        RelativeSizeAxes = Axes.Both,
                        DecodeTargetSize = decode_size,
                        // With no song, the dark the previews without a background have, not a black hole.
                        PlaceholderColor = ColorExtensions.FromHex("#2A2540")
                    },
                    videoCopy = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Alpha = 0,
                        Child = video = new VideoMirror
                        {
                            Anchor = Anchor.Centre,
                            Origin = Anchor.Centre,
                            RelativeSizeAxes = Axes.Both,
                            FillMode = TextureFillMode.Fill
                        }
                    }
                }
            },
            dim = new Box
            {
                RelativeSizeAxes = Axes.Both,
                Color = Color.Black,
                Alpha = 0
            }
        };
    }

    [BackgroundDependencyLoader]
    private void load()
    {
        if (config == null)
            return;

        backgroundDim = config.Get<int>(YuukiSetting.BackgroundDim);
        backgroundBlur = config.Get<int>(YuukiSetting.BackgroundBlur);
        disableVideo = config.Get<bool>(YuukiSetting.DisableVideo);
        disableGameplayVideo = config.Get<bool>(YuukiSetting.DisableGameplayVideo);

        // Straight to the value, no fade: it's watched while a slider is dragged.
        BindValueChanged(backgroundDim, e => dim.Alpha = YuukiBackground.PerceivedDimAlpha(Math.Clamp(e.NewValue / 100f, 0, 1)), true);
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();

        // Drawable.BindValueChanged, not the reactive's own: the working beatmap outlives this.
        if (workingBeatmap != null)
            BindValueChanged(workingBeatmap.ReactiveWorkingBeatmapSet, e => showSet(e.NewValue), true);
    }

    private void showSet(BeatmapSet? set)
    {
        // A bundled song's background is resolved by the screen's background when the song changes, so that goes first
        // (it runs in the same change notification).
        Scheduler.Add(() => copy.SetSource(set == null ? null : new BeatmapSetBackgroundSource(set, storage)));
    }

    public override void Update()
    {
        base.Update();

        bool showVideo = screenBackground?.Video != null && disableVideo?.Value != true && disableGameplayVideo?.Value != true;
        video.Source = showVideo ? screenBackground!.Video : null;
        videoCopy.Alpha = showVideo ? 1 : 0;

        // Blur is measured on screen, so a preview a third of the screen's width blurs a third as far, to look as the
        // whole screen would.
        float strength = Math.Clamp((backgroundBlur?.Value ?? 0) / 100f, 0, 1) * YuukiBackground.MAX_GAMEPLAY_BLUR;
        float screenWidth = screenBackground == null ? 0 : width(screenBackground);
        float ratio = screenWidth > 0 ? Math.Clamp(width(this) / screenWidth, 0.05f, 1) : 1;

        BlurStrength = strength * ratio;
        blur.BlurSigma = new Vector2(BlurStrength);
        // As the screen's background does: a heavy blur needs only a quarter of the pixels.
        blur.FrameBufferScale = BlurStrength > 10 ? new Vector2(0.25f) : BlurStrength > 0.5f ? new Vector2(0.5f) : Vector2.One;
    }

    private static float width(Drawable drawable) => Vector2.Distance(drawable.ScreenSpaceDrawQuad.TopLeft, drawable.ScreenSpaceDrawQuad.TopRight);

    /// <summary>
    /// How dark the dim over it is (tests).
    /// </summary>
    public float DimAlpha => dim.Alpha;

    /// <summary>
    /// How far it's blurred, on screen (tests).
    /// </summary>
    public float BlurStrength { get; private set; }

    /// <summary>
    /// Whether the song's video is showing on it (tests).
    /// </summary>
    public bool VideoShown => videoCopy.Alpha > 0;
}
