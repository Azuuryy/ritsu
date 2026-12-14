// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Testing;
using osu.Game.Overlays.SkinEditor;
using osu.Game.Skinning;
using osu.Game.Skinning.Components;
using osuTK;
using osuTK.Input;

namespace osu.Game.Tests.Visual.SkinWorkshop
{
    /// <summary>
    /// Ritsu: the skin editor's layout tools hosted outside its window, over several containers at once (Skin Workshop interfaces, part 1).
    /// </summary>
    public partial class TestSceneLayoutEditorHost : OsuManualInputManagerTestScene
    {
        private TestHost host = null!;
        private TestTarget left = null!;
        private TestTarget right = null!;

        private BigBlackBox leftBox => left.Components.OfType<BigBlackBox>().Single();
        private BigBlackBox rightBox => right.Components.OfType<BigBlackBox>().Single();

        [SetUpSteps]
        public void SetUpSteps()
        {
            AddStep("create host", () =>
            {
                left = new TestTarget { RelativeSizeAxes = Axes.Both, Width = 0.5f };
                right = new TestTarget { RelativeSizeAxes = Axes.Both, Width = 0.5f, Anchor = Anchor.TopRight, Origin = Anchor.TopRight };

                Child = host = new TestHost
                {
                    RelativeSizeAxes = Axes.Both,
                    Children = new Drawable[]
                    {
                        left,
                        right,
                    }
                };

                left.Add(box());
                right.Add(box());
                host.Add(new SkinBlueprintContainer(left, right) { RelativeSizeAxes = Axes.Both });
            });
            AddUntilStep("blueprints loaded", () => host.ChildrenOfType<SkinBlueprint>().Count(), () => Is.EqualTo(2));
        }

        private static BigBlackBox box() => new BigBlackBox
        {
            Anchor = Anchor.Centre,
            Origin = Anchor.Centre,
            Size = new Vector2(100),
        };

        [Test]
        public void ClickSelectsInEitherContainer()
        {
            AddStep("click the left box", () =>
            {
                InputManager.MoveMouseTo(leftBox);
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("left box selected", () => host.SelectedComponents, () => Is.EqualTo(new[] { leftBox }));

            AddStep("click the right box", () =>
            {
                InputManager.MoveMouseTo(rightBox);
                InputManager.Click(MouseButton.Left);
            });
            AddAssert("right box selected", () => host.SelectedComponents, () => Is.EqualTo(new[] { rightBox }));
        }

        [Test]
        public void BoxSelectSpansBothContainers()
        {
            AddStep("drag a box over both", () =>
            {
                InputManager.MoveMouseTo(host.ToScreenSpace(new Vector2(5)));
                InputManager.PressButton(MouseButton.Left);
                InputManager.MoveMouseTo(host.ToScreenSpace(host.DrawSize - new Vector2(5)));
            });
            AddStep("release", () => InputManager.ReleaseButton(MouseButton.Left));
            AddAssert("both boxes selected", () => host.SelectedComponents.ToHashSet().SetEquals(new[] { leftBox, rightBox }));
        }

        [Test]
        public void DragMovesTheSelection()
        {
            Vector2 start = Vector2.Zero;

            AddStep("press on the right box", () =>
            {
                start = rightBox.Position;
                InputManager.MoveMouseTo(rightBox);
                InputManager.PressButton(MouseButton.Left);
            });
            AddStep("drag", () => InputManager.MoveMouseTo(rightBox.ScreenSpaceDrawQuad.Centre + new Vector2(60, 40)));
            AddStep("release", () => InputManager.ReleaseButton(MouseButton.Left));
            AddAssert("right box moved", () => rightBox.Position, () => Is.Not.EqualTo(start));
            AddAssert("left box did not move", () => leftBox.Position, () => Is.EqualTo(Vector2.Zero));
        }

        [Test]
        public void DeleteKeyCallsTheHost()
        {
            AddStep("select the left box", () =>
            {
                InputManager.MoveMouseTo(leftBox);
                InputManager.Click(MouseButton.Left);
            });
            AddStep("press delete", () => InputManager.Key(Key.Delete));
            AddAssert("host asked to delete the left box", () => host.Deleted.SingleOrDefault(), () => Is.EqualTo(new ISerialisableDrawable[] { leftBox }));
        }

        [Cached(typeof(ISkinLayoutEditor))]
        private partial class TestHost : Container, ISkinLayoutEditor
        {
            public BindableList<ISerialisableDrawable> SelectedComponents { get; } = new BindableList<ISerialisableDrawable>();

            public RitsuInterfaceEditSession? InterfaceSession => null;

            public readonly List<ISerialisableDrawable[]> Deleted = new List<ISerialisableDrawable[]>();

            public void DeleteItems(ISerialisableDrawable[] items) => Deleted.Add(items);

            public void BringSelectionToFront()
            {
            }

            public void SendSelectionToBack()
            {
            }
        }

        private partial class TestTarget : Container, ISerialisableDrawableContainer
        {
            private readonly BindableList<ISerialisableDrawable> components = new BindableList<ISerialisableDrawable>();

            public IBindableList<ISerialisableDrawable> Components => components;

            public void Reload()
            {
            }

            public void Add(ISerialisableDrawable drawable)
            {
                base.Add((Drawable)drawable);
                components.Add(drawable);
            }

            public void Remove(ISerialisableDrawable component, bool disposeImmediately)
            {
                base.Remove((Drawable)component, disposeImmediately);
                components.Remove(component);
            }
        }
    }
}
