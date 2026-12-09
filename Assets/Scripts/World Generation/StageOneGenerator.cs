using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Tilemaps;

public class StageOneGenerator : MonoBehaviour
{
    [Header("Tilemap Settings")]
    [SerializeField] private Tilemap collisionTilemap;
    [SerializeField] private RuleTile pathTile;
    [SerializeField] private TileBase baseTile;
    [SerializeField] private TileBase collisionTile;
    [SerializeField] private GameObject prefabContainer;
    
    [Header("World Generation Settings")]
    [SerializeField] private WorldGenerationSettings settings;

    private BaseGenerator _generator;
    private Tilemap _tilemap;
    private TileType[,] _tileValues;
    private bool[,] _collisionValues;
    private GroundZones _groundZones;

    private const int FixPassesLimit = 50;
    private const int GlobalPassesLimit = 100;
    
    public static event Action OnTilemapGenerationFinished;

    private void Awake()
    {
        _generator = new BaseGenerator(settings);
        _tilemap = GetComponent<Tilemap>();
        _groundZones = GetComponent<GroundZones>();
        
        _tileValues = new TileType[settings.chunkSize, settings.chunkSize];
        _collisionValues = new bool[settings.chunkSize, settings.chunkSize];
    }
    
    private void Start()
    {
        if (_groundZones)
            _groundZones.OnGroundZonesUpdated += ApplyCollisionToTilemap;
        
        GenerateMatrix();
    }

    private void OnDestroy()
    {
        if (_groundZones)
            _groundZones.OnGroundZonesUpdated -= ApplyCollisionToTilemap;
    }

    private void GenerateMatrix()
    {
        var size = settings.chunkSize;
        var half = size / 2;

        for (int y = -half; y < half; y++)
        {
            for (int x = -half; x < half; x++)
            {
                var value = _generator.GetBaseTile(x, y);
                _tileValues[y + half, x + half] = value;
            }
        }

        Debug.Log("Matrix before operations");
        PrintMatrix();

        int globalPasses = 0;
        bool overallChanged = true;

        while (overallChanged && globalPasses < GlobalPassesLimit)
        {
            overallChanged = false;
            
            var localPasses = 0;
            while (localPasses < FixPassesLimit)
            {
                localPasses++;

                if (FixScarceSpots())
                {
                    overallChanged = true;
                }
                else break;
            }
            Debug.Log($"Did {localPasses} scarce passes");
            
            localPasses = 0;
            while (localPasses < FixPassesLimit)
            {
                localPasses++;

                if (FixScarceSpotsWithSubMatrix())
                {
                    overallChanged = true;
                }
                else break;
            }
            Debug.Log($"Did {localPasses} diagonal passes");

            globalPasses++;
        }
        Debug.Log($"Did {globalPasses} global passes");

        ApplyToTilemap();
        PadTilemap();
        
        OnTilemapGenerationFinished?.Invoke();
        Debug.Log("invoked tilemap generation finished");
    }

    private void PrintMatrix()
    {
        StringBuilder sb = new();
        var size =  settings.chunkSize;

        for (int i = size - 1; i >= 0; i--)
        {
            for (int j = 0; j < size; j++)
            {
                sb.Append($"{(_tileValues[i, j] == TileType.Dirt? 1 : 0)} ");
            }

            sb.Append("\n");
        }

        Debug.Log(sb.ToString());
    }

    private TileBase GetTileByValue(TileType value)
    {
        return value switch
        {
            TileType.Grass => baseTile,
            TileType.Dirt => pathTile,
            _ => baseTile,
        };
    }

    private bool FixScarceSpots()
    {
        var size = settings.chunkSize;
        bool changed = false;
        
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {

                var current = _tileValues[y, x];
                var opposite = current == TileType.Grass ? TileType.Dirt : TileType.Grass;
                
                bool horizontalAxis = x > 0 && x < size - 1 
                                      && _tileValues[y, x - 1] == opposite
                                      && _tileValues[y, x + 1] == opposite;

                bool verticalAxis = y > 0 && y < size - 1
                                    && _tileValues[y - 1, x] == opposite
                                    && _tileValues[y + 1, x] == opposite;

                if (!horizontalAxis && !verticalAxis) continue;
                
                bool wouldBreakHorizontalAxis = horizontalAxis && y > 0 && y < size - 1
                                                && _tileValues[y - 1, x] == current
                                                && _tileValues[y + 1, x] == current;

                bool wouldBreakVerticalAxis = verticalAxis && x > 0 && x < size - 1
                                              && _tileValues[y, x - 1] == current
                                              && _tileValues[y, x + 1] == current;

                if (wouldBreakVerticalAxis || wouldBreakHorizontalAxis) continue;

                _tileValues[y, x] = opposite;
                changed = true;
            }
        }

