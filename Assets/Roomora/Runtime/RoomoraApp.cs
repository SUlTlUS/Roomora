using UnityEngine;

namespace Roomora
{
    [DefaultExecutionOrder(-50)]
    public sealed class RoomoraApp : MonoBehaviour
    {
        public RoomoraEditorController controller;

        private void Awake()
        {
            EnsureController();
        }

        private void EnsureController()
        {
            if (controller == null)
            {
                controller = GetComponent<RoomoraEditorController>();
            }

            if (controller == null)
            {
                controller = gameObject.AddComponent<RoomoraEditorController>();
            }

            if (controller.builder == null)
            {
                controller.builder = GetComponent<RoomoraBuilder>();
                if (controller.builder == null)
                {
                    controller.builder = gameObject.AddComponent<RoomoraBuilder>();
                }
            }

            if (controller.ambienceController == null)
            {
                controller.ambienceController = GetComponent<RoomoraAmbienceController>();
                if (controller.ambienceController == null)
                {
                    controller.ambienceController = gameObject.AddComponent<RoomoraAmbienceController>();
                }
            }
        }
    }
}
