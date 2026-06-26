using UnityEngine;

namespace Roomora
{
    public enum RoomoraEditableCategory
    {
        Furniture,
        Opening
    }

    public sealed class RoomoraEditable : MonoBehaviour
    {
        public string id;
        public RoomoraEditableCategory category;
        public FurnitureKind furnitureKind;
        public OpeningKind openingKind;
    }
}
