// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Testing;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.LocalPriority;
using osu.Game.Overlays;
using osu.Game.Overlays.ToriiBriefing;
using osuTK;
using osuTK.Input;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace osu.Game.Tests.Visual.Navigation
{
    public partial class TestSceneRitsuProfileBanner : OsuGameTestScene
    {
        private LocalProfileManager manager => Game.Dependencies.Get<LocalProfileManager>();
        private LocalProfileOverlay overlay => Game.ChildrenOfType<LocalProfileOverlay>().Single();
        private LocalProfileBannerArea banner => overlay.ChildrenOfType<LocalProfileBannerArea>().Single();

        private int files => manager.Store.BannerStorage.GetFiles(string.Empty).Count();
        private LocalProfileBanner? stored => manager.GetProfiles().Single(p => p.Id == id).Banner;

        private System.Guid id;
        private string picture = null!;

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("create picture", () =>
            {
                picture = Path.Combine(Path.GetTempPath(), $"ritsu-banner-{System.Guid.NewGuid():N}.png");
                using var image = new Image<Rgba32>(1600, 1600, new Rgba32(200, 80, 120));
                image.SaveAsPng(picture);
            });
            // The test game is signed in to a fake account, whose briefing would cover the page and take the clicks.
            AddStep("log out", () => API.Logout());
            AddStep("remove briefing", () => Game.ChildrenOfType<ToriiBriefingOverlay>().SingleOrDefault()?.Expire());
            AddStep("create profile", () =>
            {
                id = manager.CreateDefaultProfile().Id;
                manager.Switch(id);
            });
            AddUntilStep("page ready", () => Game.ChildrenOfType<LocalProfileOverlay>().SingleOrDefault()?.IsLoaded == true);
            AddStep("open page", () => overlay.Show());
            AddUntilStep("banner area shown", () => overlay.ChildrenOfType<LocalProfileBannerArea>().SingleOrDefault()?.DrawHeight > 240);
        }

        [TearDownSteps]
        public void DeletePicture() => AddStep("delete picture", () => File.Delete(picture));

        [Test]
        public void TestChooseDragZoomAndSave()
        {
            chooseAndWait();
            AddAssert("nothing stored yet", () => stored, () => Is.Null);

            drag(new Vector2(0, 100));
            AddStep("scroll up", () => InputManager.ScrollVerticalBy(3));
            clickButton("Save");

            AddAssert("stored", () => stored != null);
            AddAssert("moved up the picture", () => stored!.Y < 0.5f);
            AddAssert("zoomed", () => stored!.Zoom > 1);
            AddAssert("one file", () => files, () => Is.EqualTo(1));
            AddAssert("no longer framing", () => !banner.IsFraming);
        }

        [Test]
        public void TestCancelKeepsPreviousBanner()
        {
            LocalProfileBanner first = null!;

            chooseAndWait();
            clickButton("Save");
            AddStep("remember", () => first = stored!);

            AddStep("reposition", () => banner.Reposition());
            drag(new Vector2(0, 100));
            clickButton("Cancel");
            AddAssert("position unchanged", () => stored!.Y, () => Is.EqualTo(first.Y));

            chooseAndWait();
            AddAssert("two files while framing", () => files, () => Is.EqualTo(2));
            clickButton("Cancel");
            AddAssert("same banner", () => stored!.File, () => Is.EqualTo(first.File));
            AddAssert("new file discarded", () => files, () => Is.EqualTo(1));
        }

        [Test]
        public void TestClosingPageCancels()
        {
            chooseAndWait();
            AddStep("close page", () => overlay.Hide());
            AddAssert("page closed", () => overlay.State.Value, () => Is.EqualTo(osu.Framework.Graphics.Containers.Visibility.Hidden));
            AddAssert("no longer framing", () => !banner.IsFraming);
            AddAssert("nothing stored", () => stored, () => Is.Null);
            AddAssert("no file", () => files, () => Is.EqualTo(0));
        }

        [Test]
        public void TestRemove()
        {
            chooseAndWait();
            clickButton("Save");
            AddStep("remove", () => banner.Remove());
            AddAssert("nothing stored", () => stored, () => Is.Null);
            AddAssert("no file", () => files, () => Is.EqualTo(0));
        }

        private void chooseAndWait()
        {
            AddStep("choose picture", () => banner.ChooseFile(new FileInfo(picture)));
            // The gradient behind the picture is a sprite too (a box).
            AddUntilStep("picture shown", () => banner.ChildrenOfType<Sprite>().Any(s => s is not Box && s.DrawWidth > 500));
        }

        private void drag(Vector2 by)
        {
            AddStep("drag", () =>
            {
                var start = banner.ScreenSpaceDrawQuad.Centre;
                InputManager.MoveMouseTo(start);
                InputManager.PressButton(MouseButton.Left);
                InputManager.MoveMouseTo(start + by);
                InputManager.ReleaseButton(MouseButton.Left);
            });
        }

        private void clickButton(string text)
        {
            AddUntilStep("controls shown", () => banner.ChildrenOfType<RoundedButton>().Single(b => b.Text.ToString() == text).IsPresent);
            AddWaitStep("settle", 3);
            AddStep($"click {text}", () =>
            {
                InputManager.MoveMouseTo(banner.ChildrenOfType<RoundedButton>().Single(b => b.Text.ToString() == text));
                InputManager.Click(MouseButton.Left);
            });
        }
    }
}
