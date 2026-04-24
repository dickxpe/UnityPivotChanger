using System.IO;
using UnityEditor;
using UnityEngine;

public class PivotChanger : EditorWindow
{
    private bool previousToolsHidden;
    private bool restrictToBounds = false;
    private int selectedMeshInstanceId;
    private Vector3 pivotPosition;

    [MenuItem("Tools/Pivot Changer")]
    private static void OpenWindow()
    {
        GetWindow<PivotChanger>("Pivot Changer");
    }

    [MenuItem("GameObject/Change Pivot", false, 49)]
    private static void OpenWindowFromGameObjectContext()
    {
        GetWindow<PivotChanger>("Pivot Changer");
    }

    [MenuItem("GameObject/Change Pivot", true)]
    private static bool ValidateOpenWindowFromGameObjectContext()
    {
        GameObject selectedObject = Selection.activeGameObject;
        return selectedObject != null && TryGetMeshTarget(selectedObject, out _, out _);
    }

    private void OnEnable()
    {
        previousToolsHidden = Tools.hidden;
        Tools.hidden = true;
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private void OnDisable()
    {
        Tools.hidden = previousToolsHidden;
        SceneView.duringSceneGui -= OnSceneGUI;
    }

    private void OnSelectionChange()
    {
        Repaint();
        SceneView.RepaintAll();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Selected Object", EditorStyles.boldLabel);

        GameObject selectedObject = Selection.activeGameObject;
        if (selectedObject == null)
        {
            EditorGUILayout.HelpBox("Select a GameObject with a MeshFilter or SkinnedMeshRenderer.", MessageType.Info);
            return;
        }


        if (!TryGetMeshTarget(selectedObject, out Mesh sourceMesh, out Object targetComponent))
        {
            EditorGUILayout.HelpBox("The selected GameObject does not contain an editable mesh component.", MessageType.Warning);
            return;
        }

        if (selectedMeshInstanceId != sourceMesh.GetInstanceID())
        {
            selectedMeshInstanceId = sourceMesh.GetInstanceID();
            pivotPosition = Vector3.zero;
        }

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.ObjectField("Source Mesh", sourceMesh, typeof(Mesh), false);
        }

        EditorGUI.BeginChangeCheck();
        Vector3 newPivotPosition = EditorGUILayout.Vector3Field("Pivot Position", pivotPosition);
        if (EditorGUI.EndChangeCheck())
        {
            pivotPosition = restrictToBounds ? ClampToBounds(newPivotPosition, sourceMesh.bounds) : newPivotPosition;
            SceneView.RepaintAll();
        }

        restrictToBounds = EditorGUILayout.Toggle("Restrict To Bounds", restrictToBounds);
        if (restrictToBounds)
        {
            pivotPosition = ClampToBounds(pivotPosition, sourceMesh.bounds);
        }

        EditorGUILayout.HelpBox("Drag the Scene view handle to place the pivot visually, or edit the values here directly.", MessageType.None);

        EditorGUILayout.Space();

        using (new EditorGUI.DisabledScope(!sourceMesh.isReadable))
        {
            if (GUILayout.Button("Center pivot position to mesh bounds center"))
            {
                pivotPosition = sourceMesh.bounds.center;
                Repaint();
                SceneView.RepaintAll();
            }

            if (GUILayout.Button("Save Mesh with new pivot"))
            {
                SavePivot(selectedObject, sourceMesh, pivotPosition, "Save Mesh with new pivot");
            }
        }

        if (!sourceMesh.isReadable)
        {
            EditorGUILayout.HelpBox(
                "This mesh is not readable. Enable Read/Write on the mesh import settings before running the pivot change.",
                MessageType.Error);
        }
    }

