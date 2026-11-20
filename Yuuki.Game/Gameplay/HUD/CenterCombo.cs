// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using Sakura.Framework.Extensions.DrawableExtensions;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Graphics.Transforms;
using Sakura.Framework.Maths;
using Sakura.Framework.Reactive;
using Yuuki.Game.Gameplay.Scoring;
using Yuuki.Game.Graphics.Colors;
using Yuuki.Game.Graphics.Text;

namespace Yuuki.Game.Gameplay.HUD;

/// <summary>
/// The <see cref="HudLayout.Center"/> combo
/// </summary>
public partial class CenterCombo : Container
{
    /// <summary>
    /// How see-through the number and its label are, over the highway and under the notes.
    /// </summary>
    public const float NUMBER_ALPHA = 0.7f;

    private const float number_size = 120;
    private const float label_size = 22;

    /// <summary>
    /// Every this many, the combo swells and glows gold.
    /// </summary>
    private const int milestone = 100;

    // Nunito Bold's digits at 120 run from 36 to 124 down their box: the number's box goes up by their middle, so the
    // digits are centred on the place given.
    private const float digits_top = 36;
    private const float digits_middle = 80;
    private const float digits_bottom = 124;

    /// <summary>
    /// From the digits' bottom to COMBO's capitals, and from the early/late line's baseline to the digits' top.
    /// </summary>
    private const float label_gap = 14;

    private const float timing_gap = 12;

    private readonly Container body;
    private readonly SpriteText number;
    private readonly Container timingBox;
    private readonly TimingLine timing;

    // Bumped per judgement so a newer one cancels the previous one's pending fade.
    private int timingVersion;

    /// <summary>
    /// The combo to show. A rise shows the new number (with a swell every 100); a fall to 0 breaks it.
    /// </summary>
    public readonly Reactive<int> Current = new Reactive<int>(0);

    public CenterCombo()
    {
        Origin = Anchor.Centre;
        // Room for the number and the line above it: a parent with no size draws none of its children.
        Size = new Vector2(600, 320);

        Children = new Drawable[]
        {
            body = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Size = new Vector2(600, 320),
                Alpha = 0,
                Children = new Drawable[]
                {
                    number = new SpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.TopCentre,
                        Y = -digits_middle,
                        Text = "0",
                        // Nunito's digits are all one width, so the number doesn't shuffle about its centre as it counts.
                        Font = YuukiFontUsage.GetFontUsage(Typeface.Nunito, (int)number_size, FontWeight.Bold),
                        Color = GameplayHud.TEXT_COLOR
                    },
                    new SpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.TopCentre,
                        // Quicksand's capitals start 7 down a 22 box.
                        Y = digits_bottom - digits_middle + label_gap - 7,
                        Text = "COMBO",
                        Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, (int)label_size, FontWeight.Bold),
                        LetterSpacing = 3.5f,
                        Color = GameplayHud.TEXT_COLOR,
                        Alpha = 0.8f
                    }
                }
            },
            // Not see-through, unlike the number: the line is what's read here.
            timingBox = new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.BottomCentre,
                AutoSizeAxes = Axes.Both,
                // The line's box ends a quarter of its size under its baseline.
                Y = digits_top - digits_middle - timing_gap + TimingLine.FONT_SIZE * 0.25f,
                Child = timing = new TimingLine
                {
                    Anchor = Anchor.TopCentre,
                    Origin = Anchor.TopCentre
                }
            }
        };
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        BindValueChanged(Current, onChanged, true);
    }

    private void onChanged(ValueChangedEvent<int> e)
    {
        body.ClearTransforms();
        number.ClearTransforms();

        if (e.NewValue > 0)
        {
            number.Text = e.NewValue.ToString();
            // Straight back in, even from the middle of a break's shake.
            body.X = 0;
            body.Scale = Vector2.One;
            body.Alpha = NUMBER_ALPHA;
            number.Color = GameplayHud.TEXT_COLOR;

            if (e.NewValue > e.OldValue && e.NewValue % milestone == 0)
            {
                body.Scale = new Vector2(1.05f);
                body.ScaleTo(1f, 800, Easing.OutQuint);
                number.Color = JudgementColors.CRITICAL;
                number.FadeToColor(GameplayHud.TEXT_COLOR, 800, Easing.OutQuint);
            }

            return;
        }

        if (e.OldValue > 0)
        {
            // Broken: the old number reddens, shakes a little and goes.
            number.Color = JudgementColors.MISS;
            number.FadeToColor(GameplayHud.TEXT_COLOR, 500, Easing.OutQuint);
            body.Scale = Vector2.One;
            body.X = 4;
            body.MoveToX(0, 400, Easing.OutElastic);
            body.FadeOut(450, Easing.InQuint);
        }
        else
            body.Alpha = 0;
    }

    /// <summary>
    /// Says above the number which way <paramref name="judgement"/> missed and by how much, for a moment, or clears the
    /// line for a judgement with nothing to say: it always speaks for the latest one.
    /// </summary>
    public void ShowTiming(JudgementResult judgement)
    {
        int version = ++timingVersion;
        timingBox.ClearTransforms();

        if (!timing.Show(judgement))
            return;

        timingBox.Alpha = 1;
        Scheduler.AddDelayed(() =>
        {
            if (version == timingVersion)
                timingBox.FadeOut(250, Easing.OutQuint);
        }, 350);
    }

    /// <summary>
    /// Shows the combo as it is now with nothing moving, and no line (on restart, or after a replay's seek).
    /// </summary>
    public void ResetDisplay()
    {
        timingVersion++;
        timingBox.ClearTransforms();
        timing.ClearDisplay();

        body.ClearTransforms();
        number.ClearTransforms();
        body.X = 0;
        body.Scale = Vector2.One;
        body.Alpha = Current.Value > 0 ? NUMBER_ALPHA : 0;
        number.Color = GameplayHud.TEXT_COLOR;
        number.Text = Current.Value.ToString();
    }

    /// <summary>
    /// Whether the number is up (tests).
    /// </summary>
    public bool Shown => body.Alpha > 0;

    /// <summary>
    /// The number shown (tests).
    /// </summary>
    public string Text => number.Text;

    /// <summary>
    /// How see-through the number is now (tests).
    /// </summary>
    public float NumberAlpha => body.Alpha;

    /// <summary>
    /// The line above the number (tests).
    /// </summary>
    public TimingLine Timing => timing;

    /// <summary>
    /// Whether the line above the number is showing (tests).
    /// </summary>
    public bool TimingShown => timingBox.Alpha > 0 && timing.ShownText != null;
}
