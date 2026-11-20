// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using System;
using System.Collections.Generic;
using System.Linq;
using Sakura.Framework.Allocation;
using Sakura.Framework.Extensions.ColorExtensions;
using Sakura.Framework.Extensions.DrawableExtensions;
using Sakura.Framework.Graphics.Containers;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Graphics.Transforms;
using Sakura.Framework.Input;
using Sakura.Framework.Maths;
using Sakura.Framework.Reactive;
using Yuuki.Game.Audio;
using Yuuki.Game.Graphics.Colors;
using Yuuki.Game.Graphics.Text;

namespace Yuuki.Game.Graphics.UserInterface;

/// <summary>
/// One of a <see cref="PreviewChoicePicker{T}"/>'s choices: its value, its name, and what makes the preview of it.
/// </summary>
public sealed record PreviewChoice<T>(T Value, string Label, Func<Drawable> CreatePreview);

/// <summary>
/// A card choice for live card preview
/// </summary>
public partial class PreviewChoicePicker<T> : Container
{
    public const float GAP = 20;
    public const float LABEL_HEIGHT = 56;

    private readonly PreviewChoice<T>[] choices;
    private readonly List<Card> cards = new List<Card>();
    private bool previewsMade;

    /// <summary>
    /// The picked value.
    /// </summary>
    public readonly Reactive<T> Current;

    [Resolved(canBeNull: true)]
    private UISoundPlayer? uiSounds { get; set; }

    public PreviewChoicePicker(IEnumerable<PreviewChoice<T>> choices)
    {
        this.choices = choices.ToArray();
        Current = new Reactive<T>(this.choices[0].Value);
        RelativeSizeAxes = Axes.X;
        // Laid out each frame from its width, but never 0 tall: a drawable masked away (as a 0-tall one is) isn't updated.
        Height = 300;
    }

    [BackgroundDependencyLoader]
    private void load([CanBeNull] IYuukiColorProvider? colorProvider, [CanBeNull] ScreenPalette? screenPalette)
    {
        YuukiColorPalette palette = ScreenPalette.Resolve(screenPalette, colorProvider);

        foreach (PreviewChoice<T> choice in choices)
        {
            var card = new Card(choice.Label, palette)
            {
                Action = () =>
                {
                    if (EqualityComparer<T>.Default.Equals(Current.Value, choice.Value))
                        return;

                    uiSounds?.Play(UISound.Select);
                    Current.Value = choice.Value;
                }
            };

            cards.Add(card);
            Add(card);
        }
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        BindValueChanged(Current, e =>
        {
            for (int i = 0; i < choices.Length; i++)
                cards[i].Picked = EqualityComparer<T>.Default.Equals(choices[i].Value, e.NewValue);
        }, true);
    }

    public override void Update()
    {
        base.Update();

        // Not while hidden: Sakura still updates what's hidden, so the settings closed would make them all at the start.
        if (!previewsMade && !IsEffectivelyHidden)
        {
            previewsMade = true;

            for (int i = 0; i < choices.Length; i++)
                cards[i].SetPreview(choices[i].CreatePreview());
        }

        float width = Math.Max(0, (DrawWidth - GAP * (cards.Count - 1)) / Math.Max(1, cards.Count));
        float height = width * 9 / 16 + LABEL_HEIGHT;

        for (int i = 0; i < cards.Count; i++)
        {
            cards[i].Size = new Vector2(width, height);
            cards[i].X = i * (width + GAP);
        }

        Height = height;
    }

    /// <summary>
    /// The cards, in order (tests).
    /// </summary>
    public IReadOnlyList<Drawable> Cards => cards;

    /// <summary>
    /// Whether card <paramref name="index"/> is the picked one (tests).
    /// </summary>
    public bool IsPicked(int index) => cards[index].Picked;

    /// <summary>
    /// The preview in card <paramref name="index"/>, once made (tests).
    /// </summary>
    public Drawable? PreviewOf(int index) => cards[index].Preview;

    private partial class Card : ClickableContainer
    {
        private const float corner = 16;
        private const float radio_size = 22;
        private const double duration = 200;

        private readonly YuukiColorPalette palette;
        private readonly Container frame;
        private readonly Container previewHolder;
        private readonly Box hoverLayer;
        private readonly Container radio;
        private readonly Circle radioDot;
        private bool picked;

        public Drawable? Preview { get; private set; }

        public Card(string text, YuukiColorPalette palette)
        {
            this.palette = palette;

            Child = frame = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                CornerRadius = corner,
                BorderThickness = 2,
                BorderColor = palette.Text.WithAlpha(0.2f),
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Color = palette.Surface.Darken(0.08f)
                    },
                    // Clipped to its own part, so what the preview draws past its edges (a hit's burst) stays off the label.
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding { Bottom = LABEL_HEIGHT },
                        Child = previewHolder = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true
                        }
                    },
                    // Material's state layer: a light wash over the card under the pointer.
                    hoverLayer = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Color = palette.Text,
                        Alpha = 0,
                        AlwaysPresent = true
                    },
                    new Container
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        RelativeSizeAxes = Axes.X,
                        Height = LABEL_HEIGHT,
                        Padding = new MarginPadding { Left = 18, Right = 18 },
                        Children = new Drawable[]
                        {
                            radio = new Container
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Size = new Vector2(radio_size),
                                Masking = true,
                                CornerRadius = radio_size / 2,
                                BorderThickness = 2,
                                BorderColor = palette.Text.WithAlpha(0.45f),
                                Child = new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Alpha = 0,
                                    AlwaysPresent = true
                                }
                            },
                            radioDot = new Circle
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.Centre,
                                X = radio_size / 2,
                                Size = new Vector2(radio_size - 10),
                                Color = palette.Control,
                                Scale = Vector2.Zero
                            },
                            new SpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                X = radio_size + 12,
                                Text = text,
                                Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, 22, FontWeight.Bold),
                                Color = palette.Text
                            }
                        }
                    }
                }
            };
        }

        public void SetPreview(Drawable preview)
        {
            Preview = preview;
            previewHolder.Child = preview;
        }

        public bool Picked
        {
            get => picked;
            set
            {
                picked = value;

                frame.BorderThickness = value ? 3 : 2;
                frame.FadeBorderColorTo(value ? palette.Control : palette.Text.WithAlpha(0.2f), duration, Easing.OutQuint);
                radio.FadeBorderColorTo(value ? palette.Control : palette.Text.WithAlpha(0.45f), duration, Easing.OutQuint);
                radioDot.ScaleTo(value ? 1f : 0f, duration, UserInterfaceConstant.SoftBounce);
            }
        }

        public override bool OnHover(MouseEvent e)
        {
            hoverLayer.FadeTo(0.08f, 150, Easing.OutQuint);
            return base.OnHover(e);
        }

        public override bool OnHoverLost(MouseEvent e)
        {
            hoverLayer.FadeTo(0, 150, Easing.OutQuint);
            return base.OnHoverLost(e);
        }
    }
}