    private void OnSceneGUI(SceneView sceneView)
    {
        GameObject selectedObject = Selection.activeGameObject;
        if (selectedObject == null)
        {
            return;
        }

        if (!TryGetMeshTarget(selectedObject, out Mesh sourceMesh, out _))
        {
            return;
        }

        if (selectedMeshInstanceId != sourceMesh.GetInstanceID())
        {
            selectedMeshInstanceId = sourceMesh.GetInstanceID();
            pivotPosition = Vector3.zero;
        }

        Transform selectedTransform = selectedObject.transform;
        DrawMeshBounds(sourceMesh.bounds, selectedTransform.localToWorldMatrix);

        Vector3 worldPivotPosition = selectedTransform.TransformPoint(pivotPosition);

        Handles.color = new Color(1f, 0.6f, 0.1f, 1f);
        float handleSize = HandleUtility.GetHandleSize(worldPivotPosition) * 0.15f;

        EditorGUI.BeginChangeCheck();
        Vector3 newWorldPivotPosition = Handles.PositionHandle(worldPivotPosition, selectedTransform.rotation);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(this, "Move Pivot Handle");
            Vector3 newLocalPivotPosition = selectedTransform.InverseTransformPoint(newWorldPivotPosition);
            pivotPosition = restrictToBounds ? ClampToBounds(newLocalPivotPosition, sourceMesh.bounds) : newLocalPivotPosition;
            Repaint();
        }

