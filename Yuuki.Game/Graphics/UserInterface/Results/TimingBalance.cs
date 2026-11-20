// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using System;
using Sakura.Framework.Allocation;
using Sakura.Framework.Graphics.Colors;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Utilities;
using Yuuki.Game.Configurations;
using Yuuki.Game.Graphics.Colors;
using Yuuki.Game.Graphics.Text;

namespace Yuuki.Game.Graphics.UserInterface.Results;

public partial class TimingBalance : Container
{
    public const float HEIGHT = 22;

    private const float bar_height = 12;
    private const float gap = 10;

    private readonly SpriteText earlyText;
    private readonly SpriteText lateText;
    private readonly Container bar;
    private readonly Box earlyFill;
    private readonly Box lateFill;
    private readonly Box middle;

    private int early;
    private int late;
    private float progress = 1;
    private bool swapped;

    // The words' room, grown to the widest they've been, so the bar doesn't shift as the counts roll up.
    private float earlyRoom;
    private float lateRoom;

    [Resolved(canBeNull: true)]
    private YuukiConfigManager? config { get; set; }

    public TimingBalance(YuukiColorPalette palette)
    {
        RelativeSizeAxes = Axes.X;
        Height = HEIGHT;

        Children = new Drawable[]
        {
            earlyText = label(Anchor.CentreLeft, palette),
            bar = new Container
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Height = bar_height,
                Masking = true,
                CornerRadius = bar_height / 2,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Color = palette.Text,
                        Alpha = 0.15f
                    },
                    earlyFill = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Width = 0
                    },
                    lateFill = new Box
                    {
                        Anchor = Anchor.TopRight,
                        Origin = Anchor.TopRight,
                        RelativeSizeAxes = Axes.Both,
                        Width = 0
                    },
                    // Cut in the panel's own color, so it reads over either side.
                    middle = new Box
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopCentre,
                        RelativeSizeAxes = Axes.Y,
                        Width = 2,
                        Color = palette.Surface
                    }
                }
            },
            lateText = label(Anchor.CentreRight, palette)
        };

        updateColors();
        apply();
    }

    private static SpriteText label(Anchor anchor, YuukiColorPalette palette) => new SpriteText
    {
        Anchor = anchor,
        Origin = anchor,
        Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, 14, FontWeight.Bold),
        LetterSpacing = 0.7f,
        Color = ResultsInk.Label(palette)
    };

    [BackgroundDependencyLoader]
    private void load()
    {
        if (config == null)
            return;

        BindValueChanged(config.Get<bool>(YuukiSetting.SwapTimingColors), e =>
        {
            swapped = e.NewValue;
            updateColors();
        }, true);
    }

    private void updateColors()
    {
        earlyFill.Color = TimingColors.DeepFor(true, swapped);
        lateFill.Color = TimingColors.DeepFor(false, swapped);
    }

    /// <summary>
    /// The run's early and late presses.
    /// </summary>
    public void Set(int early, int late)
    {
        this.early = early;
        this.late = late;
        apply();
    }

    /// <summary>
    /// How far the counts and the bar have rolled up, 0–1.
    /// </summary>
    public float Progress
    {
        get => progress;
        set
        {
            progress = value;
            apply();
        }
    }

    private void apply()
    {
        int both = early + late;

        earlyText.Text = $"EARLY {(int)MathF.Round(early * progress)}";
        lateText.Text = $"{(int)MathF.Round(late * progress)} LATE";

        // Each fills its share of the bar from its own end; rolling up, they grow toward where they'll meet.
        earlyFill.Width = both == 0 ? 0 : (float)early / both * progress;
        lateFill.Width = both == 0 ? 0 : (float)late / both * progress;
    }

    public override void Update()
    {
        base.Update();

        earlyRoom = Math.Max(earlyRoom, earlyText.DrawWidth);
        lateRoom = Math.Max(lateRoom, lateText.DrawWidth);

        float x = earlyRoom + gap;
        float width = Math.Max(0, DrawWidth - earlyRoom - lateRoom - 2 * gap);

        // Only on a change: setting them lays the bar out again.
        if (!Precision.AlmostEquals(bar.X, x) || !Precision.AlmostEquals(bar.Width, width))
        {
            bar.X = x;
            bar.Width = width;
        }
    }

    /// <summary>
    /// The words either side, early then late (tests).
    /// </summary>
    public (string Early, string Late) Shown => (earlyText.Text, lateText.Text);

    /// <summary>
    /// How much of the bar each side fills, 0–1 (tests).
    /// </summary>
    public (float Early, float Late) Fill => (earlyFill.Width, lateFill.Width);

    /// <summary>
    /// The early and late sides' colors (tests).
    /// </summary>
    public (Color Early, Color Late) Colors => (earlyFill.Color, lateFill.Color);

    /// <summary>
    /// The mark at the middle (tests).
    /// </summary>
    public Drawable Middle => middle;
}
