// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Diagnostics;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Utils;
using osu.Game.Screens.Menu;
using osuTK;

namespace osu.Game.Graphics.Containers
{
    /// <summary>
    /// A container that handles tracking of an <see cref="OsuLogo"/> through different layout scenarios.
    /// </summary>
    public partial class LogoTrackingContainer : Container
    {
        public Facade LogoFacade => facade;

        protected OsuLogo? Logo { get; private set; }

        private readonly InternalFacade facade = new InternalFacade();

        private Easing easing;
        private Vector2? startPosition;
        private double? startTime;
        private double duration;

        /// <summary>
        /// Ritsu: multiplies the tracked logo's scale on top of the scale its owner sets (the Play button's frame, Interface Workshop, part 2b).
        /// One leaves the logo as its owner set it.
        /// </summary>
        public Vector2 ScaleMultiplier { get; set; } = Vector2.One;

        /// <summary>
        /// Ritsu: multiplies the tracked logo's opacity on top of the opacity its owner sets. Zero hides the logo, which keeps tracking the facade.
        /// </summary>
        public float AlphaMultiplier { get; set; } = 1;

        /// <summary>Ritsu: the logo being tracked, if any.</summary>
        public OsuLogo? TrackedLogo => Logo;

        // Ritsu: the scale and opacity the logo's owner set, and what was last applied on top of them, while a multiplier is in use. A change to the
        // logo that was not made here (its owner's transform) becomes the owner's new value. A tracker without multipliers never touches the logo.
        private bool styled;
        private Vector2 ownerScale;
        private Vector2 appliedScale;
        private float ownerAlpha;
        private float appliedAlpha;

        // Ritsu: a logo hidden by a multiplier keeps updating, so that its owner's transforms (a fade in) still run and give the owner's value.
        private bool alwaysPresentBeforeStyling;

        /// <summary>
        /// Assign the logo that should track the facade's position, as well as how it should transform to its initial position.
        /// </summary>
        /// <param name="logo">The instance of the logo to be used for tracking.</param>
        /// <param name="duration">The duration of the initial transform. Default is instant.</param>
        /// <param name="easing">The easing type of the initial transform.</param>
        public IDisposable StartTracking(OsuLogo logo, double duration = 0, Easing easing = Easing.None)
        {
            if (Logo != null && Logo != logo)
                throw new InvalidOperationException("A different logo is already being tracked.");

            ArgumentNullException.ThrowIfNull(logo);

            if (logo.IsTracking && Logo == null)
                throw new InvalidOperationException($"Cannot track an instance of {typeof(OsuLogo)} to multiple {typeof(LogoTrackingContainer)}s");

            if (logo.IsTracking)
                throw new InvalidOperationException("A previous tracking operation is still active. Dispose of its return value before starting a new tracking operation.");

            Logo = logo;
            Logo.IsTracking = true;

            this.duration = duration;
            this.easing = easing;

            startTime = null;
            startPosition = null;

            return new InvokeOnDisposal(stopTracking);

            void stopTracking()
            {
                Debug.Assert(Logo != null);

                restoreLogoStyle();
                ScaleMultiplier = Vector2.One;
                AlphaMultiplier = 1;
                Logo.IsTracking = false;
                Logo = null;
            }
        }

        /// <summary>
        /// Gets the position that the logo should move to with respect to the <see cref="LogoFacade"/>.
        /// Manually performs a conversion of the Facade's position to the Logo's parent's relative space.
        /// </summary>
        /// <remarks>Will only be correct if the logo's <see cref="Drawable.RelativePositionAxes"/> are set to Axes.Both</remarks>
        protected Vector2 ComputeLogoTrackingPosition()
        {
            var absolutePos = Logo!.Parent!.ToLocalSpace(LogoFacade.ScreenSpaceDrawQuad.Centre);

            return new Vector2(absolutePos.X / Logo.Parent!.RelativeToAbsoluteFactor.X,
                absolutePos.Y / Logo.Parent!.RelativeToAbsoluteFactor.Y);
        }

        // Ritsu: applies the multipliers on top of what the owner set, and gives the owner's values back once they are neutral again.
        private void applyLogoStyle()
        {
            if (ScaleMultiplier == Vector2.One && AlphaMultiplier == 1)
            {
                restoreLogoStyle();
                return;
            }

            if (!styled)
            {
                styled = true;
                alwaysPresentBeforeStyling = Logo!.AlwaysPresent;
                Logo.AlwaysPresent = true;
                ownerScale = Logo.Scale;
                ownerAlpha = Logo.Alpha;
            }
            else
            {
                if (Logo!.Scale != appliedScale)
                    ownerScale = Logo.Scale;

                if (Logo.Alpha != appliedAlpha)
                    ownerAlpha = Logo.Alpha;
            }

            appliedScale = ownerScale * ScaleMultiplier;
            appliedAlpha = ownerAlpha * AlphaMultiplier;
            Logo.Scale = appliedScale;
            Logo.Alpha = appliedAlpha;
        }

        // Ritsu: only values still ours are given back: what the owner set since then stays.
        private void restoreLogoStyle()
        {
            if (!styled || Logo == null)
                return;

            if (Logo.Scale == appliedScale)
                Logo.Scale = ownerScale;

            if (Logo.Alpha == appliedAlpha)
                Logo.Alpha = ownerAlpha;

            Logo.AlwaysPresent = alwaysPresentBeforeStyling;
            styled = false;
        }

        protected override void UpdateAfterChildren()
        {
            base.UpdateAfterChildren();

            if (Logo == null)
                return;

            if (Logo.RelativePositionAxes != Axes.Both)
                throw new InvalidOperationException($"Tracking logo must have {nameof(RelativePositionAxes)} = Axes.Both");

            applyLogoStyle();

            // Account for the scale of the actual OsuLogo, as SizeForFlow only accounts for the sprite scale. The owner's scale, so that a multiplier does not resize the facade.
            facade.SetSize(new Vector2(Logo.SizeForFlow * (styled ? ownerScale.X : Logo.Scale.X)));

            var localPos = ComputeLogoTrackingPosition();

            if (LogoFacade.Parent != null && Logo.Position != localPos)
            {
                // If this is our first update since tracking has started, initialize our starting values for interpolation
                if (startTime == null || startPosition == null)
                {
                    startTime = Time.Current;
                    startPosition = Logo.Position;
                }

                if (duration != 0)
                {
                    double elapsedDuration = (double)(Time.Current - startTime);

                    float amount = (float)Interpolation.ApplyEasing(easing, Math.Min(elapsedDuration / duration, 1));

                    // Interpolate the position of the logo, where amount 0 is where the logo was when it first began interpolating, and amount 1 is the target location.
                    Logo.Position = Vector2.Lerp(startPosition.Value, localPos, amount);
                }
                else
                {
                    Logo.Position = localPos;
                }
            }
        }

        protected override void Dispose(bool isDisposing)
        {
            if (Logo != null)
                restoreLogoStyle();

            Logo?.IsTracking = false;

            base.Dispose(isDisposing);
        }

        private partial class InternalFacade : Facade
        {
            public new void SetSize(Vector2 size)
            {
                base.SetSize(size);
            }
        }

        /// <summary>
        /// A dummy object used to denote another object's location.
        /// </summary>
        public abstract partial class Facade : Drawable
        {
            public override Vector2 Size
            {
                get => base.Size;
                set => throw new InvalidOperationException($"Cannot set the Size of a {typeof(Facade)} outside of a {typeof(LogoTrackingContainer)}");
            }

            protected void SetSize(Vector2 size)
            {
                base.Size = size;
            }
        }
    }
}
