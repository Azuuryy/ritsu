// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Localisation;
using osu.Game.Offline;
using osu.Game.Overlays;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Screens.Select
{
    public partial class FooterButtonOptions
    {
        public partial class Popover : OsuPopover
        {
            private FillFlowContainer buttonFlow = null!;
            private readonly FooterButtonOptions footerButton;

            private readonly BeatmapInfo beatmap;

            // Can't use DI for these due to popover being initialised from a footer button which ends up being on the global
            // PopoverContainer.
            public ISongSelect? SongSelect { get; init; }
            public required OverlayColourProvider ColourProvider { get; init; }

            private readonly List<IDisposable> themeColourBindings = new List<IDisposable>();

            public Popover(FooterButtonOptions footerButton, BeatmapInfo beatmap)
            {
                this.footerButton = footerButton;
                this.beatmap = beatmap;
            }

            [Resolved(CanBeNull = true)]
            private RitsuProfileManager? ritsuProfiles { get; set; }

            [BackgroundDependencyLoader]
            private void load(OsuColour colours)
            {
                Content.Padding = new MarginPadding(5);

                Child = buttonFlow = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Spacing = new Vector2(2),
                };

                Debug.Assert(beatmap.BeatmapSet != null);
                var beatmapSet = beatmap.BeatmapSet;

                addHeader(CommonStrings.General);
                addButton(CollectionsStrings.ManageCollections, FontAwesome.Solid.Book, () => SongSelect?.ManageCollections());

                addSpacer();
                addHeader(SongSelectStrings.ForAllDifficulties, beatmapSet.ToString());

                if (ritsuProfiles != null)
                {
                    Guid profileId = ritsuProfiles.ActiveProfileId;
                    bool included = ritsuProfiles.AreBeatmapSetScoresIncludedInPP(profileId, beatmapSet.ID);
                    addButton(included ? "Exclude all difficulties from PP" : "Include all difficulties in PP", FontAwesome.Solid.Ban,
                        () => ritsuProfiles.SetBeatmapSetScoresIncludedInPP(profileId, beatmapSet.ID, !included));
                }

                addButton(CommonStrings.DeleteWithConfirmation, FontAwesome.Solid.Trash, () => SongSelect?.Delete(beatmapSet), colours.Red1);

                if (SongSelect == null) return;

                addSpacer();
                addHeader(SongSelectStrings.ForSelectedDifficulty, beatmap.DifficultyName);

                foreach (OsuMenuItem item in SongSelect.GetForwardActions(beatmap))
                {
                    // We can't display menus with child items here, so just ignore them.
                    if (item.Items.Any())
                        continue;

                    if (item is OsuMenuItemSpacer)
                    {
                        addSpacer();
                        continue;
                    }

                    addButton(item.Text.Value, item.Icon, item.Action.Value, item.Type == MenuItemType.Destructive ? colours.Red1 : null);
                }
            }

            private void addSpacer() => buttonFlow.Add(new Container
            {
                RelativeSizeAxes = Axes.X,
                Height = 4,
            });

            protected override void LoadComplete()
            {
                base.LoadComplete();

                ScheduleAfterChildren(() => GetContainingFocusManager()!.ChangeFocus(this));
            }

            protected override void UpdateState(ValueChangedEvent<Visibility> state)
            {
                base.UpdateState(state);
                footerButton.OverlayState.Value = state.NewValue;
            }

            protected override void Dispose(bool isDisposing)
            {
                base.Dispose(isDisposing);

                foreach (var binding in themeColourBindings)
                    binding.Dispose();

                themeColourBindings.Clear();
            }

            private void addHeader(LocalisableString text, string? context = null)
            {
                var textFlow = new OsuTextFlowContainer
                {
                    AutoSizeAxes = Axes.Y,
                    RelativeSizeAxes = Axes.X,
                    Padding = new MarginPadding { Horizontal = 8, Top = 4, Bottom = 2 },
                };

                textFlow.AddText(text, t => t.Font = OsuFont.Default.With(size: 14, weight: FontWeight.Bold));

                if (context != null)
                {
                    textFlow.NewLine();
                    var contextPart = textFlow.AddText(context, t =>
                    {
                        t.Colour = ColourProvider.Content2;
                        t.Font = OsuFont.Default.With(size: 12);
                    });

                    foreach (var partDrawable in contextPart.Drawables)
                        themeColourBindings.Add(partDrawable.BindThemeColour(ColourProvider, p => p.Content2));
                }

                buttonFlow.Add(textFlow);
            }

            private void addButton(LocalisableString text, IconUsage? icon, Action? action, Color4? colour = null)
            {
                var button = new OptionButton
                {
                    Text = text,
                    Icon = icon ?? new IconUsage(),
                    BackgroundColour = ColourProvider.Background3,
                    TextColour = colour,
                    Action = () =>
                    {
                        Scheduler.AddDelayed(Hide, 50);
                        action?.Invoke();
                    },
                };

                themeColourBindings.Add(button.BindThemeColour(ColourProvider, (b, p) => b.BackgroundColour = p.Background3));

                buttonFlow.Add(button);
            }

            protected override bool OnKeyDown(KeyDownEvent e)
            {
                // don't absorb control as ToolbarRulesetSelector uses control + number to navigate
                if (e.ControlPressed) return false;

                if (!e.Repeat && e.Key >= Key.Number1 && e.Key <= Key.Number9)
                {
                    int requested = e.Key - Key.Number1;

                    OptionButton? found = buttonFlow.Children.OfType<OptionButton>().ElementAtOrDefault(requested);

                    if (found != null)
                    {
                        found.TriggerClick();
                        return true;
                    }
                }

                return base.OnKeyDown(e);
            }

            private partial class OptionButton : OsuButton
            {
                public IconUsage Icon { get; init; }
                public Color4? TextColour { get; init; }

                public OptionButton()
                {
                    Size = new Vector2(265, 36);
                }

                [BackgroundDependencyLoader]
                private void load()
                {
                    SpriteText.Colour = TextColour ?? Color4.White;
                    Content.CornerRadius = 6;

                    Add(new SpriteIcon
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Size = new Vector2(13),
                        X = 12,
                        Icon = Icon,
                        Colour = TextColour ?? Color4.White,
                    });
                }

                protected override SpriteText CreateText() => new OsuSpriteText
                {
                    Depth = -1,
                    Origin = Anchor.CentreLeft,
                    Anchor = Anchor.CentreLeft,
                    X = 34,
                    Font = OsuFont.Default.With(size: 15),
                };
            }
        }
    }
}
