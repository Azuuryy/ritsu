// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Configuration;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Screens.InterfaceWorkshop
{
    public partial class WorkshopResultsEditor : CompositeDrawable, IWorkshopSetDraft
    {
        public readonly Bindable<ResultsScreenStyle> Style = new Bindable<ResultsScreenStyle>();

        public WorkshopOptionSwitch<ResultsScreenStyle> StyleSwitch { get; }

        internal WorkshopResultsLayoutEditor? LayoutEditor { get; set; }

        private readonly RitsuInterfaceSetStore sets;
        private ResultsScreenStyle saved;
        private bool restoring;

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
            Discard();
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            Style.BindValueChanged(change =>
            {
                if (!restoring)
                    LayoutEditor?.ChangeStyle(change.OldValue, change.NewValue);
            }, true);
        }

        public bool HasUnsavedChanges => Style.Value != saved || LayoutEditor?.Kept.edited == true;

        public void ApplyTo(RitsuInterfaceSet set)
        {
            set.Results = Style.Value;

            if (LayoutEditor?.Kept.edited == true)
                set.ResultsLayout = LayoutEditor.LayoutToSave();
        }

        public void Discard()
        {
            saved = sets.Active.Results;
            RestoreStyle(saved);
            LayoutEditor?.ReloadSaved();
        }

        internal void RestoreStyle(ResultsScreenStyle style)
        {
            restoring = true;
            Style.Value = style;
            restoring = false;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            sets.Changed += onSetsChanged;
        }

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
