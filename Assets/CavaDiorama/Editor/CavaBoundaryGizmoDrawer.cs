using UnityEditor;
using UnityEngine;

namespace CavaDiorama.Editor
{
    /// <summary>
    /// Dibuja una guía visual semitransparente en la vista Scene para todos los BoxCollider
    /// dentro de Diorama_Cava/09_Limites (sin agregar MeshRenderer ni afectar el Game View / Play Mode).
    /// Se actualiza en tiempo real al mover, rotar o escalar los límites.
    /// </summary>
    public static class CavaBoundaryGizmoDrawer
    {
        [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Active | GizmoType.Pickable)]
        private static void DrawBoundaryBoxGizmo(BoxCollider box, GizmoType gizmoType)
        {
            if (box == null || box.transform.parent == null)
                return;

            if (box.transform.parent.name != "09_Limites")
                return;

            bool isSelected = (gizmoType & (GizmoType.Selected | GizmoType.Active)) != 0;

            Matrix4x4 prevMatrix = Gizmos.matrix;
            Color prevColor = Gizmos.color;

            Gizmos.matrix = box.transform.localToWorldMatrix;

            // Relleno semitransparente naranja/ámbar para ubicar fácilmente el plano de bloqueo
            Gizmos.color = isSelected
                ? new Color(1.0f, 0.55f, 0.08f, 0.36f)
                : new Color(1.0f, 0.45f, 0.10f, 0.18f);
            Gizmos.DrawCube(box.center, box.size);

            // Contorno nítido de bordes
            Gizmos.color = isSelected
                ? new Color(1.0f, 0.85f, 0.20f, 1.0f)
                : new Color(1.0f, 0.58f, 0.12f, 0.90f);
            Gizmos.DrawWireCube(box.center, box.size);

            Gizmos.matrix = prevMatrix;
            Gizmos.color = prevColor;

            // Etiqueta legible arriba del borde superior del límite en Scene View
            Vector3 labelWorldPos = box.transform.TransformPoint(box.center + new Vector3(0f, box.size.y * 0.5f + 0.15f, 0f));
            GUIStyle style = new GUIStyle(EditorStyles.boldLabel);
            style.normal.textColor = isSelected ? new Color(1f, 0.92f, 0.35f) : new Color(1f, 0.72f, 0.30f);
            style.alignment = TextAnchor.MiddleCenter;
            Handles.Label(labelWorldPos, box.name, style);
        }
    }
}
