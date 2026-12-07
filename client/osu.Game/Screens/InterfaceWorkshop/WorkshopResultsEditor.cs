// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Game.Collections;
using osu.Game.Configuration;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Screens.InterfaceWorkshop
{
    /// <summary>
    /// Ritsu: the Interface Workshop's Results category (interface sets, part 2a). The results screen can't be arranged yet: the set only
    /// records its style, chosen here as a draft and saved with the workshop's Save, as a built-in set's copy if needed.
    /// </summary>
    public partial class WorkshopResultsEditor : CompositeDrawable, IWorkshopSetDraft
    {
        /// <summary>The style in the draft.</summary>
        public readonly Bindable<ResultsScreenStyle> Style = new Bindable<ResultsScreenStyle>();

        /// <summary>The Style row, shown in the workshop's right column.</summary>
        public WorkshopOptionSwitch<ResultsScreenStyle> StyleSwitch { get; }

        private readonly RitsuInterfaceSetStore sets;
        private ResultsScreenStyle saved;

        public WorkshopResultsEditor(RitsuInterfaceSetStore sets)
        {
            this.sets = sets;

            StyleSwitch = new WorkshopOptionSwitch<ResultsScreenStyle>("Style", new[]
            {
                (ResultsScreenStyle.Default, "Default", "The lazer results screen"),
                (ResultsScreenStyle.V2, "Modern V2", "The g0v0 results screen"),
                (ResultsScreenStyle.Legacy, "Legacy", "The stable results screen"),
            })
            {
                Picked = v => Style.Value = v,
            };
            StyleSwitch.Current.BindTo(Style);

            Masking = true;
            CornerRadius = 8;

            InternalChildren = new Drawable[]
            {
                new Box { RelativeSizeAxes = Axes.Both, Colour = RitsuCollectionStyle.Background },
                new OsuTextFlowContainer(t => t.Font = OsuFont.GetFont(size: 16, weight: FontWeight.SemiBold))
                {
                    Anchor = Anchor.Centre,
                    Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.X,
                    AutoSizeAxes = Axes.Y,
                    Padding = new MarginPadding { Horizontal = 40 },
                    TextAnchor = Anchor.TopCentre,
                    Colour = RitsuCollectionStyle.SecondaryText,
                    Text = "The results screen can't be arranged yet. Choose its style here.",
                },
            };

            Discard();
        }

        public bool HasUnsavedChanges => Style.Value != saved;

        public void ApplyTo(RitsuInterfaceSet set) => set.Results = Style.Value;

        public void Discard() => Style.Value = saved = sets.Active.Results;

        protected override void LoadComplete()
        {
            base.LoadComplete();
            sets.Changed += onSetsChanged;
        }

        // Another set became active, or the active one changed elsewhere: an untouched draft follows it.
        private void onSetsChanged() => Schedule(() =>
        {
            if (!HasUnsavedChanges)
                Discard();
        });

        protected override void Dispose(bool isDisposing)
        {
            sets.Changed -= onSetsChanged;
            base.Dispose(isDisposing);
        }
    }
}
