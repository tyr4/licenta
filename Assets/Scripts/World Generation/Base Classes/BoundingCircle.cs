using UnityEngine;

[System.Serializable]
public class BoundingCircle : IBounds
{
    public Vector2 center;
    public float radius;
    
    public BoundingCircle(Vector2 center, float radius)
    {
        this.center = center;
        this.radius = radius;
    }

    public bool Contains(Vector2 point)
    {
        return (point - center).sqrMagnitude <= radius * radius;
    }

    public Vector2 GetCenter()
    {
        return center;
    }

    public Vector2 GetSize()
    {
        return new Vector2(radius * 2, radius * 2);
    }

    public BoundingBox EncaseInRectangle()
    {
        var min = new Vector2(center.x - radius, center.y - radius);
        var max = new Vector2(center.x + radius, center.y + radius);
        
        return new BoundingBox(min, max);
    }

    public void AssignNewCenter(Vector2 newCenter)
    {
        // the radius is independent of the center so this doesnt really do anything
        center = newCenter;
        return;
    }
    
    public IBounds Clone()
    {
        return new BoundingCircle(center, radius);
    }
}
