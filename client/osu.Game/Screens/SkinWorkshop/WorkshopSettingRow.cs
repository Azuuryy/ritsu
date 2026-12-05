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
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Overlays.Settings;
using osu.Game.Skinning.Retouches;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// One retouch in the settings panel: a pink marker on the left while the draft sets a value,
    /// the control, and a button on the right which returns the value to the skin's own.
    /// </summary>
    public abstract partial class WorkshopSettingRow : CompositeDrawable
    {
        private const float marker_width = 4;
        private const float reset_column = 30;

        /// <summary>Name of the <see cref="SkinRetouches"/> property edited by this row.</summary>
        public string SettingName { get; }

        /// <summary>Whether the draft sets this value (as opposed to "from the skin").</summary>
        public bool IsSet { get; private set; }

        /// <summary>The pink marker shown while the value is set.</summary>
        public Drawable Marker { get; private set; } = null!;

        /// <summary>The button which returns the value to the skin's own.</summary>
        public IconButton ResetButton { get; private set; } = null!;

        /// <summary>Applies a change to a copy of the draft and publishes it.</summary>
        protected readonly Action<Action<SkinRetouches>> Edit;

        /// <summary>The edited skin's own values, shown while the draft does not set this one.</summary>
        public WorkshopSkinDefaults Defaults { get; set; } = WorkshopSkinDefaults.NONE;

        /// <summary>True while the control is updated from the draft, so the change is not written back.</summary>
        protected bool Refreshing { get; private set; }

        private Drawable control = null!;

        protected WorkshopSettingRow(string settingName, Action<Action<SkinRetouches>> edit)
        {
            SettingName = settingName;
            Edit = edit;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            control = CreateControl();

            InternalChildren = new[]
            {
                Marker = new Circle
                {
                    RelativeSizeAxes = Axes.Y,
                    Width = marker_width,
                    Colour = colours.Pink1,
                    Alpha = 0,
                },
                new Container
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding { Left = marker_width + 6, Right = reset_column },
                    Child = control,
                },
                ResetButton = new IconButton
                {
                    Anchor = Anchor.CentreRight,
                    Origin = Anchor.CentreRight,
                    Icon = FontAwesome.Solid.Undo,
                    IconScale = new Vector2(0.8f),
                    Size = new Vector2(26),
                    TooltipText = "Use the skin's value",
                    Action = () => Edit(ClearValue),
                    Alpha = 0,
                },
            };
        }

        /// <summary>Shows the draft's value, or the skin's own value (a neutral one when unknown) when the draft does not set it.</summary>
        public void Refresh(SkinRetouches draft)
        {
            Refreshing = true;

            try
            {
                IsSet = ReadValue(draft);
            }
            finally
            {
                Refreshing = false;
            }

            Marker.FadeTo(IsSet ? 1 : 0, 150, Easing.OutQuint);
            ResetButton.FadeTo(IsSet ? 1 : 0, 150, Easing.OutQuint);
            ResetButton.Enabled.Value = IsSet;
            // "From the skin": the control shows the skin's value, dimmed until the draft sets one.
            control.FadeTo(IsSet ? 1 : 0.65f, 150, Easing.OutQuint);
        }

        protected abstract Drawable CreateControl();

        /// <summary>Updates the control from the draft. Returns whether the draft sets the value.</summary>
        protected abstract bool ReadValue(SkinRetouches draft);

        /// <summary>Returns the value to the skin's own ("from the skin").</summary>
        protected abstract void ClearValue(SkinRetouches draft);
    }

    /// <summary>
    /// A retouch holding a single value: a colour, a number or a switch.
    /// </summary>
    public partial class WorkshopValueRow<T> : WorkshopSettingRow
        where T : struct
    {
        private readonly Bindable<T> current;
        private readonly Func<Bindable<T>, Drawable> createControl;
        private readonly Func<SkinRetouches, T?> get;
        private readonly Action<SkinRetouches, T?> set;
        private readonly Func<T, T, bool> same;
        private readonly Func<WorkshopSkinDefaults, T?>? skinValue;

        public WorkshopValueRow(string settingName, Action<Action<SkinRetouches>> edit, Bindable<T> current, Func<Bindable<T>, Drawable> createControl,
                                Func<SkinRetouches, T?> get, Action<SkinRetouches, T?> set, Func<T, T, bool>? same = null,
                                Func<WorkshopSkinDefaults, T?>? skinValue = null)
            : base(settingName, edit)
        {
            this.current = current;
            this.createControl = createControl;
            this.get = get;
            this.set = set;
            this.same = same ?? EqualityComparer<T>.Default.Equals;
            this.skinValue = skinValue;
        }

        protected override Drawable CreateControl() => createControl(current);

        protected override void LoadComplete()
        {
            base.LoadComplete();

            current.BindValueChanged(value =>
            {
                if (!Refreshing)
                    Edit(d => set(d, value.NewValue));
            });
        }

        protected override bool ReadValue(SkinRetouches draft)
        {
            T? value = get(draft);
            T shown = value ?? skinValue?.Invoke(Defaults) ?? current.Default;

            // Values written by this control come back slightly rounded (colours are stored as hex):
            // keep the control's own value so an open colour picker does not jump.
            if (!same(current.Value, shown))
                current.Value = shown;

            return value.HasValue;
        }

        protected override void ClearValue(SkinRetouches draft) => set(draft, null);
    }

    /// <summary>
    /// The combo colours: a palette of up to eight colours.
    /// </summary>
    public partial class WorkshopComboColoursRow : WorkshopSettingRow
    {
        public const int MAX_COLOURS = 8;

        private FormColourPalette palette = null!;

        public WorkshopComboColoursRow(Action<Action<SkinRetouches>> edit)
            : base(nameof(SkinRetouches.ComboColours), edit)
        {
        }

        /// <summary>The palette shown by this row.</summary>
        public BindableList<Colour4> Colours => palette.Colours;

        protected override Drawable CreateControl() => palette = new FormColourPalette
        {
            Caption = "Combo colours",
            HintText = "Up to eight colours, in order. Right-click a colour to remove it.",
            PaletteHeaderText = "Combo colour",
        };

        protected override void LoadComplete()
        {
            base.LoadComplete();

            palette.CanAdd.Value = palette.Colours.Count < MAX_COLOURS;
            palette.Colours.BindCollectionChanged((_, _) =>
            {
                palette.CanAdd.Value = palette.Colours.Count < MAX_COLOURS;

                if (Refreshing)
                    return;

                var colours = palette.Colours.Select(colour => RitsuColour.Fixed(colour)).ToList();
                Edit(d => d.ComboColours = colours.Count > 0 ? colours : null);
            });
        }

        protected override bool ReadValue(SkinRetouches draft)
        {
            var colours = draft.ComboColours;
            var shown = palette.Colours.Select(c => c.ToHex()).ToList();

            if (colours == null)
            {
                // Ritsu: show the skin's own palette, so colours can be edited or added from it.
                var skinColours = Defaults.ComboColours?.Take(MAX_COLOURS).ToList() ?? new List<Colour4>();

                if (!shown.SequenceEqual(skinColours.Select(c => c.ToHex()), StringComparer.OrdinalIgnoreCase))
                {
                    palette.Colours.Clear();
                    palette.Colours.AddRange(skinColours);
                }

                return false;
            }

            // Rebuilding the palette closes an open colour picker: only do it when the colours really differ.
            if (!shown.SequenceEqual(colours.Select(colour => ((Colour4)colour.Rest).ToHex()), StringComparer.OrdinalIgnoreCase))
            {
                palette.Colours.Clear();
                palette.Colours.AddRange(colours.Select(colour => (Colour4)colour.Rest).Take(MAX_COLOURS));
            }

            return true;
        }

        protected override void ClearValue(SkinRetouches draft) => draft.ComboColours = null;
    }

    /// <summary>
    /// A form-style colour field: caption above a swatch that opens the client's colour picker.
    /// </summary>
    public partial class WorkshopColourControl : CompositeDrawable
    {
        private readonly LocalisableString caption;
        private readonly Bindable<Colour4> current;

        private FormControlBackground background = null!;

        [Resolved]
        private OverlayColourProvider colourProvider { get; set; } = null!;

        public WorkshopColourControl(LocalisableString caption, Bindable<Colour4> current)
        {
            this.caption = caption;
            this.current = current;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChildren = new Drawable[]
            {
                background = new FormControlBackground(),
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding(9),
                    Spacing = new Vector2(0, 7),
                    Children = new Drawable[]
                    {
                        new FormFieldCaption { Caption = caption, Colour = colourProvider.Content2 },
                        new SettingsColour.ColourControl { Current = current, Height = 32, CornerRadius = 8 },
                    },
                },
            };
        }

        protected override bool OnHover(HoverEvent e)
        {
            background.VisualStyle = VisualStyle.Hovered;
            return base.OnHover(e);
        }

        protected override void OnHoverLost(HoverLostEvent e)
        {
            background.VisualStyle = VisualStyle.Normal;
            base.OnHoverLost(e);
        }
    }
}