        Handles.SphereHandleCap(0, worldPivotPosition, Quaternion.identity, handleSize, EventType.Repaint);
        Handles.Label(worldPivotPosition + Vector3.up * handleSize, "Pivot");
        sceneView.Repaint();
    }

    private static void DrawMeshBounds(Bounds bounds, Matrix4x4 localToWorldMatrix)
    {
        Vector3 center = bounds.center;
        Vector3 extents = bounds.extents;

        Vector3[] corners =
        {
            localToWorldMatrix.MultiplyPoint3x4(center + new Vector3(-extents.x, -extents.y, -extents.z)),
            localToWorldMatrix.MultiplyPoint3x4(center + new Vector3(extents.x, -extents.y, -extents.z)),
            localToWorldMatrix.MultiplyPoint3x4(center + new Vector3(extents.x, extents.y, -extents.z)),
            localToWorldMatrix.MultiplyPoint3x4(center + new Vector3(-extents.x, extents.y, -extents.z)),
            localToWorldMatrix.MultiplyPoint3x4(center + new Vector3(-extents.x, -extents.y, extents.z)),
            localToWorldMatrix.MultiplyPoint3x4(center + new Vector3(extents.x, -extents.y, extents.z)),
            localToWorldMatrix.MultiplyPoint3x4(center + new Vector3(extents.x, extents.y, extents.z)),
            localToWorldMatrix.MultiplyPoint3x4(center + new Vector3(-extents.x, extents.y, extents.z))
        };

        Color fillColor = new Color(0.15f, 0.75f, 1f, 0.12f);
        Color outlineColor = new Color(0.15f, 0.75f, 1f, 0.95f);

        Handles.DrawSolidRectangleWithOutline(new[] { corners[0], corners[1], corners[2], corners[3] }, fillColor, outlineColor);
        Handles.DrawSolidRectangleWithOutline(new[] { corners[4], corners[5], corners[6], corners[7] }, fillColor, outlineColor);
        Handles.DrawSolidRectangleWithOutline(new[] { corners[0], corners[1], corners[5], corners[4] }, fillColor, outlineColor);
        Handles.DrawSolidRectangleWithOutline(new[] { corners[2], corners[3], corners[7], corners[6] }, fillColor, outlineColor);
        Handles.DrawSolidRectangleWithOutline(new[] { corners[1], corners[2], corners[6], corners[5] }, fillColor, outlineColor);
        Handles.DrawSolidRectangleWithOutline(new[] { corners[3], corners[0], corners[4], corners[7] }, fillColor, outlineColor);
    }

    private static Vector3 ClampToBounds(Vector3 point, Bounds bounds)
    {
        Vector3 min = bounds.min;
        Vector3 max = bounds.max;

        return new Vector3(
            Mathf.Clamp(point.x, min.x, max.x),
            Mathf.Clamp(point.y, min.y, max.y),
            Mathf.Clamp(point.z, min.z, max.z));
    }

    private static bool TryGetMeshTarget(GameObject selectedObject, out Mesh sourceMesh, out Object targetComponent)
    {
        MeshFilter meshFilter = selectedObject.GetComponent<MeshFilter>();
        if (meshFilter != null && meshFilter.sharedMesh != null)
        {
            sourceMesh = meshFilter.sharedMesh;
            targetComponent = meshFilter;
            return true;
        }

        SkinnedMeshRenderer skinnedMeshRenderer = selectedObject.GetComponent<SkinnedMeshRenderer>();
        if (skinnedMeshRenderer != null && skinnedMeshRenderer.sharedMesh != null)
        {
            sourceMesh = skinnedMeshRenderer.sharedMesh;
            targetComponent = skinnedMeshRenderer;
            return true;
        }

        sourceMesh = null;
        targetComponent = null;
        return false;
    }

    private void SavePivot(GameObject selectedObject, Mesh sourceMesh, Vector3 pivotOffset, string undoLabel)
    {
        Mesh centeredMesh = Object.Instantiate(sourceMesh);
        centeredMesh.name = sourceMesh.name + "_Pivot";

        Vector3[] vertices = centeredMesh.vertices;
        for (int index = 0; index < vertices.Length; index++)
        {
            vertices[index] -= pivotOffset;
        }

        centeredMesh.vertices = vertices;
        centeredMesh.RecalculateBounds();

        string assetPath = EditorUtility.SaveFilePanelInProject(
            "Save Pivot Mesh",
            centeredMesh.name,
            "asset",
            "Choose where to save the pivot-adjusted mesh.");

        if (string.IsNullOrEmpty(assetPath))
        {
            DestroyImmediate(centeredMesh);
            return;
        }

        Mesh existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existingMesh != null)
        {
            bool shouldReplace = EditorUtility.DisplayDialog(
                "Replace Existing Mesh",
                "A mesh asset already exists at this location. Replace it?",
                "Replace",
                "Cancel");

            if (!shouldReplace)
            {
                DestroyImmediate(centeredMesh);
                return;
            }

            AssetDatabase.DeleteAsset(assetPath);
        }

        AssetDatabase.CreateAsset(centeredMesh, assetPath);
        AssetDatabase.SaveAssets();

        Undo.RecordObject(selectedObject.transform, undoLabel);
        ApplyMeshToObject(selectedObject, centeredMesh);
        selectedObject.transform.localPosition += selectedObject.transform.localRotation * Vector3.Scale(selectedObject.transform.localScale, pivotOffset);

        EditorUtility.SetDirty(selectedObject);
        EditorGUIUtility.PingObject(centeredMesh);
        Selection.activeGameObject = selectedObject;

        selectedMeshInstanceId = centeredMesh.GetInstanceID();
        pivotPosition = Vector3.zero;
        Repaint();
        SceneView.RepaintAll();
    }

    private static void ApplyMeshToObject(GameObject selectedObject, Mesh newMesh)
    {
        MeshFilter meshFilter = selectedObject.GetComponent<MeshFilter>();
        if (meshFilter != null)
        {
            Undo.RecordObject(meshFilter, "Center Mesh Pivot");
            meshFilter.sharedMesh = newMesh;
        }

        SkinnedMeshRenderer skinnedMeshRenderer = selectedObject.GetComponent<SkinnedMeshRenderer>();
        if (skinnedMeshRenderer != null)
        {
            Undo.RecordObject(skinnedMeshRenderer, "Center Mesh Pivot");
            skinnedMeshRenderer.sharedMesh = newMesh;
        }

        MeshCollider meshCollider = selectedObject.GetComponent<MeshCollider>();
        if (meshCollider != null)
        {
            Undo.RecordObject(meshCollider, "Center Mesh Pivot");
            meshCollider.sharedMesh = newMesh;
        }
    }
}
