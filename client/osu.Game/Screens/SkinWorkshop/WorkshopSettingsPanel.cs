// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Screens;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// The right side of the Skin Workshop: the selected category's retouches, bound to the draft.
    /// </summary>
    public partial class WorkshopSettingsPanel : CompositeDrawable
    {
        /// <summary>The combo colour last selected in Circles; the simulation shows it.</summary>
        public readonly Bindable<RitsuColour?> FocusedComboColour = new Bindable<RitsuColour?>();

        public readonly Bindable<SkinRetouches> Draft = new Bindable<SkinRetouches>(new SkinRetouches());
        public readonly Bindable<WorkshopCategory> Category = new Bindable<WorkshopCategory>();
        public readonly Bindable<WorkshopSkinStyle> Style = new Bindable<WorkshopSkinStyle>();

        // Ritsu: the edited skin's own values, shown by controls the draft does not set.
        public readonly Bindable<WorkshopSkinDefaults> Defaults = new Bindable<WorkshopSkinDefaults>(WorkshopSkinDefaults.NONE);

        // Ritsu: file rows share the settings list while value-row access remains typed for existing controls.
        private FillFlowContainer<Drawable> rows = null!;
        private OsuSpriteText title = null!;
        private OsuSpriteText summary = null!;
        private SpriteIcon titleIcon = null!;

        // Ritsu: track copies by skin and element across category rebuilds.
        private readonly HashSet<(Guid SkinId, string Key)> pendingFileImports = new HashSet<(Guid, string)>();

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        /// <summary>The rows currently shown.</summary>
        public IEnumerable<WorkshopSettingRow> Rows => rows.OfType<WorkshopSettingRow>();
        public IEnumerable<WorkshopFileRow> FileRows => fileRows;

        // Ritsu: the file rows shown, also those inside the sound grid.
        private List<WorkshopFileRow> fileRows = new List<WorkshopFileRow>();

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Surface },
                new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding(10),
                    RowDimensions = new[]
                    {
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(GridSizeMode.Absolute, 10),
                        new Dimension(),
                    },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            WorkshopCategoryList.CreateHeader(out titleIcon, out title, out summary, colours),
                        },
                        new[] { Empty() },
                        new Drawable[]
                        {
                            new OsuScrollContainer
                            {
                                RelativeSizeAxes = Axes.Both,
                                ScrollbarOverlapsContent = false,
                                Child = rows = new FillFlowContainer<Drawable>
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical,
                                    Spacing = new Vector2(0, 6),
                                },
                            },
                        },
                    },
                },
            };
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Category.BindValueChanged(_ => rebuild());
            Style.BindValueChanged(_ => rebuild());
            Draft.BindValueChanged(_ => refresh());
            Defaults.BindValueChanged(_ => refresh());
            rebuild();
        }

        private void edit(Action<SkinRetouches> change)
        {
            var copy = Draft.Value.Clone();
            change(copy);
            Draft.Value = copy;
        }

        // Ritsu: keep the current row in sync while copies finish on the update thread.
        internal bool TryStartFileImport(Guid skinId, string key)
        {
            if (!pendingFileImports.Add((skinId, key)))
                return false;

            refreshFileRows();
            return true;
        }

        internal void ScheduleImportCompletion(Action completion) => Schedule(completion);

        /// <summary>
        /// Copies <paramref name="sourcePath"/> into the edited skin's retouch storage, then points the draft at the copy.
        /// Works for any target, including one whose category is not shown.
        /// </summary>
        public void ImportFile(WorkshopFileTarget target, string sourcePath)
        {
            var screen = this.FindClosestParent<SkinWorkshopScreen>();
            if (screen == null)
                return;

            var skinId = screen.EditedSkin.Value.ID;
            var store = skins.RetouchStore;
            if (!TryStartFileImport(skinId, target.Key))
                return;

            _ = Task.Run(() =>
            {
                string? imported = null;

                try
                {
                    imported = store.ImportFile(skinId, sourcePath, target.Image ? "images" : "samples", target.Key);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    // Reported on the update thread.
                }

                Schedule(() =>
                {
                    FinishFileImport(skinId, target.Key);
                    if (!screen.IsCurrentScreen() || screen.EditedSkin.Value.ID != skinId)
                        return;

                    if (imported != null)
                        edit(d => target.SetPath(d, imported));
                    else
                        FileRows.FirstOrDefault(row => row.SettingName == target.Key)?.ShowImportError();
                });
            });
        }

        internal void FinishFileImport(Guid skinId, string key)
        {
            pendingFileImports.Remove((skinId, key));
            refreshFileRows();
        }

        private static bool isColourRow(WorkshopSettingRow row) => row is WorkshopColourRow or WorkshopComboColoursRow;

        private void rebuild()
        {
            titleIcon.Icon = WorkshopCategoryList.IconFor(Category.Value);
            title.Text = Category.Value.GetLocalisableDescription();
            rows.Clear();

            var valueRows = CreateRows(Category.Value, Style.Value, edit).ToList();

            // Ritsu: colour rows and the other values are titled sections; a title appears only when its section has rows.
            var colourRows = valueRows.Where(isColourRow).ToList();
            var settingRows = valueRows.Where(row => !isColourRow(row)).ToList();

            if (colourRows.Count > 0)
            {
                rows.Add(new WorkshopSectionTitle("Colours"));
                rows.AddRange(colourRows);
            }

            if (settingRows.Count > 0)
            {
                rows.Add(new WorkshopSectionTitle("Settings"));
                rows.AddRange(settingRows);
            }

            foreach (var comboRow in rows.OfType<WorkshopComboColoursRow>())
                comboRow.FocusedColour.BindValueChanged(c => FocusedComboColour.Value = c.NewValue);

            // Ritsu: judgement colours are a section of their own in Circles (Skin Workshop colours, part 4).
            var judgementRows = CreateJudgementRows(Category.Value, Style.Value, edit).ToList();

            if (judgementRows.Count > 0)
            {
                rows.Add(new WorkshopSectionTitle("Judgements"));
                rows.AddRange(judgementRows);
            }

            // Ritsu: sounds are cells of a grid, like the editor's sample settings.
            bool soundGrid = Category.Value == WorkshopCategory.Sounds;
            fileRows = CreateFileRows(Category.Value, Style.Value, edit, soundGrid).ToList();

            if (soundGrid)
                rows.Add(new WorkshopSoundGrid(fileRows.ToDictionary(row => row.SettingName)));
            else
            {
                // Files are a section of their own, apart from the values above.
                if (fileRows.Count > 0)
                    rows.Add(new WorkshopSectionTitle("Files"));

                rows.AddRange(fileRows);
            }

            refresh();
        }

        private void refresh()
        {
            foreach (var row in rows.OfType<WorkshopSettingRow>())
            {
                row.Defaults = Defaults.Value;
                row.Refresh(Draft.Value);
            }

            refreshFileRows();

            int changed = rows.OfType<WorkshopSettingRow>().Count(r => r.IsSet) + FileRows.Count(r => r.IsSet);
            summary.Text = changed == 0 ? "From the skin" : changed == 1 ? "1 change" : $"{changed} changes";
        }

        // Ritsu: rows may have been reconstructed while their copy was running.
        private void refreshFileRows()
        {
            var skinId = this.FindClosestParent<SkinWorkshopScreen>()?.EditedSkin.Value.ID;
            foreach (var row in FileRows)
                row.Refresh(Draft.Value, skinId.HasValue && pendingFileImports.Contains((skinId.Value, row.SettingName)));
        }

        /// <summary>Whether a category has anything to show for a skin style. Categories without content are hidden.</summary>
        public static bool HasContent(WorkshopCategory category, WorkshopSkinStyle style)
        {
            switch (category)
            {
                // Ritsu: the interface of the gameplay screen, for every style; its settings are those of the selected element.
                case WorkshopCategory.Gameplay:
                    return true;

                case WorkshopCategory.Circles:
                    return true;

                // Ritsu: sizes apply to every style; colours and images only to Legacy skins.
                case WorkshopCategory.Sliders:
                case WorkshopCategory.Spinners:
                    return true;

                case WorkshopCategory.Elements:
                    return style == WorkshopSkinStyle.Legacy;

                case WorkshopCategory.Cursor:
                    return style == WorkshopSkinStyle.Legacy || style == WorkshopSkinStyle.Argon;

                case WorkshopCategory.Sounds:
                    // Ritsu: sounds apply to Legacy, Argon, and Triangles.
                    return true;

                default:
                    return false;
            }
        }

        private static void clearExactColours(SkinRetouches draft, params RitsuColourElement[] elements)
        {
            var names = elements.Select(element => element.ToString()).ToHashSet(StringComparer.Ordinal);
            draft.ExactColours.RemoveAll(names.Contains);
        }

        /// <summary>Whether the draft sets any value of a category.</summary>
        public static bool HasValues(SkinRetouches draft, WorkshopCategory category)
        {
            var probe = draft.Clone();
            Clear(probe, category);
            return Newtonsoft.Json.JsonConvert.SerializeObject(probe) != Newtonsoft.Json.JsonConvert.SerializeObject(draft);
        }

        /// <summary>Returns every value of a category to "from the skin".</summary>
        public static void Clear(SkinRetouches draft, WorkshopCategory category)
        {
            switch (category)
            {
                case WorkshopCategory.Circles:
                    clearExactColours(draft, RitsuColourElement.Combo, RitsuColourElement.ApproachCircle, RitsuColourElement.Judgement300,
                        RitsuColourElement.Judgement100, RitsuColourElement.Judgement50, RitsuColourElement.JudgementMiss);
                    draft.ComboColours = null;
                    draft.CircleScale = null;
                    draft.ApproachCircleColour = null;
                    draft.ApproachCircleScale = null;
                    draft.Judgement300Colour = null;
                    draft.Judgement100Colour = null;
                    draft.Judgement50Colour = null;
                    draft.JudgementMissColour = null;
                    // Ritsu: category reset clears image paths from the draft but leaves copied files on disk.
                    foreach (string key in new[] { "hitcircle", "hitcircleoverlay", "approachcircle" }) draft.Images.Remove(key);
                    break;

                case WorkshopCategory.Sliders:
                    clearExactColours(draft, RitsuColourElement.SliderTrack, RitsuColourElement.SliderBorder, RitsuColourElement.SliderBall);
                    draft.SliderTrack = null;
                    draft.SliderBorder = null;
                    draft.SliderBall = null;
                    draft.SliderScale = null;
                    draft.SliderThickness = null;
                    draft.SliderBorderWidth = null;
                    foreach (string key in new[] { "sliderb", "sliderfollowcircle", "reversearrow" }) draft.Images.Remove(key);
                    break;

                case WorkshopCategory.Spinners:
                    clearExactColours(draft, RitsuColourElement.SpinnerBackground);
                    draft.SpinnerBackground = null;
                    draft.SpinnerScale = null;
                    foreach (string key in new[] { "spinner-background", "spinner-circle", "spinner-approachcircle" }) draft.Images.Remove(key);
                    break;

                case WorkshopCategory.Cursor:
                    clearExactColours(draft, RitsuColourElement.CursorTint, RitsuColourElement.CursorPressed, RitsuColourElement.CursorTrail);
                    draft.CursorTint = null;
                    draft.CursorPressedColour = null;
                    draft.CursorScale = null;
                    draft.CursorTrailEnabled = null;
                    draft.CursorTrailLength = null;
                    draft.CursorTrailDensity = null;
                    draft.CursorTrailWidth = null;
                    draft.CursorPressedScale = null;
                    draft.CursorTrailColour = null;
                    foreach (string key in new[] { "cursor", "cursormiddle", "cursortrail" }) draft.Images.Remove(key);
                    break;

                case WorkshopCategory.Sounds:
                    draft.Samples.Clear();
                    break;

                case WorkshopCategory.Elements:
                    draft.ShowHitCircleNumbers = null;
                    draft.ShowApproachCircles = null;
                    draft.ShowHitLighting = null;
                    draft.ShowFollowPoints = null;
                    draft.ShowKiaiFlash = null;
                    break;
            }
        }

        /// <summary>The rows of a category which apply to a skin style.</summary>
        public static IEnumerable<WorkshopSettingRow> CreateRows(WorkshopCategory category, WorkshopSkinStyle style, Action<Action<SkinRetouches>> edit)
        {
            if (!HasContent(category, style))
                yield break;

            switch (category)
            {
                case WorkshopCategory.Circles:
                    yield return new WorkshopComboColoursRow(edit);
                    yield return slider(nameof(SkinRetouches.CircleScale), "Size", SkinRetouches.OBJECT_SCALE, d => d.CircleScale, (d, v) => d.CircleScale = v, edit);
                    yield return colour(nameof(SkinRetouches.ApproachCircleColour), "Approach circle", RitsuColourElement.ApproachCircle, d => d.ApproachCircleColour, (d, v) => d.ApproachCircleColour = v, edit);
                    yield return slider(nameof(SkinRetouches.ApproachCircleScale), "Approach circle size", SkinRetouches.OBJECT_SCALE, d => d.ApproachCircleScale,
                        (d, v) => d.ApproachCircleScale = v, edit);

                    break;

                case WorkshopCategory.Sliders:
                    yield return slider(nameof(SkinRetouches.SliderScale), "Size", SkinRetouches.OBJECT_SCALE, d => d.SliderScale, (d, v) => d.SliderScale = v, edit);
                    yield return slider(nameof(SkinRetouches.SliderThickness), "Body width", SkinRetouches.SLIDER_THICKNESS, d => d.SliderThickness, (d, v) => d.SliderThickness = v, edit);
                    yield return slider(nameof(SkinRetouches.SliderBorderWidth), "Border width", SkinRetouches.SLIDER_BORDER_WIDTH, d => d.SliderBorderWidth,
                        (d, v) => d.SliderBorderWidth = v, edit);

                    if (style != WorkshopSkinStyle.Legacy)
                        break;

                    yield return colour(nameof(SkinRetouches.SliderTrack), "Track", RitsuColourElement.SliderTrack, d => d.SliderTrack, (d, v) => d.SliderTrack = v, edit, s => s.SliderTrack);
                    yield return colour(nameof(SkinRetouches.SliderBorder), "Border", RitsuColourElement.SliderBorder, d => d.SliderBorder, (d, v) => d.SliderBorder = v, edit, s => s.SliderBorder);
                    yield return colour(nameof(SkinRetouches.SliderBall), "Ball", RitsuColourElement.SliderBall, d => d.SliderBall, (d, v) => d.SliderBall = v, edit, s => s.SliderBall);

                    break;

                case WorkshopCategory.Spinners:
                    yield return slider(nameof(SkinRetouches.SpinnerScale), "Size", SkinRetouches.OBJECT_SCALE, d => d.SpinnerScale, (d, v) => d.SpinnerScale = v, edit);

                    if (style != WorkshopSkinStyle.Legacy)
                        break;

                    yield return colour(nameof(SkinRetouches.SpinnerBackground), "Background", RitsuColourElement.SpinnerBackground, d => d.SpinnerBackground, (d, v) => d.SpinnerBackground = v, edit, s => s.SpinnerBackground);

                    break;

                case WorkshopCategory.Cursor:
                    yield return colour(nameof(SkinRetouches.CursorTint), "Tint", RitsuColourElement.CursorTint, d => d.CursorTint, (d, v) => d.CursorTint = v, edit);
                    yield return colour(nameof(SkinRetouches.CursorPressedColour), "Pressed colour", RitsuColourElement.CursorPressed, d => d.CursorPressedColour, (d, v) => d.CursorPressedColour = v, edit);
                    yield return slider(nameof(SkinRetouches.CursorScale), "Scale", SkinRetouches.CURSOR_SCALE, d => d.CursorScale, (d, v) => d.CursorScale = v, edit);
                    yield return slider(nameof(SkinRetouches.CursorPressedScale), "Size when pressed", SkinRetouches.CURSOR_PRESSED_SCALE, d => d.CursorPressedScale,
                        (d, v) => d.CursorPressedScale = v, edit);
                    yield return toggle(nameof(SkinRetouches.CursorTrailEnabled), "Trail", d => d.CursorTrailEnabled, (d, v) => d.CursorTrailEnabled = v, edit);
                    yield return slider(nameof(SkinRetouches.CursorTrailLength), "Trail length", SkinRetouches.CURSOR_TRAIL_LENGTH, d => d.CursorTrailLength, (d, v) => d.CursorTrailLength = v, edit);
                    yield return slider(nameof(SkinRetouches.CursorTrailDensity), "Trail density", SkinRetouches.CURSOR_TRAIL_DENSITY, d => d.CursorTrailDensity,
                        (d, v) => d.CursorTrailDensity = v, edit);
                    yield return slider(nameof(SkinRetouches.CursorTrailWidth), "Trail width", SkinRetouches.CURSOR_TRAIL_WIDTH, d => d.CursorTrailWidth,
                        (d, v) => d.CursorTrailWidth = v, edit);
                    yield return colour(nameof(SkinRetouches.CursorTrailColour), "Trail colour", RitsuColourElement.CursorTrail, d => d.CursorTrailColour, (d, v) => d.CursorTrailColour = v, edit);

                    break;

                case WorkshopCategory.Elements:
                    yield return toggle(nameof(SkinRetouches.ShowHitCircleNumbers), "Hit circle numbers", d => d.ShowHitCircleNumbers, (d, v) => d.ShowHitCircleNumbers = v, edit);
                    yield return toggle(nameof(SkinRetouches.ShowApproachCircles), "Approach circles", d => d.ShowApproachCircles, (d, v) => d.ShowApproachCircles = v, edit);
                    yield return toggle(nameof(SkinRetouches.ShowHitLighting), "Hit lighting", d => d.ShowHitLighting, (d, v) => d.ShowHitLighting = v, edit);
                    yield return toggle(nameof(SkinRetouches.ShowFollowPoints), "Follow points", d => d.ShowFollowPoints, (d, v) => d.ShowFollowPoints = v, edit);
                    yield return toggle(nameof(SkinRetouches.ShowKiaiFlash), "Kiai flash", d => d.ShowKiaiFlash, (d, v) => d.ShowKiaiFlash = v, edit);

                    break;
            }
        }

        // Ritsu: the static row factory keeps the exact image and sound set independently verifiable.
        // File rows edit draft paths only; storage writes occur when an import is chosen.
        public static IEnumerable<WorkshopFileRow> CreateFileRows(WorkshopCategory category, WorkshopSkinStyle style, Action<Action<SkinRetouches>> edit,
                                                                 bool cells = false)
            => WorkshopFileTargets.For(category, style).Select(target => new WorkshopFileRow(target, edit, cells));

        /// <summary>
        /// The colour a circle, a slider head and a slider take once judged, in Circles for every style. Fixed or a gradient that does not
        /// turn; the skin's behaviour when unset.
        /// </summary>
        public static IEnumerable<WorkshopSettingRow> CreateJudgementRows(WorkshopCategory category, WorkshopSkinStyle style, Action<Action<SkinRetouches>> edit)
        {
            if (category != WorkshopCategory.Circles || !HasContent(category, style))
                yield break;

            yield return colour(nameof(SkinRetouches.Judgement300Colour), "300", RitsuColourElement.Judgement300, d => d.Judgement300Colour, (d, v) => d.Judgement300Colour = v, edit);
            yield return colour(nameof(SkinRetouches.Judgement100Colour), "100", RitsuColourElement.Judgement100, d => d.Judgement100Colour, (d, v) => d.Judgement100Colour = v, edit);
            yield return colour(nameof(SkinRetouches.Judgement50Colour), "50", RitsuColourElement.Judgement50, d => d.Judgement50Colour, (d, v) => d.Judgement50Colour = v, edit);
            yield return colour(nameof(SkinRetouches.JudgementMissColour), "Miss", RitsuColourElement.JudgementMiss, d => d.JudgementMissColour, (d, v) => d.JudgementMissColour = v, edit);
        }

        private static WorkshopSettingRow colour(string name, LocalisableString caption, RitsuColourElement element,
                                                 Func<SkinRetouches, RitsuColour?> get, Action<SkinRetouches, RitsuColour?> set,
                                                 Action<Action<SkinRetouches>> edit, Func<WorkshopSkinDefaults, Colour4?>? skinValue = null)
            => new WorkshopColourRow(name, caption, element, get, set, edit, skinValue);

        private static WorkshopSettingRow slider(string name, LocalisableString caption, (float Min, float Max) range, Func<SkinRetouches, float?> get, Action<SkinRetouches, float?> set,
                                                 Action<Action<SkinRetouches>> edit)
            => new WorkshopValueRow<float>(name, edit, new BindableFloat(1) { MinValue = range.Min, MaxValue = range.Max, Precision = 0.01f },
                current => new FormSliderBar<float> { Caption = caption, Current = current, LabelFormat = v => $"{v:0.00}×" },
                get, set);

        private static WorkshopSettingRow toggle(string name, LocalisableString caption, Func<SkinRetouches, bool?> get, Action<SkinRetouches, bool?> set,
                                                 Action<Action<SkinRetouches>> edit)
            => new WorkshopValueRow<bool>(name, edit, new BindableBool(true),
                current => new FormCheckBox { Caption = caption, Current = current },
                get, set);
    }
}
