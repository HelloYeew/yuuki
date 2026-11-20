// This code is part of yuuki. project. Licensed under the MIT License.
// See the LICENSE file for full license text.

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System;
using Sakura.Framework;
using Sakura.Framework.Allocation;
using Sakura.Framework.Audio;
using Sakura.Framework.Configurations;
using Sakura.Framework.Extensions.ColorExtensions;
using Sakura.Framework.Extensions.DrawableExtensions;
using Sakura.Framework.Extensions.ObjectExtensions;
using Sakura.Framework.Graphics.Colors;
using Sakura.Framework.Graphics.Containers;
using Sakura.Framework.Graphics.Drawables;
using Sakura.Framework.Graphics.Performance;
using Sakura.Framework.Graphics.Primitives;
using Sakura.Framework.Graphics.Textures;
using Sakura.Framework.Graphics.Transforms;
using Sakura.Framework.Input;
using Sakura.Framework.Platform;
using Sakura.Framework.Platform.Dialogs;
using Sakura.Framework.Reactive;
using Sakura.Framework.Threading;
using Yuuki.Game.Audio;
using Yuuki.Game.Configurations;
using Yuuki.Game.Database;
using Yuuki.Game.Gameplay;
using Yuuki.Game.Gameplay.HUD;
using Yuuki.Game.Graphics.Colors;
using Yuuki.Game.Graphics.Containers;
using Yuuki.Game.Graphics.Text;
using Yuuki.Game.Graphics.Screens;
using Yuuki.Game.Graphics.ScreenStacks;
using Yuuki.Game.Graphics.UserInterface.Results;
using Vector2 = Sakura.Framework.Maths.Vector2;

namespace Yuuki.Game.Graphics.UserInterface.Overlay;

public partial class SettingsOverlay : FocusedOverlayContainer
{
    private const float control_width = 360;
    private const float sidebar_x = 48;
    private const float sidebar_width = 260;

    /// <summary>
    /// Space around the panel: it takes everything right of the sidebar, to the window's edges.
    /// </summary>
    private const float panel_margin = 48;

    /// <summary>
    /// The phone's: a narrower sidebar and smaller margins, so the rows keep room for their text on a
    /// canvas as small as 1097×617, and the sidebar ends above the back button.
    /// </summary>
    private const float phone_sidebar_width = 210;

    private const float phone_panel_margin = 28;

    /// <summary>
    /// The search over the panel, and the gap between them.
    /// </summary>
    private const float search_height = 52;

    private const float search_gap = 14;

    /// <summary>
    /// How visible the settings stay while the playfield preview shows over them.
    /// </summary>
    private const float previewing_alpha = 0.4f;

    private YuukiColorPalette palette;

    private Container settingsContent = null!;
    private Container settingsBanner = null!;
    private Container panel = null!;
    private Container searchArea = null!;
    private Container panelArea = null!;
    private Container searchRow = null!;
    private SearchBox searchBox = null!;
    private FlowContainer sidebar = null!;
    private LeftBottomShearButton backButton = null!;
    private YuukiScrollableContainer scroll = null!;
    private PlayfieldPreview playfieldPreview = null!;
    private FlowContainer scrollContent = null!;

    // The Gameplay section's rows with the live game beside them.
    private Drawable gameplaySection = null!;
    private LiveGameBody gameplayBody = null!;
    private bool phoneLayout;

    private readonly List<Section> sections = new List<Section>();

    // The Controls section's keycap rows take turns waiting for a key; key presses go to the one waiting.
    private readonly KeycapCaptureGroup keyCapture = new KeycapCaptureGroup();

    [Resolved(canBeNull: true)]
    private UISoundPlayer? uiSounds { get; set; }

    [Resolved(canBeNull: true)]
    private ITextureManager? textureManager { get; set; }

    [Resolved(canBeNull: true)]
    private Storage? storage { get; set; }

    [Resolved(canBeNull: true)]
    private AppHost? host { get; set; }

    [Resolved(canBeNull: true)]
    private IPlatformHaptics? haptics { get; set; }

    [Resolved(canBeNull: true)]
    private BeatmapImportManager? importManager { get; set; }

    [Resolved(canBeNull: true)]
    private GameLayout? gameLayout { get; set; }

    [Resolved(canBeNull: true)]
    private IAudioManager? audioManager { get; set; }

    [Resolved(canBeNull: true)]
    private YuukiAudioManager? music { get; set; }

    [Resolved(canBeNull: true)]
    private YuukiScreenStack? screenStack { get; set; }

    [Resolved(canBeNull: true)]
    private OffsetManager? offsets { get; set; }

    private YuukiDropdown<string>? outputDevices;

    private const string framework_url = "https://github.com/HelloYeew/sakura";
    private const string yuuki_url = "https://github.com/HelloYeew/yuuki";
    private const string voicevox_url = "https://voicevox.hiroshiba.jp/";

