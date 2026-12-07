// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Collections;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osuTK;

namespace osu.Game.Screens.SkinWorkshop
{
    /// <summary>
    /// Ritsu: a workshop row with a caption and a few text choices, the chosen one in pink, as the element's Version row (interface sets,
    /// part 2a: the Play menu's starting point and the results style).
    /// </summary>
    public partial class WorkshopOptionSwitch<T> : CompositeDrawable
        where T : struct, Enum
    {
        /// <summary>The choice shown as chosen.</summary>
        public readonly Bindable<T> Current = new Bindable<T>();

        /// <summary>Called when the player clicks a choice other than <see cref="Current"/>; the owner decides whether it changes.</summary>
        public Action<T>? Picked;

        private readonly string caption;
        private readonly IReadOnlyList<(T value, string text, string tooltip)> choices;
        private readonly Dictionary<T, OsuClickableContainer> options = new Dictionary<T, OsuClickableContainer>();

        [Resolved]
        private OsuColour colours { get; set; } = null!;

        public WorkshopOptionSwitch(string caption, IReadOnlyList<(T value, string text, string tooltip)> choices)
        {
            this.caption = caption;
            this.choices = choices;

            RelativeSizeAxes = Axes.X;
            Height = 26;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            FillFlowContainer flow;

            InternalChild = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.Both,
                Direction = FillDirection.Horizontal,
                Spacing = new Vector2(12, 0),
                Children = new Drawable[]
                {
                    new OsuSpriteText
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        Text = caption,
                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                    },
                    flow = new FillFlowContainer
                    {
                        Anchor = Anchor.CentreLeft,
                        Origin = Anchor.CentreLeft,
                        AutoSizeAxes = Axes.Both,
                        Direction = FillDirection.Horizontal,
                        Spacing = new Vector2(12, 0),
                    },
                },
            };

            foreach (var (value, text, tooltip) in choices)
            {
                flow.Add(options[value] = new OsuClickableContainer
                {
                    Anchor = Anchor.CentreLeft,
                    Origin = Anchor.CentreLeft,
                    AutoSizeAxes = Axes.Both,
                    Child = new OsuSpriteText
                    {
                        Text = text,
                        Font = OsuFont.GetFont(size: 14, weight: FontWeight.SemiBold),
                    },
                    TooltipText = tooltip,
                    Action = () =>
                    {
                        if (!EqualityComparer<T>.Default.Equals(value, Current.Value))
                            Picked?.Invoke(value);
                    },
                });
            }
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            Current.BindValueChanged(_ => updateColours(), true);
        }

        private void updateColours()
        {
            foreach (var (value, option) in options)
                option.Child.Colour = EqualityComparer<T>.Default.Equals(value, Current.Value) ? colours.Pink1 : RitsuCollectionStyle.SecondaryText;
        }

        /// <summary>The button of <paramref name="value"/>.</summary>
        public OsuClickableContainer OptionFor(T value) => options[value];

        /// <summary>The buttons, in order (tests).</summary>
        public IEnumerable<OsuClickableContainer> Options => choices.Select(c => options[c.value]);
    }
}
