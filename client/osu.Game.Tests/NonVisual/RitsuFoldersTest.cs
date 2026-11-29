// Copyright (c) 2026 Ritsu contributors. Licensed under the MIT Licence.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using osu.Framework.Platform;
using osu.Game.Library;

namespace osu.Game.Tests.NonVisual
{
    [TestFixture]
    public class RitsuFoldersTest
    {
        private static readonly Guid collection = Guid.NewGuid();
        private static readonly Guid reading = Guid.NewGuid();
        private static readonly Guid lowAr = Guid.NewGuid();
        private static readonly Guid ar8 = Guid.NewGuid();
        private static readonly Guid streams = Guid.NewGuid();

        private static List<RitsuSubgroup> tree() => new List<RitsuSubgroup>
        {
            new RitsuSubgroup(reading, collection, "Reading", new[] { "a" }),
            new RitsuSubgroup(lowAr, collection, "Low AR", new[] { "b" }, reading),
            new RitsuSubgroup(ar8, collection, "AR 8", new[] { "c", "a" }, lowAr),
            new RitsuSubgroup(streams, collection, "Streams", new[] { "d" }),
        };

        [Test]
        public void TestPathsChildrenAndContent()
        {
            var folders = tree();
            Assert.That(RitsuFolders.Path(folders, ar8).Select(f => f.Name), Is.EqualTo(new[] { "Reading", "Low AR", "AR 8" }));
            Assert.That(RitsuFolders.Children(folders, collection, null).Select(f => f.Name), Is.EqualTo(new[] { "Reading", "Streams" }));
            Assert.That(RitsuFolders.Hashes(folders, reading, false), Is.EquivalentTo(new[] { "a" }));
            Assert.That(RitsuFolders.Hashes(folders, reading, true), Is.EquivalentTo(new[] { "a", "b", "c" }));
        }

        [Test]
        public void TestFoldersWithoutParentStayAtTheTop()
        {
            // folders saved before nesting have no parent, and a missing parent is treated the same way.
            var folders = tree();
            folders.Add(new RitsuSubgroup(Guid.NewGuid(), collection, "Orphan", Array.Empty<string>(), Guid.NewGuid()));
            Assert.That(RitsuFolders.Children(folders, collection, null).Select(f => f.Name), Is.EqualTo(new[] { "Orphan", "Reading", "Streams" }));
        }

        [Test]
        public void TestDifficultiesMayAppearInSeveralFoldersByDefault()
        {
            var folders = tree();
            RitsuFolders.Add(folders, new HashSet<Guid>(), streams, new[] { "c" });
            Assert.That(folders.Single(f => f.Id == ar8).Hashes, Does.Contain("c"));
            Assert.That(folders.Single(f => f.Id == streams).Hashes, Does.Contain("c"));
        }

        [Test]
        public void TestExclusiveFolderKeepsTheLatestPlacement()
        {
            var folders = tree();
            RitsuFolders.Add(folders, new HashSet<Guid> { reading }, lowAr, new[] { "a" });

            Assert.That(folders.Single(f => f.Id == lowAr).Hashes, Does.Contain("a"));
            Assert.That(folders.Single(f => f.Id == reading).Hashes, Does.Not.Contain("a"));
            Assert.That(folders.Single(f => f.Id == ar8).Hashes, Does.Not.Contain("a"));
            Assert.That(folders.Single(f => f.Id == streams).Hashes, Is.EqualTo(new[] { "d" }), "folders outside the exclusive branch are untouched");
        }

        [Test]
        public void TestExclusiveCollectionCoversEveryFolder()
        {
            var folders = tree();
            Assert.That(RitsuFolders.Duplicates(folders, collection), Is.EqualTo(1), "\"a\" is in Reading and AR 8");
            RitsuFolders.Add(folders, new HashSet<Guid>(), streams, new[] { "b" });
            Assert.That(RitsuFolders.Duplicates(folders, collection), Is.EqualTo(2));

            RitsuFolders.Add(folders, new HashSet<Guid> { collection }, streams, new[] { "c" });
            Assert.That(folders.Single(f => f.Id == ar8).Hashes, Is.EqualTo(new[] { "a" }));
        }

        [Test]
        public void TestMovesCannotCreateCycles()
        {
            var folders = tree();
            Assert.That(RitsuFolders.CanMove(folders, reading, ar8), Is.False);
            Assert.That(RitsuFolders.CanMove(folders, reading, reading), Is.False);
            Assert.That(RitsuFolders.CanMove(folders, ar8, streams), Is.True);
            Assert.That(RitsuFolders.CanMove(folders, ar8, null), Is.True);
        }

        [Test]
        public void TestDeleteMovesContentUpOrRemovesTheBranch()
        {
            var kept = RitsuFolders.Delete(tree(), lowAr, true);
            Assert.That(kept.Select(f => f.Id), Is.EquivalentTo(new[] { reading, ar8, streams }));
            Assert.That(kept.Single(f => f.Id == ar8).ParentId, Is.EqualTo(reading));
            Assert.That(kept.Single(f => f.Id == reading).Hashes, Is.EquivalentTo(new[] { "a", "b" }));

            var removed = RitsuFolders.Delete(tree(), lowAr, false);
            Assert.That(removed.Select(f => f.Id), Is.EquivalentTo(new[] { reading, streams }));
        }

        [Test]
        public void TestLibraryReadsFlatSubgroupsAndPersistsNesting()
        {
            string path = Path.Combine(Path.GetTempPath(), $"ritsu-folders-{Guid.NewGuid():N}");
            try
            {
                var storage = new NativeStorage(path);
                Directory.CreateDirectory(Path.Combine(path, "ritsu"));
                File.WriteAllText(Path.Combine(path, "ritsu", "library.json"),
                    $"{{\"Subgroups\":[{{\"Id\":\"{reading}\",\"CollectionId\":\"{collection}\",\"Name\":\"Reading\",\"Hashes\":[\"a\"]}}]}}");

                var library = new RitsuLibrary(storage);
                Assert.That(library.Subgroups.Single().ParentId, Is.Null);

                library.SaveSubgroup(new RitsuSubgroup(lowAr, collection, "Low AR", Array.Empty<string>(), reading));
                library.SetExclusive(reading, true);
                library.AddToSubgroup(lowAr, new[] { "a" });

                var reloaded = new RitsuLibrary(storage);
                Assert.That(reloaded.Subgroups.Single(f => f.Id == lowAr).ParentId, Is.EqualTo(reading));
                Assert.That(reloaded.Subgroups.Single(f => f.Id == lowAr).Hashes, Is.EqualTo(new[] { "a" }));
                Assert.That(reloaded.Subgroups.Single(f => f.Id == reading).Hashes, Is.Empty);

                reloaded.DeleteSubgroup(reading);
                Assert.That(reloaded.Subgroups, Is.Empty);
                Assert.That(reloaded.ExclusiveFolders, Is.Empty);
            }
            finally
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, true);
            }
        }
    }
}
