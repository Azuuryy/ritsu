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

        private const float max_icon_size = 100;

        // Stable keeps ten places, this far apart, whatever the difficulty.
        private const float star_spacing = 27;

        private const float text_x = 136;
        private const float column_width = 30;

        private StableThumbnail thumbnail = null!;
        private OsuSpriteText title = null!;
        private OsuSpriteText artist = null!;
        private OsuSpriteText difficulty = null!;
        private Container modeHolder = null!;
        private StablePanelRank rank = null!;
        private Container stars = null!;
        private bool hasModeIcon;

        private IBindable<StarDifficulty>? starDifficulty;
        private CancellationTokenSource? cancellation;
        private double starRating;

        [Resolved]
        private BeatmapDifficultyCache difficultyCache { get; set; } = null!;

        [Resolved]
        private IRulesetStore rulesets { get; set; } = null!;

        [Resolved]
        private ISongSelect? songSelect { get; set; }

        internal Container Stars => stars;

        protected BeatmapInfo Beatmap => ((GroupedBeatmap)Item!.Model).Beatmap;

        protected override Drawable CreateContent() => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Children = new Drawable[]
            {
                thumbnail = new StableThumbnail { Position = new Vector2(8, 4), Size = new Vector2(114, 85) },
                modeHolder = new Container { Position = new Vector2(128, 14), Size = new Vector2(26) },
                rank = new StablePanelRank { Position = new Vector2(120, 46), Changed = placeTexts },
                title = Text(26, text_x, 22),
                artist = Text(20, text_x, 42),
                difficulty = Text(19, text_x, 59, true),
                stars = new Container { Y = 69, Size = new Vector2(star_spacing * 10, star_size) },
            }
        };

        protected override void PrepareForUse()
        {
            // Ritsu: a panel the list let go of before its first frame has nothing to show.
            if (Item == null)
                return;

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

            // A skin hides the icon with an empty image, or puts a decoration of the screen under its name: neither takes room here.
            hasModeIcon = texture == null || (texture.Width > 1 && Math.Max(texture.DisplayWidth, texture.DisplayHeight) <= max_icon_size);

            Drawable icon = !hasModeIcon
                ? Empty()
                : texture != null
                ? new Sprite { FillMode = FillMode.Fit, Texture = texture }
                : rulesets.GetRuleset(ruleset)?.CreateInstance().CreateIcon() ?? Empty();

            icon.RelativeSizeAxes = Axes.Both;
            modeHolder.Child = icon;

            rank.Refresh();
            placeTexts();
            showStars(starRating);
        }

        // The mode and the rank have their column only when one of them shows.
        private void placeTexts()
        {
            float x = text_x + (hasModeIcon || rank.Shown ? column_width : 0);

            title.X = artist.X = difficulty.X = stars.X = x;
        }

        protected override void UpdateTexts()
        {
            // Stable fades the names of the other difficulties of the open set.
            bool faded = this is StablePanelBeatmap && !Selected.Value;

            title.Alpha = artist.Alpha = faded ? 0.2f : 1;
            difficulty.Alpha = stars.Alpha = faded ? 0.8f : 1;
        }

        // Ten places of the skin's star: full ones, one smaller by what is left over, and the rest small and faint.
        private void showStars(double rating)
        {
            starRating = rating;

            var texture = StableCarouselSkin.Texture(Skin, Skins, "star");

            stars.Clear();

            for (int i = 0; i < 10; i++)
            {
                float part = (float)Math.Clamp(rating - i, 0, 1);
                bool filled = part > 0.001f;

                stars.Add(new Container
                {
                    X = i * star_spacing,
                    Size = new Vector2(star_size),
                    Alpha = filled ? 1 : 0.2f,
                    Child = new Sprite
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        RelativeSizeAxes = Axes.Both,
                        FillMode = FillMode.Fit,
                        Texture = texture,
                        Scale = new Vector2(filled ? Math.Max(0.5f, part) : 0.5f),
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

        protected override bool IsOpen => true;
    }

    /// <summary>A difficulty on its own, when sets are not grouped.</summary>
    public partial class StablePanelStandalone : StableDifficultyPanel
    {
        protected override Color4 RestingColour => Beatmap.BeatmapSet != null && Played(Beatmap.BeatmapSet) ? PLAYED : NOT_PLAYED;
    }
}
