public class SpawnedBounds
{
    public IBounds bounds;
    public int depth;
    public SpawnedType spawnedType;

    public SpawnedBounds(IBounds bounds, int depth, SpawnedType spawnedType)
    {
        this.bounds = bounds;
        this.depth = depth;
        this.spawnedType = spawnedType;
    }
}