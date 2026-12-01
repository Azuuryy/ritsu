// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using osu.Framework.Allocation;
using osu.Framework.Audio;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Localisation;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Overlays.Volume
{
    /// <summary>
    /// A volume meter with a mute button. Muting silences the channel without changing its volume, so unmuting restores it.
    /// </summary>
    public partial class MutableVolumeMeter : VolumeMeter
    {
        private MuteButton muteButton = null!;

        public Bindable<bool> IsMuted { get; } = new Bindable<bool>();

        private readonly Func<AudioManager, IAdjustableAudioComponent>? target;
        private readonly BindableDouble muteAdjustment = new BindableDouble();

        [Resolved]
        private VolumeOverlay volumeOverlay { get; set; } = null!;

        /// <param name="name">The name of the channel.</param>
        /// <param name="circleSize">The size of the meter.</param>
        /// <param name="meterColour">The colour of the meter.</param>
        /// <param name="target">The audio component silenced while muted, or null when another component applies <see cref="IsMuted"/>.</param>
        public MutableVolumeMeter(LocalisableString name, float circleSize, Color4 meterColour, Func<AudioManager, IAdjustableAudioComponent>? target)
            : base(name, circleSize, meterColour)
        {
            this.target = target;
        }

        [BackgroundDependencyLoader]
        private void load(AudioManager audio)
        {
            if (target != null)
            {
                var component = target(audio);
                IsMuted.BindValueChanged(muted =>
                {
                    if (muted.NewValue)
                        component.AddAdjustment(AdjustableProperty.Volume, muteAdjustment);
                    else
                        component.RemoveAdjustment(AdjustableProperty.Volume, muteAdjustment);
                });
            }

            Add(muteButton = new MuteButton
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.Centre,
                Blending = BlendingParameters.Additive,
                X = CircleSize / 2,
                Y = CircleSize * 0.23f,
                // the smaller meters keep their value readable above the button.
                Scale = new Vector2(Math.Min(1, CircleSize / 140f + 0.1f)),
                Current = { BindTarget = IsMuted }
            });

            muteButton.Current.ValueChanged += _ => volumeOverlay.Show();
        }

        public void ToggleMute() => muteButton.Current.Value = !muteButton.Current.Value;
    }
}
