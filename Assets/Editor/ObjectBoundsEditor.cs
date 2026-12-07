using Alchemy.Editor;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

[CustomEditor(typeof(ObjectBounds))]
public class ObjectBoundsEditor : AlchemyEditor
{
    private const PrimitiveBoundsHandle.Axes XY =
        PrimitiveBoundsHandle.Axes.X | PrimitiveBoundsHandle.Axes.Y;

    private readonly BoxBoundsHandle boxHandle = new BoxBoundsHandle { axes = XY };
    private readonly SphereBoundsHandle sphereHandle = new SphereBoundsHandle { axes = XY };

    private void OnSceneGUI()
    {
        serializedObject.Update();

        var type = (BoundsType)serializedObject.FindProperty("boundsType").enumValueIndex;

        if (type == BoundsType.Rectangle)
            EditBox();
        else if (type == BoundsType.Circle)
            EditCircle();
    }

    private void EditBox()
    {
        var minProp = serializedObject.FindProperty("rectangle.min");
        var maxProp = serializedObject.FindProperty("rectangle.max");

        Vector2 min = minProp.vector2Value;
        Vector2 max = maxProp.vector2Value;

        boxHandle.center = (min + max) * 0.5f;
        boxHandle.size = max - min;

        EditorGUI.BeginChangeCheck();
        boxHandle.DrawHandle();
        if (EditorGUI.EndChangeCheck())
        {
            Vector2 center = boxHandle.center;
            Vector2 half = (Vector2)boxHandle.size * 0.5f;

            minProp.vector2Value = center - half;
            maxProp.vector2Value = center + half;
            serializedObject.ApplyModifiedProperties();
        }
    }

    private void EditCircle()
    {
        var centerProp = serializedObject.FindProperty("circle.center");
        var radiusProp = serializedObject.FindProperty("circle.radius");

        sphereHandle.center = centerProp.vector2Value;
        sphereHandle.radius = radiusProp.floatValue;

        EditorGUI.BeginChangeCheck();
        sphereHandle.DrawHandle();
        if (EditorGUI.EndChangeCheck())
        {
            centerProp.vector2Value = sphereHandle.center;
            radiusProp.floatValue = sphereHandle.radius;
            serializedObject.ApplyModifiedProperties();
        }
    }
}