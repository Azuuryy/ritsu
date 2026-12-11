// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Input.Events;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Skinning.Retouches;
using osuTK;
using osuTK.Input;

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

        public IReadOnlyList<RitsuColour> Colours { get; private set; } = Array.Empty<RitsuColour>();

        internal IReadOnlyList<OsuClickableContainer> Swatches => swatches;

        /// <summary>The colour last selected, as edited; it stays after the picker closes. Null until one is selected.</summary>
        public readonly Bindable<RitsuColour?> FocusedColour = new Bindable<RitsuColour?>();

        private int focusedIndex = -1;
        internal RoundedButton AddColourButton { get; private set; } = null!;

        private readonly List<ComboSwatch> swatches = new List<ComboSwatch>();
        private readonly Bindable<RitsuColour> pickerColour = new Bindable<RitsuColour>(RitsuColour.Fixed(Colour4.White));
        private readonly BindableBool exact = new BindableBool();
        private FillFlowContainer<Drawable> swatchFlow = null!;
        private Container pickerHost = null!;
        private int selectedIndex = -1;

        public WorkshopComboColoursRow(Action<Action<SkinRetouches>> edit)
            : base(nameof(SkinRetouches.ComboColours), edit)
        {
        }

        protected override Drawable CreateControl()
        {
            var control = new Container
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Masking = true,
                CornerRadius = 7,
                Children = new Drawable[]
                {
                    new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                    new FillFlowContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Padding = new MarginPadding(9),
                        Spacing = new Vector2(0, 7),
                        Direction = FillDirection.Vertical,
                        Children = new Drawable[]
                        {
                            new FormFieldCaption
                            {
                                Caption = "Combo colours",
                                Colour = RitsuCollectionStyle.SecondaryText,
                                TooltipText = "Up to eight colours, in order. Right-click a colour to remove it.",
                            },
                            new FormCheckBox { Caption = "Exact colour", Current = exact },
                            swatchFlow = new FillFlowContainer<Drawable>
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Direction = FillDirection.Full,
                                Spacing = new Vector2(3),
                                Child = AddColourButton = new RoundedButton
                                {
                                    Size = new Vector2(24, 28),
                                    Text = "+",
                                    TooltipText = "Add a combo colour",
                                    BackgroundColour = RitsuCollectionStyle.Control,
                                    Action = addColour,
                                },
                            },
                            pickerHost = new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Alpha = 0,
                            },
                        },
                    },
                },
            };
            swatchFlow.SetLayoutPosition(AddColourButton, float.MaxValue);
            return control;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            pickerColour.BindValueChanged(e =>
            {
                if (Refreshing || selectedIndex < 0)
                    return;

                var updated = Colours.ToList();
                updated[selectedIndex] = e.NewValue;
                Edit(d => d.ComboColours = updated);
                FocusedColour.Value = e.NewValue;
            });

            exact.BindValueChanged(e =>
            {
                if (!Refreshing)
                    Edit(d =>
                    {
                        if (e.NewValue)
                        {
                            if (!d.ExactColours.Contains(nameof(RitsuColourElement.Combo)))
                                d.ExactColours.Add(nameof(RitsuColourElement.Combo));
                        }
                        else
                            d.ExactColours.RemoveAll(name => name == nameof(RitsuColourElement.Combo));
                    });
            });
        }

        protected override bool ReadValue(SkinRetouches draft)
        {
            var colours = draft.ComboColours;
            exact.Value = draft.ExactColours.Contains(nameof(RitsuColourElement.Combo));
            var shown = colours?.Take(MAX_COLOURS).ToArray()
                        ?? Defaults.ComboColours?.Take(MAX_COLOURS).Select(c => RitsuColour.Fixed(c)).ToArray()
                        ?? Array.Empty<RitsuColour>();

            if (shown.Length == 0)
                shown = new[] { RitsuColour.Fixed(Colour4.White) };

            if (!Colours.SequenceEqual(shown))
            {
                Colours = shown;
                updateSwatches();
                if (selectedIndex >= shown.Length)
                    closePicker();
                else if (selectedIndex >= 0)
                    pickerColour.Value = shown[selectedIndex];

                if (focusedIndex >= shown.Length)
                    focusedIndex = -1;

                FocusedColour.Value = focusedIndex >= 0 ? shown[focusedIndex] : null;
            }

            return colours != null || exact.Value;
        }

        protected override void ClearValue(SkinRetouches draft)
        {
            draft.ComboColours = null;
            draft.ExactColours.RemoveAll(name => name == nameof(RitsuColourElement.Combo));
        }

        private void updateSwatches()
        {
            while (swatches.Count > Colours.Count)
            {
                swatchFlow.Remove(swatches[^1], true);
                swatches.RemoveAt(swatches.Count - 1);
            }

            for (int i = 0; i < Colours.Count; i++)
            {
                if (i == swatches.Count)
                {
                    int index = i;
                    var swatch = new ComboSwatch(() => removeColour(index))
                    {
                        Action = () =>
                        {
                            if (selectedIndex == index)
                                closePicker();
                            else
                                openPicker(index);
                        },
                    };
                    swatches.Add(swatch);
                    swatchFlow.Add(swatch);
                }

                swatches[i].SetColour(Colours[i], Colours.Count > 1);
            }

            updateSelection();
            AddColourButton.Enabled.Value = Colours.Count < MAX_COLOURS;
        }

        private void addColour()
        {
            if (Colours.Count >= MAX_COLOURS)
                return;

            var updated = Colours.Append(RitsuColour.Fixed(Colours[^1].Rest)).ToList();
            Edit(d => d.ComboColours = updated);
            openPicker(updated.Count - 1);
        }

        private void removeColour(int index)
        {
            if (Colours.Count <= 1)
                return;

            if (selectedIndex == index)
                closePicker();
            else if (selectedIndex > index)
                selectedIndex--;

            var updated = Colours.ToList();
            updated.RemoveAt(index);
            Edit(d => d.ComboColours = updated);
        }

        private void openPicker(int index)
        {
            closePicker();
            pickerColour.Value = Colours[index];
            selectedIndex = index;
            focusedIndex = index;
            FocusedColour.Value = Colours[index];
            pickerHost.Child = new WorkshopColourPicker(RitsuColourElement.Combo, pickerColour);
            pickerHost.Alpha = 1;
            updateSelection();
        }

        private void closePicker()
        {
            selectedIndex = -1;
            pickerHost.Clear();
            pickerHost.Alpha = 0;
            updateSelection();
        }

        private void updateSelection()
        {
            for (int i = 0; i < swatches.Count; i++)
                swatches[i].BorderThickness = i == selectedIndex ? 2 : 0;
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Key != Key.Escape || e.Repeat || selectedIndex < 0)
                return base.OnKeyDown(e);

            closePicker();
            return true;
        }

        private partial class ComboSwatch : OsuClickableContainer
        {
            private readonly Action remove;
            private readonly Box firstStop;
            private readonly FillFlowContainer<Box> strip;

            public ComboSwatch(Action remove)
            {
                this.remove = remove;
                Size = new Vector2(24, 28);
                Masking = true;
                CornerRadius = 5;

                Children = new Drawable[]
                {
                    firstStop = new Box { RelativeSizeAxes = Axes.Both },
                    strip = new FillFlowContainer<Box>
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        RelativeSizeAxes = Axes.X,
                        Height = 6,
                        Direction = FillDirection.Horizontal,
                    },
                };
            }

            [BackgroundDependencyLoader]
            private void load(OsuColour colours) => BorderColour = colours.Pink1;

            public void SetColour(RitsuColour colour, bool canRemove)
            {
                firstStop.Colour = colour.Rest;
                TooltipText = $"{colour.Kind} · {colour.Rest.ToHex()}" + (canRemove ? " · Right-click to remove" : string.Empty);
                strip.Clear();

                if (colour.Kind == RitsuColourKind.Fixed)
                    return;

                foreach (var stop in colour.Stops)
                    strip.Add(new Box { RelativeSizeAxes = Axes.Both, Width = 1f / colour.Stops.Count, Colour = stop });
            }

            protected override bool OnMouseDown(MouseDownEvent e)
            {
                if (e.Button != MouseButton.Right)
                    return base.OnMouseDown(e);

                remove();
                return true;
            }
        }
    }

    public partial class WorkshopColourRow : WorkshopSettingRow
    {
        private readonly LocalisableString caption;
        private readonly RitsuColourElement element;
        private readonly Func<SkinRetouches, RitsuColour?> get;
        private readonly Action<SkinRetouches, RitsuColour?> set;
        private readonly Func<WorkshopSkinDefaults, Colour4?>? skinValue;
        private readonly Bindable<RitsuColour> current = new Bindable<RitsuColour>(RitsuColour.Fixed(Colour4.White));
        private readonly BindableBool exact = new BindableBool();

        public WorkshopColourRow(string name, LocalisableString caption, RitsuColourElement element, Func<SkinRetouches, RitsuColour?> get,
                                 Action<SkinRetouches, RitsuColour?> set, Action<Action<SkinRetouches>> edit, Func<WorkshopSkinDefaults, Colour4?>? skinValue)
            : base(name, edit)
        {
            this.caption = caption;
            this.element = element;
            this.get = get;
            this.set = set;
            this.skinValue = skinValue;
        }

        protected override Drawable CreateControl() => new WorkshopColourControl(caption, element, current, exact);

        protected override void LoadComplete()
        {
            base.LoadComplete();

            current.BindValueChanged(e =>
            {
                if (!Refreshing)
                    Edit(d => set(d, e.NewValue));
            });

            exact.BindValueChanged(e =>
            {
                if (!Refreshing)
                    Edit(d =>
                    {
                        if (e.NewValue)
                        {
                            if (!d.ExactColours.Contains(element.ToString()))
                                d.ExactColours.Add(element.ToString());
                        }
                        else
                            d.ExactColours.RemoveAll(name => name == element.ToString());
                    });
            });
        }

        protected override bool ReadValue(SkinRetouches draft)
        {
            var value = get(draft);
            current.Value = value ?? RitsuColour.Fixed(skinValue?.Invoke(Defaults) ?? Colour4.White);
            exact.Value = draft.ExactColours.Contains(element.ToString());
            return value != null || exact.Value;
        }

        protected override void ClearValue(SkinRetouches draft)
        {
            set(draft, null);
            draft.ExactColours.RemoveAll(name => name == element.ToString());
        }
    }

    public partial class WorkshopColourControl : CompositeDrawable
    {
        private readonly LocalisableString caption;
        private readonly RitsuColourElement element;
        private readonly Bindable<RitsuColour> current;
        private readonly BindableBool exact;

        public WorkshopColourControl(LocalisableString caption, RitsuColourElement element, Bindable<RitsuColour> current, BindableBool exact)
        {
            this.caption = caption;
            this.element = element;
            this.current = current;
            this.exact = exact;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Masking = true;
            CornerRadius = 7;

            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Raised },
                new FillFlowContainer
                {
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Direction = FillDirection.Vertical,
                    Padding = new MarginPadding(9),
                    Spacing = new Vector2(0, 7),
                    Children = new Drawable[]
                    {
                        new FormFieldCaption { Caption = caption, Colour = RitsuCollectionStyle.SecondaryText },
                        new WorkshopColourPicker(element, current),
                    }.Concat(supportsExactColour(element)
                        ? new Drawable[] { new FormCheckBox { Caption = "Exact colour", Current = exact } }
                        : Array.Empty<Drawable>()).ToArray(),
                },
            };
        }

        private static bool supportsExactColour(RitsuColourElement element) => RitsuColourElements.SupportsExactColour(element);
    }
}
