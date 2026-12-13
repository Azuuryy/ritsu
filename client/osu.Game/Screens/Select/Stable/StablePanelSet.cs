// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Linq;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Graphics.Sprites;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Screens.Select.Stable
{
    public partial class StablePanelSet : StableCarouselPanel
    {
        private readonly RitsuSetPanelMenu menu = new RitsuSetPanelMenu();

        private StableThumbnail thumbnail = null!;
        private OsuSpriteText title = null!;
        private OsuSpriteText artist = null!;

        private BeatmapSetInfo set => ((GroupedBeatmapSet)Item!.Model).BeatmapSet;

        public StablePanelSet()
        {
            AddInternal(menu);
        }

        protected override Drawable CreateContent() => new Container
        {
            RelativeSizeAxes = Axes.Both,
            Children = new Drawable[]
            {
                thumbnail = new StableThumbnail { Position = new Vector2(8, 7), Size = new Vector2(112, HEIGHT - 14) },
                new FillFlowContainer
                {
                    Position = new Vector2(132, 14),
                    AutoSizeAxes = Axes.Both,
                    Direction = FillDirection.Vertical,
                    Children = new Drawable[]
                    {
                        title = Text(22),
                        artist = Text(16),
                    }
                },
            }
        };

        protected override Color4 RestingColour => Played(set) ? PLAYED : NOT_PLAYED;

        protected override bool IsOpen => Expanded.Value;

        protected override void PrepareForUse()
        {
            // The lowest beatmap id of the set, as the lazer panels choose its picture.
            thumbnail.Beatmap = set.Beatmaps.MinBy(b => b.OnlineID);
            title.Text = new RomanisableString(set.Metadata.TitleUnicode, set.Metadata.Title);
            artist.Text = LocalisableString.Interpolate($"{new RomanisableString(set.Metadata.ArtistUnicode, set.Metadata.Artist)} // {set.Metadata.Author.Username}");

            base.PrepareForUse();
        }

        protected override void FreeAfterUse()
        {
            thumbnail.Beatmap = null;
            base.FreeAfterUse();
        }

        public override MenuItem[] ContextMenuItems => Item == null ? Array.Empty<MenuItem>() : menu.ForSet(set, Expanded.Value, () => TriggerClick());
    }
}
