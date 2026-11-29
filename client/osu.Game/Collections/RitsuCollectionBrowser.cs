// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Library;
using osu.Game.Localisation;

namespace osu.Game.Collections
{
    /// <summary>
    /// Tree and panel layout: every collection and its nested folders on the left, the selected one's content on the right.
    /// </summary>
    internal partial class RitsuCollectionBrowser : CompositeDrawable
    {
        private readonly RitsuFolderTree tree;
        private readonly RitsuFolderPanel panel;
        private readonly OsuTextBox newCollection;

        internal readonly Bindable<RitsuFolderNode?> Selection = new Bindable<RitsuFolderNode?>();

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        public RitsuCollectionBrowser(ManageCollectionsDialog manager, RitsuLibrary library)
        {
            RelativeSizeAxes = Axes.Both;
            tree = new RitsuFolderTree(manager, library, Selection);
            panel = new RitsuFolderPanel(manager, library, Selection) { Padding = new MarginPadding(10) };
            newCollection = new OsuTextBox
            {
                RelativeSizeAxes = Axes.X,
                Height = 40,
                PlaceholderText = CollectionsStrings.CreateNew,
                ReleaseFocusOnCommit = false,
            };
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours)
        {
            InternalChild = new GridContainer
            {
                RelativeSizeAxes = Axes.Both,
                ColumnDimensions = new[]
                {
                    new Dimension(GridSizeMode.Relative, 0.4f),
                    new Dimension(GridSizeMode.Absolute, 10),
                    new Dimension(),
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            CornerRadius = 10,
                            Children = new Drawable[]
                            {
                                new Box { RelativeSizeAxes = Axes.Both, Colour = colours.GreySeaFoamDarker.Darken(0.3f) },
                                new GridContainer
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    RowDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.AutoSize) },
                                    Content = new[]
                                    {
                                        new Drawable[]
                                        {
                                            new OsuScrollContainer
                                            {
                                                RelativeSizeAxes = Axes.Both,
                                                ScrollbarOverlapsContent = false,
                                                Child = new Container
                                                {
                                                    RelativeSizeAxes = Axes.X,
                                                    AutoSizeAxes = Axes.Y,
                                                    Padding = new MarginPadding(6),
                                                    Child = tree,
                                                },
                                            },
                                        },
                                        new Drawable[] { newCollection },
                                    },
                                },
                            },
                        },
                        Empty(),
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Masking = true,
                            CornerRadius = 10,
                            Children = new Drawable[]
                            {
                                new Box { RelativeSizeAxes = Axes.Both, Colour = colours.GreySeaFoamDarker.Darken(0.3f) },
                                new OsuScrollContainer
                                {
                                    RelativeSizeAxes = Axes.Both,
                                    ScrollbarOverlapsContent = false,
                                    Child = panel,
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
            newCollection.OnCommit += (_, _) =>
            {
                string name = newCollection.Text.Trim();
                if (name.Length == 0)
                    return;

                var created = realm.Write(r => r.Add(new BeatmapCollection(name)).ID);
                newCollection.Text = string.Empty;
                Selection.Value = new RitsuFolderNode(created, null);
            };
        }

        public string Filter
        {
            set => tree.Filter = value;
        }

        public new MarginPadding Padding
        {
            get => base.Padding;
            set => base.Padding = value;
        }
    }
}
