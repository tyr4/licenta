#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

[CustomPropertyDrawer(typeof(PreviewFieldAttribute))]
public class PreviewFieldDrawer : PropertyDrawer
{
    public override VisualElement CreatePropertyGUI(SerializedProperty property)
    {
        float size = ((PreviewFieldAttribute)attribute).size;

        // row: [label] [square box]
        var row = new VisualElement();
        row.style.flexDirection = FlexDirection.Row;
        row.style.alignItems = Align.FlexStart;

        var label = new Label(property.displayName);
        label.style.minWidth = 120;
        label.style.flexGrow = 1;      // takes the free space, pushing the box right
        label.style.flexShrink = 0;
        // label.style.width = Length.Percent(90);   // roughly the inspector's default label column
        // label.style.flexGrow = 0;
        row.Add(label);

        var field = new ObjectField
        {
            objectType = fieldInfo.FieldType,
            allowSceneObjects = false
        };
        field.BindProperty(property);

        // fixed square that cannot shrink or grow
        field.style.width = size;
        field.style.height = size;
        field.style.minWidth = size;
        field.style.minHeight = size;
        field.style.flexGrow = 0;
        field.style.flexShrink = 0;
        row.Add(field);

        // hide the default icon + name text inside the box (the selector circle stays)
        field.Query(className: "unity-object-field-display__icon").ForEach(e => e.style.display = DisplayStyle.None);
        field.Query(className: "unity-object-field-display__label").ForEach(e => e.style.display = DisplayStyle.None);

        // thumbnail drawn over the box; clicks pass through to the field underneath
        var image = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        image.style.position = Position.Absolute;
        image.style.left = 2;
        image.style.top = 2;
        image.style.bottom = 2;
        image.style.right = 16;              // leave room for the selector circle
        field.Add(image);

        void Refresh() => image.image = GetPreview(field.value);

        field.RegisterValueChangedCallback(_ => Refresh());
        field.schedule.Execute(Refresh).Every(250);   // AssetPreview loads asynchronously
        Refresh();

        return row;
    }

    private static Texture GetPreview(Object obj)
    {
        if (obj == null) return null;

        if (obj is GameObject go)
        {
            var sr = go.GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                var spritePreview = AssetPreview.GetAssetPreview(sr.sprite);
                if (spritePreview != null) return spritePreview;
            }
        }

        return AssetPreview.GetAssetPreview(obj) ?? AssetPreview.GetMiniThumbnail(obj);
    }
}
#endif