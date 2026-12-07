using System;
using Alchemy.Inspector;
using UnityEngine;

[System.Serializable]
public class Anchor : IComparable<Anchor>
{
    public bool ignoreDepth;
    public AnchorType type;

    [ShowIf(nameof(IsFixedCorner))] public CornerDirection direction;
    [ShowIf(nameof(IsNotCirlce))] public float width;
    [ShowIf(nameof(IsNotCirlce))] public float height;
    
    [ShowIf(nameof(IsCircle))] public float radius;

    [ShowIf(nameof(IsFixedNonCorner))] public Vector2 offset;
    
    public bool IsCircle => type == AnchorType.FixedCircle || type == AnchorType.RandomCircle || type == AnchorType.CenteredCircle;
    public bool IsNotCirlce => !IsCircle;
    public bool IsBox => type == AnchorType.RandomBox || type == AnchorType.FixedBox || type == AnchorType.CenteredBox;
    public bool IsFixedNonCorner => type == AnchorType.FixedCircle || type == AnchorType.FixedBox;
    public bool IsFixedCorner => type == AnchorType.FixedCorner;
    public bool IsFixed => IsFixedCorner || IsFixedNonCorner;
    public bool IsRandomPosition => type == AnchorType.RandomBox || type == AnchorType.RandomCorner || type == AnchorType.RandomCircle;
    public bool IsRandomCorner => type == AnchorType.RandomCorner;
    public bool IsCentered => type == AnchorType.CenteredBox || type == AnchorType.CenteredCircle;
    public bool IsCorner => type == AnchorType.RandomCorner || type == AnchorType.FixedCorner;

    private Vector2 ShapeHalfSize => IsCircle ? new Vector2(radius, radius) : new Vector2(width / 2f, height / 2f);

    public int CompareTo(Anchor other)
    {
        if (other == null) return 1;

        int thisRank = (IsFixed || IsCentered) ? 0 : 1;
        int otherRank = (other.IsFixed || other.IsCentered) ? 0 : 1;

        return thisRank.CompareTo(otherRank);
    }
    
    public Vector2 GetAnchorCenter(IBounds context)
    {
        var ctxBox = context.EncaseInRectangle();
        var ctxCenter = ctxBox.GetCenter();

        if (IsCentered) return ctxCenter;
        if (IsFixedNonCorner) return ctxCenter + offset;
        if (IsCorner) return GetCornerCenter(context, GetCornerDirection(direction));

        return ctxCenter;
    }

    public Vector2 GetCornerDirection(CornerDirection cornerDir)
    {
        switch (cornerDir)
        {
            case CornerDirection.UpRight:
                return Vector2.up + Vector2.right;
            
            case CornerDirection.UpLeft:
                return Vector2.up + Vector2.left;

            case CornerDirection.DownRight:
                return Vector2.down + Vector2.right;

            case CornerDirection.DownLeft:
                return Vector2.down + Vector2.left;
            
            default:
                return Vector2.zero;
        }
    }

    public Vector2 GetCornerCenter(IBounds context, Vector2 dir)
    {
        var box = context.EncaseInRectangle();
        var center = box.GetCenter();

        return center + GetRoom(context) * dir;
    }

    private Vector2 GetRoom(IBounds context)
    {
        var box = context.EncaseInRectangle();
        Vector2 room = (box.max - box.min) / 2f - ShapeHalfSize;
        
        return new Vector2(Mathf.Max(0f, room.x), Mathf.Max(0f, room.y));
    }

    public Vector2 GetRandomCornerDirection(float value)
    {
        return value switch
        {
            <= 0.25f => GetCornerDirection(CornerDirection.UpRight),
            <= 0.5f => GetCornerDirection(CornerDirection.DownRight),
            <= 0.75f => GetCornerDirection(CornerDirection.DownLeft),
            _ => GetCornerDirection(CornerDirection.UpLeft)
        };
    }

    public BoundingBox GetCenterRegion(IBounds context)
    {
        var box = context.EncaseInRectangle();
        var center = box.GetCenter();
        var room = GetRoom(context);
        
        return new BoundingBox(center - room, center + room);
    }

    public IBounds CreateShape(Vector2 center)
    {
        if (IsCircle)
        {
            return new BoundingCircle(center, radius);
        }
        
        return new BoundingBox(center, width, height);
    }
}
