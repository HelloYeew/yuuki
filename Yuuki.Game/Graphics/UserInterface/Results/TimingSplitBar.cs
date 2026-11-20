// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using System;
using Sakura.Framework.Allocation;
using Sakura.Framework.Extensions.ColorExtensions;
using Sakura.Framework.Graphics.Colors;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Maths;
using Yuuki.Game.Configurations;
using Yuuki.Game.Graphics.Colors;
using Yuuki.Game.Graphics.Text;

namespace Yuuki.Game.Graphics.UserInterface.Results;

public partial class TimingSplitBar : Container
{
    public const float WIDTH = 170;
    public const float HEIGHT = 18;

    private const float count_width = 38;
    private const float gap = 6;
    private const float bar_height = 10;
    private const float bar_width = WIDTH - 2 * (count_width + gap);

    private readonly SpriteText earlyText;
    private readonly SpriteText lateText;
    private readonly Box earlyFill;
    private readonly Box lateFill;

    private int early;
    private int late;
    private float progress = 1;
    private bool swapped;

    [Resolved(canBeNull: true)]
    private YuukiConfigManager? config { get; set; }

    public TimingSplitBar(YuukiColorPalette palette)
    {
        Size = new Vector2(WIDTH, HEIGHT);

        Children = new Drawable[]
        {
            earlyText = count(Anchor.CentreRight, count_width, palette),
            new Container
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                X = count_width + gap,
                Size = new Vector2(bar_width, bar_height),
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
                    // From the middle out: early leftward, late rightward.
                    earlyFill = new Box
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopRight,
                        RelativeSizeAxes = Axes.Both,
                        Width = 0
                    },
                    lateFill = new Box
                    {
                        Anchor = Anchor.TopCentre,
                        Origin = Anchor.TopLeft,
                        RelativeSizeAxes = Axes.Both,
                        Width = 0
                    }
                }
            },
            // The middle, standing out past the bar so an empty side still shows where it starts.
            new Box
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.Centre,
                X = count_width + gap + bar_width / 2,
                Size = new Vector2(2, HEIGHT),
                Color = palette.Text.WithAlpha(0.5f)
            },
            lateText = count(Anchor.CentreLeft, WIDTH - count_width, palette)
        };

        updateColors();
    }

    private static SpriteText count(Anchor origin, float x, YuukiColorPalette palette) => new SpriteText
    {
        Anchor = Anchor.CentreLeft,
        Origin = origin,
        X = x,
        Text = "0",
        Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, 15, FontWeight.Bold),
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
    /// The counts it shows.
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

        earlyText.Text = ((int)MathF.Round(early * progress)).ToString();
        lateText.Text = ((int)MathF.Round(late * progress)).ToString();
        earlyFill.Width = both == 0 ? 0 : 0.5f * early / both * progress;
        lateFill.Width = both == 0 ? 0 : 0.5f * late / both * progress;
    }

    /// <summary>
    /// The counts shown, early then late (tests).
    /// </summary>
    public (string Early, string Late) Shown => (earlyText.Text, lateText.Text);

    /// <summary>
    /// How much of the bar each side takes, 0–0.5 of it (tests).
    /// </summary>
    public (float Early, float Late) Fill => (earlyFill.Width, lateFill.Width);

    /// <summary>
    /// The early and late sides' colors (tests).
    /// </summary>
    public (Color Early, Color Late) Colors => (earlyFill.Color, lateFill.Color);
}
