using UnityEngine;

public interface IBounds
{
    public bool Contains(Vector2 point);
    public Vector2 GetCenter();

    public Vector2 GetSize();
    public BoundingBox EncaseInRectangle();
    public void AssignNewCenter(Vector2 newCenter);
    public IBounds Clone();
}