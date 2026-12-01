// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Testing;
using osu.Game.Overlays;
using osu.Game.Overlays.Volume;

namespace osu.Game.Tests.Visual.UserInterface
{
    public partial class TestSceneVolumeOverlay : OsuTestScene
    {
        private VolumeOverlay volume = null!;

        protected override IReadOnlyDependencyContainer CreateChildDependencies(IReadOnlyDependencyContainer parent)
        {
            var dependencies = new DependencyContainer(base.CreateChildDependencies(parent));
            dependencies.CacheAs(volume = new VolumeOverlay());
            return dependencies;
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();

            AddRange(new Drawable[]
            {
                volume,
                new ScrollAdjustsVolume
                {
                    RelativeSizeAxes = Axes.Both,
                },
            });

            AddStep("show controls", () => volume.Show());
        }

        [Test]
        public void TestChannelsMuteWithoutChangingVolume()
        {
            AddStep("show controls", () => volume.Show());
            AddUntilStep("every channel has a mute button", () => volume.ChildrenOfType<MuteButton>().Count() == 4);

            AddStep("mute music and effects", () =>
            {
                volume.IsMusicMuted.Value = true;
                volume.IsEffectMuted.Value = true;
            });
            AddAssert("music and effects are silent", () => Audio.Tracks.AggregateVolume.Value == 0 && Audio.Samples.AggregateVolume.Value == 0);
            AddAssert("their volumes are unchanged", () => Audio.VolumeTrack.Value > 0 && Audio.VolumeSample.Value > 0);
            AddAssert("master is not muted", () => !volume.IsMuted.Value && Audio.AggregateVolume.Value > 0);

            AddStep("unmute", () =>
            {
                volume.IsMusicMuted.Value = false;
                volume.IsEffectMuted.Value = false;
            });
            AddAssert("music and effects play again", () => Audio.Tracks.AggregateVolume.Value > 0 && Audio.Samples.AggregateVolume.Value > 0);
        }
    }
}