    [BackgroundDependencyLoader]
    private void load(YuukiConfigManager configManager, FrameworkConfigManager frameworkConfigManager, [CanBeNull] IYuukiColorProvider? colorProvider)
    {
        RelativeSizeAxes = Axes.Both;
        Anchor = Anchor.Centre;
        Origin = Anchor.Centre;

        palette = colorProvider.IsNotNull()
            ? colorProvider!.GetPalette(YuukiScreenPart.Play)
            : DefaultYuukiColorProvider.GetDefaultPaletteForPart(YuukiScreenPart.Play);

        FlowContainer content;

        AddRange(new Drawable[]
        {
            // Everything but the playfield preview, so the settings can step back while it shows.
            settingsContent = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Bleed = Edges.All,
                        Color = palette.Backdrop,
                        Alpha = 0.85f
                    },
                    settingsBanner = createBanner(),
                    sidebar = new FlowContainer
                    {
                        Anchor = Anchor.TopLeft,
                        Origin = Anchor.TopLeft,
                        Position = new Vector2(sidebar_x, 190),
                        AutoSizeAxes = Axes.Both,
                        Direction = FlowDirection.Vertical,
                        Spacing = new Vector2(0, 10)
                    },
                    // The search spans the panel's width, over it.
                    searchArea = new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = panel_margin + search_height,
                        Padding = new MarginPadding
                        {
                            Left = sidebar_x + sidebar_width + panel_margin,
                            Right = panel_margin,
                            Top = panel_margin
                        },
                        Child = searchRow = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Alpha = 0,
                            Child = searchBox = new SearchBox
                            {
                                SettingsKeys = handleKey
                            }
                        }
                    },
                    // The panel fills whatever the window leaves beside the sidebar and under the search. Sized
                    // relatively, it follows every window resize (and any aspect ratio) by itself, with no resize
                    // handling needed.
                    panelArea = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Padding = new MarginPadding
                        {
                            Left = sidebar_x + sidebar_width + panel_margin,
                            Right = panel_margin,
                            Top = panel_margin + search_height + search_gap,
                            Bottom = panel_margin
                        },
                        Child = panel = new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            CornerRadius = 14,
                            Alpha = 0,
                            Children = new Drawable[]
                            {
                                new Box
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Color = palette.Surface,
                                    Alpha = 0.96f
                                },
                                scroll = new YuukiScrollableContainer
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    Child = scrollContent = content = new FlowContainer
                                    {
                                        RelativeSizeAxes = Axes.X,
                                        AutoSizeAxes = Axes.Y,
                                        Direction = FlowDirection.Vertical,
                                        Spacing = new Vector2(0, 36),
                                        Padding = new MarginPadding { Top = 36, Bottom = 36, Left = 44, Right = 44 }
                                    }
                                }
                            }
                        }
                    },
                    backButton = new LeftBottomShearButton
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        Position = new Vector2(-200, LeftBottomShearButton.DEFAULT_POSITION.Y),
                        Alpha = 0,
                        Action = Hide,
                        BackgroundColor = palette.Surface
                    }
                }
            },
            // Over everything, so the highway shows through the settings while it's being placed.
            playfieldPreview = new PlayfieldPreview()
        });

        // What a phone leaves out: a choice of renderer or audio driver (it has the one that works), an audio buffer
        // size (the system sizes its own: a set one takes Android off its low-latency path, and iOS queues 30 ms
        // whatever it is), a cursor, other windows to turn the volume down for, and a folder to open.
        bool phone = RuntimeInfo.IsMobile;

        addSection(content, IconUsage.Monitor, "Graphics",
            phone ? null : settingRow("Renderer", "The graphics backend the game draws with.",
                dropdown(frameworkConfigManager.Get<RendererType>(FrameworkSetting.RendererType), RendererTypes.GetSuitableRenderers()),
                "graphics api", "compatibility", "directx"),
            settingRow("Window mode", phone ? "Full screen hides the status and navigation bars; a swipe in from an edge shows them for a moment." : "Windowed, borderless or full screen.",
                dropdown(frameworkConfigManager.Get<WindowMode>(FrameworkSetting.WindowMode), host?.Window?.SupportedWindowModes ?? Enum.GetValues<WindowMode>(),
                    phone ? formatPhoneWindowMode : null),
                "fullscreen", "display", "screen", "status bar", "navigation bar", "immersive"),
            settingRow("Frame limiter", "How often frames are drawn. VSync avoids tearing; unlimited is the most responsive.",
                dropdown(frameworkConfigManager.Get<FrameSync>(FrameworkSetting.FrameLimiter), Enum.GetValues<FrameSync>()),
                "fps", "framerate", "refresh rate"),
            phone ? null : settingRow("Low latency mode", "Starts each frame just in time for the graphics card, so what you press shows sooner. Uses NVIDIA Reflex or AMD Anti-Lag 2 where your card has them, and works on any card without them. Boost is for NVIDIA cards with Reflex: it also keeps the card at full speed between frames, which can take a little more off the delay but uses more power. On any other card Boost is the same as On.",
                dropdown(frameworkConfigManager.Get<LowLatencyMode>(FrameworkSetting.LowLatencyMode), Enum.GetValues<LowLatencyMode>(), formatLowLatencyMode),
                "reflex", "anti-lag", "nvidia", "amd", "boost", "input lag", "latency"),
            settingRow("Execution mode", "Whether drawing and updating run on their own threads.",
                dropdown(frameworkConfigManager.Get<ExecutionMode>(FrameworkSetting.ExecutionMode), Enum.GetValues<ExecutionMode>()),
                "threading", "multithreaded", "performance"),
            settingRow("Hardware video decoding", "Decode background videos on the GPU where it can.",
                toggle(frameworkConfigManager.Get<bool>(FrameworkSetting.HardwareAcceleration)),
                "acceleration", "decoder", "performance"),
            settingRow("Disable background video", "Show only the background image, without decoding the beatmap's video.",
                toggle(configManager.Get<bool>(YuukiSetting.DisableVideo)),
                "no-video", "performance"));

        addSection(content, IconUsage.VolumeUp, "Audio",
            settingRow("Master volume", "Everything, together.",
                percentSlider(frameworkConfigManager.Get<double>(FrameworkSetting.MasterVolume)),
                "sound", "loudness"),
            phone ? null : settingRow("Inactive volume", "How loud the game gets, of master volume, while you're in another window.",
                percentSlider(configManager.Get<double>(YuukiSetting.InactiveVolume)),
                "unfocused", "background", "alt-tab", "minimize"),
            settingRow("Music volume", "The songs.",
                percentSlider(frameworkConfigManager.Get<double>(FrameworkSetting.TrackVolume)),
                "track", "bgm", "song"),
            settingRow("Effects volume", "Hitsounds and interface sounds.",
                percentSlider(frameworkConfigManager.Get<double>(FrameworkSetting.SampleVolume)),
                "sfx", "samples"),
            settingRow("Hitsound volume", "The notes, holds and combo break during play, on top of effects volume.",
                percentSlider(configManager.Get<double>(YuukiSetting.HitsoundVolume)),
                "samples", "sfx", "keysound"),
            settingRow("Yuuki's voice", $"On the results screen, Yuuki calls your rank and says how she felt about the run ({ResultsVoice.CREDIT}).",
                toggle(configManager.Get<bool>(YuukiSetting.ResultsVoice)),
                "speech", "character", "results", "tsumugi", "voicevox", "subtitles"),
            settingRow("Output device", "Where sound plays. The system default follows your system as its choice changes.",
                outputDeviceDropdown(frameworkConfigManager.Get<string>(FrameworkSetting.AudioDevice)),
                "device", "output", "speaker", "headphone", "bluetooth"));

        // Everything the setup screen before a song offers, so it can be set up without picking one.
        addGameplaySection(content,
            settingRow("Scroll speed", "How long a note is on screen before it reaches the line. Lower is faster.",
                intSlider(configManager.Get<int>(YuukiSetting.ScrollSpeed), 300, 1200, 10, v => $"{v} ms"),
                "note speed", "hi-speed", "velocity"),
            settingRow("Follow song BPM", "Scroll speed becomes the time at 120 BPM, so faster songs scroll faster.",
                toggle(configManager.Get<bool>(YuukiSetting.ScrollSpeedFollowsBpm)),
                "tempo", "note speed"),
            audioOffsetRow = settingRow("Audio offset", audio_offset_description,
                intSlider(configManager.Get<int>(YuukiSetting.AudioOffset), YuukiConfigManager.MIN_AUDIO_OFFSET, YuukiConfigManager.MAX_AUDIO_OFFSET, 1,
                    v => v > 0 ? $"+{v} ms" : $"{v} ms"),
                "latency", "delay", "sync", "timing", "calibrate", "headphones", "bluetooth"),
            visualOffsetRow = settingRow("Visual offset", visual_offset_description,
                intSlider(configManager.Get<int>(YuukiSetting.VisualOffset), YuukiConfigManager.MIN_VISUAL_OFFSET, YuukiConfigManager.MAX_VISUAL_OFFSET, 1,
                    v => v > 0 ? $"+{v} ms" : $"{v} ms"),
                "latency", "delay", "sync", "display", "screen", "monitor", "calibrate"),
            settingRow("How offsets work", "What Sakura measures by itself, the three offsets you set for the rest, and which one to change.",
                offsetGuideButton(),
                "latency", "delay", "sync", "timing", "audio offset", "visual offset", "help", "guide", "explain"),
            settingRow("Calibrate offsets", "Tap along to clicks, then to notes, and both offsets are worked out for you.",
                calibrateButton(),
                "latency", "delay", "sync", "timing", "audio offset", "visual offset", "wizard"),
            settingRow("Offsets by device", "What you're playing on now, every pair of headphones and screen you've played on, and every song offset.",
                offsetDevicesButton(),
                "latency", "delay", "sync", "timing", "audio offset", "visual offset", "song offset", "device", "headphones", "bluetooth",
                "display", "monitor", "per device"),
            settingRow("Background dim", "How dark the background is during play.",
                intSlider(configManager.Get<int>(YuukiSetting.BackgroundDim), 0, 100, 5, v => $"{v}%"),
                "brightness", "level"),
            settingRow("Background blur", "How blurred the background is during play.",
                intSlider(configManager.Get<int>(YuukiSetting.BackgroundBlur), 0, 100, 5, v => $"{v}%")),
            settingRow("Disable video during play", "Show only the background image while playing. Menus and song select keep the video.",
                toggle(configManager.Get<bool>(YuukiSetting.DisableGameplayVideo)),
                "no-video", "performance"),
            settingRow("Early or late", "Under a Critical, Break or Hit, which way you missed a BLOOM and by how much: EARLY −57.6ms or LATE +31.2ms. Minus is early, as on the results screen.",
                toggle(configManager.Get<bool>(YuukiSetting.ShowTiming)),
                "fast", "slow", "timing", "milliseconds", "ms", "error", "deviation", "judgement", "judgment", "bloom", "critical"),
            settingRow("Swap early and late colors", "Red for EARLY and blue for LATE, the other way round.",
                toggle(configManager.Get<bool>(YuukiSetting.SwapTimingColors)),
                "fast", "slow", "timing", "red", "blue", "colour", "sdvx"),
            wideSettingRow("HUD layout",
                hudLayoutPicker(configManager.Get<HudLayout>(YuukiSetting.HudLayout)),
                "hud", "combo", "judgement", "judgment", "lane", "middle", "centre", "side", "sdvx", "sound voltex", "early", "late"),
            // Only where there's a motor to feel.
            haptics?.IsSupported == true
                ? settingRow("Haptics", "Feel your hits: a tap for every note you hit, firmer the better the hit, and a buzz for a full combo or a fail.",
                    toggle(configManager.Get<bool>(YuukiSetting.Haptics)),
                    "vibration", "vibrate", "rumble", "taptic", "feedback", "touch")
                : null,
            settingRow("Playfield size", "How much of the window the note highway takes. It keeps its shape at any size.",
                percentSlider(configManager.Get<double>(YuukiSetting.PlayfieldSize), YuukiConfigManager.MIN_PLAYFIELD_SIZE, YuukiConfigManager.MAX_PLAYFIELD_SIZE),
                "scale", "scaling", "lanes"),
            settingRow("Horizontal position", "Where the playfield sits between the left and right of the window.",
                percentSlider(configManager.Get<double>(YuukiSetting.PlayfieldPositionX)),
                "playfield", "screen", "scaling"),
            settingRow("Vertical position", "Where a smaller playfield sits between the top and bottom of the window.",
                percentSlider(configManager.Get<double>(YuukiSetting.PlayfieldPositionY)),
                "playfield", "screen", "scaling"));

        // Any change to where the playfield goes flashes it up over the settings, so it can be placed
        // without starting a song.
        foreach (YuukiSetting setting in new[] { YuukiSetting.PlayfieldSize, YuukiSetting.PlayfieldPositionX, YuukiSetting.PlayfieldPositionY })
            BindValueChanged(configManager.Get<double>(setting), _ => showPlayfieldPreview());

        gameplaySection = sections.Single(section => section.Title == "Gameplay").Body;
        // Where the panel's top is, in the body's own space: what it holds the live game at.
        gameplayBody.PanelTop = () => scroll.CurrentScroll.Y - scrollContent.Padding.Top - gameplaySection.Y - gameplayBody.Y;

        // The keys each lane and action are on: nothing to bind on a phone, played by touch.
        if (!phone)
            addControlsSection(content, configManager);

        addSection(content, IconUsage.Palette, "Interface",
            settingRow("Original-language titles", "Show titles, artists and sources in their original script instead of romanised.",
                toggle(configManager.Get<bool>(YuukiSetting.UseUnicodeInfo)),
                "unicode", "romaji", "metadata", "language"),
            settingRow("yuuki. theme on start", "Open the game on the yuuki. theme instead of a random song.",
                toggle(configManager.Get<bool>(YuukiSetting.UseYuukiTheme)),
                "intro", "welcome", "menu music", "startup"),
            settingRow("Song list layout", "A horizontal strip of covers, or a vertical list.",
                dropdown(configManager.Get<CarouselOrientation>(YuukiSetting.CarouselOrientation), Enum.GetValues<CarouselOrientation>()),
                "carousel", "song select", "coverflow", "strip", "rail"),
            settingRow("Blur song select background", "Soften the background, and frost the glass the song list sits on. Off is lighter on slower machines.",
                toggle(configManager.Get<bool>(YuukiSetting.BlurBackground)),
                "carousel"),
            settingRow("UI scale", "How big menus, buttons and text are. Gameplay keeps its own size. A phone starts bigger, so less goes further, and from 1.4× up you get the phone layout, with bigger text and buttons.",
                multiplierSlider(configManager.Get<double>(YuukiSetting.UIScale), YuukiConfigManager.MIN_UI_SCALE, YuukiConfigManager.MAX_UI_SCALE),
                "scaling", "zoom", "interface size", "layout", "phone", "mobile", "compact", "tablet", "responsive"),
            phone ? null : settingRow("Cursor size", "How big the cursor is.",
                multiplierSlider(configManager.Get<double>(YuukiSetting.CursorSize), 0.5, 2),
                "mouse", "pointer", "scale"),
            phone ? null : settingRow("Cursor rotation", "Turn the cursor to point along a drag while a button is held.",
                toggle(configManager.Get<bool>(YuukiSetting.CursorRotate)),
                "mouse", "pointer", "rotate"),
            phone ? settingRow("Touch effects", "Stars and a petal where you tap, and a trail of stars where you drag. Never during a song.",
                toggle(configManager.Get<bool>(YuukiSetting.TouchEffects)),
                "tap", "sparkle", "stars", "petal", "sakura", "trail") : null,
            settingRow("Clock", "A face, the time, the game's running time, or all three. Clicking the clock changes it too.",
                dropdown(configManager.Get<ClockDisplayMode>(YuukiSetting.ClockDisplayMode), Enum.GetValues<ClockDisplayMode>(), formatClockMode),
                "footer", "runtime", "controller"),
            settingRow("24-hour time", "Show the time as 15:30 instead of 3:30 PM.",
                toggle(configManager.Get<bool>(YuukiSetting.Prefer24HourTime)),
                "clock", "12-hour", "am", "pm"));

        // The framework's own low-level settings, everything not offered above. Kept apart, behind a
        // warning, so they're reachable for troubleshooting without inviting casual fiddling.
        addSection(content, IconUsage.BugReport, "Debug",
            warningBanner("If you don't know what one of these does, don't touch it.",
                "They're the framework's low-level settings, here for troubleshooting."),
            phone ? null : settingRow("Game folder", "Where your settings, scores and beatmaps are kept.",
                new PillButton(palette.Control, Color.White)
                {
                    Text = "Open yuuki. folder",
                    Action = () => storage?.PresentExternally()
                },
                "files", "directory", "storage", "logs", "data"),
            settingRow("Import beatmaps", phone
                    ? "Adds osu!mania beatmaps (.osz) to your library. You can also open one with yuuki. from your files or browser."
                    : "Adds osu!mania beatmaps (.osz) to your library. You can also drop them on the window.",
                importButton(),
                "osz", "songs", "maps", "add"),
            settingRow("Performance overlay", "The frame-time graph in the corner.",
                dropdown(frameworkConfigManager.Get<PerformanceOverlayState>(FrameworkSetting.ShowFpsGraph), Enum.GetValues<PerformanceOverlayState>()),
                "fps", "framerate", "counter", "frame time"),
            settingRow("Log overlay", "The log as it's written, in the bottom-left corner (Ctrl+Shift+L).",
                toggle(frameworkConfigManager.Get<bool>(FrameworkSetting.ShowLogOverlay)),
                "console", "messages", "errors", "warnings"),
            settingRow("Zero-copy video", "Hand decoded video frames straight to the GPU, skipping a copy.",
                toggle(frameworkConfigManager.Get<bool>(FrameworkSetting.VideoZeroCopy)),
                "performance"),
            phone ? null : settingRow("Audio buffer size", "Smaller cuts audio latency; larger guards against crackling.",
                dropdown(frameworkConfigManager.Get<int>(FrameworkSetting.AudioDeviceBufferFrames), new[] { 128, 256, 512, 1024, 2048 },
                    frames => $"{frames} frames"),
                "delay", "stutter", "glitch"),
            phone ? null : settingRow("Audio driver", "The audio backend sound plays through.",
                dropdown(frameworkConfigManager.Get<AudioBackend>(FrameworkSetting.AudioBackend), AudioBackends.GetSuitableBackends()),
                "device", "output", "speaker", "headphone"),
            RuntimeInfo.IsWindows
                ? settingRow("Exclusive audio",
                    "Plays to your audio device alone, for the lowest delay. Other apps go silent while yuuki. plays, voice chat too. "
                    + "From the next time yuuki. starts.",
                    toggle(frameworkConfigManager.Get<bool>(FrameworkSetting.AudioExclusiveMode)),
                    "wasapi", "exclusive mode", "latency", "delay", "lag")
                : null,
            phone ? null : settingRow("Relative mouse mode", "Lock and hide the cursor, reading raw mouse movement.",
                toggle(frameworkConfigManager.Get<bool>(FrameworkSetting.RelativeMouseMode)),
                "raw input", "cursor"),
            phone ? null : settingRow("Cursor sensitivity", "How far the cursor moves in relative mouse mode.",
                multiplierSlider(frameworkConfigManager.Get<double>(FrameworkSetting.CursorSensitivity), 0.1, 4),
                "mouse", "speed", "velocity", "raw input"));

        addSection(content, IconUsage.Info, "About",
            settingRow("Voice", $"Yuuki's voice on the results screen is 春日部つむぎ, made with VOICEVOX, a free text-to-speech engine. {ResultsVoice.CREDIT}",
                links(("春日部つむぎ", ResultsVoice.CREDIT_URL), ("VOICEVOX", voicevox_url)),
                "credits", "acknowledgements", "tsumugi", "kasukabe", "voicevox", "speech"));

        // Under it all, whatever's searched for: not a section, so a search doesn't hide it.
        content.Add(createAbout());

        searchBox.Text.BindValueChanged(e => applySearch(e.NewValue));

        if (gameLayout != null)
            BindValueChanged(gameLayout.Current, e => applyLayout(e.NewValue == DisplayLayout.Phone), true);
    }

    /// <summary>
    /// On a phone: a smaller banner, a narrower and tighter sidebar, smaller margins and bigger row text.
    /// </summary>
    private void applyLayout(bool phone)
    {
        float sidebarWidth = phone ? phone_sidebar_width : sidebar_width;
        float margin = phone ? phone_panel_margin : panel_margin;

        settingsBanner.Scale = new Vector2(phone ? 0.75f : 1);
        settingsBanner.Y = phone ? 28 : 48;

        sidebar.Y = phone ? 124 : 190;
        sidebar.Spacing = new Vector2(0, phone ? 6 : 10);

        foreach (SidebarButton button in sidebar.Children.OfType<SidebarButton>())
            button.Size = new Vector2(sidebarWidth, phone ? 46 : 52);

        searchArea.Height = margin + search_height;
        searchArea.Padding = new MarginPadding
        {
            Left = sidebar_x + sidebarWidth + margin,
            Right = margin,
            Top = margin
        };
        panelArea.Padding = new MarginPadding
        {
            Left = sidebar_x + sidebarWidth + margin,
            Right = margin,
            Top = margin + search_height + search_gap,
            Bottom = margin
        };

        foreach (SettingRow row in sections.SelectMany(section => section.Rows))
            row.SetPhone(phone);

        phoneLayout = phone;
        gameplayBody.Phone = phone;
    }

    #region Layout

    private Container createBanner() => new Container
    {
        Anchor = Anchor.TopLeft,
        Origin = Anchor.TopLeft,
        Size = new Vector2(320, 100),
        Position = new Vector2(-200, 48),
        Alpha = 0,
        Children = new Drawable[]
        {
            new Container
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.Both,
                Masking = true,
                Shear = UserInterfaceConstant.Shear,
                CornerRadius = 5,
                // Its slanted end goes past the screen's edge, under a notch or camera cutout too.
                Bleed = Edges.Left,
                Child = new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Color = palette.Surface
                }
            },
            new SpriteText
            {
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                Text = "Settings",
                Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, 56, FontWeight.Bold),
                Color = palette.Text
            }
        }
    };

    // A row the platform doesn't have comes as null, and is left out.
    private void addSection(FlowContainer content, IconUsage icon, string title, params Drawable?[] rows) => addSection(content, icon, title, false, rows);

    /// <summary>
    /// The Gameplay section: its rows beside a live game that shows them as they're changed (<see cref="LiveGameBody"/>).
    /// </summary>
    private void addGameplaySection(FlowContainer content, params Drawable?[] rows) => addSection(content, IconUsage.SportsEsports, "Gameplay", true, rows);

    private void addSection(FlowContainer content, IconUsage icon, string title, bool liveGame, Drawable?[] rows)
    {
        var section = new FlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FlowDirection.Vertical,
            Spacing = new Vector2(0, 22),
            Child = new FlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FlowDirection.Horizontal,
                Spacing = new Vector2(12, 0),
                Children = new Drawable[]
                {
                    new IconSprite
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Icon = icon,
                        IconSize = 30,
                        Filled = true,
                        Color = palette.Control
                    },
                    new SpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = title,
                        Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, 32, FontWeight.Bold),
                        Color = palette.Control
                    }
                }
            }
        };

        FlowContainer rowsTarget = section;

        if (liveGame)
        {
            rowsTarget = new FlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FlowDirection.Vertical,
                Spacing = section.Spacing
            };

            section.Add(gameplayBody = new LiveGameBody(rowsTarget, palette));
        }

        foreach (Drawable? row in rows)
        {
            if (row != null)
                rowsTarget.Add(row);
        }

        content.Add(section);

        var button = new SidebarButton(icon, title, palette)
        {
            Action = () => scroll.ScrollTo(new Vector2(0, section.Y))
        };

        sidebar.Add(button);
        sections.Add(new Section(section, button, title, rows.OfType<SettingRow>().ToArray()));
    }

    /// <summary>
    /// A section: its part of the panel, its sidebar button, and the rows a search looks through.
    /// </summary>
    private sealed record Section(Drawable Body, SidebarButton Button, string Title, IReadOnlyList<SettingRow> Rows);

    private void applySearch(string search)
    {
        string[] words = search.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        foreach (Section section in sections)
        {
            string[] remaining = words.Where(word => !matches(section.Title, word)).ToArray();
            bool anyShown = false;

            foreach (SettingRow row in section.Rows)
            {
                bool shown = remaining.All(word => row.FilterTerms.Any(term => matches(term, word)));
                row.Alpha = shown ? 1 : 0;
                anyShown |= shown;
            }

            section.Body.Alpha = anyShown ? 1 : 0;
            section.Button.Available = anyShown;
        }

        // What's left starts from the top; the old position could be past the end of it.
        scroll.ScrollToStart(false);
    }

    private Drawable separator() => new Box
    {
        RelativeSizeAxes = Axes.X,
        Height = 2,
        Color = palette.Text,
        Alpha = 0.15f
    };

    private static bool matches(string term, string word) => term.Contains(word, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The search's current text, as typed (tests).
    /// </summary>
    public string SearchText
    {
        get => searchBox.Text.Value;
        set => searchBox.Text.Value = value;
    }

    /// <summary>
    /// The titles of the settings the search leaves showing, in order (tests).
    /// </summary>
    public IEnumerable<string> ShownSettings => sections.Where(s => s.Body.Alpha > 0)
                                                        .SelectMany(s => s.Rows)
                                                        .Where(row => row.Alpha > 0)
                                                        .Select(row => row.Title);

    /// <summary>
    /// The names of the sections the search leaves showing (tests).
    /// </summary>
    public IEnumerable<string> ShownSections => sections.Where(s => s.Body.Alpha > 0).Select(s => s.Title);

    /// <summary>
    /// The Gameplay section's live game, once made (tests).
    /// </summary>
    public HudPreview? GameplayLiveGame => gameplayBody.Game;

    /// <summary>
    /// The live game's frame, and the Gameplay rows beside it (tests).
    /// </summary>
    public Drawable GameplayLiveFrame => gameplayBody.Frame;

    public Drawable GameplayRows => gameplayBody.Rows;

    /// <summary>
    /// The panel the settings scroll in (tests).
    /// </summary>
    public Drawable Panel => panel;

    /// <summary>
    /// Scrolls the Gameplay section <paramref name="into"/> units up past the panel's top, at once (tests).
    /// </summary>
    public void ScrollIntoGameplay(float into) => scroll.ScrollTo(new Vector2(0, gameplaySection.Y + into), false);

    /// <summary>
    /// The section buttons down the left (tests).
    /// </summary>
    public Drawable Sidebar => sidebar;

    /// <summary>
    /// Whether the search box has the keyboard (tests).
    /// </summary>
    public bool SearchFocused => searchBox.HasFocus;

    /// <summary>
    /// Every key the game listens for in play. The lanes for each lane count and the two swipes are
    /// keycaps to rebind (click one, then press a key); pause, skip and quick retry are fixed, shown so
    /// they can be found. The setup screen before a song edits the same settings for that song's lanes.
    /// </summary>
    private void addControlsSection(FlowContainer content, YuukiConfigManager configManager)
    {
        Reactive<Key> swipeLeft = configManager.Get<Key>(YuukiSetting.SwipeLeftKey);
        Reactive<Key> swipeRight = configManager.Get<Key>(YuukiSetting.SwipeRightKey);
        Reactive<Key> songOffsetDown = configManager.Get<Key>(YuukiSetting.SongOffsetDownKey);
        Reactive<Key> songOffsetUp = configManager.Get<Key>(YuukiSetting.SongOffsetUpKey);

        var rows = new List<Drawable>();

        for (int lanes = LaneKeyLayouts.MIN_LANES; lanes <= LaneKeyLayouts.MAX_LANES; lanes++)
        {
            int count = lanes;
            Reactive<string> setting = configManager.Get<string>(YuukiConfigManager.LaneKeysSetting(count));
            Key[] defaults = LaneKeyLayouts.Default(count);

            var strip = new KeycapStrip(palette, LaneKeyLayouts.Parse(setting.Value, count), defaults, keyCapture)
            {
                // A lane on a swipe key would never fire (swipes are checked first), and one on a song offset key would
                // take its presses.
                IsReserved = key => isReservedInPlay(key) || key == swipeLeft.Value || key == swipeRight.Value
                                    || key == songOffsetDown.Value || key == songOffsetUp.Value
            };

            strip.KeysChanged += keys => setting.Value = LaneKeyLayouts.Format(keys);
            BindValueChanged(setting, e => strip.SetKeys(LaneKeyLayouts.Parse(e.NewValue, count)));

            rows.Add(settingRow($"{count} lanes", count == LaneKeyLayouts.MIN_LANES
                    ? "Left to right. Click a key, then press the one you want; a key already in the row swaps over."
                    : $"Left to right, for {count}-lane songs.",
                keycaps(strip),
                "keys", "keybinds", "bindings", $"{count}k"));
        }

        var swipes = new KeycapStrip(palette, new[] { swipeLeft.Value, swipeRight.Value },
            new[] { swipeLeft.Default, swipeRight.Default }, keyCapture)
        {
            Format = (side, key) => side == 0 ? $"{KeyLabels.For(key)}  «" : $"»  {KeyLabels.For(key)}",
            // A swipe on a lane's key would take that lane's presses in every song with that many lanes.
            IsReserved = key => isReservedInPlay(key) || usedByAnyLane(configManager, key) || key == songOffsetDown.Value || key == songOffsetUp.Value
        };

        swipes.KeysChanged += keys =>
        {
            swipeLeft.Value = keys[0];
            swipeRight.Value = keys[1];
        };

        BindValueChanged(swipeLeft, _ => swipes.SetKeys(new[] { swipeLeft.Value, swipeRight.Value }));
        BindValueChanged(swipeRight, _ => swipes.SetKeys(new[] { swipeLeft.Value, swipeRight.Value }));

        rows.Add(settingRow("Swipe", "Left swipe, then right swipe. A swipe that goes either way takes either.", keycaps(swipes),
            "keys", "keybinds", "bindings", "flick"));

        var songOffsetKeys = new KeycapStrip(palette, new[] { songOffsetDown.Value, songOffsetUp.Value },
            new[] { songOffsetDown.Default, songOffsetUp.Default }, keyCapture)
        {
            Format = (side, key) => side == 0 ? $"{KeyLabels.For(key)}  lower" : $"raise  {KeyLabels.For(key)}",
            // On a lane's key or a swipe's it would never be seen: they take the press first.
            IsReserved = key => isReservedInPlay(key) || usedByAnyLane(configManager, key) || key == swipeLeft.Value || key == swipeRight.Value
        };

        songOffsetKeys.KeysChanged += keys =>
        {
            songOffsetDown.Value = keys[0];
            songOffsetUp.Value = keys[1];
        };

        BindValueChanged(songOffsetDown, _ => songOffsetKeys.SetKeys(new[] { songOffsetDown.Value, songOffsetUp.Value }));
        BindValueChanged(songOffsetUp, _ => songOffsetKeys.SetKeys(new[] { songOffsetDown.Value, songOffsetUp.Value }));

        rows.Add(settingRow("Song offset", "Lowers, then raises, the song's own offset while playing or paused: 5 ms a press, 1 ms with Alt.",
            keycaps(songOffsetKeys), "keys", "keybinds", "bindings", "nudge", "offset", "timing"));

        rows.Add(settingRow("Pause", "Pauses the song, with a count-in to resume.", fixedKeys("Esc"),
            "keys", "keybinds", "escape"));
        rows.Add(settingRow("Skip intro", "Jumps ahead when the first note is a while away. Works even where it's a lane key.", fixedKeys("Space"),
            "keys", "keybinds", "space"));
        rows.Add(settingRow("Quick retry", "Hold to start the song over, in play, paused or failed.", fixedKeys("Hold  `"),
            "keys", "keybinds", "restart"));

        addSection(content, IconUsage.Keyboard, "Controls", rows.ToArray());
    }

    /// <summary>Keys no lane or swipe may take: Enter (it starts a song from the setup screen) and the quick retry key.</summary>
    private static bool isReservedInPlay(Key key) => key is Key.Enter or Key.Grave;

    private static bool usedByAnyLane(YuukiConfigManager configManager, Key key)
    {
        for (int lanes = LaneKeyLayouts.MIN_LANES; lanes <= LaneKeyLayouts.MAX_LANES; lanes++)
        {
            if (LaneKeyLayouts.Parse(configManager.Get<string>(YuukiConfigManager.LaneKeysSetting(lanes)).Value, lanes).Contains(key))
                return true;
        }

        return false;
    }

    /// <summary>A keycap row with a revert button while it's off its default.</summary>
    private static SettingControl keycaps(KeycapStrip strip) =>
        new SettingControl(strip, new RevertToDefaultButton(() => strip.IsDefault, strip.ResetToDefault), keycap_height);

    private SettingControl fixedKeys(params string[] labels)
    {
        var strip = new KeycapStrip(palette, labels.Select(_ => Key.Unknown).ToArray()) { Editable = false };
        strip.Format = (index, _) => labels[index];
        return new SettingControl(strip, HeaderHeight: keycap_height);
    }

    /// <summary>A keycap's height, for centring a row's revert button on it.</summary>
    private const float keycap_height = 37;

    /// <summary>
    /// A setting: title and explanation on the left, its control on the right — with, for a setting
    /// (not an action), a revert button left of the control while it's off its default. A search finds
    /// it by its title, explanation, <paramref name="keywords"/> and, for a dropdown, its choices.
    /// </summary>
    private SettingRow settingRow(string title, string description, SettingControl setting, params string[] keywords)
    {
        Drawable control = setting.Control;
        control.Anchor = Anchor.TopRight;
        control.Origin = Anchor.TopRight;

        var row = new SettingRow(title, description, control, palette,
            new[] { title, description }.Concat(keywords).Concat(setting.Choices ?? Array.Empty<string>()).ToArray());

        if (setting.Revert is RevertToDefaultButton revert)
        {
            revert.Anchor = Anchor.TopRight;
            revert.Origin = Anchor.CentreRight;
            revert.Y = setting.HeaderHeight / 2;
            revert.LeftOf = control;
            row.Add(revert);
        }

        return row;
    }

    /// <summary>
    /// A setting picked by looking (<see cref="PreviewChoicePicker{T}"/>): its title alone over a control the row's full
    /// width, with its revert button at the title's right while it's off its default.
    /// </summary>
    private SettingRow wideSettingRow(string title, SettingControl setting, params string[] keywords)
    {
        Drawable control = setting.Control;
        control.Anchor = Anchor.TopLeft;
        control.Origin = Anchor.TopLeft;

        var row = new SettingRow(title, string.Empty, control, palette,
            new[] { title }.Concat(keywords).Concat(setting.Choices ?? Array.Empty<string>()).ToArray(), wide: true);

        if (setting.Revert is RevertToDefaultButton revert)
        {
            revert.Anchor = Anchor.TopRight;
            revert.Origin = Anchor.CentreRight;
            revert.Y = SettingRow.TITLE_MIDDLE;
            row.Add(revert);
        }

        return row;
    }

    /// <summary>
    /// The HUD layouts, each shown playing, side by side.
    /// </summary>
    private SettingControl hudLayoutPicker(Reactive<HudLayout> setting)
    {
        var picker = new PreviewChoicePicker<HudLayout>(new[]
        {
            new PreviewChoice<HudLayout>(HudLayout.Classic, "Classic", () => new HudPreview(HudLayout.Classic)),
            new PreviewChoice<HudLayout>(HudLayout.Center, "Center", () => new HudPreview(HudLayout.Center))
        });

        picker.Current.BindTo(setting);
        setting.BindTo(picker.Current);
        return new SettingControl(picker, RevertToDefaultButton.For(setting), Choices: new[] { "Classic", "Center" });
    }

    /// <summary>
    /// What a settings row shows on its right: the control and, for a setting, the button that reverts
    /// it, centred on the control's top <see cref="HeaderHeight"/> (a dropdown grows when it opens).
    /// </summary>
    private readonly record struct SettingControl(Drawable Control, RevertToDefaultButton? Revert = null, float HeaderHeight = 0, IReadOnlyList<string>? Choices = null)
    {
        public static implicit operator SettingControl(Drawable control) => new SettingControl(control);
    }

    /// <summary>
    /// A row of <see cref="settingRow"/>, and what a search finds it by. Its explanation wraps in what the
    /// control (and its revert button) leaves of the row.
    /// </summary>
    private partial class SettingRow : Container
    {
        /// <summary>
        /// Kept clear between the explanation and the revert button left of the control.
        /// </summary>
        private const float text_gap = 32;

        /// <summary>
        /// Between a wide row's title and its control.
        /// </summary>
        private const float wide_gap = 14;

        /// <summary>
        /// About the middle of a title's line, for a revert button beside it.
        /// </summary>
        public const float TITLE_MIDDLE = 14;

        private readonly bool wide;

        public readonly string Title;

        /// <summary>Its title, explanation, keywords and any dropdown choices.</summary>
        public readonly IReadOnlyList<string> FilterTerms;

        private readonly Drawable control;
        private readonly FlowContainer text;
        private readonly SpriteText titleText;
        private readonly TextFlowContainer descriptionText;

        /// <param name="wide">Whether the control goes under the title, the row's full width, rather than on its right.</param>
        public SettingRow(string title, string description, Drawable control, YuukiColorPalette palette, IReadOnlyList<string> filterTerms, bool wide = false)
        {
            Title = title;
            FilterTerms = filterTerms;
            this.control = control;
            this.wide = wide;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            Children = new Drawable[]
            {
                text = new FlowContainer
                {
                    AutoSizeAxes = Axes.Y,
                    Direction = FlowDirection.Vertical,
                    Spacing = new Vector2(0, 4),
                    Children = new Drawable[]
                    {
                        titleText = new SpriteText
                        {
                            Text = title,
                            Color = palette.Text
                        },
                        descriptionText = new TextFlowContainer(t => t.Color = palette.TextMuted)
                        {
                            RelativeSizeAxes = Axes.X,
                            Width = 1,
                            AutoSizeAxes = Axes.Y,
                            Text = description,
                            // Out of the flow with nothing to say.
                            Alpha = string.IsNullOrEmpty(description) ? 0 : 1
                        }
                    }
                },
                control
            };

            SetPhone(false);
        }

        private bool phone;

        /// <summary>
        /// Changes the explanation, for one that says what's in use now. A search still finds it by the first.
        /// </summary>
        public void SetDescription(string description)
        {
            descriptionText.Text = description;
            SetPhone(phone);
        }

        /// <summary>
        /// Bigger text on a phone, where the desktop sizes come out too small to read.
        /// </summary>
        public void SetPhone(bool phone)
        {
            this.phone = phone;
            titleText.Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, phone ? 24 : 22, FontWeight.Bold);

            var descriptionFont = YuukiFontUsage.GetFontUsage(Typeface.Nunito, phone ? 19 : 15, FontWeight.Regular);

            foreach (SpriteText word in descriptionText.Children.OfType<SpriteText>())
                word.Font = descriptionFont;
        }

        public override void Update()
        {
            base.Update();

            if (wide)
            {
                text.Width = Math.Max(0, DrawWidth - RevertToDefaultButton.SIZE - text_gap);
                control.Y = text.DrawHeight + wide_gap;
                return;
            }

            text.Width = Math.Max(0, DrawWidth - control.DrawWidth - RevertToDefaultButton.SIZE - RevertToDefaultButton.SPACING - text_gap);
        }
    }

    // The overlay lives as long as the game, so binding its controls both ways to the long-lived
    // settings can't leak a screen (see the binding notes on FinalSetupScreen for short-lived ones).

    /// <summary>
    /// Picks .osz files and imports them in the background; progress and the result show as
    /// notifications. Dropping .osz files on the window does the same.
    /// </summary>
    // A phone's window always fills the screen: its modes are whether the system bars show.
    private static string formatPhoneWindowMode(WindowMode mode) => mode == WindowMode.Windowed ? "System bars shown" : "Full screen";

    /// <summary>
    /// Says on Boost itself that it does more than On only with NVIDIA Reflex.
    /// </summary>
    private static string formatLowLatencyMode(LowLatencyMode mode) => mode == LowLatencyMode.Boost ? "Boost (NVIDIA)" : mode.ToString();

    private Drawable calibrateButton() => new PillButton(palette.Control, Color.White)
    {
        Text = "Calibrate",
        Action = () =>
        {
            // Over a song being played, its music would be heard over the clicks.
            if (screenStack == null || music?.InGameplay == true)
                return;

            Hide();
            screenStack.Push(new CalibrationScreen { ReturnsToSettings = true });
        }
    };

    private Drawable offsetDevicesButton() => new PillButton(palette.Control, Color.White)
    {
        Text = "Manage",
        Action = () =>
        {
            if (screenStack == null || music?.InGameplay == true)
                return;

            Hide();
            screenStack.Push(new OffsetDevicesScreen { ReturnsToSettings = true });
        }
    };

    private const string audio_offset_description = "Hitting late on average? Lower it. Early? Raise it. The results screen can work it out for you.";
    private const string visual_offset_description = "Notes meeting the line after the music? Raise it. Before? Lower it. Moves only what you see, not the judging.";

    private SettingRow? audioOffsetRow;
    private SettingRow? visualOffsetRow;
    private string? shownAudioDescription;
    private string? shownVisualDescription;

    // Says which device each offset is kept for, as the devices change.
    private void updateOffsetDescriptions()
    {
        if (offsets == null)
            return;

        string audio = offsets.PerDevice ? $"For {OffsetManager.AudioDeviceLabel(offsets.AudioDevice)}. {audio_offset_description}" : audio_offset_description;
        string visual = offsets.PerDevice ? $"For {OffsetManager.DisplayLabel(offsets.Display)}. {visual_offset_description}" : visual_offset_description;

        if (audio != shownAudioDescription)
            audioOffsetRow?.SetDescription(shownAudioDescription = audio);

        if (visual != shownVisualDescription)
            visualOffsetRow?.SetDescription(shownVisualDescription = visual);
    }

    private Drawable offsetGuideButton() => new PillButton(palette.Control, Color.White)
    {
        Text = "Explain",
        Action = () =>
        {
            // Not over a song being played, as for calibrating, which it leads to.
            if (screenStack == null || music?.InGameplay == true)
                return;

            Hide();
            screenStack.Push(new OffsetGuideScreen { ReturnsToSettings = true });
        }
    };

    private Drawable importButton() => new PillButton(palette.Control, Color.White)
    {
        Text = "Import .osz files",
        Action = () => host?.ShowOpenFileDialog(new FileDialogOptions
        {
            Title = "Choose .osz files to import",
            AllowMultiple = true,
            Filters = new[]
            {
                new FileDialogFilter("osu! beatmaps", "osz")
            }
        }, result =>
        {
            if (result.Successful)
                importManager?.Import(result.Paths.ToList());
        })
    };

    private SettingControl dropdown<T>(Reactive<T> setting, IEnumerable<T> items, Func<T, string>? format = null)
    {
        var dropdown = new YuukiDropdown<T>
        {
            Width = control_width,
            Items = items
        };

        if (format != null)
            dropdown.Formatter = format;

        dropdown.Current.BindTo(setting);
        setting.BindTo(dropdown.Current);
        return new SettingControl(dropdown, RevertToDefaultButton.For(setting), dropdown.ItemHeight, dropdown.Items.Select(dropdown.Formatter).ToArray());
    }

    /// <summary>
    /// The output devices, the system's default first. A device picked and then unplugged stays listed, marked, so the
    /// choice shows as what it is. The list follows devices being plugged in and out while the settings are open.
    /// </summary>
    private SettingControl outputDeviceDropdown(Reactive<string> setting)
    {
        var dropdown = outputDevices = new YuukiDropdown<string>
        {
            Width = control_width,
            Items = outputDeviceChoices(setting.Value),
            Formatter = formatOutputDevice
        };

        dropdown.Current.BindTo(setting);
        setting.BindTo(dropdown.Current);

        if (audioManager != null)
            audioManager.OutputDevicesChanged += listOutputDevices;

        return new SettingControl(dropdown, RevertToDefaultButton.For(setting), dropdown.ItemHeight, dropdown.Items.Select(dropdown.Formatter).ToArray());
    }

    private void listOutputDevices()
    {
        if (outputDevices != null)
            outputDevices.Items = outputDeviceChoices(outputDevices.Current.Value);
    }

    private string[] outputDeviceChoices(string picked)
    {
        var devices = audioManager?.OutputDevices ?? Array.Empty<string>();
        var choices = devices.Prepend(string.Empty);

        return string.IsNullOrEmpty(picked) || devices.Contains(picked) ? choices.ToArray() : choices.Append(picked).ToArray();
    }

    private string formatOutputDevice(string name)
    {
        if (name.Length == 0)
            return "System default";

        return audioManager?.OutputDevices.Contains(name) == false ? $"{name} (not connected)" : name;
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();

        if (offsets != null)
        {
            offsets.Changed += updateOffsetDescriptions;
            updateOffsetDescriptions();
        }
    }

    protected override void Dispose(bool isDisposing)
    {
        if (audioManager != null)
            audioManager.OutputDevicesChanged -= listOutputDevices;

        if (offsets != null)
            offsets.Changed -= updateOffsetDescriptions;

        base.Dispose(isDisposing);
    }

    private static string formatClockMode(ClockDisplayMode mode) => mode switch
    {
        ClockDisplayMode.DigitalWithRuntime => "Digital with running time",
        _ => mode.ToString()
    };

    private SettingControl toggle(Reactive<bool> setting)
    {
        var checkbox = new YuukiCheckbox();
        checkbox.Current.BindTo(setting);
        setting.BindTo(checkbox.Current);
        return new SettingControl(checkbox, RevertToDefaultButton.For(setting), checkbox.Height);
    }

    /// <summary>A slider for a fraction (a volume, the playfield's size or position), shown as "50%".</summary>
    private SettingControl percentSlider(Reactive<double> setting, double min = 0, double max = 1)
    {
        SpriteText value;

        var slider = new YuukiSliderBar<double>(palette.Control, palette.Text.WithAlpha(0.25f))
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            RelativeSizeAxes = Axes.None,
            Width = control_width - 76,
            MinValue = min,
            MaxValue = max,
            KeyboardStep = 0.05,
            DefaultValue = setting.Default
        };

        var control = new Container
        {
            Size = new Vector2(control_width, 30),
            Children = new Drawable[]
            {
                slider,
                value = new SpriteText
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, 20, FontWeight.Bold),
                    Color = palette.Text
                }
            }
        };

        slider.Current.BindTo(setting);
        setting.BindTo(slider.Current);
        slider.Current.BindValueChanged(e => value.Text = $"{e.NewValue * 100:0}%", true);

        return new SettingControl(control, RevertToDefaultButton.For(setting), control.Height);
    }

    /// <summary>A multiplier slider (e.g. cursor sensitivity, cursor size), shown as "1.00×".</summary>
    private SettingControl multiplierSlider(Reactive<double> setting, double min, double max)
    {
        SpriteText value;

        var slider = new YuukiSliderBar<double>(palette.Control, palette.Text.WithAlpha(0.25f))
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            RelativeSizeAxes = Axes.None,
            Width = control_width - 76,
            MinValue = min,
            MaxValue = max,
            KeyboardStep = 0.05,
            DefaultValue = 1
        };

        var control = new Container
        {
            Size = new Vector2(control_width, 30),
            Children = new Drawable[]
            {
                slider,
                value = new SpriteText
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, 20, FontWeight.Bold),
                    Color = palette.Text
                }
            }
        };

        slider.Current.BindTo(setting);
        setting.BindTo(slider.Current);
        slider.Current.BindValueChanged(e => value.Text = $"{e.NewValue:0.00}×", true);

        return new SettingControl(control, RevertToDefaultButton.For(setting), control.Height);
    }

    /// <summary>A slider for a whole-number setting (scroll speed, offset, dim), its value shown by <paramref name="format"/>.</summary>
    private SettingControl intSlider(Reactive<int> setting, int min, int max, int keyboardStep, Func<int, string> format)
    {
        SpriteText value;

        var slider = new YuukiSliderBar<int>(palette.Control, palette.Text.WithAlpha(0.25f))
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
            RelativeSizeAxes = Axes.None,
            Width = control_width - 96,
            MinValue = min,
            MaxValue = max,
            KeyboardStep = keyboardStep,
            DefaultValue = setting.Default
        };

        var control = new Container
        {
            Size = new Vector2(control_width, 30),
            Children = new Drawable[]
            {
                slider,
                value = new SpriteText
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, 20, FontWeight.Bold),
                    Color = palette.Text
                }
            }
        };

        slider.Current.BindTo(setting);
        setting.BindTo(slider.Current);
        slider.Current.BindValueChanged(e => value.Text = format(e.NewValue), true);

        return new SettingControl(control, RevertToDefaultButton.For(setting), control.Height);
    }

    /// <summary>An amber notice at the top of a section.</summary>
    private Drawable warningBanner(string title, string detail) => new Container
    {
        RelativeSizeAxes = Axes.X,
        AutoSizeAxes = Axes.Y,
        Masking = true,
        CornerRadius = 10,
        Children = new Drawable[]
        {
            new Box
            {
                RelativeSizeAxes = Axes.Both,
                Color = JudgementColors.CRITICAL
            },
            new FlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Direction = FlowDirection.Horizontal,
                Spacing = new Vector2(14, 0),
                Padding = new MarginPadding { Top = 14, Bottom = 14, Left = 18, Right = 18 },
                Children = new Drawable[]
                {
                    new IconSprite
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Icon = IconUsage.Warning,
                        IconSize = 32,
                        Filled = true,
                        Color = Color.White
                    },
                    new FlowContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        AutoSizeAxes = Axes.Both,
                        Direction = FlowDirection.Vertical,
                        Spacing = new Vector2(0, 2),
                        Children = new Drawable[]
                        {
                            new SpriteText
                            {
                                Text = title,
                                Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, 20, FontWeight.Bold),
                                Color = Color.White
                            },
                            new SpriteText
                            {
                                Text = detail,
                                Font = YuukiFontUsage.GetFontUsage(Typeface.Nunito, 15, FontWeight.Regular),
                                Color = Color.White
                            }
                        }
                    }
                }
            }
        }
    };

    /// <summary>
    /// The foot of the settings, under a line: the game's logo, version and build, and the framework it runs on.
    /// </summary>
    private Drawable createAbout()
    {
        string built = BuildInfo.BuildTime is DateTime time ? string.Create(CultureInfo.InvariantCulture, $"  ·  built {time:yyyy-MM-dd HH:mm}") : "";
        string commit = BuildInfo.Commit is string hash ? $"  ·  {hash}" : "";

        return new FlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FlowDirection.Vertical,
            Spacing = new Vector2(0, 24),
            Children = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.X,
                    Height = 2,
                    Color = palette.Text,
                    Alpha = 0.15f
                },
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Children = new Drawable[]
                    {
                        new FlowContainer
                        {
                            AutoSizeAxes = Axes.Both,
                            Direction = FlowDirection.Horizontal,
                            Spacing = new Vector2(18, 0),
                            Children = new Drawable[]
                            {
                                new LogoLink(logo("logo.png", new Vector2(348, 140) * 0.42f, Anchor.Centre))
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    Action = () => host?.OpenUrlExternally(yuuki_url)
                                },
                                new FlowContainer
                                {
                                    Anchor = Anchor.CentreLeft,
                                    Origin = Anchor.CentreLeft,
                                    AutoSizeAxes = Axes.Both,
                                    Direction = FlowDirection.Vertical,
                                    Spacing = new Vector2(0, 2),
                                    Children = new Drawable[]
                                    {
                                        aboutLine(versionText(BuildInfo.GameVersion), bold: false),
                                        aboutLine($"{BuildInfo.Configuration} build{built}{commit}", bold: false)
                                    }
                                }
                            }
                        },
                        new FlowContainer
                        {
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            AutoSizeAxes = Axes.Both,
                            Direction = FlowDirection.Vertical,
                            Spacing = new Vector2(0, 4),
                            Children = new Drawable[]
                            {
                                aboutLine("Powered by", bold: true, Anchor.TopRight),
                                new LogoLink(logo("framework-logo.png", new Vector2(566, 98) * 0.36f, Anchor.Centre))
                                {
                                    Anchor = Anchor.TopRight,
                                    Origin = Anchor.TopRight,
                                    Action = () => host?.OpenUrlExternally(framework_url)
                                },
                                aboutLine(versionText(BuildInfo.FrameworkVersion), bold: false, Anchor.TopRight)
                            }
                        }
                    }
                }
            }
        };
    }

    /// <summary>
    /// A button for each link, side by side, each opening it in the browser.
    /// </summary>
    private Drawable links(params (string Text, string Url)[] links) => new FlowContainer
    {
        AutoSizeAxes = Axes.Both,
        Direction = FlowDirection.Horizontal,
        Spacing = new Vector2(12, 0),
        Children = links.Select(link => (Drawable)new PillButton(palette.Control, Color.White)
        {
            Text = link.Text,
            Action = () => host?.OpenUrlExternally(link.Url)
        }).ToArray()
    };

    private static string versionText(string version) => version == "development" ? "Development build" : $"Version {version}";

    private Drawable logo(string texture, Vector2 size, Anchor anchor = Anchor.CentreLeft) => new Sprite
    {
        Anchor = anchor,
        Origin = anchor,
        Size = size,
        Texture = textureManager?.Get(texture)
    };

    private SpriteText aboutLine(string text, bool bold, Anchor anchor = Anchor.TopLeft) => new SpriteText
    {
        Anchor = anchor,
        Origin = anchor,
        Text = text,
        Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, bold ? 18 : 15, bold ? FontWeight.Bold : FontWeight.Regular),
        Color = bold ? palette.Text : palette.TextMuted
    };

    #endregion

    public override void Update()
    {
        base.Update();

        // The sidebar follows the scroll: the section whose top has scrolled past (or nearly) is lit. One
        // a search has hidden isn't laid out, so its position is stale.
        float position = scroll.CurrentScroll.Y + 60;
        int active = -1;

        for (int i = 0; i < sections.Count; i++)
        {
            if (sections[i].Body.Alpha > 0 && (active < 0 || sections[i].Body.Y <= position))
                active = i;
        }

        for (int i = 0; i < sections.Count; i++)
            sections[i].Button.Selected = i == active;
    }

    private void showPlayfieldPreview()
    {
        // A computer's live game beside the rows shows the playfield where it'll be; a phone's is above them, out of
        // sight from the playfield's rows at the section's end.
        if (!phoneLayout)
            return;

        // In quickly, then held and let go of: a drag keeps it showing, and it fades after the last
        // change. The settings dim to let it through, and come back as it goes.
        playfieldPreview.ClearTransforms();
        playfieldPreview.FadeIn(150, Easing.OutQuint).Then().FadeOut(1500, Easing.InQuint);

        settingsContent.ClearTransforms();
        settingsContent.FadeTo(previewing_alpha, 150, Easing.OutQuint).Then().FadeIn(1500, Easing.InQuint);
    }

    protected override void PopIn()
    {
        uiSounds?.Play(UISound.OverlayOpen);
        this.FadeIn(400, Easing.OutQuint);
        settingsBanner.MoveToX(-40, 500, Easing.OutQuint).FadeIn(500, Easing.OutQuint);
        backButton.MoveTo(LeftBottomShearButton.DEFAULT_POSITION, 500, Easing.OutQuint).FadeIn(500, Easing.OutQuint);

        foreach (Drawable column in new Drawable[] { searchRow, panel })
        {
            column.ClearTransforms();
            column.X = 120;
            column.MoveToX(0, 600, UserInterfaceConstant.SoftBounce).FadeIn(400, Easing.OutQuint);
        }

        for (int i = 0; i < sections.Count; i++)
            sections[i].Button.SlideIn(i * 60);

        // Ready to type into. Not by touch, where that's the on-screen keyboard covering the settings: there
        // it comes up when the search is tapped.
        if (gameLayout?.Touch.Value == true)
            return;

        searchBox.HoldFocus = true;
        Scheduler.Add(() =>
        {
            if (State != Visibility.Visible)
                return;

            GetContainingFocusManager()?.ChangeFocus(searchBox);
            searchBox.SelectAll();
        });
    }

    protected override void PopOut()
    {
        keyCapture.CancelCapture();

        // Let go of the keyboard, or the hidden search would go on taking every key.
        searchBox.HoldFocus = false;
        if (searchBox.HasFocus)
            GetContainingFocusManager()?.ChangeFocus(null);

        uiSounds?.Play(UISound.OverlayClose);
        this.FadeOut(400, Easing.OutQuint);
        settingsBanner.MoveToX(-200, 500, Easing.OutQuint).FadeOut(500, Easing.OutQuint);
        backButton.MoveTo(new Vector2(-200, LeftBottomShearButton.DEFAULT_POSITION.Y), 500, Easing.OutQuint).FadeOut(500, Easing.OutQuint);
        searchRow.MoveToX(120, 400, Easing.InCubic).FadeOut(300, Easing.OutQuint);
        panel.MoveToX(120, 400, Easing.InCubic).FadeOut(300, Easing.OutQuint);
    }

    public override bool OnKeyDown(KeyEvent e)
    {
        if (handleKey(e))
            return true;

        if (!searchBox.HasFocus && isSearchKey(e))
        {
            GetContainingFocusManager()?.ChangeFocus(searchBox);
            return true;
        }

        return base.OnKeyDown(e);
    }

    /// <summary>
    /// The keys the settings answer wherever the keyboard is (the search passes them on): a keycap
    /// waiting for a key takes it, and Escape or Ctrl+O close the settings.
    /// </summary>
    private bool handleKey(KeyEvent e)
    {
        // A keycap waiting for a key takes it (Escape there cancels the rebind, not the settings).
        if (keyCapture.HandleKey(e))
            return true;

        if (e.Key == Key.Escape || e.Key == Key.O && e.ControlPressed)
        {
            Hide();
            return true;
        }

        return false;
    }

    private static bool isSearchKey(KeyEvent e)
    {
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) != 0)
            return false;

        return e.Key is >= Key.A and <= Key.Z or >= Key.Number0 and <= Key.Number9;
    }

    private partial class SearchBox : YuukiTextBox
    {
        private const float text_left = 18;

        /// <summary>The settings' own keys (<see cref="handleKey"/>), offered each key before the box uses it.</summary>
        public Func<KeyEvent, bool>? SettingsKeys { get; init; }

        /// <summary>
        /// While set, the box gets the keyboard back when whatever took it lets go
        /// Set while the settings are open.
        /// </summary>
        public bool HoldFocus { get; set; }

        public override bool RequestsFocus => HoldFocus;

        public SearchBox()
        {
            RelativeSizeAxes = Axes.Both;
            Size = Vector2.One;
            CornerRadius = 12;
            PlaceholderText = "type to search";
            ReleaseFocusOnCommit = false;

            SpriteText.Font = YuukiFontUsage.GetFontUsage(Typeface.Nunito, 22, FontWeight.Bold);
            PlaceholderSprite.Font = YuukiFontUsage.GetFontUsage(Typeface.Nunito, 22, FontWeight.Regular);
            PlaceholderSprite.Color = Color.White.WithAlpha(0.6f);
            ImeText.Font = SpriteText.Font;

            // Text stops short of the magnifier on the right.
            var margin = new MarginPadding { Left = text_left, Right = text_left + 26 + 12 };
            SpriteText.Margin = margin;
            PlaceholderSprite.Margin = margin;
            ImeText.Margin = margin;

            AddInternal(new IconSprite
            {
                Anchor = Anchor.CentreRight,
                Origin = Anchor.CentreRight,
                X = -text_left,
                Icon = IconUsage.Search,
                IconSize = 26,
                Color = Color.White
            });
        }

        public override bool OnKeyDown(KeyEvent e)
        {
            if (!HasFocus)
                return base.OnKeyDown(e);

            // Mid-composition, Enter and Escape are the IME's.
            if (!IsComposing)
            {
                if (e.Key == Key.Escape && Text.Value.Length > 0)
                {
                    Text.Value = string.Empty;
                    return true;
                }

                if (SettingsKeys?.Invoke(e) == true)
                    return true;
            }

            // Tab moves on through the settings.
            if (e.Key == Key.Tab)
                return base.OnKeyDown(e);

            base.OnKeyDown(e);

            // Kept even when the box has no use for it: a key goes on to the screens behind the settings
            // before it reaches the settings, so a letter typed here could start a song.
            return true;
        }
    }

    /// <summary>
    /// The Gameplay section's rows with a live game beside them (<see cref="HudPreview"/> over the song's background), which
    /// shows the settings as they're changed. On a computer the game takes a column on the left and is held at the panel's
    /// top while the rows scroll by; on a phone it sits above the rows, smaller. The game is made the first time it shows.
    /// </summary>
    private partial class LiveGameBody : Container
    {
        /// <summary>
        /// How much of the width the game's column takes on a computer, and the most it's ever as wide.
        /// </summary>
        private const float column_share = 0.42f;

        private const float column_max_width = 720;

        /// <summary>
        /// How much of the width the game takes on a phone, above the rows.
        /// </summary>
        private const float phone_share = 0.45f;

        private const float gap = 36;

        /// <summary>
        /// How far under the panel's top it's held.
        /// </summary>
        private const float pin_margin = 24;

        private readonly FlowContainer rows;
        private readonly Container live;
        private float laidOutWidth = -1;
        private bool laidOutPhone;

        /// <summary>
        /// Whether it's laid out for a phone: the game above the rows rather than beside them.
        /// </summary>
        public bool Phone { get; set; }

        /// <summary>
        /// Where the panel's top is in this body's own space, read each frame to hold the game in view.
        /// </summary>
        public Func<float>? PanelTop { get; set; }

        public LiveGameBody(FlowContainer rows, YuukiColorPalette palette)
        {
            this.rows = rows;
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            Children = new Drawable[]
            {
                rows,
                live = new Container
                {
                    Masking = true,
                    CornerRadius = 14,
                    BorderThickness = 2,
                    BorderColor = palette.Text.WithAlpha(0.2f),
                    // It moves within the body's height to stay in view, so it's no part of that height.
                    BypassAutoSizeAxes = Axes.Both
                }
            };
        }

        public override void Update()
        {
            base.Update();

            // Not while hidden: Sakura still updates what's hidden, so the settings closed would make it at the start.
            if (live.Children.Count == 0 && !IsEffectivelyHidden)
                live.Add(new HudPreview(songBackground: true));

            float width = DrawWidth;
            if (width <= 0)
                return;

            float liveWidth = Phone ? width * phone_share : Math.Min(width * column_share, column_max_width);
            float liveHeight = liveWidth * 9 / 16;

            // Only when they change: new padding lays the rows out again.
            if (width != laidOutWidth || Phone != laidOutPhone)
            {
                laidOutWidth = width;
                laidOutPhone = Phone;

                live.Size = new Vector2(liveWidth, liveHeight);
                live.X = Phone ? (width - liveWidth) / 2 : 0;
                rows.Padding = Phone ? new MarginPadding { Top = liveHeight + gap } : new MarginPadding { Left = liveWidth + gap };
                // Never shorter than the game beside the rows (a search can leave just one): it's out of the body's height,
                // and would hang past the section's end, under what follows.
                AutoSizeMinimum = new Vector2(0, Phone ? 0 : liveHeight);
            }

            // Here rather than in the overlay's update, after the scroll has moved this frame, so it never trails it.
            live.Y = Phone || PanelTop == null ? 0 : Math.Clamp(PanelTop() + pin_margin, 0, Math.Max(0, DrawHeight - liveHeight));
        }

        /// <summary>
        /// The game, once made (tests).
        /// </summary>
        public HudPreview? Game => live.Children.Count > 0 ? live.Children[0] as HudPreview : null;

        /// <summary>
        /// The game's frame (tests).
        /// </summary>
        public Drawable Frame => live;

        /// <summary>
        /// The rows' column (tests).
        /// </summary>
        public Drawable Rows => rows;
    }

    /// <summary>
    /// Where the playfield will be during play: its highway's outline, drawn through the same
    /// <see cref="PlayfieldAdjustmentContainer"/> (which follows the settings itself)
    /// Hidden until <see cref="showPlayfieldPreview"/>.
    /// </summary>
    private partial class PlayfieldPreview : PlayfieldAdjustmentContainer
    {
        // It's drawn over the settings, so the sliders under it must still get the drag.
        public override bool HandlePositionalInput => false;

        private readonly LaneBackground highway;

        [Resolved(canBeNull: true)]
        private GameLayout? gameLayout { get; set; }

        public PlayfieldPreview()
        {
            Alpha = 0;

            Child = highway = new LaneBackground
            {
                RelativeSizeAxes = Axes.Both,
                Color = Color.White,
                Alpha = 0.5f
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            // Higher by touch, as the playfield is.
            if (gameLayout != null)
                BindValueChanged(gameLayout.Touch, e => layOut(e.NewValue), true);
            else
                layOut(false);
        }

        private void layOut(bool touch)
        {
            var perspective = new LanePerspective();
            perspective.LayOut(BASE_SIZE.X, BASE_SIZE.Y, touch);

            // The same trapezoid the playfield's backdrop fills, at every lane count.
            highway.SetCorners(
                perspective.Project(1, perspective.EdgeOffset(0)),
                perspective.Project(1, perspective.EdgeOffset(perspective.LaneCount)),
                perspective.Project(0, perspective.EdgeOffset(perspective.LaneCount)),
                perspective.Project(0, perspective.EdgeOffset(0)));
        }
    }

    /// <summary>A logo that opens a link: it grows a little under the cursor, and clicks like a button.</summary>
    private partial class LogoLink : ClickableContainer
    {
        private readonly Drawable logo;

        public LogoLink(Drawable logo)
        {
            this.logo = logo;
            Size = logo.Size;

            Children = new Drawable[]
            {
                logo,
                new HoverClickSounds()
            };
        }

        public override bool OnHover(MouseEvent e)
        {
            // Cleared first: the framework retargets a running scale in place instead of starting over.
            logo.ClearTransforms();
            logo.ScaleTo(1.06f, 200, Easing.OutQuint);
            return base.OnHover(e);
        }

        public override bool OnHoverLost(MouseEvent e)
        {
            logo.ClearTransforms();
            logo.ScaleTo(1f, 300, Easing.OutQuint);
            return base.OnHoverLost(e);
        }
    }

    /// <summary>A section in the sidebar: dark and white when it's the one on screen.</summary>
    private partial class SidebarButton : ClickableContainer
    {
        private readonly YuukiColorPalette palette;
        private readonly Container body;
        private readonly Box background;
        private readonly IconSprite iconSprite;
        private readonly SpriteText label;

        private bool selected;
        private bool hovered;
        private bool available = true;

        public bool Selected
        {
            set
            {
                if (selected == value)
                    return;

                selected = value;
                updateState();
            }
        }

        /// <summary>Whether a search leaves anything in its section. A button whose section is hidden dims and can't be clicked.</summary>
        public bool Available
        {
            set
            {
                if (available == value)
                    return;

                available = value;
                Enabled.Value = value;
                this.FadeTo(value ? 1 : 0.35f, 200, Easing.OutQuint);
            }
        }

        public SidebarButton(IconUsage icon, string text, YuukiColorPalette palette)
        {
            this.palette = palette;
            Size = new Vector2(sidebar_width, 52);

            Child = body = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Masking = true,
                        Shear = UserInterfaceConstant.Shear,
                        CornerRadius = 6,
                        Child = background = new Box
                        {
                            RelativeSizeAxes = Axes.Both
                        }
                    },
                    new FlowContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        X = 34,
                        AutoSizeAxes = Axes.Both,
                        Direction = FlowDirection.Horizontal,
                        Spacing = new Vector2(10, 0),
                        Children = new Drawable[]
                        {
                            iconSprite = new IconSprite
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Icon = icon,
                                IconSize = 24,
                                Filled = true
                            },
                            label = new SpriteText
                            {
                                Anchor = Anchor.CentreLeft,
                                Origin = Anchor.CentreLeft,
                                Text = text,
                                Font = YuukiFontUsage.GetFontUsage(Typeface.Quicksand, 22, FontWeight.Bold)
                            }
                        }
                    }
                }
            };

            updateState();

            Add(new HoverClickSounds(UISound.TabSelect) { Enabled = () => available });
        }

        public void SlideIn(double delay)
        {
            body.ClearTransforms();
            body.Alpha = 0;
            body.X = -40;
            Scheduler.AddDelayed(() =>
            {
                body.MoveToX(0, 500, UserInterfaceConstant.SoftBounce);
                body.FadeIn(250, Easing.OutQuint);
            }, delay);
        }

        public override bool OnHover(MouseEvent e)
        {
            hovered = true;
            updateState();
            return base.OnHover(e);
        }

        public override bool OnHoverLost(MouseEvent e)
        {
            hovered = false;
            updateState();
            return base.OnHoverLost(e);
        }

        private void updateState()
        {
            Color fill = selected ? palette.Control : palette.Surface.Lighten(hovered ? 0.3f : 0.15f);
            Color foreground = selected ? Color.White : palette.Text;

            background.FadeToColor(fill, 150, Easing.OutQuint);
            background.FadeTo(selected || hovered ? 1f : 0.85f, 150, Easing.OutQuint);
            iconSprite.FadeToColor(foreground, 150, Easing.OutQuint);
            label.FadeToColor(foreground, 150, Easing.OutQuint);
        }
    }
}
