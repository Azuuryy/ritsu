// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Library.Twitch
{
    /// <summary>
    /// The sign-in code, blurred until clicked so that it does not show on a stream. While hidden, other letters are blurred in its
    /// place: the code itself is not drawn at all.
    /// </summary>
    internal partial class RitsuTwitchCodeSpoiler : OsuClickableContainer
    {
        private const string placeholder = "XXXX-XXXX";

        private string code = string.Empty;
        private bool revealed;

        private readonly BufferedContainer blur;
        private readonly OsuSpriteText codeText;
        private readonly OsuSpriteText hint;

        public bool Revealed => revealed;

        public RitsuTwitchCodeSpoiler()
        {
            Size = new Vector2(150, 34);
            Masking = true;
            CornerRadius = 5;

            Children = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = Color4.Black, Alpha = 0.35f },
                blur = new BufferedContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    Child = codeText = new OsuSpriteText
                    {
                        Anchor = Anchor.Centre,
                        Origin = Anchor.Centre,
                        Font = OsuFont.GetFont(size: 22, weight: FontWeight.SemiBold),
                    },
                },
                hint = new OsuSpriteText
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    Text = "Click to show",
                    Font = OsuFont.GetFont(size: 13, weight: FontWeight.Bold),
                    Shadow = true,
                },
            };

            Action = () =>
            {
                revealed = !revealed;
                update();
            };

            update();
        }

        [BackgroundDependencyLoader]
        private void load(OsuColour colours) => codeText.Colour = colours.Pink1;

        /// <summary>
        /// The code to hide. A different code starts hidden again.
        /// </summary>
        public string Code
        {
            set
            {
                if (value == code)
                    return;

                code = value;
                revealed = false;
                update();
            }
        }

        private void update()
        {
            codeText.Text = revealed ? code : placeholder;
            blur.BlurSigma = revealed ? Vector2.Zero : new Vector2(5);
            hint.Alpha = revealed ? 0 : 1;
        }
    }
}
