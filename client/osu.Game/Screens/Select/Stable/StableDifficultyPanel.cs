// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using System.Threading;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Graphics.Sprites;
using osu.Game.Rulesets;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.Stable
{
    /// <summary>Ritsu: what a difficulty's stable panel shows: picture, mode, rank, names and star row.</summary>
    public abstract partial class StableDifficultyPanel : StableCarouselPanel
    {
        private const float star_size = 18;

        private StableThumbnail thumbnail = null!;
        private OsuSpriteText title = null!;
        private OsuSpriteText artist = null!;
        private OsuSpriteText difficulty = null!;
        private Container modeHolder = null!;
        private StablePanelRank rank = null!;
        private FillFlowContainer stars = null!;

        private IBindable<StarDifficulty>? starDifficulty;
        private CancellationTokenSource? cancellation;
        private double starRating;

        [Resolved]
        private BeatmapDifficultyCache difficultyCache { get; set; } = null!;

        [Resolved]
        private IRulesetStore rulesets { get; set; } = null!;

        [Resolved]
        private ISongSelect? songSelect { get; set; }

        internal FillFlowContainer Stars => stars;

        protected BeatmapInfo Beatmap => ((GroupedBeatmap)Item!.Model).Beatmap;

        protected override Drawable CreateContent() => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Children = new Drawable[]
            {
                thumbnail = new StableThumbnail { Position = new Vector2(8, 7), Size = new Vector2(112, HEIGHT - 14) },
                modeHolder = new Container { Position = new Vector2(128, 10), Size = new Vector2(26) },
                rank = new StablePanelRank { Position = new Vector2(128, 44) },
                new FillFlowContainer
                {
                    Position = new Vector2(162, 6),
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Children = new Drawable[]
                    {
                        title = Text(21),
                        artist = Text(15),
                        difficulty = Text(16, true),
                        stars = new FillFlowContainer { AutoSizeAxes = Axes.X, Height = star_size, Direction = FillDirection.Horizontal },
                    }
                },
            }
        };

        protected override void PrepareForUse()
        {
            var beatmap = Beatmap;

            thumbnail.Beatmap = beatmap;
            title.Text = new RomanisableString(beatmap.Metadata.TitleUnicode, beatmap.Metadata.Title);
            artist.Text = LocalisableString.Interpolate($"{new RomanisableString(beatmap.Metadata.ArtistUnicode, beatmap.Metadata.Artist)} // {beatmap.Metadata.Author.Username}");
            difficulty.Text = beatmap.DifficultyName;
            rank.Beatmap = beatmap;

            ApplySkin();

            cancellation?.Cancel();
            cancellation = new CancellationTokenSource();
            showStars(beatmap.StarRating);
            starDifficulty = difficultyCache.GetBindableDifficultyPreview(beatmap, cancellation.Token, SongSelect.DIFFICULTY_CALCULATION_DEBOUNCE);
            starDifficulty.BindValueChanged(d => showStars(d.NewValue.Stars), true);

            base.PrepareForUse();
        }

        protected override void FreeAfterUse()
        {
            cancellation?.Cancel();
            cancellation = null;
            starDifficulty = null;
            thumbnail.Beatmap = null;
            rank.Beatmap = null;

            base.FreeAfterUse();
        }

        protected override void ApplySkin()
        {
            if (Item == null)
                return;

            var ruleset = Beatmap.Ruleset.ShortName;
            var texture = StableCarouselSkin.Texture(Skin, Skins, $"mode-{ruleset}-small");

            Drawable icon = texture != null
                ? new Sprite { FillMode = FillMode.Fit, Texture = texture }
                : rulesets.GetRuleset(ruleset)?.CreateInstance().CreateIcon() ?? Empty();

            icon.RelativeSizeAxes = Axes.Both;
            modeHolder.Child = icon;

            rank.Refresh();
            showStars(starRating);
        }

        // Up to ten of the skin's star, the last one drawn smaller by what is left over, as stable does.
        private void showStars(double rating)
        {
            starRating = rating;

            var texture = StableCarouselSkin.Texture(Skin, Skins, "star");
            int count = (int)Math.Ceiling(Math.Clamp(rating, 0, 10) - 0.001);

            stars.Clear();

            for (int i = 0; i < count; i++)
            {
                float part = (float)Math.Min(1, rating - i);

                stars.Add(new Container
                {
                    Size = new Vector2(star_size),
                    Child = new Sprite
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        FillMode = FillMode.Fit,
                        Texture = texture,
                        Scale = new Vector2(part),
                    }
                });
            }
        }

        public override MenuItem[] ContextMenuItems => Item == null || songSelect == null
            ? Array.Empty<MenuItem>()
            : songSelect.GetForwardActions(Beatmap).ToArray<MenuItem>();

        protected override void Dispose(bool isDisposing)
        {
            cancellation?.Cancel();
            base.Dispose(isDisposing);
        }
    }

    /// <summary>A difficulty below its set's panel.</summary>
    public partial class StablePanelBeatmap : StableDifficultyPanel
    {
        protected override Color4 RestingColour => OF_OPEN_SET;
    }

    /// <summary>A difficulty on its own, when sets are not grouped.</summary>
    public partial class StablePanelStandalone : StableDifficultyPanel
    {
        protected override Color4 RestingColour => Beatmap.BeatmapSet != null && Played(Beatmap.BeatmapSet) ? PLAYED : NOT_PLAYED;
    }
}
