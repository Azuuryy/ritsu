// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Skinning.Retouches;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// The right side of the Skin Workshop: the selected category's retouches, bound to the draft.
    /// </summary>
    public partial class WorkshopSettingsPanel : CompositeDrawable
    {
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

        /// <summary>The rows currently shown.</summary>
        public IEnumerable<WorkshopSettingRow> Rows => rows.OfType<WorkshopSettingRow>();
        public IEnumerable<WorkshopFileRow> FileRows => rows.OfType<WorkshopFileRow>();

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

        internal void FinishFileImport(Guid skinId, string key)
        {
            pendingFileImports.Remove((skinId, key));
            refreshFileRows();
        }

        private void rebuild()
        {
            titleIcon.Icon = WorkshopCategoryList.IconFor(Category.Value);
            title.Text = Category.Value.GetLocalisableDescription();
            rows.Clear();
            rows.AddRange(CreateRows(Category.Value, Style.Value, edit));
            rows.AddRange(CreateFileRows(Category.Value, Style.Value, edit));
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
                case WorkshopCategory.Circles:
                    return true;

                case WorkshopCategory.Sliders:
                case WorkshopCategory.Spinners:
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
                    draft.ComboColours = null;
                    // Ritsu: category reset clears image paths from the draft but leaves copied files on disk.
                    foreach (string key in new[] { "hitcircle", "hitcircleoverlay", "approachcircle" }) draft.Images.Remove(key);
                    break;

                case WorkshopCategory.Sliders:
                    draft.SliderTrack = null;
                    draft.SliderBorder = null;
                    draft.SliderBall = null;
                    foreach (string key in new[] { "sliderb", "sliderfollowcircle", "reversearrow" }) draft.Images.Remove(key);
                    break;

                case WorkshopCategory.Spinners:
                    draft.SpinnerBackground = null;
                    foreach (string key in new[] { "spinner-background", "spinner-circle", "spinner-approachcircle" }) draft.Images.Remove(key);
                    break;

                case WorkshopCategory.Cursor:
                    draft.CursorTint = null;
                    draft.CursorPressedColour = null;
                    draft.CursorScale = null;
                    draft.CursorTrailEnabled = null;
                    draft.CursorTrailLength = null;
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

                    break;

                case WorkshopCategory.Sliders:
                    yield return colour(nameof(SkinRetouches.SliderTrack), "Track", d => d.SliderTrack, (d, v) => d.SliderTrack = v, edit, s => s.SliderTrack);
                    yield return colour(nameof(SkinRetouches.SliderBorder), "Border", d => d.SliderBorder, (d, v) => d.SliderBorder = v, edit, s => s.SliderBorder);
                    yield return colour(nameof(SkinRetouches.SliderBall), "Ball", d => d.SliderBall, (d, v) => d.SliderBall = v, edit, s => s.SliderBall);

                    break;

                case WorkshopCategory.Spinners:
                    yield return colour(nameof(SkinRetouches.SpinnerBackground), "Background", d => d.SpinnerBackground, (d, v) => d.SpinnerBackground = v, edit, s => s.SpinnerBackground);

                    break;

                case WorkshopCategory.Cursor:
                    yield return colour(nameof(SkinRetouches.CursorTint), "Tint", d => d.CursorTint, (d, v) => d.CursorTint = v, edit);
                    yield return colour(nameof(SkinRetouches.CursorPressedColour), "Pressed colour", d => d.CursorPressedColour, (d, v) => d.CursorPressedColour = v, edit);
                    yield return slider(nameof(SkinRetouches.CursorScale), "Scale", 0.5f, 2f, d => d.CursorScale, (d, v) => d.CursorScale = v, edit);
                    yield return toggle(nameof(SkinRetouches.CursorTrailEnabled), "Trail", d => d.CursorTrailEnabled, (d, v) => d.CursorTrailEnabled = v, edit);
                    yield return slider(nameof(SkinRetouches.CursorTrailLength), "Trail length", 0.25f, 3f, d => d.CursorTrailLength, (d, v) => d.CursorTrailLength = v, edit);
                    yield return colour(nameof(SkinRetouches.CursorTrailColour), "Trail colour", d => d.CursorTrailColour, (d, v) => d.CursorTrailColour = v, edit);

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
        public static IEnumerable<WorkshopFileRow> CreateFileRows(WorkshopCategory category, WorkshopSkinStyle style, Action<Action<SkinRetouches>> edit)
        {
            if (category == WorkshopCategory.Sounds)
            {
                foreach (string bank in new[] { "normal", "soft", "drum" })
                {
                    foreach (string sample in new[] { "hitnormal", "hitwhistle", "hitfinish", "hitclap", "slidertick", "sliderslide" })
                    {
                        string sampleKey = $"{bank}-{sample}";
                        yield return soundRow(sampleKey, $"{bank}: {sample}", edit);
                    }
                }

                yield return soundRow("spinnerspin", "Spinner spin", edit);
                yield return soundRow("spinnerbonus", "Spinner bonus", edit);
                yield return soundRow("combobreak", "Combo break", edit);
                yield break;
            }

            if (style != WorkshopSkinStyle.Legacy)
                yield break;

            switch (category)
            {
                case WorkshopCategory.Circles:
                    yield return imageRow("hitcircle", "Hit circle", edit);
                    yield return imageRow("hitcircleoverlay", "Hit circle overlay", edit);
                    yield return imageRow("approachcircle", "Approach circle", edit);
                    break;

                case WorkshopCategory.Sliders:
                    yield return imageRow("sliderb", "Slider ball", edit);
                    yield return imageRow("sliderfollowcircle", "Slider follow circle", edit);
                    yield return imageRow("reversearrow", "Reverse arrow", edit);
                    break;

                case WorkshopCategory.Spinners:
                    yield return imageRow("spinner-background", "Background image", edit);
                    yield return imageRow("spinner-circle", "Spinner circle", edit);
                    yield return imageRow("spinner-approachcircle", "Approach circle", edit);
                    break;

                case WorkshopCategory.Cursor:
                    yield return imageRow("cursor", "Cursor", edit);
                    yield return imageRow("cursormiddle", "Cursor middle", edit);
                    yield return imageRow("cursortrail", "Cursor trail", edit);
                    break;
            }
        }

        // Ritsu: file rows edit draft paths only; storage writes occur when their import action is selected.
        private static WorkshopFileRow imageRow(string key, string name, Action<Action<SkinRetouches>> edit)
            => new WorkshopFileRow(key, name, true, edit, d => d.Images.GetValueOrDefault(key), (d, path) =>
            {
                if (path == null) d.Images.Remove(key);
                else d.Images[key] = path;
            });

        private static WorkshopFileRow soundRow(string key, string name, Action<Action<SkinRetouches>> edit)
            => new WorkshopFileRow(key, name, false, edit, d => d.Samples.GetValueOrDefault(key), (d, path) =>
            {
                if (path == null) d.Samples.Remove(key);
                else d.Samples[key] = path;
            });

        private static WorkshopSettingRow colour(string name, LocalisableString caption, Func<SkinRetouches, string?> get, Action<SkinRetouches, string?> set,
                                                 Action<Action<SkinRetouches>> edit, Func<WorkshopSkinDefaults, Colour4?>? skinValue = null)
            => new WorkshopValueRow<Colour4>(name, edit, new Bindable<Colour4>(Colour4.White),
                current => new WorkshopColourControl(caption, current),
                d => Colour4.TryParseHex(get(d)?.Trim() ?? string.Empty, out var parsed) ? parsed : null,
                (d, v) => set(d, v?.ToHex()),
                (a, b) => a.ToHex() == b.ToHex(),
                skinValue);

        private static WorkshopSettingRow slider(string name, LocalisableString caption, float min, float max, Func<SkinRetouches, float?> get, Action<SkinRetouches, float?> set,
                                                 Action<Action<SkinRetouches>> edit)
            => new WorkshopValueRow<float>(name, edit, new BindableFloat(1) { MinValue = min, MaxValue = max, Precision = 0.01f },
                current => new FormSliderBar<float> { Caption = caption, Current = current, LabelFormat = v => $"{v:0.00}×" },
                get, set);

        private static WorkshopSettingRow toggle(string name, LocalisableString caption, Func<SkinRetouches, bool?> get, Action<SkinRetouches, bool?> set,
                                                 Action<Action<SkinRetouches>> edit)
            => new WorkshopValueRow<bool>(name, edit, new BindableBool(true),
                current => new FormCheckBox { Caption = caption, Current = current },
                get, set);
    }
}
