// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Events;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Dialog;
using osuTK;
using osuTK.Input;

namespace osu.Game.Commands
{
    internal partial class RitsuCommandPalette : PopupDialog
    {
        private readonly RitsuCommandRegistry registry;
        private readonly string? prefix;
        private readonly OsuSpriteText status;
        private readonly PaletteSearch search;
        private readonly FillFlowContainer rows;
        private readonly OsuScrollContainer scroll;
        private RitsuPaletteEntry[] entries = Array.Empty<RitsuPaletteEntry>();
        private RitsuPaletteEntry[] visibleEntries = Array.Empty<RitsuPaletteEntry>();
        private int selection;
        private Bindable<RitsuInterfaceStyle> interfaceStyle = null!;
        private RitsuInterfacePalette palette = RitsuInterfacePalette.For(RitsuInterfaceStyle.Background);

        public RitsuCommandPalette(RitsuCommandRegistry registry, string? prefix = null)
        {
            this.registry = registry;
            this.prefix = prefix;
            HeaderText = prefix == null ? "Ritsu command palette" : "Play queue";
            Icon = FontAwesome.Solid.Terminal;

            MainContent.Add(new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Padding = new MarginPadding { Horizontal = 35, Vertical = 10 },
                Spacing = new Vector2(0, 6),
                Children = new Drawable[]
                {
                    search = new PaletteSearch(handleSearchKey)
                    {
                        RelativeSizeAxes = Axes.X,
                        PlaceholderText = "Search actions or enter /recent",
                        ReleaseFocusOnCommit = false,
                    },
                    status = new OsuSpriteText(),
                    scroll = new OsuScrollContainer
                    {
                        RelativeSizeAxes = Axes.X,
                        Height = 270,
                        Child = rows = new FillFlowContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Direction = FillDirection.Vertical,
                            Spacing = new Vector2(0, 3),
                        },
                    },
                },
            });
            Buttons = new PopupDialogButton[]
            {
                new PopupDialogOkButton { Text = "Run", Action = runSelection, HideDialogOnAction = false },
                new PopupDialogCancelButton { Text = "Close" },
            };
        }

        [BackgroundDependencyLoader]
        private void load(OsuConfigManager config)
        {
            interfaceStyle = RitsuInterfacePalette.Track(config, p =>
            {
                palette = p;
                search.ApplyPalette(p);
                applyRowPalette();
            });
        }

        protected override void Dispose(bool isDisposing)
        {
            interfaceStyle?.UnbindAll();
            base.Dispose(isDisposing);
        }

        private void applyRowPalette()
        {
            foreach (var (row, index) in rows.Children.OfType<PaletteRow>().Select((row, index) => (row, index)))
                row.ApplyPalette(palette, index == selection);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            entries = registry.Entries(prefix);
            search.Current.BindValueChanged(_ =>
            {
                selection = 0;
                status.Text = string.Empty;
                refresh();
            }, true);
        }

        protected override void PopIn()
        {
            base.PopIn();
            search.Delay(ENTER_DURATION).Schedule(() => GetContainingFocusManager()?.ChangeFocus(search));
        }

        private RitsuCommand? matchCommand(string query)
        {
            var command = registry.Match(query);
            return prefix == null || command?.Alias.StartsWith(prefix, StringComparison.Ordinal) == true ? command : null;
        }

        private void refresh()
        {
            string query = search.Text.Trim();
            var match = matchCommand(query);
            visibleEntries = match != null
                ? entries.Where(e => e.Command == match).ToArray()
                : entries.Where(e => e.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                                     || e.Alias.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            selection = Math.Clamp(selection, 0, Math.Max(0, visibleEntries.Length - 1));
            rows.Clear();
            if (visibleEntries.Length == 0)
            {
                rows.Add(new OsuSpriteText { Text = prefix != null && query.Length == 0 ? "The queue is empty." : "No matching actions" });
                return;
            }

            foreach (var (entry, index) in visibleEntries.Select((entry, index) => (entry, index)))
            {
                var row = new PaletteRow
                {
                    Text = $"{entry.Title}   {entry.Alias} {entry.Command.Options}".TrimEnd(),
                    Alpha = index == selection ? 1 : 0.65f,
                    Action = () => invoke(entry),
                };
                row.ApplyPalette(palette, index == selection);
                rows.Add(row);
            }
        }

        private bool handleSearchKey(Key key)
        {
            if (key is Key.Up or Key.Down && visibleEntries.Length > 0)
            {
                int direction = key == Key.Up ? -1 : 1;
                int previous = selection;
                selection = Math.Clamp(selection + direction, 0, visibleEntries.Length - 1);
                rows[previous].Alpha = 0.65f;
                rows[selection].Alpha = 1;
                applyRowPalette();
                scroll.ScrollIntoView(rows[selection]);
                return true;
            }

            if (key is Key.Enter or Key.KeypadEnter)
            {
                runSelection();
                return true;
            }

            return false;
        }

        private void runSelection()
        {
            string query = search.Text.Trim();
            var command = matchCommand(query);
            if (command != null)
            {
                string arguments = query[command.Alias.Length..].Trim();
                if (command.Choices == null)
                {
                    invoke(command, arguments);
                    return;
                }

                if (arguments.Length > 0)
                {
                    status.Text = $"Choose an entry for {command.Alias}.";
                    return;
                }

                if (visibleEntries.Length == 0)
                {
                    status.Text = "No choices are available.";
                    return;
                }
            }
            else if (query.StartsWith('/') && visibleEntries.Length == 0)
            {
                status.Text = "Unknown command.";
                return;
            }

            if (visibleEntries.Length > 0)
                invoke(visibleEntries[selection]);
        }

        private void invoke(RitsuPaletteEntry entry)
        {
            string query = search.Text.Trim();
            string input = entry.Choice?.Id ?? (matchCommand(query) == entry.Command ? query[entry.Alias.Length..].Trim() : string.Empty);
            invoke(entry.Command, input);
        }

        private void invoke(RitsuCommand command, string arguments)
        {
            var invocation = RitsuCommandRegistry.Bind(command, arguments);
            if (invocation.Run == null)
            {
                status.Text = invocation.Error ?? "This action is unavailable.";
                return;
            }

            if (!invocation.KeepOpen)
            {
                Hide();
                invocation.Run();
                return;
            }

            invocation.Run();
            entries = registry.Entries(prefix);
            status.Text = string.Empty;
            refresh();
            GetContainingFocusManager()?.ChangeFocus(search);
        }

        private partial class PaletteRow : RoundedButton
        {
            private RitsuInterfacePalette palette = RitsuInterfacePalette.For(RitsuInterfaceStyle.Background);
            private bool selected;

            public PaletteRow()
            {
                RelativeSizeAxes = Axes.X;
                Height = 28;
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                // Ritsu: palette rows are flat, without the animated triangles.
                Triangles?.Hide();
                applyColours();
            }

            public void ApplyPalette(RitsuInterfacePalette newPalette, bool isSelected)
            {
                palette = newPalette;
                selected = isSelected;
                applyColours();
            }

            private void applyColours()
            {
                BackgroundColour = selected ? palette.SelectedRow : palette.ListRow;
                SpriteText.Colour = selected ? palette.SelectedRowText : palette.RowText;
            }
        }

        private partial class PaletteSearch : OsuTextBox
        {
            private readonly Func<Key, bool> handleKey;
            private RitsuInterfacePalette? palette;

            public override bool RequestsFocus => true;

            public PaletteSearch(Func<Key, bool> handleKey)
            {
                this.handleKey = handleKey;
            }

            /// <summary>
            /// Ritsu: the field fill and border of the interface style, in place of the yellow focus border.
            /// </summary>
            public void ApplyPalette(RitsuInterfacePalette newPalette)
            {
                palette = newPalette;
                applyColours();
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();
                applyColours();
            }

            private void applyColours()
            {
                // Applied after the text box's own loader, which sets the yellow border.
                if (palette == null)
                    return;

                BackgroundUnfocused = palette.FieldFill;
                BackgroundFocused = palette.FieldFill;
                BackgroundCommit = palette.FieldBorder;
                BorderColour = palette.FieldBorder;
            }

            protected override bool OnKeyDown(KeyDownEvent e) => handleKey(e.Key) || base.OnKeyDown(e);
        }
    }
}
