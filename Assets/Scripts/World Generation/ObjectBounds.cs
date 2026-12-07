using Alchemy.Inspector;
using UnityEngine;

public class ObjectBounds : MonoBehaviour
{
    // TODO: support more shapes, in sync with the other enum and bounding object types
    [SerializeField] private BoundsType boundsType;
    
    [Indent] [ShowIf(nameof(IsRectangle))] 
    [SerializeField] private BoundingBox rectangle;
    
    [Indent] [ShowIf(nameof(IsCircle))] 
    [SerializeField] private BoundingCircle circle;
    
    private bool IsRectangle => boundsType == BoundsType.Rectangle;
    private bool IsCircle => boundsType == BoundsType.Circle;

    public IBounds GetBounds()
    {
        switch (boundsType)
        {
            case BoundsType.Rectangle:
                return rectangle;
            
            case BoundsType.Circle:
                return circle;
            
            default:
                return null;
        }
    }
    
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Vector2 worldPos = transform.position;
        
        if (IsRectangle)
        {
            var center = rectangle.GetCenter();
            var size = rectangle.GetSize();

            Gizmos.DrawWireCube(center + worldPos, size);
        }
        else if (IsCircle)
        {
            Gizmos.DrawWireSphere(circle.center + worldPos, circle.radius);
        }
    }
}
