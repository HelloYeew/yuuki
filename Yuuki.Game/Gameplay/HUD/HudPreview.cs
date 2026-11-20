// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using System.Collections.Generic;
using System.Linq;
using Sakura.Framework.Allocation;
using Sakura.Framework.Extensions.ColorExtensions;
using Sakura.Framework.Graphics.Containers;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Maths;
using Yuuki.Game.Beatmaps;
using Yuuki.Game.Beatmaps.ControlPoints;
using Yuuki.Game.Configurations;
using Yuuki.Game.Gameplay.Replays;
using Yuuki.Game.Graphics.Containers;
using Yuuki.Game.Graphics.Screens;
using Yuuki.Game.Graphics.UserInterface.Overlay;

namespace Yuuki.Game.Gameplay.HUD;

/// <summary>
/// <see cref="GameplayContainer"/> live in <see cref="SettingsOverlay"/>
/// </summary>
public partial class HudPreview : Container
{
    /// <summary>
    /// The gameplay canvas it's drawn at, then fitted to its size.
    /// </summary>
    private static readonly Vector2 canvas = new Vector2(1920, 1080);

    private const int note_count = 40;
    private const double note_gap = 250;

    /// <summary>
    /// How long after the last note it goes round again.
    /// </summary>
    private const double tail = 1200;

    /// <summary>
    /// How far off each press is, in ms, round and round (negative early): mostly a Bloom, and a Critical, Break or Hit
    /// either way among them.
    /// </summary>
    private static readonly double[] errors = { -6, 12, -28.4, 3, 41.2, -8, -61.7, 15, 2, -35.6, 9, 104.3, -4, 26.8, -11, 57.9, 5, -18, 33.1, -2 };

    /// <summary>
    /// The note it lets go by, for a miss.
    /// </summary>
    private const int missed_note = 29;

    /// <summary>
    /// The tempo it's charted at, when there's no song to take one from.
    /// </summary>
    private const double default_bpm = 120;

    private readonly HudLayout? layout;
    private readonly bool songBackground;
    private PlayableBeatmap chart = null!;
    private GameplayContainer gameplay = null!;
    private double loopEnd;
    private bool stopped;

    [Resolved(canBeNull: true)]
    private YuukiConfigManager? config { get; set; }

    [Resolved(canBeNull: true)]
    private WorkingBeatmap? workingBeatmap { get; set; }

    public override bool HandlePositionalInput => false;

    public override bool HandleNonPositionalInput => false;

    /// <param name="layout">The layout it plays in; null follows the player's setting (<see cref="YuukiSetting.HudLayout"/>).</param>
    /// <param name="songBackground">
    /// Whether it plays over the song's background as play shows it, dimmed and blurred by the settings (<see cref="PlayBackdrop"/>),
    /// rather than a plain dark one.
    /// </param>
    public HudPreview(HudLayout? layout = null, bool songBackground = false)
    {
        this.layout = layout;
        this.songBackground = songBackground;
        RelativeSizeAxes = Axes.Both;
    }

    [BackgroundDependencyLoader]
    private void load()
    {
        chart = Chart();
        double preempt = GameplayScreen.ScrollPreempt(config, chart);
        loopEnd = chart.LastNoteTime + tail;

        Child = new DrawSizePreservingFillContainer
        {
            RelativeSizeAxes = Axes.Both,
            TargetDrawSize = canvas,
            Children = new Drawable[]
            {
                songBackground
                    ? Backdrop = new PlayBackdrop()
                    // Where a song's background would be, dimmed.
                    : new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Color = ColorExtensions.FromHex("#2A2540")
                    },
                gameplay = new GameplayContainer(chart)
                {
                    Replay = Replay(chart),
                    Layout = layout,
                    Muted = true,
                    LeadInTime = preempt,
                    SongLength = loopEnd,
                    Preempt = preempt
                }
            }
        };
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();

        // The notes follow the scroll speed as it's changed, at the song's tempo for "Follow song BPM".
        if (config != null)
        {
            BindValueChanged(config.Get<int>(YuukiSetting.ScrollSpeed), _ => updateScrollSpeed());
            BindValueChanged(config.Get<bool>(YuukiSetting.ScrollSpeedFollowsBpm), _ => updateScrollSpeed());
        }

