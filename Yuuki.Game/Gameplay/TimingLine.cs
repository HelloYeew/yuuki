// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using System;
using System.Globalization;
using Sakura.Framework.Allocation;
using Sakura.Framework.Graphics.Colors;
using Sakura.Framework.Graphics.Containers;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Reactive;
using Yuuki.Game.Beatmaps;
using Yuuki.Game.Configurations;
using Yuuki.Game.Gameplay.Scoring;
using Yuuki.Game.Graphics.Colors;
using Yuuki.Game.Graphics.Text;

namespace Yuuki.Game.Gameplay;

public partial class TimingLine : FlowContainer
{
    public const float FONT_SIZE = 20;

    private const float unit_size = 14;

    /// <summary>
    /// Between the word and the number.
    /// </summary>
    private const float word_gap = 7;

    /// <summary>
    /// How far the smaller "ms" is lifted, so it sits on the number's baseline rather than its box's bottom: the two
    /// sizes apart, times Quicksand's descent (a quarter of its size).
    /// </summary>
    private const float unit_lift = (FONT_SIZE - unit_size) * 0.25f;

    private readonly SpriteText word;
    private readonly SpriteText amount;
    private readonly SpriteText unit;

    // Null with no settings to go by (some tests), which is as if they were at their defaults.
    private Reactive<bool>? showTiming;
    private Reactive<bool>? swapColors;

    public static string? TimingWord(JudgementResult judgement)
    {
        bool saysWhich = judgement.Result is HitResult.Critical or HitResult.Break or HitResult.Hit;

        if (!saysWhich || judgement.Note.Type is NoteType.Pass or NoteType.Touch || judgement.TimingError == 0)
            return null;

        return judgement.TimingError < 0 ? "EARLY" : "LATE";
    }

    public static string FormatMs(double error)
    {
        double size = Math.Max(0.1, Math.Round(Math.Abs(error), 1, MidpointRounding.AwayFromZero));
        return (error < 0 ? "−" : "+") + size.ToString("0.0", CultureInfo.InvariantCulture);
    }

    public TimingLine()
    {
        AutoSizeAxes = Axes.Both;
        Direction = FlowDirection.Horizontal;
        Alpha = 0;

        Children = new Drawable[]
        {
            word = text(FONT_SIZE),
            amount = text(FONT_SIZE),
            // In a box padded underneath, since the flow places what it holds: a child's own Y would be overwritten.
            new Container
            {
                Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft,
                AutoSizeAxes = Axes.Both,
                Padding = new MarginPadding { Left = 1, Bottom = unit_lift },
                Child = unit = text(unit_size)
            }
        };

        word.LetterSpacing = 1.6f;
        amount.Margin = new MarginPadding { Left = word_gap };
        unit.Text = "ms";
    }

    private static SpriteText text(float size) => new SpriteText
    {
        Anchor = Anchor.BottomLeft,
        Origin = Anchor.BottomLeft,
        Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, (int)size, FontWeight.Bold)
    };

    [BackgroundDependencyLoader]
    private void load([CanBeNull] YuukiConfigManager? config)
    {
        showTiming = config?.Get<bool>(YuukiSetting.ShowTiming);
        swapColors = config?.Get<bool>(YuukiSetting.SwapTimingColors);
    }

    /// <summary>
    /// Says what there is to say about <paramref name="judgement"/>, or hides with nothing to.
    /// </summary>
    /// <returns>Whether it says anything.</returns>
    public bool Show(JudgementResult judgement)
    {
        string? which = showTiming?.Value == false ? null : TimingWord(judgement);

        if (which == null)
        {
            ClearDisplay();
            return false;
        }

        Color color = TimingColors.For(judgement.TimingError < 0, swapColors?.Value ?? false);

        word.Text = which;
        amount.Text = FormatMs(judgement.TimingError);
        word.Color = amount.Color = unit.Color = color;
        Alpha = 1;
        return true;
    }
    
    public void ClearDisplay()
    {
        word.Text = "";
        amount.Text = "";
        Alpha = 0;
    }

    /// <summary>
    /// What it says, as one line ("EARLY −57.6ms"), or null while it says nothing (tests).
    /// </summary>
    public string? ShownText => Alpha > 0 ? $"{word.Text} {amount.Text}{unit.Text}" : null;

    /// <summary>
    /// The color it says it in (tests).
    /// </summary>
    public Color ShownColor => word.Color;
}
