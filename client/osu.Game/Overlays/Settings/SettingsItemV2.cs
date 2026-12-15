// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Allocation;
using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Game.Graphics.UserInterfaceV2;

namespace osu.Game.Overlays.Settings
{
    public sealed partial class SettingsItemV2 : CompositeDrawable, ISettingsItem, IConditionalFilterable
    {
        public readonly IFormControl Control;

        private readonly SettingsRevertToDefaultButton revertButton;

        private readonly BindableBool controlDefault = new BindableBool(true);
        private readonly BindableBool controlEnabled = new BindableBool(true);

        /// <summary>
        /// Whether a revert button should be displayed when the control is modified away from default state.
        /// </summary>
        public bool ShowRevertToDefaultButton { get; init; } = true;

        /// <summary>
        /// A note to display underneath the setting.
        /// </summary>
        public readonly Bindable<SettingsNote.Data?> Note = new Bindable<SettingsNote.Data?>();

        public SettingsItemV2(IFormControl control)
        {
            Control = control;

            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;

            InternalChild = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Padding = SettingsPanel.CONTENT_PADDING,
                Direction = FillDirection.Vertical,
                Children = new Drawable[]
                {
                    new Container
                    {
                        RelativeSizeAxes = Axes.X,
                        AutoSizeAxes = Axes.Y,
                        Children = new[]
                        {
                            revertButton = new SettingsRevertToDefaultButton
                            {
                                Anchor = Anchor.TopRight,
                                Origin = Anchor.TopRight,
                                Action = ApplyDefault,
                            },
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Child = (Drawable)control,
                            }
                        }
                    },
                    new SettingsNote
                    {
                        RelativeSizeAxes = Axes.X,
                        Current = { BindTarget = Note },
                    },
                },
            };
        }

        #region Dependencies

        private string? requirement;
        private IBindable<bool>[] parents = Array.Empty<IBindable<bool>>();
        private IBindable<bool>? searching;
        private SettingsNote.Data? requirementNote;

        /// <summary>
        /// Hides this setting while any of <paramref name="required"/> is off. A search still finds it and says what to turn on.
        /// </summary>
        public SettingsItemV2 ShowOnlyWith(string requirementName, params IBindable<bool>[] required)
        {
            requirement = requirementName;
            parents = required.Select(p => p.GetBoundCopy()).ToArray();
            return this;
        }

        [BackgroundDependencyLoader]
        private void load(SettingsPanel? panel)
        {
            if (requirement == null)
                return;

            searching = panel?.Searching.GetBoundCopy();
            searching?.BindValueChanged(_ => updateRequirement());

            foreach (var parent in parents)
                parent.BindValueChanged(_ => updateRequirement());

            updateRequirement();
        }

        private void updateRequirement()
        {
            bool met = parents.All(p => p.Value);
            CanBeShown.Value = met || searching?.Value == true;

            if (!met)
                Note.Value = requirementNote = new SettingsNote.Data($"Needs \u201c{requirement}\u201d to be on.", SettingsNote.Type.Informational);
            else if (requirementNote != null && Note.Value == requirementNote)
                Note.Value = null;
        }

        #endregion

        protected override void LoadComplete()
        {
            base.LoadComplete();

            controlDefault.Value = Control.IsDefault;
            controlEnabled.Value = !Control.IsDisabled;

            controlDefault.BindValueChanged(_ => updateDefaultState());
            controlEnabled.BindValueChanged(_ => updateDefaultState(), true);
            FinishTransforms(true);
        }

        private void updateDefaultState()
        {
            bool showRevertButton = !controlDefault.Value && controlEnabled.Value && ShowRevertToDefaultButton;

            if (showRevertButton)
                revertButton.Show();
            else
                revertButton.Hide();
        }

        protected override void Update()
        {
            base.Update();
            controlDefault.Value = Control.IsDefault;
            controlEnabled.Value = !Control.IsDisabled;

            revertButton.Height = Control.MainDrawHeight;
        }

        #region ISettingsItem

        public bool HasClassicDefault => ApplyClassicDefault != null;

        /// <summary>
        /// If set, this setting is considered as having a "classic" default value,
        /// and this is the function for overwriting the control with that value.
        /// </summary>
        public Action<IFormControl>? ApplyClassicDefault { get; set; }

        void ISettingsItem.ApplyClassicDefault() => ApplyClassicDefault?.Invoke(Control);

        public void ApplyDefault()
        {
            if (!Control.IsDisabled)
                Control.SetDefault();
        }

        public event Action SettingChanged
        {
            add => Control.ValueChanged += value;
            remove => Control.ValueChanged -= value;
        }

        #endregion

        #region Filtering

        public const string CLASSIC_DEFAULT_SEARCH_TERM = @"has-classic-default";

        public IEnumerable<string> Keywords { get; init; } = Enumerable.Empty<string>();

        public IEnumerable<LocalisableString> FilterTerms
        {
            get
            {
                var filterTerms = new List<LocalisableString>(Keywords.Select(k => (LocalisableString)k));
                filterTerms.AddRange(Control.FilterTerms);

                if (HasClassicDefault)
                    filterTerms.Add(CLASSIC_DEFAULT_SEARCH_TERM);

                return filterTerms;
            }
        }

        private bool matchingFilter = true;

        public bool MatchingFilter
        {
            get => matchingFilter;
            set
            {
                bool wasPresent = IsPresent;

                matchingFilter = value;

                if (IsPresent != wasPresent)
                    Invalidate(Invalidation.Presence);
            }
        }

        public override bool IsPresent => base.IsPresent && MatchingFilter;

        public bool FilteringActive { get; set; }

        public BindableBool CanBeShown { get; } = new BindableBool(true);

        IBindable<bool> IConditionalFilterable.CanBeShown => CanBeShown;

        #endregion
    }
}
