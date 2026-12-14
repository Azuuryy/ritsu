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
                thumbnail = new StableThumbnail { Position = new Vector2(8, 4), Size = new Vector2(114, 85) },
                title = Text(26, 136, 22),
                artist = Text(20, 136, 42),
            }
        };

        protected override Color4 RestingColour => Played(set) ? PLAYED : NOT_PLAYED;

        // Stable replaces a set's panel with its difficulties once it is open: it stays in the list, unseen and unclickable.
        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => !Expanded.Value && base.ReceivePositionalInputAt(screenSpacePos);

        protected override void Update()
        {
            base.Update();
            Body.Alpha = Expanded.Value ? 0 : 1;
        }

        protected override void PrepareForUse()
        {
            // Ritsu: a panel the list let go of before its first frame has nothing to show.
            if (Item == null)
                return;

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
