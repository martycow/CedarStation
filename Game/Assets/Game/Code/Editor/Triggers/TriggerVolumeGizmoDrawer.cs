#if UNITY_EDITOR
using Game.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    /// <summary>
    /// Scene view gizmos for <see cref="TriggerVolume"/>: a shape in the state color, a label,
    /// a flash after the volume fires, and lines to the objects that the sequence changes.
    /// </summary>
    internal static class TriggerVolumeGizmoDrawer
    {
        private const float IdleFillAlpha = 0.08f;
        private const float SelectedFillAlpha = 0.18f;
        private const float FlashFillAlpha = 0.5f;
        private const float FlashSeconds = 0.5f;
        private const float LabelOffset = 0.2f;
        private const float TargetMarkerRadius = 0.15f;

        internal static Color GetStateColor(TriggerStateType state)
        {
            return state switch
            {
                TriggerStateType.Armed => CedarEditorUtils.ColorLive,
                TriggerStateType.Blocked => CedarEditorUtils.ColorWarning,
                TriggerStateType.Running => CedarEditorUtils.ColorDevice,
                TriggerStateType.Spent => new Color(0.5f, 0.5f, 0.5f),
                TriggerStateType.Disabled => CedarEditorUtils.ColorOffline,
                _ => CedarEditorUtils.ColorSingleton
            };
        }

        [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Pickable)]
        private static void DrawVolumeGizmo(TriggerVolume volume, GizmoType gizmoType)
        {
            var volumeCollider = volume.GetComponent<Collider>();
            if (volumeCollider == null)
                return;

            var isSelected = (gizmoType & GizmoType.Selected) != 0;
            var color = GetStateColor(volume.State);
            var fillAlpha = isSelected ? SelectedFillAlpha : IdleFillAlpha;

            if (Application.isPlaying && volume.HasFired && Time.time - volume.LastFireTime < FlashSeconds)
                fillAlpha = FlashFillAlpha;

            DrawShape(volume.transform, volumeCollider, color, fillAlpha);

            var bounds = volumeCollider.bounds;
            var labelPosition = bounds.center + Vector3.up * (bounds.extents.y + LabelOffset);
            var label = Application.isPlaying
                ? $"{volume.TriggerID}  [{volume.State}]"
                : $"{volume.TriggerID}  ({volume.Activation})";

            Handles.color = color;
            Handles.Label(labelPosition, label);

            if (isSelected)
                DrawTargetLines(volume, bounds.center, color);
        }

        private static void DrawShape(Transform transform, Collider volumeCollider, Color color, float fillAlpha)
        {
            var fillColor = new Color(color.r, color.g, color.b, fillAlpha);

            Gizmos.matrix = transform.localToWorldMatrix;
            switch (volumeCollider)
            {
                case BoxCollider box:
                    Gizmos.color = fillColor;
                    Gizmos.DrawCube(box.center, box.size);
                    Gizmos.color = color;
                    Gizmos.DrawWireCube(box.center, box.size);
                    break;

                case SphereCollider sphere:
                    Gizmos.color = fillColor;
                    Gizmos.DrawSphere(sphere.center, sphere.radius);
                    Gizmos.color = color;
                    Gizmos.DrawWireSphere(sphere.center, sphere.radius);
                    break;

                default:
                    Gizmos.matrix = Matrix4x4.identity;
                    Gizmos.color = color;
                    Gizmos.DrawWireCube(volumeCollider.bounds.center, volumeCollider.bounds.size);
                    break;
            }

            Gizmos.matrix = Matrix4x4.identity;
        }

        private static void DrawTargetLines(TriggerVolume volume, Vector3 origin, Color color)
        {
            Gizmos.color = color;

            foreach (var step in volume.Steps)
            {
                if (step == null)
                    continue;

                foreach (var target in step.Targets)
                {
                    if (!TryGetPosition(target, out var targetPosition))
                        continue;

                    Gizmos.DrawLine(origin, targetPosition);
                    Gizmos.DrawWireSphere(targetPosition, TargetMarkerRadius);
                }
            }
        }

        private static bool TryGetPosition(Object target, out Vector3 position)
        {
            position = default;

            if (target == null)
                return false;

            if (target is Component component)
            {
                position = component.transform.position;
                return true;
            }

            if (target is GameObject gameObject)
            {
                position = gameObject.transform.position;
                return true;
            }

            return false;
        }
    }
}
#endif
