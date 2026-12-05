// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Settings;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;
using osuTK.Input;
using Vector2 = osuTK.Vector2;

namespace osu.Game.Screens.SkinWorkshop
{
    public partial class WorkshopColourPicker : CompositeDrawable
    {
        public Bindable<RitsuColourKind> Kind { get; } = new Bindable<RitsuColourKind>();
        public IReadOnlyList<SettingsColour.ColourControl> Stops => stops;
        public OsuDropdown<RitsuGradientType> TypeDropdown { get; private set; } = null!;
        public BasicSliderBar<float> AngleSlider { get; private set; } = null!;
        public OsuDropdown<string> RotationDropdown { get; private set; } = null!;
        public BasicSliderBar<double> TurnsSlider { get; private set; } = null!;
        public OsuDropdown<RitsuColourSource> SourceDropdown { get; private set; } = null!;
        public BasicSliderBar<double> UntilSlider { get; private set; } = null!;
        public RoundedButton AddStopButton { get; private set; } = null!;

        private const string rotation_none = "None";
        private const string rotation_beat = "With the beat";
        private const string rotation_speed = "Free speed";

        private readonly RitsuColourElement element;
        private readonly Bindable<RitsuColour> current;

        // Ritsu: the workshop's Simulate value, moved to the colour being picked.
        [Resolved(CanBeNull = true)]
        private RitsuColourSimulation? simulation { get; set; }
        private readonly IReadOnlyList<RitsuGradientType> types;
        private readonly List<SettingsColour.ColourControl> stops = new List<SettingsColour.ColourControl>();

        private readonly BindableFloat angle = new BindableFloat { MinValue = 0, MaxValue = 360, Precision = 1 };
        private readonly BindableDouble turns = new BindableDouble
        {
            MinValue = RitsuGradientRotation.BEAT_TURNS.Min,
            MaxValue = RitsuGradientRotation.BEAT_TURNS.Max,
            Precision = 0.05,
        };
        private readonly BindableDouble until = new BindableDouble
        {
            MinValue = RitsuColour.ACCURACY_UNTIL.Min,
            MaxValue = RitsuColour.ACCURACY_UNTIL.Max,
            Precision = 0.01,
        };
        private FillFlowContainer<KindTab> tabs = null!;
        private FillFlowContainer<Drawable> stopFlow = null!;
        private Drawable typeField = null!;
        private Drawable angleField = null!;
        private Drawable rotationField = null!;
        private Drawable turnsField = null!;
        private Drawable sourceField = null!;
        private Drawable untilField = null!;
        private OsuSpriteText angleValue = null!;
        private OsuSpriteText turnsLabel = null!;
        private OsuSpriteText turnsValue = null!;
        private OsuSpriteText untilValue = null!;
        private bool refreshing;