        return changed;
    }

    private bool FixScarceSpotsWithSubMatrix()
    {
        var size = settings.chunkSize;
        bool changed = false;

        for (int y = 1; y < size - 1; y++)
        {
            for (int x = 1; x < size - 1; x++)
            {
                var current = _tileValues[y, x];
                var opposite = current == TileType.Grass ? TileType.Dirt : TileType.Grass;

                bool diagonal = _tileValues[y - 1, x - 1] == opposite 
                                && _tileValues[y + 1, x + 1] == opposite
                                && _tileValues[y - 1, x + 1] == current
                                && _tileValues[y + 1, x - 1] == current;

                bool diagonalMirrored = _tileValues[y - 1, x + 1] == opposite
                                        && _tileValues[y + 1, x - 1] == opposite
                                        && _tileValues[y - 1, x - 1] == current
                                        && _tileValues[y + 1, x + 1] == current;

                bool lineVertical = _tileValues[y + 1, x] == current
                                    && _tileValues[y, x - 1] == opposite
                                    && _tileValues[y, x + 1] == opposite
                                    && _tileValues[y + 1, x - 1] == opposite
                                    && _tileValues[y + 1, x + 1] == opposite;

                bool lineHorizontal = _tileValues[y, x - 1] == current
                                      && _tileValues[y - 1, x] == opposite
                                      && _tileValues[y + 1, x] == opposite
                                      && _tileValues[y - 1, x - 1] == opposite
                                      && _tileValues[y + 1, x - 1] == opposite;
                
                if (diagonal)
                {
                    _tileValues[y - 1, x - 1] = current;
                    _tileValues[y + 1, x + 1] = current;
                    changed = true;
                }
                else if (diagonalMirrored)
                {
                    _tileValues[y - 1, x + 1] = current;
                    _tileValues[y + 1, x - 1] = current;
                    changed = true;
                }

                if (lineVertical)
                {
                    _tileValues[y, x] = opposite;
                    _tileValues[y + 1, x] = opposite;
                    changed = true;
                }
                else if (lineHorizontal)
                {
                    _tileValues[y, x] = opposite;
                    _tileValues[y, x - 1] = opposite;
                    changed = true;
                }
            }
        }

        return changed;
    }

    private void ApplyToTilemap()
    {
        var half = settings.chunkSize / 2;
        var positions = new List<Vector3Int>();
        var tiles = new List<TileBase>();
            
        for (int y = -half; y < half; y++)
        {
            for (int x = -half; x < half; x++)
            {
                var tilePos = new Vector3Int(x, y, 0);
                positions.Add(tilePos);
                tiles.Add(GetTileByValue(_tileValues[y + half, x + half]));
            }
        }
        
        _tilemap.SetTiles(positions.ToArray(), tiles.ToArray());
    }

    private void PadTilemap()
    {
        var half = settings.chunkSize / 2;
        
        for (int i = -half - 2; i < half + 2; i++)
        {
            var up1 = new Vector3Int(i, -half - 1, 0);
            var up2 = new Vector3Int(i, -half - 2, 0);

            var down1 = new Vector3Int(i, half, 0);
            var down2 = new Vector3Int(i, half + 1, 0);
            
            var left1 = new Vector3Int(-half - 1, i, 0);
            var left2 = new Vector3Int(-half - 2, i, 0);
            
            var right1 = new Vector3Int(half, i, 0);
            var right2 = new Vector3Int(half + 1, i, 0);

            var allPos = new[] { up1, up2, down1, down2, left1, left2, right1, right2 };

            foreach (var pos in allPos)
            {
                _tilemap.SetTile(pos, GetTileByValue(TileType.Dirt));
            }
        }
    }

    private void PopulateCollisionMatrix()
    {
        var half = settings.chunkSize / 2;
        
        for (int y = -half; y < half; y++)
        {
            for (int x = -half; x < half; x++)
            {
                var tilePos = _tilemap.GetCellCenterWorld(new Vector3Int(x, y, 0));
                var shouldHaveCollision = _groundZones.SampleMask(tilePos);
                
                _collisionValues[y + half, x + half] = shouldHaveCollision;
            }
        }
    }
    
    public void ApplyCollisionToTilemap()
    {
        var half = settings.chunkSize / 2;
        var positions = new List<Vector3Int>();
        var tiles = new List<TileBase>();
        
        PopulateCollisionMatrix();

        collisionTilemap.ClearAllTiles();
        for (int y = -half; y < half; y++)
        {
            for (int x = -half; x < half; x++)
            {
                if (!_collisionValues[y + half, x + half]) continue;
                
                var pos = new Vector3Int(x, y, 0); 
                positions.Add(pos);
                tiles.Add(collisionTile);
            }
        }
        
        collisionTilemap.SetTiles(positions.ToArray(), tiles.ToArray());
    }

    public BoundingBox GetWorldSize()
    {
        if (_tilemap == null) _tilemap = GetComponent<Tilemap>();
        var size = settings.chunkSize;
        // since the tilemap usually sits at (0, 0) this isnt required
        // optionally, add 2 on all sides because of the last tilemap correction step
        Vector2 offset = _tilemap.transform.position;

        return new BoundingBox(offset, size, size);
    }

    public Vector2 GetTilemapOffset()
    {
        return _tilemap.transform.position;
    }

    public GameObject GetPrefabContainer()
    {
        return prefabContainer;
    }
    
    public bool IsBlocked(IBounds bounds)
    {
        if (_collisionValues == null) return false;
        
        _groundZones.EnsureBaked();
        var box = bounds.EncaseInRectangle();

        var min = collisionTilemap.WorldToCell(box.min);
        var max = collisionTilemap.WorldToCell(box.max - new Vector2(0.001f, 0.001f));
        var half = settings.chunkSize / 2;
        
        for (int y = min.y; y <= max.y; y++)
        {
            for (int x = min.x; x <= max.x; x++)
            {
                int row = x + half;
                int column = y + half;
                
                if (column < 0 || row < 0 || column >= settings.chunkSize || row >= settings.chunkSize) return true;
                
                if (_collisionValues[column, row]) return true;
            }
        }

        return false;
    }

    public bool IsOnTileType(IBounds bounds, List<TileType> types)
    {
        if (_tileValues == null) return false;
        if (types == null || types.Count == 0) return true;
        
        var box = bounds.EncaseInRectangle();

        var min = _tilemap.WorldToCell(box.min);
        var max = _tilemap.WorldToCell(box.max - new Vector2(0.001f, 0.001f));
        var half = settings.chunkSize / 2;
        
        for (int y = min.y; y <= max.y; y++)
        {
            for (int x = min.x; x <= max.x; x++)
            {
                int row = x + half;
                int column = y + half;
                
                if (column < 0 || row < 0 || column >= settings.chunkSize || row >= settings.chunkSize) return true;

                int ok = 0;
                foreach (var type in types)
                {
                    if (_tileValues[column, row] == type)
                    {
                        ok = 1;
                        break;
                    }
                }

                if (ok == 0) return false;
            }
        }

        return true;
    }

    public bool IsOnPalette(IBounds bounds, List<Palette> palettes)
    {        
        if (_tileValues == null || _groundZones == null) return false;
        if (palettes == null || palettes.Count == 0) return true;

        _groundZones.EnsureBaked();
        var box = bounds.EncaseInRectangle();

        var min = _tilemap.WorldToCell(box.min);
        var max = _tilemap.WorldToCell(box.max - new Vector2(0.001f, 0.001f));
        var half = settings.chunkSize / 2;
        
        for (int y = min.y; y <= max.y; y++)
        {
            for (int x = min.x; x <= max.x; x++)
            {
                int row = x + half;
                int column = y + half;
                
                if (column < 0 || row < 0 || column >= settings.chunkSize || row >= settings.chunkSize) return true;

                int ok = 0;
                foreach (var palette in palettes)
                {
                    var pos = _tilemap.GetCellCenterWorld(new Vector3Int(x, y, 0));
                    if (_groundZones.SamplePalette(pos) == palette)
                    {
                        ok = 1;
                        break;
                    }
                }

                if (ok == 0) return false;
            }
        }

        return true;
        
    }
}