        if (workingBeatmap != null)
        {
            BindValueChanged(workingBeatmap.ReactiveWorkingBeatmap, _ => updateScrollSpeed());
            BindValueChanged(workingBeatmap.ReactiveWorkingBeatmapSet, _ => updateScrollSpeed());
        }

        updateScrollSpeed();
        gameplay.Restart();
    }

    /// <summary>
    /// Charts it at the song's tempo and scrolls it as play would: the notes stay where they are, only how long each is on
    /// screen changes, which is all a tempo changes about how play looks.
    /// </summary>
    private void updateScrollSpeed()
    {
        chart.ControlPoints.Clear();
        chart.ControlPoints.Add(new TimingPoint(0, 60000 / songBpm()));

        double preempt = GameplayScreen.ScrollPreempt(config, chart);
        gameplay.Preempt = preempt;
        gameplay.LeadInTime = preempt;
    }

    private double songBpm()
    {
        // The difficulty's own timing, or failing that the song's listed tempo.
        ControlPointInfo? points = workingBeatmap?.ReactiveWorkingBeatmap.Value?.ControlPoints;
        double bpm = points?.HasTiming == true ? points.TimingPointAt(0).Bpm : workingBeatmap?.ReactiveWorkingBeatmapSet.Value?.BPM ?? default_bpm;
        return double.IsFinite(bpm) && bpm > 0 ? bpm : default_bpm;
    }

    /// <summary>
    /// Stopped while hidden (the settings closed): Sakura still updates a hidden drawable's children, and only skips one
    /// masked away, so it would go on playing for nobody. Shown again, it starts over.
    /// </summary>
    public override void UpdateSubTree()
    {
        if (IsLoaded && IsEffectivelyHidden)
        {
            if (!stopped)
            {
                stopped = true;
                gameplay.Stop();
            }

            return;
        }

        if (stopped)
        {
            stopped = false;
            gameplay.Restart();
        }

        base.UpdateSubTree();
    }

    /// <summary>
    /// Whether it's stopped, for being hidden (tests).
    /// </summary>
    public bool Stopped => stopped;

    public override void Update()
    {
        base.Update();

        if (gameplay.GameplayClock.CurrentTime > loopEnd)
            gameplay.Restart();
    }

    /// <summary>
    /// The layout it shows; null, the player's.
    /// </summary>
    public HudLayout? Layout => layout;

    /// <summary>
    /// What it plays (tests).
    /// </summary>
    public GameplayContainer Gameplay => gameplay;

    /// <summary>
    /// The song's background it plays over, if it does (tests).
    /// </summary>
    public PlayBackdrop? Backdrop { get; private set; }

    /// <summary>
    /// The chart it plays: a note every quarter of a second across four lanes, back and forth, with a chord every eighth.
    /// </summary>
    public static PlayableBeatmap Chart()
    {
        int[] path = { 0, 1, 2, 3, 2, 1 };
        var notes = new List<BeatmapNote>();

        for (int i = 0; i < note_count; i++)
        {
            int lane = path[i % path.Length];
            double time = i * note_gap;
            notes.Add(new BeatmapNote { Type = NoteType.Tap, Lane = (NoteLane)lane, StartTime = time, EndTime = time });

            if (i % 8 == 7)
                notes.Add(new BeatmapNote { Type = NoteType.Tap, Lane = (NoteLane)(3 - lane), StartTime = time, EndTime = time });
        }

        return new PlayableBeatmap(notes.ToArray(), laneCount: 4);
    }

    /// <summary>
    /// Its presses: each note pressed by <see cref="errors"/> and let go of soon after, but for one let go by.
    /// </summary>
    public static ReplayData Replay(PlayableBeatmap chart)
    {
        var inputs = new List<ReplayInput>();
        int pressed = 0;

        for (int i = 0; i < chart.Notes.Length; i++)
        {
            BeatmapNote note = chart.Notes[i];
            int lane = (int)note.Lane;

            if (i != missed_note)
            {
                double press = note.StartTime + errors[pressed++ % errors.Length];
                inputs.Add(new ReplayInput(press, ReplayInputKind.LanePress, lane));
                inputs.Add(new ReplayInput(press + 80, ReplayInputKind.LaneRelease, lane));
            }
        }

        return new ReplayData
        {
            ChartLength = chart.LastNoteTime,
            Inputs = inputs.OrderBy(input => input.Time).ToList()
        };
    }
}