        public WorkshopColourPicker(RitsuColourElement element, Bindable<RitsuColour> current)
        {
            this.element = element;
            this.current = current.GetBoundCopy();
            types = RitsuColourElements.GradientTypes(element);
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            InternalChild = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 6),
                Children = new Drawable[]
                {
                    tabs = new FillFlowContainer<KindTab>
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 25,
                        Direction = FillDirection.Horizontal,
                        Padding = new MarginPadding { Left = 3, Right = 6 },
                        ChildrenEnumerable = Enum.GetValues<RitsuColourKind>().Select(kind => new KindTab(kind, colours.Pink1)
                        {
                            Action = () => Kind.Value = kind,
                        }),
                    },
                    typeField = createField("Type", TypeDropdown = new PickerDropdown<RitsuGradientType>
                    {
                        Items = types,
                    }),
                    angleField = createSliderField("Angle", angle, colours.Pink1, out var angleSlider, out angleValue, out _),
                    rotationField = createField("Rotation", RotationDropdown = new PickerDropdown<string>
                    {
                        Items = new[] { rotation_none, rotation_beat, rotation_speed },
                    }),
                    turnsField = createSliderField("Turns per beat", turns, colours.Pink1, out var turnsSlider, out turnsValue, out turnsLabel),
                    sourceField = createField("Source", SourceDropdown = new PickerDropdown<RitsuColourSource>
                    {
                        Items = Enum.GetValues<RitsuColourSource>(),
                    }),
                    untilField = createSliderField("Until", until, colours.Pink1, out var untilSlider, out untilValue, out _),
                    stopFlow = new FillFlowContainer<Drawable>
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Direction = FillDirection.Full,
                        Spacing = new Vector2(3),
                        Child = AddStopButton = new RoundedButton
                        {
                            Size = new Vector2(24, 28),
                            Text = "+",
                            TooltipText = "Add a stop",
                            BackgroundColour = RitsuCollectionStyle.Control,
                            Action = addStop,
                        },
                    },
                },
            };

            AngleSlider = angleSlider;
            TurnsSlider = turnsSlider;
            TurnsSlider.Anchor = TurnsSlider.Origin = Anchor.CentreRight;
            TurnsSlider.X = -42;
            TurnsSlider.Width = 0.4f;
            UntilSlider = untilSlider;
            stopFlow.SetLayoutPosition(AddStopButton, float.MaxValue);
            refresh(current.Value);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            Kind.BindValueChanged(e =>
            {
                if (!refreshing)
                    changeKind(e.NewValue);
            });
            TypeDropdown.Current.BindValueChanged(e =>
            {
                if (!refreshing && current.Value.Kind == RitsuColourKind.Gradient)
                    current.Value = RitsuColour.Gradient(e.NewValue, current.Value.Angle, current.Value.Stops, current.Value.Rotation);
            });
            angle.BindValueChanged(e =>
            {
                if (!refreshing && current.Value.Kind == RitsuColourKind.Gradient && RitsuColour.HasAngle(current.Value.Type))
                    current.Value = RitsuColour.Gradient(current.Value.Type, e.NewValue, current.Value.Stops, current.Value.Rotation);
            });
            RotationDropdown.Current.BindValueChanged(e =>
            {
                if (refreshing || !canRotate(current.Value))
                    return;

                current.Value = current.Value.WithRotation(e.NewValue switch
                {
                    rotation_beat => RitsuGradientRotation.Default(RitsuRotationDrive.Beat),
                    rotation_speed => RitsuGradientRotation.Default(RitsuRotationDrive.Speed),
                    _ => null,
                });
            });
            turns.BindValueChanged(e =>
            {
                if (!refreshing && canRotate(current.Value) && current.Value.Rotation is { } rotation)
                    current.Value = current.Value.WithRotation(rotation with { Turns = e.NewValue });
            });
            SourceDropdown.Current.BindValueChanged(e =>
            {
                if (!refreshing && current.Value.Kind == RitsuColourKind.Dynamic)
                    current.Value = RitsuColour.Dynamic(e.NewValue, defaultUntil(e.NewValue), current.Value.Stops);
            });
            until.BindValueChanged(e =>
            {
                if (!refreshing && current.Value.Kind == RitsuColourKind.Dynamic && current.Value.Source != RitsuColourSource.Progression)
                    current.Value = RitsuColour.Dynamic(current.Value.Source, e.NewValue, current.Value.Stops);
            });
            current.BindValueChanged(e => refresh(e.NewValue), true);
        }

        private void changeKind(RitsuColourKind kind)
        {
            var value = current.Value;
            var newStops = value.Kind == RitsuColourKind.Fixed ? new[] { value.Rest, Color4.White } : value.Stops;
            current.Value = kind switch
            {
                RitsuColourKind.Gradient => RitsuColour.Gradient(types[0], 0, newStops),
                RitsuColourKind.Dynamic => RitsuColour.Dynamic(RitsuColourSource.Progression, 0, newStops),
                _ => RitsuColour.Fixed(value.Rest),
            };
        }

        private bool canRotate(RitsuColour value) => value.Kind == RitsuColourKind.Gradient && RitsuColourElements.Rotates(element, value.Type);

        private void refresh(RitsuColour value)
        {
            refreshing = true;

            try
            {
                Kind.Value = value.Kind;

                foreach (var tab in tabs)
                    tab.SetActive(tab.Kind == value.Kind);

                bool gradient = value.Kind == RitsuColourKind.Gradient;
                bool dynamic = value.Kind == RitsuColourKind.Dynamic;
                bool showAngle = gradient && RitsuColour.HasAngle(value.Type);
                bool showRotation = canRotate(value);
                var rotation = showRotation ? value.Rotation : null;
                bool showUntil = dynamic && value.Source != RitsuColourSource.Progression;

                TypeDropdown.Current.Value = gradient && types.Contains(value.Type) ? value.Type : types[0];
                SourceDropdown.Current.Value = value.Source;
                RotationDropdown.Current.Value = rotation?.Drive switch
                {
                    RitsuRotationDrive.Beat => rotation_beat,
                    RitsuRotationDrive.Speed => rotation_speed,
                    _ => rotation_none,
                };
                setVisible(typeField, TypeDropdown, gradient);
                setVisible(sourceField, SourceDropdown, dynamic);
                setVisible(angleField, AngleSlider, showAngle);
                setVisible(rotationField, RotationDropdown, showRotation);
                setVisible(turnsField, TurnsSlider, rotation != null);
                setVisible(untilField, UntilSlider, showUntil);

                if (showAngle)
                {
                    angle.Value = value.Angle;
                    angleValue.Text = $"{angle.Value:0}°";
                }

                if (rotation != null)
                    refreshTurns(rotation);

                if (showUntil)
                    refreshUntil(value);

                refreshStops(value);
            }
            finally
            {
                refreshing = false;
            }
        }

        private void refreshTurns(RitsuGradientRotation rotation)
        {
            var (min, max) = rotation.Range;
            if (turns.MinValue != min)
            {
                turns.MinValue = min;
                turns.MaxValue = max;
            }

            turnsLabel.Text = rotation.Drive == RitsuRotationDrive.Beat ? "Turns per beat" : "Turns per second";
            turns.Value = rotation.Turns;
            turnsValue.Text = turns.Value.ToString("0.##", CultureInfo.CurrentCulture);
        }

        private void refreshUntil(RitsuColour value)
        {
            bool accuracy = value.Source == RitsuColourSource.Accuracy;
            double min = accuracy ? RitsuColour.ACCURACY_UNTIL.Min : RitsuColour.MISSES_UNTIL.Min;
            double max = accuracy ? RitsuColour.ACCURACY_UNTIL.Max : RitsuColour.MISSES_UNTIL.Max;

            if (until.MinValue != min)
            {
                until.MinValue = Math.Min(until.MinValue, min);
                until.MaxValue = max;
                until.MinValue = min;
                until.Precision = accuracy ? 0.01 : 1;
            }

            until.Value = value.Until;
            untilValue.Text = accuracy ? $"{until.Value * 100:0} %" : until.Value.ToString("0", CultureInfo.CurrentCulture);
        }

        private void refreshStops(RitsuColour value)
        {
            bool fixedColour = value.Kind == RitsuColourKind.Fixed;

            while (stops.Count > value.Stops.Count)
            {
                stopFlow.Remove(stops[^1], true);
                stops.RemoveAt(stops.Count - 1);
            }

            for (int i = 0; i < value.Stops.Count; i++)
            {
                if (i == stops.Count)
                {
                    int index = i;
                    var swatch = new StopSwatch(() => removeStop(index), () => showStop(index));
                    swatch.Current.BindValueChanged(e =>
                    {
                        if (refreshing)
                            return;

                        var updated = current.Value.Stops.ToArray();
                        updated[index] = e.NewValue;
                        setStops(updated);
                        showStop(index);
                    });
                    stops.Add(swatch);
                    stopFlow.Add(swatch);
                }

                var stop = (StopSwatch)stops[i];
                stop.SetCompact(!fixedColour);
                stop.Current.Value = value.Stops[i];
            }

            AddStopButton.Alpha = fixedColour ? 0 : 1;
            AddStopButton.Enabled.Value = !fixedColour && value.Stops.Count < RitsuColour.MAX_STOPS;
        }

        private void addStop()
        {
            var value = current.Value;
            if (value.Kind != RitsuColourKind.Fixed && value.Stops.Count < RitsuColour.MAX_STOPS)
                setStops(value.Stops.Append(Color4.White).ToArray());
        }

        private void removeStop(int index)
        {
            var value = current.Value;
            if (value.Stops.Count > RitsuColour.MIN_STOPS)
                setStops(value.Stops.Where((_, i) => i != index).ToArray());
        }

        /// <summary>
        /// Ritsu: the colour just picked or changed is shown on the previews: Simulate moves to that colour's place in a dynamic colour.
        /// </summary>
        private void showStop(int index)
        {
            var value = current.Value;

            if (simulation == null || value.Kind != RitsuColourKind.Dynamic || value.Stops.Count < 2 || index >= value.Stops.Count)
                return;

            simulation.Value.Value = index / (double)(value.Stops.Count - 1);
        }

        private void setStops(IReadOnlyList<Color4> updated)
        {
            var value = current.Value;
            current.Value = value.Kind switch
            {
                RitsuColourKind.Gradient => RitsuColour.Gradient(value.Type, value.Angle, updated, value.Rotation),
                RitsuColourKind.Dynamic => RitsuColour.Dynamic(value.Source, value.Until, updated),
                _ => RitsuColour.Fixed(updated[0]),
            };
        }

        private static double defaultUntil(RitsuColourSource source) => source switch
        {
            RitsuColourSource.Accuracy => RitsuColour.DEFAULT_ACCURACY_UNTIL,
            RitsuColourSource.Misses => RitsuColour.DEFAULT_MISSES_UNTIL,
            _ => 0,
        };

        private static void setVisible(Drawable field, Drawable control, bool visible)
        {
            field.Alpha = control.Alpha = visible ? 1 : 0;
        }

        private static Drawable createField(string caption, Drawable control) => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X,
            AutoSizeAxes = Axes.Y,
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(0, 3),
            Children = new[] { createLabel(caption), control },
        };

        private static Drawable createSliderField<T>(string caption, BindableNumber<T> current, Color4 pink,
                                                      out BasicSliderBar<T> slider, out OsuSpriteText value, out OsuSpriteText label)
            where T : struct, INumber<T>, IMinMaxValue<T>
        {
            return new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 21,
                Children = new Drawable[]
                {
                    label = createLabel(caption, Anchor.CentreLeft),
                    slider = new BasicSliderBar<T>
                    {
                        Current = current,
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.X,
                        Width = 0.48f,
                        Height = 12,
                        CornerRadius = 4,
                        BackgroundColour = RitsuCollectionStyle.Control,
                        SelectionColour = pink,
                        FocusColour = pink,
                        TransferValueOnCommit = true,
                    },
                    value = new OsuSpriteText
                    {
                        Anchor = Anchor.CentreRight,
                        Origin = Anchor.CentreRight,
                        Font = OsuFont.GetFont(size: 14),
                    },
                },
            };
        }

        private static OsuSpriteText createLabel(string text, Anchor anchor = Anchor.TopLeft) => new OsuSpriteText
        {
            Text = text,
            Anchor = anchor,
            Origin = anchor,
            Colour = RitsuCollectionStyle.SecondaryText,
            Font = OsuFont.GetFont(size: 14),
        };

        private partial class PickerDropdown<T> : OsuDropdown<T>
        {
            public PickerDropdown()
            {
                RelativeSizeAxes = Axes.X;
            }

            protected override DropdownHeader CreateHeader() => new PickerHeader();

            protected override LocalisableString GenerateItemText(T item)
                => item is RitsuGradientType.AlongObject ? "Along object" : base.GenerateItemText(item);

            protected override void LoadComplete()
            {
                base.LoadComplete();

                var menu = (OsuDropdownMenu)Menu;
                menu.BackgroundColour = RitsuCollectionStyle.Raised;
                menu.HoverColour = RitsuCollectionStyle.Control;
                menu.SelectionColour = RitsuCollectionStyle.Surface;
            }

            protected override bool OnKeyDown(KeyDownEvent e)
            {
                if (e.Key != Key.Escape || Menu.State != MenuState.Open)
                    return base.OnKeyDown(e);

                Menu.State = MenuState.Closed;
                return true;
            }

            private partial class PickerHeader : OsuDropdownHeader
            {
                public PickerHeader()
                {
                    Height = 30;
                    Foreground.Padding = new MarginPadding { Horizontal = 8, Vertical = 5 };
                    Text.Font = OsuFont.GetFont(size: 15);
                }

                protected override void LoadComplete()
                {
                    base.LoadComplete();
                    SearchBar.State.ValueChanged += _ => updatePlate();
                    Enabled.BindValueChanged(_ => updatePlate(), true);
                }

                protected override bool OnHover(HoverEvent e)
                {
                    bool handled = base.OnHover(e);
                    updatePlate();
                    return handled;
                }

                protected override void OnHoverLost(HoverLostEvent e)
                {
                    base.OnHoverLost(e);
                    updatePlate();
                }

                private void updatePlate() => Background.Colour = IsHovered ? RitsuCollectionStyle.Raised : RitsuCollectionStyle.Control;
            }
        }

        private partial class StopSwatch : SettingsColour.ColourControl
        {
            private readonly Action remove;
            private readonly Action picked;
            private readonly OsuSpriteText hex;

            public StopSwatch(Action remove, Action picked)
            {
                this.remove = remove;
                this.picked = picked;
                hex = Children.OfType<OsuSpriteText>().Single();
                CornerRadius = 5;
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                Current.BindValueChanged(e => TooltipText = e.NewValue.ToHex(), true);
            }

            public void SetCompact(bool compact)
            {
                RelativeSizeAxes = compact ? Axes.None : Axes.X;
                Size = compact ? new Vector2(24, 28) : new Vector2(1, 32);
                hex.Alpha = compact ? 0 : 1;
            }

            protected override bool OnMouseDown(MouseDownEvent e)
            {
                if (e.Button != MouseButton.Right)
                    return base.OnMouseDown(e);

                remove();
                return true;
            }

            protected override bool OnClick(ClickEvent e)
            {
                picked();
                return base.OnClick(e);
            }
        }

        private partial class KindTab : OsuClickableContainer
        {
            public RitsuColourKind Kind { get; }

            private readonly Box plate;
            private readonly Box underline;
            private readonly OsuSpriteText text;

            public KindTab(RitsuColourKind kind, Color4 pink)
            {
                Kind = kind;
                RelativeSizeAxes = Axes.Both;
                Width = 1f / 3;
                Masking = true;
                CornerRadius = 5;
                Shear = OsuGame.SHEAR;

                Children = new Drawable[]
                {
                    plate = new Box { RelativeSizeAxes = Axes.Both },
                    underline = new Box
                    {
                        Anchor = Anchor.BottomLeft,
                        Origin = Anchor.BottomLeft,
                        RelativeSizeAxes = Axes.X,
                        Height = 3,
                        Colour = pink,
                    },
                    text = new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Shear = -OsuGame.SHEAR,
                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                        Text = kind.ToString(),
                    },
                };
            }

            public void SetActive(bool active)
            {
                plate.Colour = active ? RitsuCollectionStyle.Control : RitsuCollectionStyle.Raised;
                underline.Alpha = active ? 1 : 0;
                text.Colour = active ? Color4.White : RitsuCollectionStyle.SecondaryText;
            }
        }
    }
}
