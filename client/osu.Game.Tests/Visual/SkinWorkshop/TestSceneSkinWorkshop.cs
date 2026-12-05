// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Cursor;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Database;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.Settings;
using osu.Game.Rulesets.Osu.Objects.Drawables;
using osu.Game.Rulesets.Osu.Skinning.Legacy;
using osu.Game.Screens.Footer;
using osu.Game.Screens.SkinWorkshop;
using osu.Game.Skinning;
using osu.Game.Skinning.Retouches;
using osuTK.Graphics;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    public partial class TestSceneSkinWorkshop : ScreenTestScene
    {
        private static readonly string[] cursor_settings =
        {
            nameof(SkinRetouches.CursorTint),
            nameof(SkinRetouches.CursorPressedColour),
            nameof(SkinRetouches.CursorScale),
            nameof(SkinRetouches.CursorPressedScale),
            nameof(SkinRetouches.CursorTrailEnabled),
            nameof(SkinRetouches.CursorTrailLength),
            nameof(SkinRetouches.CursorTrailDensity),
            nameof(SkinRetouches.CursorTrailWidth),
            nameof(SkinRetouches.CursorTrailColour),
        };

        [Resolved]
        private SkinManager skins { get; set; } = null!;

        [Resolved]
        private RealmAccess realm { get; set; } = null!;

        private SkinWorkshopScreen screen = null!;

        private Live<SkinInfo> skin(Guid id) => realm.Run(r => r.Find<SkinInfo>(id)!.ToLive(realm));

        private Live<SkinInfo> classic => skin(SkinInfo.CLASSIC_SKIN);
        private Live<SkinInfo> argon => skin(SkinInfo.ARGON_SKIN);

        public override void SetUpSteps()
        {
            base.SetUpSteps();

            AddStep("clear retouches", () =>
            {
                foreach (var id in new[] { SkinInfo.CLASSIC_SKIN, SkinInfo.ARGON_SKIN, SkinInfo.ARGON_PRO_SKIN, SkinInfo.TRIANGLES_SKIN })
                    skins.RetouchStore.Save(id, new SkinRetouches());
            });
        }

        public override void TearDownSteps()
        {
            // Unsaved changes would hold the screen open while the base class exits every screen.
            AddStep("drop unsaved changes", () =>
            {
                if (screen?.IsCurrentScreen() == true)
                    screen.Draft.Value = skins.RetouchStore.Load(screen.EditedSkin.Value.ID);
                DialogOverlay.CurrentDialog?.Hide();
            });

            base.TearDownSteps();
        }

        [Test]
        public void OpensWithCurrentSkinAndNoChanges()
        {
            loadWorkshop(() => classic);

            AddAssert("edits the current skin", () => screen.EditedSkin.Value.ID, () => Is.EqualTo(SkinInfo.CLASSIC_SKIN));
            AddAssert("no unsaved changes", () => !screen.HasUnsavedChanges.Value);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddAssert("cursor settings shown", () => screen.SettingsPanel.Rows.Select(r => r.SettingName), () => Is.EqualTo(cursor_settings));
            AddAssert("nothing marked", () => screen.SettingsPanel.Rows.All(r => !r.IsSet && r.Marker.Alpha == 0));
        }

        [Test]
        public void EditingMarksAndSaves()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);

            setTint(Colour4.Red);

            AddUntilStep("tint marked", () => row(nameof(SkinRetouches.CursorTint)).Marker.Alpha, () => Is.EqualTo(1));
            AddAssert("unsaved changes", () => screen.HasUnsavedChanges.Value);
            AddAssert("store untouched", () => skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN).CursorTint, () => Is.Null);

            pressFooter("Save");

            AddAssert("store has the tint", () => skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN).CursorTint?.Rest.ToHex(), () => Is.EqualTo(Colour4.Red.ToHex()));
            AddAssert("no unsaved changes", () => !screen.HasUnsavedChanges.Value);
            AddAssert("marker stays", () => row(nameof(SkinRetouches.CursorTint)).IsSet && row(nameof(SkinRetouches.CursorTint)).Marker.Alpha > 0);
        }

        [Test]
        public void ResetClearsCategory()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);

            setTint(Colour4.Red);
            AddStep("set scale", () => row(nameof(SkinRetouches.CursorScale)).ChildrenOfType<FormSliderBar<float>>().Single().Current.Value = 1.5f);
            AddStep("set the other cursor values", () =>
            {
                var draft = withComboColours(screen.Draft.Value);
                draft.CursorPressedColour = Colour4.Blue.ToHex();
                draft.CursorTrailEnabled = false;
                draft.CursorTrailLength = 2;
                draft.CursorTrailDensity = 3;
                draft.CursorTrailWidth = 2;
                draft.CursorPressedScale = 1.5f;
                draft.CursorTrailColour = Colour4.Green.ToHex();
                screen.Draft.Value = draft;
            });
            AddAssert("all cursor values set", () => screen.SettingsPanel.Rows.Count(r => r.IsSet), () => Is.EqualTo(cursor_settings.Length));

            // F2 goes through the footer's Reset button.
            AddStep("press F2", () => InputManager.Key(Key.F2));

            AddAssert("cursor values unset", () => cursor_settings.All(name => typeof(SkinRetouches).GetProperty(name)!.GetValue(screen.Draft.Value) == null));
            AddUntilStep("markers gone", () => screen.SettingsPanel.Rows.All(r => !r.IsSet && r.Marker.Alpha == 0));
            AddAssert("other categories kept", () => screen.Draft.Value.ComboColours, () => Is.Not.Null);
        }

        [Test]
        public void WorkshopHasNoHudCategory()
        {
            loadWorkshop(() => classic);

            AddAssert("no HUD category", () => Enum.GetNames<WorkshopCategory>(), () => Does.Not.Contain("Hud"));
            AddAssert("every gameplay category shown", () => screen.CategoryList.VisibleCategories,
                () => Is.EqualTo(new[]
                {
                    WorkshopCategory.Circles, WorkshopCategory.Sliders, WorkshopCategory.Spinners, WorkshopCategory.Cursor,
                    WorkshopCategory.Sounds, WorkshopCategory.Elements,
                }));
        }

        [Test]
        public void FilesHaveTheirOwnTitledSection()
        {
            loadWorkshop(() => classic);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddUntilStep("file rows shown", () => screen.SettingsPanel.FileRows.Any());
            AddAssert("a files title right before the first file row", () =>
            {
                var flow = screen.SettingsPanel.FileRows.First().Parent!.ChildrenOfType<Drawable>().Where(d => d.Parent == screen.SettingsPanel.FileRows.First().Parent).ToList();
                int first = flow.IndexOf(screen.SettingsPanel.FileRows.First());
                return first > 0 && flow[first - 1] is WorkshopSectionTitle title && title.Text == "Files";
            });
            AddStep("select sliders", () => screen.SelectedCategory.Value = WorkshopCategory.Sliders);
            AddUntilStep("body width and border width named", () => screen.SettingsPanel.ChildrenOfType<FormSliderBar<float>>().Select(r => r.Caption.ToString()),
                () => Is.EqualTo(new[] { "Size", "Body width", "Border width" }));
        }

        [Test]
        public void ArgonHidesLegacyOnlyControls()
        {
            loadWorkshop(() => argon);

            AddAssert("argon style", () => screen.Style.Value, () => Is.EqualTo(WorkshopSkinStyle.Argon));
            AddAssert("elements hidden", () => screen.CategoryList.VisibleCategories,
                () => Is.EqualTo(new[] { WorkshopCategory.Circles, WorkshopCategory.Sliders, WorkshopCategory.Spinners, WorkshopCategory.Cursor, WorkshopCategory.Sounds }));
            AddAssert("sliders offer sizes only", () => WorkshopSettingsPanel.CreateRows(WorkshopCategory.Sliders, WorkshopSkinStyle.Argon, _ => { }).Select(r => r.SettingName),
                () => Is.EqualTo(new[] { nameof(SkinRetouches.SliderScale), nameof(SkinRetouches.SliderThickness), nameof(SkinRetouches.SliderBorderWidth) }));
            AddAssert("circles offer the approach circle", () => WorkshopSettingsPanel.CreateRows(WorkshopCategory.Circles, WorkshopSkinStyle.Argon, _ => { }).Select(r => r.SettingName),
                () => Is.EqualTo(new[] { nameof(SkinRetouches.ComboColours), nameof(SkinRetouches.CircleScale), nameof(SkinRetouches.ApproachCircleColour),
                    nameof(SkinRetouches.ApproachCircleScale) }));
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddAssert("no files: no files title", () => screen.SettingsPanel.ChildrenOfType<WorkshopSectionTitle>(), () => Is.Empty);
            AddAssert("spinners offer size only", () => WorkshopSettingsPanel.CreateRows(WorkshopCategory.Spinners, WorkshopSkinStyle.Argon, _ => { }).Select(r => r.SettingName),
                () => Is.EqualTo(new[] { nameof(SkinRetouches.SpinnerScale) }));
            AddAssert("no element controls", () => !WorkshopSettingsPanel.CreateRows(WorkshopCategory.Elements, WorkshopSkinStyle.Argon, _ => { }).Any());
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddAssert("cursor settings shown", () => screen.SettingsPanel.Rows.Select(r => r.SettingName), () => Is.EqualTo(cursor_settings));
        }

        [Test]
        public void LeavingWithUnsavedPrompts()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            setTint(Colour4.Red);

            AddStep("press escape", () => InputManager.Key(Key.Escape));
            AddUntilStep("prompt shown", () => DialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog);
            AddAssert("screen still current", () => screen.IsCurrentScreen());

            AddStep("hold discard", () =>
            {
                InputManager.MoveMouseTo(DialogOverlay.CurrentDialog!.ChildrenOfType<PopupDialogDangerousButton>().Single());
                InputManager.PressButton(MouseButton.Left);
            });
            AddUntilStep("screen exited", () => !screen.IsCurrentScreen());
            AddStep("release", () => InputManager.ReleaseButton(MouseButton.Left));
            AddAssert("store unchanged", () => skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN).IsEmpty);
        }

        [Test]
        public void SwitchingSkinWithUnsavedPrompts()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            setTint(Colour4.Red);

            AddStep("select argon in the selector", () => selector().Current.Value = argon);
            AddUntilStep("prompt shown", () => DialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog);
            AddStep("cancel", () => DialogOverlay.CurrentDialog!.ChildrenOfType<PopupDialogCancelButton>().Single().TriggerClick());
            AddUntilStep("prompt closed", () => DialogOverlay.CurrentDialog == null);

            AddAssert("still edits classic", () => screen.EditedSkin.Value.ID, () => Is.EqualTo(SkinInfo.CLASSIC_SKIN));
            AddAssert("selector shows classic", () => selector().Current.Value.ID, () => Is.EqualTo(SkinInfo.CLASSIC_SKIN));
            AddAssert("draft kept", () => screen.Draft.Value.CursorTint?.Rest.ToHex(), () => Is.EqualTo(Colour4.Red.ToHex()));
            AddAssert("still unsaved", () => screen.HasUnsavedChanges.Value);
            AddAssert("store unchanged", () => skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN).IsEmpty);
        }

        [Test]
        public void CtrlSSaves()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            setTint(Colour4.Red);
            AddUntilStep("save enabled", () => footerButton("Save")?.Enabled.Value == true);

            AddStep("press ctrl+s", () =>
            {
                InputManager.PressKey(Key.ControlLeft);
                InputManager.Key(Key.S);
                InputManager.ReleaseKey(Key.ControlLeft);
            });
            AddAssert("store has the tint", () => skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN).CursorTint?.Rest.ToHex(), () => Is.EqualTo(Colour4.Red.ToHex()));
            AddAssert("no unsaved changes", () => !screen.HasUnsavedChanges.Value);
        }

        [Test]
        public void TwoSwitchesBeforePromptSaveUnderEditedSkin()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            setTint(Colour4.Red);

            AddStep("switch to argon then triangles in one frame", () =>
            {
                screen.EditedSkin.Value = argon;
                screen.EditedSkin.Value = skin(SkinInfo.TRIANGLES_SKIN);
            });
            AddUntilStep("prompt shown", () => DialogOverlay.CurrentDialog is WorkshopUnsavedChangesDialog);
            AddAssert("back on classic", () => screen.EditedSkin.Value.ID, () => Is.EqualTo(SkinInfo.CLASSIC_SKIN));

            AddStep("save", () => DialogOverlay.CurrentDialog!.ChildrenOfType<PopupDialogOkButton>().Single().TriggerClick());
            AddUntilStep("edits triangles", () => screen.EditedSkin.Value.ID, () => Is.EqualTo(SkinInfo.TRIANGLES_SKIN));
            AddAssert("classic has the tint", () => skins.RetouchStore.Load(SkinInfo.CLASSIC_SKIN).CursorTint?.Rest.ToHex(), () => Is.EqualTo(Colour4.Red.ToHex()));
            AddAssert("argon untouched", () => skins.RetouchStore.Load(SkinInfo.ARGON_SKIN).IsEmpty);
            AddAssert("triangles untouched", () => skins.RetouchStore.Load(SkinInfo.TRIANGLES_SKIN).IsEmpty);
        }

        [Test]
        public void ScreenProvidesItsOwnPopoverContainer()
        {
            loadWorkshop(() => classic);

            // The test harness supplies a PopoverContainer of its own; in game only the screen's own one makes
            // colour pickers and the import file chooser appear.
            AddAssert("popover container inside the screen", () => screen.ChildrenOfType<PopoverContainer>().Any());
        }

        [Test]
        public void SelectorDoesNotChangeCurrentSkin()
        {
            loadWorkshop(() => classic);

            AddStep("select argon in the selector", () => selector().Current.Value = argon);
            AddAssert("edits argon", () => screen.EditedSkin.Value.ID, () => Is.EqualTo(SkinInfo.ARGON_SKIN));
            AddAssert("argon style", () => screen.Style.Value, () => Is.EqualTo(WorkshopSkinStyle.Argon));
            AddAssert("current skin unchanged", () => skins.CurrentSkinInfo.Value.ID, () => Is.EqualTo(SkinInfo.CLASSIC_SKIN));
        }

        [Test]
        public void PickerOffersThreeKinds()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);

            AddAssert("three kind tabs", () => tintPicker().ChildrenOfType<OsuSpriteText>().Where(t => t.IsPresent)
                .Select(t => t.Text.ToString()).Where(t => Enum.GetNames<RitsuColourKind>().Contains(t)),
                () => Is.EqualTo(Enum.GetNames<RitsuColourKind>()));
            AddAssert("fixed shows one swatch", () => tintPicker().Stops.Count, () => Is.EqualTo(1));
            AddAssert("fixed hides type and source", () => !tintPicker().TypeDropdown.IsPresent && !tintPicker().SourceDropdown.IsPresent);
        }

        [Test]
        public void TrailOffersOnlyAlongObject()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);

            AddAssert("trail types", () => picker(nameof(SkinRetouches.CursorTrailColour)).TypeDropdown.Items,
                () => Is.EqualTo(new[] { RitsuGradientType.AlongObject }));
            AddAssert("tint types", () => tintPicker().TypeDropdown.Items,
                () => Is.EqualTo(new[] { RitsuGradientType.Linear, RitsuGradientType.Radial, RitsuGradientType.Conic }));
            AddStep("select sliders", () => screen.SelectedCategory.Value = WorkshopCategory.Sliders);
            AddAssert("track types", () => picker(nameof(SkinRetouches.SliderTrack)).TypeDropdown.Items,
                () => Is.EqualTo(new[] { RitsuGradientType.Linear, RitsuGradientType.Radial, RitsuGradientType.AlongObject }));
        }

        [Test]
        public void SwitchingKindKeepsTheFirstColour()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            setTint(Colour4.Red);

            AddStep("click gradient tab", () => click(tintPicker().ChildrenOfType<OsuSpriteText>().Single(t => t.Text.ToString() == "Gradient")));
            AddAssert("gradient written", () => screen.Draft.Value.CursorTint,
                () => Is.EqualTo(RitsuColour.Gradient(RitsuGradientType.Linear, 0, new Color4[] { Colour4.Red, Colour4.White })));
            AddStep("switch to dynamic", () => tintPicker().Kind.Value = RitsuColourKind.Dynamic);
            AddAssert("progression written with the same stops", () => screen.Draft.Value.CursorTint,
                () => Is.EqualTo(RitsuColour.Dynamic(RitsuColourSource.Progression, 0, new Color4[] { Colour4.Red, Colour4.White })));
            AddStep("switch back to fixed", () => tintPicker().Kind.Value = RitsuColourKind.Fixed);
            AddAssert("fixed red restored", () => screen.Draft.Value.CursorTint, () => Is.EqualTo(RitsuColour.Fixed(Colour4.Red)));
        }

        [Test]
        public void StopsStayBetweenTwoAndEight()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("switch tint to gradient", () => tintPicker().Kind.Value = RitsuColourKind.Gradient);

            AddRepeatStep("add stops", () => tintPicker().AddStopButton.TriggerClick(), RitsuColour.MAX_STOPS - RitsuColour.MIN_STOPS);
            AddAssert("eight stops and add disabled", () => tintPicker().Stops.Count == 8 && !tintPicker().AddStopButton.Enabled.Value);
            AddRepeatStep("right-click last stop", () => click(tintPicker().Stops.Last(), MouseButton.Right), RitsuColour.MAX_STOPS - RitsuColour.MIN_STOPS + 1);
            AddAssert("two stops remain", () => screen.Draft.Value.CursorTint?.Stops.Count, () => Is.EqualTo(2));
        }

        [Test]
        public void UntilFollowsTheSource()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("switch tint to dynamic", () => tintPicker().Kind.Value = RitsuColourKind.Dynamic);

            AddStep("select accuracy", () => tintPicker().SourceDropdown.Current.Value = RitsuColourSource.Accuracy);
            AddAssert("accuracy range and default", () =>
            {
                var slider = (BindableNumber<double>)tintPicker().UntilSlider.Current;
                return (slider.MinValue, slider.MaxValue, slider.Value, tintPicker().UntilSlider.IsPresent);
            }, () => Is.EqualTo((0.5, 0.99, 0.9, true)));
            AddStep("select misses", () => tintPicker().SourceDropdown.Current.Value = RitsuColourSource.Misses);
            AddAssert("misses range and default", () =>
            {
                var slider = (BindableNumber<double>)tintPicker().UntilSlider.Current;
                return (slider.MinValue, slider.MaxValue, slider.Value, tintPicker().UntilSlider.IsPresent);
            }, () => Is.EqualTo((1.0, 100.0, 10.0, true)));
            AddStep("select progression", () => tintPicker().SourceDropdown.Current.Value = RitsuColourSource.Progression);
            AddAssert("progression hides until", () => !tintPicker().UntilSlider.IsPresent);
        }

        [Test]
        public void AngleOnlyForAngledGradients()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("switch tint to gradient", () => tintPicker().Kind.Value = RitsuColourKind.Gradient);

            AddAssert("linear shows angle", () => tintPicker().AngleSlider.IsPresent);
            AddStep("select radial", () => tintPicker().TypeDropdown.Current.Value = RitsuGradientType.Radial);
            AddAssert("radial hides angle", () => !tintPicker().AngleSlider.IsPresent);
        }


        [Test]
        public void ConicOfferedOnShapesOnly()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddAssert("tint offers conic", () => tintPicker().TypeDropdown.Items, () => Does.Contain(RitsuGradientType.Conic));

            AddStep("select sliders", () => screen.SelectedCategory.Value = WorkshopCategory.Sliders);
            AddAssert("track excludes conic", () => picker(nameof(SkinRetouches.SliderTrack)).TypeDropdown.Items,
                () => Does.Not.Contain(RitsuGradientType.Conic));
        }

        [Test]
        public void RotationControlsFollowType()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddAssert("fixed hides rotation", () => !tintPicker().RotationDropdown.IsPresent);
            AddStep("switch tint to gradient", () => tintPicker().Kind.Value = RitsuColourKind.Gradient);

            AddAssert("linear shows rotation", () => tintPicker().RotationDropdown.IsPresent);
            AddStep("select conic", () => tintPicker().TypeDropdown.Current.Value = RitsuGradientType.Conic);
            AddAssert("conic shows rotation and angle", () => tintPicker().RotationDropdown.IsPresent && tintPicker().AngleSlider.IsPresent);
            AddStep("turn with the beat", () => tintPicker().RotationDropdown.Current.Value = "With the beat");
            AddAssert("rotation is set", () => screen.Draft.Value.CursorTint?.Rotation, () => Is.Not.Null);

            AddStep("select radial", () => tintPicker().TypeDropdown.Current.Value = RitsuGradientType.Radial);
            AddAssert("radial hides rotation", () => !tintPicker().RotationDropdown.IsPresent);
            AddAssert("radial clears rotation", () => screen.Draft.Value.CursorTint?.Rotation, () => Is.Null);

            AddStep("select sliders", () => screen.SelectedCategory.Value = WorkshopCategory.Sliders);
            AddStep("switch track to a linear gradient", () => picker(nameof(SkinRetouches.SliderTrack)).Kind.Value = RitsuColourKind.Gradient);
            AddAssert("linear track hides rotation", () => !picker(nameof(SkinRetouches.SliderTrack)).RotationDropdown.IsPresent);
        }

        [Test]
        public void RotationDriveWritesTheDraft()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("switch tint to gradient", () => tintPicker().Kind.Value = RitsuColourKind.Gradient);

            AddAssert("rotation choices", () => tintPicker().RotationDropdown.Items,
                () => Is.EqualTo(new[] { "None", "With the beat", "Free speed" }));
            AddAssert("none hides turns", () => !tintPicker().TurnsSlider.IsPresent);
            AddStep("turn with the beat", () => tintPicker().RotationDropdown.Current.Value = "With the beat");
            AddAssert("beat default", () => screen.Draft.Value.CursorTint?.Rotation,
                () => Is.EqualTo(new RitsuGradientRotation(RitsuRotationDrive.Beat, 0.25)));
            AddAssert("beat slider range and step", turnsSliderRange, () => Is.EqualTo((-1.0, 1.0, 0.05, true)));
            AddStep("turn at free speed", () => tintPicker().RotationDropdown.Current.Value = "Free speed");
            AddAssert("speed default", () => screen.Draft.Value.CursorTint?.Rotation,
                () => Is.EqualTo(new RitsuGradientRotation(RitsuRotationDrive.Speed, 0.5)));
            AddAssert("speed slider range and step", turnsSliderRange, () => Is.EqualTo((-2.0, 2.0, 0.05, true)));
            AddStep("set 1.5 turns per second", () => tintPicker().TurnsSlider.Current.Value = 1.5);
            AddAssert("speed turns written", () => screen.Draft.Value.CursorTint?.Rotation,
                () => Is.EqualTo(new RitsuGradientRotation(RitsuRotationDrive.Speed, 1.5)));
            AddStep("slide through 0", () => tintPicker().TurnsSlider.Current.Value = 0);
            AddAssert("0 turns kept as a rotation", () => screen.Draft.Value.CursorTint?.Rotation,
                () => Is.EqualTo(new RitsuGradientRotation(RitsuRotationDrive.Speed, 0)));
            AddAssert("slider still shown", () => tintPicker().TurnsSlider.IsPresent);
            AddStep("back to 1.5 turns per second", () => tintPicker().TurnsSlider.Current.Value = 1.5);

            AddStep("edit type, angle and stops", () =>
            {
                tintPicker().TypeDropdown.Current.Value = RitsuGradientType.Conic;
                tintPicker().AngleSlider.Current.Value = 90;
                tintPicker().AddStopButton.TriggerClick();
                tintPicker().Stops.Last().Current.Value = Colour4.Blue;
                click(tintPicker().Stops.Last(), MouseButton.Right);
            });
            AddAssert("gradient edits reached the draft",
                () => (screen.Draft.Value.CursorTint?.Type, screen.Draft.Value.CursorTint?.Angle, screen.Draft.Value.CursorTint?.Stops.Count),
                () => Is.EqualTo((RitsuGradientType.Conic, 90f, 2)));
            AddAssert("gradient edits preserve rotation", () => screen.Draft.Value.CursorTint?.Rotation,
                () => Is.EqualTo(new RitsuGradientRotation(RitsuRotationDrive.Speed, 1.5)));

            AddStep("turn off rotation", () => tintPicker().RotationDropdown.Current.Value = "None");
            AddAssert("none clears rotation", () => screen.Draft.Value.CursorTint?.Rotation, () => Is.Null);
        }

        [Test]
        public void GradientStopClickLeavesSimulate()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("set a dynamic colour and a gradient tint", () => editDraft(d =>
            {
                d.ApproachCircleColour = accuracyRedToBlue;
                d.CursorTint = RitsuColour.Gradient(RitsuGradientType.Linear, 0, new[] { Color4.Red, Color4.Blue });
            }));
            AddAssert("simulate is shown", () => screen.SimulateSlider.IsPresent);
            AddStep("simulate at 0.3", () => screen.SimulateSlider.Current.Value = 0.3);
            AddStep("click the last gradient stop", () => click(tintPicker().Stops.Last()));
            AddAssert("gradient stop opens its editor", () => screen.ChildrenOfType<OsuPopover>().Any(p => p.IsPresent));
            AddAssert("simulate stays at 0.3", () => screen.SimulateSlider.Current.Value, () => Is.EqualTo(0.3).Within(1e-9));
            AddStep("close the picker", () => InputManager.Key(Key.Escape));
        }

        [Test]
        public void ComboColourOpensThePicker()
        {
            loadWorkshop(() => classic);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddStep("set three combo colours", () => setComboPalette(Colour4.Red, Colour4.Blue, Colour4.Green));

            AddStep("click the second swatch", () => click(comboRow().Swatches[1]));
            AddAssert("picker shows the second colour", () => comboPicker().Stops.Single().Current.Value.ToHex(),
                () => Is.EqualTo(Colour4.Blue.ToHex()));
            AddStep("make the second colour dynamic", () => comboPicker().Kind.Value = RitsuColourKind.Dynamic);
            AddAssert("only the second colour changed", () => screen.Draft.Value.ComboColours?.Select(c => c.Kind),
                () => Is.EqualTo(new[] { RitsuColourKind.Fixed, RitsuColourKind.Dynamic, RitsuColourKind.Fixed }));
            AddAssert("other colours kept", () => screen.Draft.Value.ComboColours?.Select(c => c.Rest.ToHex()),
                () => Is.EqualTo(new[] { Colour4.Red.ToHex(), Colour4.Blue.ToHex(), Colour4.Green.ToHex() }));
        }

        [Test]
        public void ComboColoursStayBetweenOneAndEight()
        {
            loadWorkshop(() => classic);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddStep("set one combo colour", () => setComboPalette(Colour4.Red));

            AddRepeatStep("add combo colours", () => comboRow().AddColourButton.TriggerClick(), WorkshopComboColoursRow.MAX_COLOURS - 1);
            AddAssert("eight colours and add disabled", () => comboRow().Colours.Count == 8 && !comboRow().AddColourButton.Enabled.Value);
            AddRepeatStep("right-click last swatch", () => click(comboRow().Swatches.Last(), MouseButton.Right), WorkshopComboColoursRow.MAX_COLOURS);
            AddAssert("last colour cannot be removed", () => screen.Draft.Value.ComboColours, () => Is.EqualTo(new[] { RitsuColour.Fixed(Colour4.Red) }));
            AddStep("clear combo colours", () => comboRow().ResetButton.TriggerClick());
            AddAssert("draft palette cleared", () => screen.Draft.Value.ComboColours, () => Is.Null);
            AddAssert("skin palette restored", () => comboRow().Colours.Select(c => c.Rest.ToHex()),
                () => Is.EqualTo(screen.SettingsPanel.Defaults.Value.ComboColours!.Select(c => c.ToHex())));
        }

        [Test]
        public void UnchangedComboColoursKeepThePickerOpen()
        {
            WorkshopColourPicker openPicker = null!;
            Drawable openSwatch = null!;

            loadWorkshop(() => classic);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddStep("set two combo colours", () => setComboPalette(Colour4.Red, Colour4.Blue));
            AddStep("open the second colour", () => click(comboRow().Swatches[1]));
            AddStep("remember picker and swatch", () =>
            {
                openPicker = comboPicker();
                openSwatch = comboRow().Swatches[1];
            });
            AddStep("refresh with the same colours and a different circle scale", () =>
            {
                var draft = screen.Draft.Value.Clone();
                draft.CircleScale = 1.25f;
                screen.Draft.Value = draft;
            });
            AddAssert("same picker and swatch remain", () => ReferenceEquals(openPicker, comboPicker()) && ReferenceEquals(openSwatch, comboRow().Swatches[1]));
        }

        [Test]
        public void UnsetComboColoursShowSkinPalette()
        {
            loadWorkshop(() => classic);
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);

            AddAssert("skin defaults read", () => screen.SettingsPanel.Defaults.Value.ComboColours, () => Is.Not.Null.And.Not.Empty);
            AddUntilStep("palette shows the skin's colours", () => comboRow().Colours.Select(c => c.Rest.ToHex()),
                () => Is.EqualTo(screen.SettingsPanel.Defaults.Value.ComboColours!.Select(c => c.ToHex())));
            AddAssert("draft untouched", () => screen.Draft.Value.ComboColours, () => Is.Null);
            AddAssert("row not marked", () => !comboRow().IsSet);
            AddAssert("no unsaved changes", () => !screen.HasUnsavedChanges.Value);

            AddStep("add a colour", () => comboRow().AddColourButton.TriggerClick());
            AddStep("set the added colour to purple", () => comboPicker().Stops.Single().Current.Value = Colour4.Purple);
            AddAssert("draft holds the skin's colours plus the new one", () => screen.Draft.Value.ComboColours?.Select(colour => colour.Rest.ToHex()),
                () => Is.EqualTo(screen.SettingsPanel.Defaults.Value.ComboColours!.Select(c => c.ToHex()).Append(Colour4.Purple.ToHex())));
            AddUntilStep("row marked", () => comboRow().IsSet);
        }

        [Test]
        public void UnsetSliderColoursShowSkinValues()
        {
            loadWorkshop(() => classic);
            AddStep("select sliders", () => screen.SelectedCategory.Value = WorkshopCategory.Sliders);

            AddAssert("legacy border default known", () => screen.SettingsPanel.Defaults.Value.SliderBorder, () => Is.Not.Null);
            AddUntilStep("border control shows the skin's border", () => colourControl(nameof(SkinRetouches.SliderBorder)).Current.Value.ToHex(),
                () => Is.EqualTo(screen.SettingsPanel.Defaults.Value.SliderBorder!.Value.ToHex()));
            AddAssert("draft untouched", () => screen.Draft.Value.SliderBorder, () => Is.Null);
            AddAssert("no unsaved changes", () => !screen.HasUnsavedChanges.Value);
        }

        [Test]
        public void OpeningSkinListKeepsHeaderInPlace()
        {
            float headerY = 0;

            loadWorkshop(() => classic);
            AddStep("note header position", () => headerY = selectorHeader().ScreenSpaceDrawQuad.TopLeft.Y);
            AddStep("open the skin list", () =>
            {
                InputManager.MoveMouseTo(selectorHeader());
                InputManager.Click(MouseButton.Left);
            });
            AddUntilStep("menu open", () => selector().ChildrenOfType<Menu>().Any(m => m.State == MenuState.Open));
            AddAssert("header did not move", () => selectorHeader().ScreenSpaceDrawQuad.TopLeft.Y, () => Is.EqualTo(headerY).Within(0.5f));
        }

        [Test]
        public void SimulateShowsOnlyWithDynamicColours()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddAssert("hidden without dynamic colours", () => screen.SimulateSlider.Alpha, () => Is.EqualTo(0));
            AddStep("dynamic tint", () => editDraft(d => d.CursorTint = accuracyRedToBlue));
            AddAssert("shown", () => screen.SimulateSlider.Alpha, () => Is.EqualTo(1));
            AddStep("select sounds", () => screen.SelectedCategory.Value = WorkshopCategory.Sounds);
            AddAssert("hidden without a simulation", () => screen.SimulateSlider.Alpha, () => Is.EqualTo(0));
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("fixed tint", () => editDraft(d => d.CursorTint = RitsuColour.Fixed(Color4.Red)));
            AddAssert("hidden again", () => screen.SimulateSlider.Alpha, () => Is.EqualTo(0));
        }

        [Test]
        public void SimulateDrivesDynamicColours()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("dynamic tint", () => editDraft(d => d.CursorTint = accuracyRedToBlue));
            AddStep("simulate fully", () => screen.SimulateSlider.Current.Value = 1);
            AddUntilStep("simulated cursor blue", simulatedCursorColour, () => Is.EqualTo(Color4.Blue));
        }

        [Test]
        public void SimulateAtZeroLeavesRealSources()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("dynamic tint", () => editDraft(d => d.CursorTint = accuracyRedToBlue));
            // Autoplay keeps 100 % accuracy: the real source gives the first shade.
            AddUntilStep("cursor red at 100 %", simulatedCursorColour, () => Is.EqualTo(Color4.Red));
            AddStep("simulate fully", () => screen.SimulateSlider.Current.Value = 1);
            AddUntilStep("cursor blue", simulatedCursorColour, () => Is.EqualTo(Color4.Blue));
            AddStep("back to 0", () => screen.SimulateSlider.Current.Value = 0);
            AddUntilStep("cursor red again", simulatedCursorColour, () => Is.EqualTo(Color4.Red));
        }

        [Test]
        public void SimulateSurvivesASkinRebuild()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("dynamic tint", () => editDraft(d => d.CursorTint = accuracyRedToBlue));
            AddStep("simulate fully", () => screen.SimulateSlider.Current.Value = 1);
            AddUntilStep("cursor blue", simulatedCursorColour, () => Is.EqualTo(Color4.Blue));
            AddStep("change another retouch", () => editDraft(d => d.CursorScale = 1.5f));
            AddStep("select circles", () => screen.SelectedCategory.Value = WorkshopCategory.Circles);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddUntilStep("rebuilt cursor still blue", simulatedCursorColour, () => Is.EqualTo(Color4.Blue));
        }

        [Test]
        public void EnlargedViewFollowsSimulateAtZero()
        {
            loadWorkshop(() => classic);
            AddStep("select sliders", () => screen.SelectedCategory.Value = WorkshopCategory.Sliders);
            AddStep("dynamic combo colour over the progression", () => editDraft(d => d.ComboColours = new List<RitsuColour> { RitsuColour.Dynamic(RitsuColourSource.Progression, 0, new[] { Color4.Red, Color4.Blue }) }));
            AddStep("simulate fully", () => screen.SimulateSlider.Current.Value = 1);
            AddUntilStep("slider blue", () => simulatedSliderColour()?.R, () => Is.EqualTo(0).Within(0.02));
            AddUntilStep("slider held", () => screen.Simulation.Cells[WorkshopCategory.Sliders].Alpha, () => Is.EqualTo(1));
            AddStep("back to 0", () => screen.SimulateSlider.Current.Value = 0);
            // The slider is held a quarter of the way through the map, but a still frame's own progression means nothing: 0 is the first shade.
            AddUntilStep("slider red", () => simulatedSliderColour()?.B, () => Is.EqualTo(0).Within(0.02));
        }

        [Test]
        public void CursorViewPressesWithGameplayKeys()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("red at rest, blue pressed", () => editDraft(d =>
            {
                d.CursorTint = Colour4.Red.ToHex();
                d.CursorPressedColour = Colour4.Blue.ToHex();
            }));
            AddStep("hover the cursor view", () => InputManager.MoveMouseTo(screen.Simulation.Cells[WorkshopCategory.Cursor]));
            AddUntilStep("cursor at rest", simulatedCursorColour, () => Is.EqualTo(Color4.Red));
            AddStep("press an unbound key", () => InputManager.PressKey(Key.A));
            AddWaitStep("wait", 5);
            AddAssert("still at rest", simulatedCursorColour, () => Is.EqualTo(Color4.Red));
            AddStep("release it", () => InputManager.ReleaseKey(Key.A));
            // Z is the first osu! gameplay key by default.
            AddStep("press Z", () => InputManager.PressKey(Key.Z));
            AddUntilStep("cursor pressed", simulatedCursorColour, () => Is.EqualTo(Color4.Blue));
            AddStep("release Z", () => InputManager.ReleaseKey(Key.Z));
            AddUntilStep("cursor released", simulatedCursorColour, () => Is.EqualTo(Color4.Red));
            AddStep("press X", () => InputManager.PressKey(Key.X));
            AddUntilStep("pressed with X", simulatedCursorColour, () => Is.EqualTo(Color4.Blue));
            AddStep("release X", () => InputManager.ReleaseKey(Key.X));
            AddUntilStep("released again", simulatedCursorColour, () => Is.EqualTo(Color4.Red));
            AddStep("hold the left mouse button", () => InputManager.PressButton(MouseButton.Left));
            AddUntilStep("pressed with the mouse", simulatedCursorColour, () => Is.EqualTo(Color4.Blue));
            AddStep("release the mouse button", () => InputManager.ReleaseButton(MouseButton.Left));
        }

        [Test]
        public void PickingAColourShowsIt()
        {
            loadWorkshop(() => classic);
            AddStep("select cursor", () => screen.SelectedCategory.Value = WorkshopCategory.Cursor);
            AddStep("dynamic tint, three colours", () => editDraft(d => d.CursorTint = RitsuColour.Dynamic(RitsuColourSource.Progression, 0, new[] { Color4.Red, Color4.Lime, Color4.Blue })));
            AddUntilStep("three stops shown", () => tintPicker().Stops.Count, () => Is.EqualTo(3));
            AddStep("click the last colour", () => click(tintPicker().Stops[2]));
            AddAssert("simulate on the last colour", () => screen.SimulateSlider.Current.Value, () => Is.EqualTo(1));
            AddUntilStep("cursor blue", simulatedCursorColour, () => Is.EqualTo(Color4.Blue));
            AddStep("close the picker", () => InputManager.Key(Key.Escape));
            AddStep("click the middle colour", () => click(tintPicker().Stops[1]));
            AddAssert("simulate on the middle colour", () => screen.SimulateSlider.Current.Value, () => Is.EqualTo(0.5));
            AddUntilStep("cursor green", simulatedCursorColour, () => Is.EqualTo(Color4.Lime));
            AddStep("close the picker", () => InputManager.Key(Key.Escape));
            AddStep("click the first colour", () => click(tintPicker().Stops[0]));
            AddAssert("simulate on the first colour", () => screen.SimulateSlider.Current.Value, () => Is.EqualTo(0));
            AddUntilStep("cursor red", simulatedCursorColour, () => Is.EqualTo(Color4.Red));
        }

        private static readonly RitsuColour accuracyRedToBlue = RitsuColour.Dynamic(RitsuColourSource.Accuracy, 0.9, new[] { Color4.Red, Color4.Blue });

        private void editDraft(Action<SkinRetouches> change)
        {
            var draft = screen.Draft.Value.Clone();
            change(draft);
            screen.Draft.Value = draft;
        }

        private Color4? simulatedSliderColour()
            => screen.Simulation.Cells[WorkshopCategory.Sliders].ChildrenOfType<DrawableSlider>().FirstOrDefault()?.AccentColour.Value;

        private Color4? simulatedCursorColour()
            => (Colour4?)screen.Simulation.Cells[WorkshopCategory.Cursor].ChildrenOfType<LegacyCursor>().FirstOrDefault()?.ExpandTarget?.Colour;

        private void loadWorkshop(Func<Live<SkinInfo>> current)
        {
            AddStep("set current skin", () => skins.CurrentSkinInfo.Value = current());
            AddStep("open workshop", () => LoadScreen(screen = new SkinWorkshopScreen()));
            AddUntilStep("wait for workshop", () => screen.IsCurrentScreen() && screen.IsLoaded);
        }

        private WorkshopSettingRow row(string name) => screen.SettingsPanel.Rows.Single(r => r.SettingName == name);

        private WorkshopComboColoursRow comboRow() => (WorkshopComboColoursRow)row(nameof(SkinRetouches.ComboColours));

        private WorkshopColourPicker comboPicker() => comboRow().ChildrenOfType<WorkshopColourPicker>().Single();

        private void setComboPalette(params Colour4[] colours)
        {
            var draft = screen.Draft.Value.Clone();
            draft.ComboColours = colours.Select(c => RitsuColour.Fixed(c)).ToList();
            screen.Draft.Value = draft;
        }

        private SettingsColour.ColourControl colourControl(string name) => row(name).ChildrenOfType<SettingsColour.ColourControl>().Single();

        private (double Min, double Max, double Step, bool Visible) turnsSliderRange()
        {
            var slider = tintPicker().TurnsSlider;
            var current = (BindableNumber<double>)slider.Current;
            return (current.MinValue, current.MaxValue, current.Precision, slider.IsPresent);
        }

        private WorkshopColourPicker tintPicker() => picker(nameof(SkinRetouches.CursorTint));

        private WorkshopColourPicker picker(string name) => row(name).ChildrenOfType<WorkshopColourPicker>().Single();

        private void click(Drawable target, MouseButton button = MouseButton.Left)
        {
            InputManager.MoveMouseTo(target);
            InputManager.Click(button);
        }

        private DropdownHeader selectorHeader() => selector().ChildrenOfType<DropdownHeader>().Single();

        private ShearedDropdown<Live<SkinInfo>> selector() => screen.ChildrenOfType<ShearedDropdown<Live<SkinInfo>>>().Single();

        private void setTint(Colour4 colour) =>
            AddStep("set cursor tint", () => row(nameof(SkinRetouches.CursorTint)).ChildrenOfType<SettingsColour.ColourControl>().Single().Current.Value = colour);

        private void pressFooter(string text)
        {
            AddUntilStep($"{text} enabled", () => footerButton(text)?.Enabled.Value == true);
            AddStep($"press {text}", () => footerButton(text)!.TriggerClick());
        }

        private ScreenFooterButton? footerButton(string text)
            => ScreenFooter.ChildrenOfType<ScreenFooterButton>().FirstOrDefault(b => b.Text.ToString() == text);

        private static SkinRetouches withComboColours(SkinRetouches draft)
        {
            var copy = draft.Clone();
            copy.ComboColours = new() { "#ff0000" };
            return copy;
        }
    }
}
