using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(MinMaxSliderAttribute))]
public class MinMaxSliderDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        var attr = (MinMaxSliderAttribute)attribute;
        bool isInt = property.propertyType == SerializedPropertyType.Vector2Int;

        if (!isInt && property.propertyType != SerializedPropertyType.Vector2)
        {
            EditorGUI.LabelField(position, label.text, "Use with Vector2 or Vector2Int");
            return;
        }

        float lo, hi;
        if (isInt)
        {
            var vi = property.vector2IntValue;
            lo = vi.x; hi = vi.y;
        }
        else
        {
            var vf = property.vector2Value;
            lo = vf.x; hi = vf.y;
        }

        EditorGUI.BeginProperty(position, label, property);
        EditorGUI.BeginChangeCheck();

        position = EditorGUI.PrefixLabel(position, label);

        const float fieldW = 45f, gap = 4f;
        var minRect = new Rect(position.x, position.y, fieldW, position.height);
        var sliderRect = new Rect(position.x + fieldW + gap, position.y,
                                  position.width - 2 * (fieldW + gap), position.height);
        var maxRect = new Rect(position.xMax - fieldW, position.y, fieldW, position.height);

        if (isInt)
        {
            lo = EditorGUI.IntField(minRect, Mathf.RoundToInt(lo));
            hi = EditorGUI.IntField(maxRect, Mathf.RoundToInt(hi));
        }
        else
        {
            lo = EditorGUI.FloatField(minRect, lo);
            hi = EditorGUI.FloatField(maxRect, hi);
        }

        EditorGUI.MinMaxSlider(sliderRect, ref lo, ref hi, attr.min, attr.max);

        if (isInt)
        {
            int a = Mathf.Clamp(Mathf.RoundToInt(lo), Mathf.CeilToInt(attr.min), Mathf.FloorToInt(attr.max));
            int b = Mathf.Clamp(Mathf.RoundToInt(hi), a, Mathf.FloorToInt(attr.max));
            if (EditorGUI.EndChangeCheck())
                property.vector2IntValue = new Vector2Int(a, b);
        }
        else
        {
            lo = Mathf.Clamp(lo, attr.min, hi);
            hi = Mathf.Clamp(hi, lo, attr.max);
            if (EditorGUI.EndChangeCheck())
                property.vector2Value = new Vector2(lo, hi);
        }

        EditorGUI.EndProperty();
    }
}