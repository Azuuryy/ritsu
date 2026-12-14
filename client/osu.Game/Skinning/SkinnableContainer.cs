// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Threading;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Screens.Play;
using osu.Game.Skinning.Interfaces;

namespace osu.Game.Skinning
{
    /// <summary>
    /// A container which holds many skinnable components, with functionality to add, remove and reload layouts.
    /// Used to allow user customisation of skin layouts.
    /// </summary>
    /// <remarks>
    /// This is currently used as a means of serialising skin layouts to files.
    /// Currently, one json file in a skin will represent one <see cref="SkinnableContainer"/>, containing
    /// the output of <see cref="ISerialisableDrawableContainer.CreateSerialisedInfo"/>.
    /// </remarks>
    public partial class SkinnableContainer : SkinReloadableDrawable, ISerialisableDrawableContainer
    {
        /// <summary>
        /// Invoked when the skinnable components of this container finish loading.
        /// </summary>
        public event Action<Drawable>? OnComponentsLoaded;

        private Container? content;

        /// <summary>
        /// The lookup criteria which will be used to retrieve components from the active skin.
        /// </summary>
        public GlobalSkinnableContainerLookup Lookup { get; }

        public IBindableList<ISerialisableDrawable> Components => components;

        private readonly BindableList<ISerialisableDrawable> components = new BindableList<ISerialisableDrawable>();

        public override bool IsPresent => base.IsPresent || Scheduler.HasPendingTasks; // ensure that components are loaded even if the target container is hidden (ie. due to user toggle).

        public bool ComponentsLoaded { get; private set; }

        private CancellationTokenSource? cancellationSource;

        public SkinnableContainer(GlobalSkinnableContainerLookup lookup)
        {
            Lookup = lookup;
        }

        // Ritsu: the active interface version answers gameplay zones before the skin (Skin Workshop interfaces, part 1).
        [Resolved(CanBeNull = true)]
        private RitsuInterfaceLayouts? interfaces { get; set; }

        // Ritsu: the run these containers belong to, so a version only lays out osu!standard.
        [Resolved(CanBeNull = true)]
        private GameplayState? gameplayState { get; set; }

        // Ritsu: views that show the skin alone leave the interface out.
        [Resolved(CanBeNull = true)]
        private RitsuInterfaceHidden? interfaceHidden { get; set; }

        // Ritsu: the layouts of the other screens (Interface Workshop, part 1a). Gameplay keeps the nearest gameplay layouts above.
        [Resolved(CanBeNull = true)]
        private RitsuInterfaceLayoutSet? interfaceSet { get; set; }

        private IBindable<int>? interfaceRevision;

        /// <summary>Ritsu: whether the interface changed and the rebuild it asked for has not started: what is shown is out of date.</summary>
        internal bool InterfaceReloadScheduled { get; private set; }

        private RitsuInterfaceLayouts? layouts
            => RitsuInterfaceZones.Of(Lookup) is RitsuInterfaceZone zone
                ? RitsuInterfaceZones.ScreenOf(zone) == RitsuInterfaceScreen.Gameplay ? interfaces : interfaceSet?.For(zone)
                : null;

        public void Reload()
        {
            Drawable? layout = interfaceHidden == null ? layouts?.CreateLayout(Lookup, CurrentSkin, gameplayState?.Ruleset.RulesetInfo) : null;

            if (layout == null && Lookup.Lookup != GlobalSkinnableContainers.Results)
                layout = CurrentSkin.GetDrawableComponent(new UserSkinComponentLookup(Lookup)) ?? CurrentSkin.GetDrawableComponent(Lookup);

            Reload(layout as Container);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            if (layouts is RitsuInterfaceLayouts own)
            {
                interfaceRevision = own.Revision.GetBoundCopy();
                interfaceRevision.BindValueChanged(_ =>
                {
                    InterfaceReloadScheduled = true;
                    Scheduler.AddOnce(Reload);
                });
            }
        }

        public void Reload(Container? componentsContainer)
        {
            // Ritsu: not loaded before the list empties, so whoever follows the list (the skin editor) does not take the empty zone as loaded.
            ComponentsLoaded = false;
            InterfaceReloadScheduled = false;
            ClearInternal();
            components.Clear();

            content = componentsContainer ?? new Container
            {
                RelativeSizeAxes = Axes.Both
            };

            cancellationSource?.Cancel();
            cancellationSource = null;

            LoadComponentAsync(content, wrapper =>
            {
                AddInternal(wrapper);
                components.AddRange(wrapper.Children.OfType<ISerialisableDrawable>());
                ComponentsLoaded = true;
                OnComponentsLoaded?.Invoke(this);
            }, (cancellationSource = new CancellationTokenSource()).Token);
        }

        /// <inheritdoc cref="ISerialisableDrawableContainer"/>
        /// <exception cref="NotSupportedException">Thrown when attempting to add an element to a target which is not supported by the current skin.</exception>
        /// <exception cref="ArgumentException">Thrown if the provided instance is not a <see cref="Drawable"/>.</exception>
        public void Add(ISerialisableDrawable component)
        {
            if (content == null)
                throw new NotSupportedException("Attempting to add a new component to a target container which is not supported by the current skin.");

            if (!(component is Drawable drawable))
                throw new ArgumentException($"Provided argument must be of type {nameof(Drawable)}.", nameof(component));

            content.Add(drawable);
            components.Add(component);
        }

        /// <inheritdoc cref="ISerialisableDrawableContainer"/>
        /// <exception cref="NotSupportedException">Thrown when attempting to add an element to a target which is not supported by the current skin.</exception>
        /// <exception cref="ArgumentException">Thrown if the provided instance is not a <see cref="Drawable"/>.</exception>
        public void Remove(ISerialisableDrawable component, bool disposeImmediately)
        {
            if (content == null)
                throw new NotSupportedException("Attempting to remove a new component from a target container which is not supported by the current skin.");

            if (!(component is Drawable drawable))
                throw new ArgumentException($"Provided argument must be of type {nameof(Drawable)}.", nameof(component));

            content.Remove(drawable, disposeImmediately);
            components.Remove(component);
        }

        protected override void SkinChanged(ISkinSource skin)
        {
            base.SkinChanged(skin);

            Reload();
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            OnComponentsLoaded = null;
        }
    }
}
