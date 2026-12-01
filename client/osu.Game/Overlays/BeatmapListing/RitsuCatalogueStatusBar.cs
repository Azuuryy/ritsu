// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Threading;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Localisation;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterface;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.BeatmapListing
{
    /// <summary>
    /// Ritsu: the state of each beatmap catalogue as a coloured dot, and the choice of catalogue, above the beatmap listing.
    /// </summary>
    public partial class RitsuCatalogueStatusBar : CompositeDrawable
    {
        /// <summary>
        /// How often the catalogues are checked while the listing is shown.
        /// </summary>
        private const double check_interval = 60_000;

        private readonly RitsuCatalogueClient client = new RitsuCatalogueClient();
        private CancellationTokenSource? checks;
        private double lastCheck = double.MinValue;

        public RitsuCatalogueStatusBar()
        {
            RelativeSizeAxes = Axes.X;
            Height = 40;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            var dots = new FillFlowContainer
            {
                AutoSizeAxes = Axes.Both,
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(16, 0),
                Child = new OsuSpriteText
                {
                    Text = "Catalogues",
                    Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                },
            };

            foreach (var source in RitsuCatalogueSources.All)
                dots.Add(new SourceDot(source));

            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = new Color4(0.1f, 0.12f, 0.14f, 1f) },
                new Container
                {
                    RelativeSizeAxes = Axes.Both,
                    Padding = new MarginPadding { Horizontal = 20 },
                    Children = new Drawable[]
                    {
                        dots,
                        new OsuEnumDropdown<RitsuCatalogueProvider>
                        {
                            Width = 220,
                            Anchor = Anchor.CentreRight,
                            Origin = Anchor.CentreRight,
                            Current = RitsuCatalogueSources.Preference,
                        },
                    }
                },
            };
        }

        protected override void Update()
        {
            base.Update();

            if (Time.Current - lastCheck < check_interval)
                return;

            lastCheck = Time.Current;
            CheckNow();
        }

        /// <summary>
        /// Checks every catalogue now. A search also updates the state of the catalogue it used.
        /// </summary>
        public void CheckNow()
        {
            checks?.Cancel();
            checks = new CancellationTokenSource();
            var token = checks.Token;

            foreach (var source in RitsuCatalogueSources.All)
                _ = client.CheckAsync(source, token).ContinueWith(_ => { }, CancellationToken.None);
        }

        protected override void Dispose(bool isDisposing)
        {
            checks?.Cancel();
            client.Dispose();
            base.Dispose(isDisposing);
        }

        private partial class SourceDot : CompositeDrawable, IHasTooltip
        {
            private readonly RitsuCatalogueSource source;
            private readonly IBindable<RitsuCatalogueHealth> health = new Bindable<RitsuCatalogueHealth>();
            private readonly IBindable<string> detail = new Bindable<string>(string.Empty);
            private Circle dot = null!;

            [Resolved]
            private OsuColour colours { get; set; } = null!;

            public SourceDot(RitsuCatalogueSource source)
            {
                this.source = source;
                AutoSizeAxes = Axes.Both;
                Anchor = Anchor.CentreLeft;
                Origin = Anchor.CentreLeft;
            }

            [BackgroundDependencyLoader]
            private void load()
            {
                InternalChild = new FillFlowContainer
                {
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Horizontal,
                    Spacing = new Vector2(6, 0),
                    Children = new Drawable[]
                    {
                        dot = new Circle { Size = new Vector2(10), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                        new OsuSpriteText { Text = source.Name, Font = OsuFont.GetFont(size: 14), Anchor = Anchor.CentreLeft, Origin = Anchor.CentreLeft },
                    }
                };
            }

            protected override void LoadComplete()
            {
                base.LoadComplete();

                // the state changes on background threads: it is shown on the update thread.
                health.BindTo(source.Health);
                detail.BindTo(source.Detail);
                health.BindValueChanged(_ => Scheduler.AddOnce(updateState));
                detail.BindValueChanged(_ => Scheduler.AddOnce(updateState));
                updateState();
            }

            private void updateState()
            {
                dot.FadeColour(health.Value switch
                {
                    RitsuCatalogueHealth.Available => colours.Lime1,
                    RitsuCatalogueHealth.Unavailable => colours.Red1,
                    RitsuCatalogueHealth.Checking => colours.Yellow,
                    _ => colours.Gray9,
                }, 200);
            }

            public LocalisableString TooltipText => health.Value switch
            {
                RitsuCatalogueHealth.Available => $"{source.Name}: available",
                RitsuCatalogueHealth.Unavailable => string.IsNullOrEmpty(detail.Value) ? $"{source.Name}: unavailable" : $"{source.Name}: unavailable ({detail.Value})",
                RitsuCatalogueHealth.Checking => $"{source.Name}: checking…",
                _ => $"{source.Name}: not checked yet",
            };
        }
    }
}
