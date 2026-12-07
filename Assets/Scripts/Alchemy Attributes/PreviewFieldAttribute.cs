using UnityEngine;

public class PreviewFieldAttribute : PropertyAttribute
{
    public readonly float size;
    public PreviewFieldAttribute(float size = 64) => this.size = size;
}
