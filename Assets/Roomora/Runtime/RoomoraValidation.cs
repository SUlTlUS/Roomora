using System.Collections.Generic;
using UnityEngine;

namespace Roomora
{
    public static class RoomoraValidation
    {
        public const float GridSize = 0.1f;
        public const float RotationStep = 15f;

        public static Vector3 SnapFloorPosition(Vector3 position, RoomLayoutData layout)
        {
            var halfWidth = layout.roomWidth * 0.5f - 0.35f;
            var halfDepth = layout.roomDepth * 0.5f - 0.35f;
            position.x = Mathf.Clamp(Snap(position.x, GridSize), -halfWidth, halfWidth);
            position.y = 0f;
            position.z = Mathf.Clamp(Snap(position.z, GridSize), -halfDepth, halfDepth);
            return position;
        }

        public static float SnapYaw(float yaw)
        {
            return Mathf.Repeat(Mathf.Round(yaw / RotationStep) * RotationStep, 360f);
        }

        public static float ClampOpeningCenter(RoomOpeningData opening, RoomLayoutData layout)
        {
            var length = GetWallLength(opening.wall, layout);
            var margin = 0.2f + opening.width * 0.5f;
            return Mathf.Clamp(Snap(opening.center, GridSize), -length * 0.5f + margin, length * 0.5f - margin);
        }

        public static bool IsOpeningValid(RoomOpeningData opening, RoomLayoutData layout, IReadOnlyList<RoomOpeningData> existing)
        {
            if (opening.width <= 0.2f || opening.height <= 0.2f)
            {
                return false;
            }

            var length = GetWallLength(opening.wall, layout);
            if (opening.Min < -length * 0.5f + 0.08f || opening.Max > length * 0.5f - 0.08f)
            {
                return false;
            }

            if (opening.Bottom < -0.01f || opening.Top > layout.roomHeight - 0.08f)
            {
                return false;
            }

            for (var i = 0; i < existing.Count; i++)
            {
                var other = existing[i];
                if (other == opening || other.id == opening.id || other.wall != opening.wall)
                {
                    continue;
                }

                var horizontalOverlap = opening.Min < other.Max + 0.12f && opening.Max > other.Min - 0.12f;
                var verticalOverlap = opening.Bottom < other.Top + 0.08f && opening.Top > other.Bottom - 0.08f;
                if (horizontalOverlap && verticalOverlap)
                {
                    return false;
                }
            }

            return true;
        }

        public static float GetWallLength(WallSide side, RoomLayoutData layout)
        {
            return side == WallSide.North || side == WallSide.South ? layout.roomWidth : layout.roomDepth;
        }

        private static float Snap(float value, float step)
        {
            return Mathf.Round(value / step) * step;
        }
    }
}
