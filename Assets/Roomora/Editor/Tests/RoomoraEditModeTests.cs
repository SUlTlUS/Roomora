using NUnit.Framework;
using Roomora;
using UnityEngine;

namespace Roomora.Editor.Tests
{
    public sealed class RoomoraEditModeTests
    {
        [Test]
        public void LayoutJsonRoundTrips()
        {
            var layout = RoomLayoutData.CreateDefault();
            var json = JsonUtility.ToJson(layout, true);
            var copy = JsonUtility.FromJson<RoomLayoutData>(json);

            Assert.AreEqual(layout.roomWidth, copy.roomWidth);
            Assert.AreEqual(layout.openings.Count, copy.openings.Count);
            Assert.AreEqual(layout.furniture.Count, copy.furniture.Count);
            Assert.AreEqual(layout.furniture[0].kind, copy.furniture[0].kind);
        }

        [Test]
        public void OpeningValidationRejectsOverlap()
        {
            var layout = RoomLayoutData.CreateDefault();
            var existing = new RoomOpeningData
            {
                id = "window_a",
                kind = OpeningKind.Window,
                wall = WallSide.North,
                center = 0f,
                width = 1.2f,
                height = 1f,
                sillHeight = 0.8f
            };
            var overlapping = new RoomOpeningData
            {
                id = "window_b",
                kind = OpeningKind.Window,
                wall = WallSide.North,
                center = 0.2f,
                width = 1.2f,
                height = 1f,
                sillHeight = 0.8f
            };
            layout.openings.Clear();
            layout.openings.Add(existing);

            Assert.IsFalse(RoomoraValidation.IsOpeningValid(overlapping, layout, layout.openings));
        }

        [Test]
        public void BuilderCreatesWallSegmentsAroundOpenings()
        {
            var root = new GameObject("RoomoraBuilderTest");
            try
            {
                var builder = root.AddComponent<RoomoraBuilder>();
                builder.preferImportedNightRoom = false;
                var layout = RoomLayoutData.CreateDefault();
                builder.Build(layout);

                Assert.Greater(builder.contentRoot.childCount, layout.furniture.Count);
                Assert.IsTrue(builder.OpeningTransforms.ContainsKey(layout.openings[0].id));
                Assert.IsTrue(builder.FurnitureTransforms.ContainsKey(layout.furniture[0].id));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
