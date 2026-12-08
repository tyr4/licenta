using UnityEngine;

[System.Serializable]
public class BoundingBox : IBounds 
{
    public Vector2 min;
    public Vector2 max;
    
    public BoundingBox(Vector2 min, Vector2 max)
    {
        this.min = min;
        this.max = max;
    }

    public BoundingBox(Vector2 center, float width, float height)
    {
        var half = new Vector2(width / 2f, height / 2f);
        min = center - half;
        max = center + half;
    }

    public bool Contains(Vector2 point)
    {
        return point.x >= min.x && point.x <= max.x && point.y >= min.y && point.y <= max.y;
    }

    public Vector2 GetCenter()
    {
        return (min + max) * 0.5f;
    }

    public Vector2 GetSize()
    {
        return max - min;
    }

    public static BoundingBox operator *(BoundingBox a, Vector2 b)
    {
        return new BoundingBox(a.min * b, a.max * b);
    }
    
    public BoundingBox EncaseInRectangle()
    {
        return this;
    }

    public void AssignNewCenter(Vector2 newCenter)
    {
        var size = GetSize();
        
        min = new Vector2(newCenter.x - size.x / 2, newCenter.y - size.y / 2);
        max = new Vector2(newCenter.x + size.x / 2, newCenter.y + size.y / 2);
    }

    public void RecalculateBoundsFromSize(float width, float height)
    {
        var center = GetCenter();
        
        min = new Vector2(center.x - width / 2, center.y - height / 2);
        max = new Vector2(center.x + width / 2, center.y + height / 2);
    }

    public override string ToString()
    {
        return $"Min {min} Max {max}";
    }

    public IBounds Clone()
    {
        return new BoundingBox(min, max);
    }
}
