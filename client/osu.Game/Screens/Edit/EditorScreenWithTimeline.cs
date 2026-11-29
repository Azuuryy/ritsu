// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Graphics.UserInterface;
using osu.Game.Screens.Edit.Compose.Components.Timeline;

namespace osu.Game.Screens.Edit
{
    [Cached]
    public abstract partial class EditorScreenWithTimeline : EditorScreen
    {
        public TimelineArea TimelineArea { get; private set; } = null!;

        public Container MainContent { get; private set; } = null!;

        private LoadingSpinner spinner = null!;
        private Container timelineContent = null!;
        private Container mainArea = null!;
        private EditorPreviewPanel timelinePanel = null!;

        private const float preview_top_bar_height = 40;

        protected EditorScreenWithTimeline(EditorScreenMode type)
            : base(type)
        {
        }

        [BackgroundDependencyLoader(true)]
        private void load()
        {
            Child = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Children = new Drawable[]
                {
                    mainArea = new Container
                    {
                        RelativeSizeAxes = Axes.Both,
                        Child = MainContent = new Container
                        {
                            Name = "Main content",
                            RelativeSizeAxes = Axes.Both,
                            Child = spinner = new LoadingSpinner(true)
                            {
                                State = { Value = Visibility.Visible },
                            },
                        },
                    },
                    timelinePanel = new EditorPreviewPanel
                    {
                        Name = "Timeline",
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Child = new GridContainer
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Content = new[] { new Drawable[] { timelineContent = new Container { RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y } } },
                            RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                            ColumnDimensions = new[] { new Dimension(), new Dimension(GridSizeMode.Absolute, 90) },
                        },
                    },
                },
            };
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();
            float inset = timelinePanel.CollapseEnabled ? 0 : timelinePanel.DrawHeight;
            if (mainArea.Padding.Top != inset)
                mainArea.Padding = new MarginPadding { Top = inset };

            // ritsu: while previewing, the editor's top bar overlays the screen; the timeline sits right below it so both stay usable once revealed.
            timelinePanel.Y = timelinePanel.CollapseEnabled ? preview_top_bar_height : 0;
        }

        protected void SetTimelinePreview(bool enabled) => timelinePanel.CollapseEnabled = enabled;

        protected override void LoadComplete()
        {
            base.LoadComplete();

            LoadComponentAsync(CreateMainContent(), content =>
            {
                spinner.State.Value = Visibility.Hidden;

                MainContent.Add(content);
                content.FadeInFromZero(300, Easing.OutQuint);

                LoadComponentAsync(TimelineArea = new TimelineArea(CreateTimelineContent()), timeline =>
                {
                    ConfigureTimeline(timeline);
                    timelineContent.Add(timeline);
                });
            });
        }

        protected virtual void ConfigureTimeline(TimelineArea timelineArea)
        {
        }

        protected abstract Drawable CreateMainContent();

        protected virtual Drawable CreateTimelineContent() => new Container();
    }
}
