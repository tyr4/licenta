using System.Collections.Generic;
using System.Linq;
using Alchemy.Inspector;
using UnityEngine;
using Random = UnityEngine.Random;

#if UNITY_EDITOR
using System;
using UnityEditor;
#endif

public class RulesetParser : MonoBehaviour
{
    [SerializeField] private SpawnRuleset spawnRuleset;
    [SerializeField] private StageOneGenerator stageGenerator;
    [SerializeField] private GroundZones groundZones;
    [SerializeField] private int seed; // TODO: change this from script sometime so its random
    [SerializeField] private bool useLabels;

    private enum Pass
    {
        Zones,
        Objects
    }
    
    private List<SpawnedBounds> _spawnedObjectBounds = new();
    private List<SpawnedBounds> _spawnedAnchorBounds = new();
    private List<GameObject> _spawnedObjects = new();
    
    private List<SpawnedBounds> _gizmosBounds = new();
    private BoundingBox _globalWorldSize;

    private int _lastSeed;
    
    private void Awake()
    {
        _lastSeed = seed;
        StageOneGenerator.OnTilemapGenerationFinished += OnTilemapGenerationFinished;
    }

    private void OnDestroy()
    {
        StageOneGenerator.OnTilemapGenerationFinished -= OnTilemapGenerationFinished;
    }

    private void Update()
    {
        if (_lastSeed != seed)
        {
            _lastSeed = seed;
            OnTilemapGenerationFinished();
        }
    }

    [Button]
    private void OnTilemapGenerationFinished()
    {
        RunRuleParser();
    }

    private void RunRuleParser()
    {
        ClearObjectsAndBounds();
        
        // prep: sort descending by priority
        var ordered = spawnRuleset.spawnRules
            .Where(r => r != null)
            .OrderByDescending(r => r.priority)
            .ToList();

        // pass 1: spawn all ground zones
        ParseRuleset(ordered, Pass.Zones);
        
        // pass 2: spawn all prefabs, as some may depend on that
        // clear the already spawned anchors to not have duplicates
        _spawnedAnchorBounds.Clear();
        ParseRuleset(ordered, Pass.Objects);
    }
    
    private void ParseRuleset(List<SpawnRule> rules, Pass pass, IBounds context = null, int depth = 0)
    {
        if (context == null)
        {
            _globalWorldSize = GetGlobalWorldSize();
            context = _globalWorldSize;
        }
        
        // TODO: sort this by priority
        foreach (var rule in rules)
        {
            if (rule == null) continue;
            var salt = $"/{depth}/{rule.StableId}";
            
            var anchorRng = RNG.Derive(seed, "anchor" + salt);
            var actionRng = RNG.Derive(seed, "action" + salt);
            
            var anchorBounds = ResolveAnchorBounds(rule, context, depth, anchorRng);
                
            foreach (var bounds in anchorBounds)
            {
                if (rule.ActionGroundZone == (pass == Pass.Zones))
                {
                    HandleAction(rule, bounds.bounds, depth, actionRng);
                }
                
                if (!rule.useComboRule) continue;
                
                if (rule.comboRules == null || rule.comboRules.Count == 0)
                {
                    Debug.LogWarning("Using a combo rule but the rule is null or count is 0");
                }
                    
                ParseRuleset(rule.comboRules, pass, bounds.bounds, depth + 1);
            }
        }
    }
    
    private List<SpawnedBounds> ResolveAnchorBounds(SpawnRule rule, IBounds context, int depth, RNG rng)
    {
        var anchors = PickAnchors(rule, rng);
        var bounds = new List<SpawnedBounds>(Mathf.Max(1, anchors.Count));
        
        // VERY IMPORTANT TO SORT THIS TO SPAWN FIXED POINTS FIRST
        anchors.Sort();

        if (anchors.Count == 0)
        {
            var anchorBounds = new SpawnedBounds(context, depth);
            bounds.Add(anchorBounds);
            _spawnedAnchorBounds.Add(anchorBounds);
            
            return bounds;
        }

        foreach (var anchor in anchors)
        {
            var anchorBounds = GenerateAnchorBounds(anchor, context, depth, rng);
            
            bounds.Add(anchorBounds);
            _spawnedAnchorBounds.Add(anchorBounds);
        }

        return bounds;
    }
    
    private List<Anchor> PickAnchors(SpawnRule rule, RNG rng)
    {
        var result = new List<Anchor>();
        
        if (!rule.useAnchors) return result;
        
        if (rule.anchors == null || rule.anchors.Count == 0)
        {
            Debug.LogError("Rule anchors container is null or empty");
            return result;
        }

        int amount = rule.anchorFilter switch
        {
            AnchorFilter.PickOneAnchor => 1,
            AnchorFilter.PickTwoAnchors => 2,
            AnchorFilter.PickThreeAnchors => 3,
            AnchorFilter.PickNAnchors => rule.anchorAmount,
            AnchorFilter.PickAllAnchors => rule.anchors.Count,
            _ => 0
        };

        amount = Mathf.Clamp(amount, 0, rule.anchors.Count);
        
        var indices = UniqueIndices(0, rule.anchors.Count, amount, rng);
        if (indices == null) return result;
        
        for (int i = 0; i < amount; i++)
        {
            var index = indices[i];
            result.Add(rule.anchors[index]);
        }

        return result;
    }
    
    private SpawnedBounds GenerateAnchorBounds(Anchor anchor, IBounds context, int depth, RNG rng)
    {
        Vector2 center;

        if (!anchor.IsRandomPosition)
            center = anchor.GetAnchorCenter(context);
        else if (anchor.IsRandomCorner)
            center = anchor.GetCornerCenter(context, anchor.GetRandomCornerDirection(rng.NextFloat()));
        else
            center = PickRandomAnchorCenter(anchor, context, depth, rng);
        
        return new SpawnedBounds(anchor.CreateShape(center), depth);
    }

    private Vector2 PickRandomAnchorCenter(Anchor anchor, IBounds context, int depth, RNG rng)
    {
        bool AcceptAnchor(Vector2 center)
        {
            var shape = anchor.CreateShape(center);
        
            return !OverlapsShape(shape, _spawnedAnchorBounds, depth);
        }

        var sampler = new PointSampler(rng, _spawnedAnchorBounds);
        var center = sampler.SimulateInsideBounds(context, depth, anchor.ignoreDepth? null : AcceptAnchor);

        return center;
    }

    private void HandleAction(SpawnRule rule, IBounds bounds, int depth, RNG rng)
    {
        var count = rule.ActionLandmark? 1 : rng.Range(rule.spawnCount.x, rule.spawnCount.y);

        switch (rule.action)
        {
            case SpawnAction.SpawnPrefab:
            case SpawnAction.SpawnLandmark:
            {
                if (rule.prefabs == null || rule.prefabs.Count == 0) return;
                
                var sampler = PointSampler.ForRule(rule, rng, _spawnedObjectBounds);
                
                for (int i = 0; i < count; i++)
                {
                    // uniform mix of prefabs chosen
                    /* TODO: instead of preventing prefabs from spawning in a box or cicle,
                     make an outer box where they can spawn, larger than the bounding one,
                     and limit spawning only there for the effect of objects spawning close together
                    */
                    var choice = rng.Range(0, rule.prefabs.Count);
                    var prefab = rule.prefabs[choice];

                    if (!prefab) continue;
                    
                    var spawned = SpawnPrefab(rule, prefab, bounds, depth, sampler);
                }

                break;
            }

            case SpawnAction.SpawnGroundZone:
            {
                if (rule.possibleZoneChoices == null || rule.possibleZoneChoices.Count == 0) return;
                
                var sampler = PointSampler.ForRule(rule, rng);

                for (int i = 0; i < count; i++)
                {
                    // uniform mix of zones chosen
                    var choice = rng.Range(0, rule.possibleZoneChoices.Count);
                    var zone = rule.possibleZoneChoices[choice];

                    if (zone?.palette is null || !zone.noiseSettings) continue;
                    SpawnZone(rule, zone, bounds, sampler);
                }

                break;
            }

            default:
            {
                // Debug.LogError($"Action {rule.action} is invalid");
                return;
            }
        }
    }

    private GameObject SpawnPrefab(SpawnRule rule, GameObject prefab, IBounds bounds, int depth, PointSampler sampler)
    {
        IBounds beforeSpawnBounds = null;
        
        if (prefab.TryGetComponent<ObjectBounds>(out var prefabBounds))
        {
            beforeSpawnBounds = prefabBounds.GetBounds();
        }
        
        bool AcceptPrefab(Vector2 center)
        {
            if (beforeSpawnBounds == null) return false;
            
            var shape = beforeSpawnBounds.Clone();
            shape.AssignNewCenter(center + shape.GetCenter());


            var existsPalette = rule.allowedPalettes != null && rule.allowedPalettes.Count > 0;
            
            return !OverlapsShape(shape, _spawnedObjectBounds, depth)
                   && stageGenerator.IsOnTileType(shape, rule.allowedTiles) 
                   && ((existsPalette && stageGenerator.IsOnPalette(shape, rule.allowedPalettes))  || !stageGenerator.IsBlocked(shape))
                   && _globalWorldSize.Contains(center);
        }
        
        var spawnPoint = sampler.SimulateInsideBounds(bounds, depth, AcceptPrefab);
        var container = stageGenerator.GetPrefabContainer();

        // TODO: change rotation to the objects 3D export in 16 rotations
        var spawned = Instantiate(prefab, spawnPoint, Quaternion.identity, container.transform);
        if (spawned.TryGetComponent<ObjectBounds>(out var spawnedBounds))
        {
            var newBounds = spawnedBounds.GetBounds();
            newBounds.AssignNewCenter(spawnPoint + newBounds.GetCenter());
            
            _spawnedObjectBounds.Add(new SpawnedBounds(newBounds, depth));
        }
        
        _spawnedObjects.Add(spawned);
        return spawned;
    }

    private void SpawnZone(SpawnRule rule, SpawnRule.ZoneSettings zoneSettings, IBounds bounds, PointSampler sampler)
    {
        Vector2Int widthRange = rule.zoneWidth;
        Vector2Int heightRange = rule.zoneHeight;

        var width = sampler.rng.Range(widthRange.x, widthRange.y);
        var height = sampler.rng.Range(heightRange.x, heightRange.y);
        var center = sampler.SimulateInsideBounds(bounds);
        
        var box = new BoundingBox(center, width, height);
        var palette = zoneSettings.palette;
        var noise = zoneSettings.noiseSettings;
        
        groundZones.AddZone(new Zone(palette, noise, box));
    }

    private bool OverlapsShape(IBounds shape, List<SpawnedBounds> spawnedBounds, int depth)
    {
        if (spawnedBounds == null) return false;

        var shapeBox = shape.EncaseInRectangle();
        foreach (var spawned in spawnedBounds)
        {
            var existing = spawned.bounds.EncaseInRectangle();

            var spawnedContainsNew = (
                                     existing.Contains(shape.GetCenter())
                                     || existing.Contains(shapeBox.max)
                                     || existing.Contains(shapeBox.min)
                                     || existing.Contains(new Vector2(shapeBox.max.x, shapeBox.min.y))
                                     || existing.Contains(new Vector2(shapeBox.min.x, shapeBox.max.y))
                                     ) && depth == spawned.depth;

            var newContainsSpawned = (
                                     shape.Contains(existing.GetCenter())
                                     || shape.Contains(existing.max)
                                     || shape.Contains(existing.min)
                                     || shape.Contains(new Vector2(existing.max.x, existing.min.y))
                                     || shape.Contains(new Vector2(existing.min.x, existing.max.y))
                                     ) && depth == spawned.depth;

            // Debug.Log($"EXISTING {existing.GetCenter()} DEPTH {spawned.depth} NEW {shape.GetCenter()} DEPTH {depth}");
            // Debug.Log($"EXISTING CONTAINS SHAPE CENTER {existing.Contains(shape.GetCenter())}");
            
            if (spawnedContainsNew || newContainsSpawned)
            {
                // Debug.Log($"{shape.GetCenter()} overlaps with {existing.GetCenter()} at depth {depth} (box depth {spawned.depth})\n" +
                          // $"new inside spawned: {spawnedContainsNew} spawned inside new: {newContainsSpawned}");
                return true;
            }
        }

        return false;
    }

    private int[] UniqueIndices(int minInclusive, int maxExclusive, int count, RNG rng)
    {
        int size = maxExclusive - minInclusive;
        if (count < 0 || count > size)
        {
            Debug.LogWarning($"Cannot choose {count}/{size} unique points");
            return null;
        }

        var pool = new int[size];
        for (int i = 0; i < size; i++)
        {
            pool[i] = minInclusive + i;
        }

        for (int i = 0; i < count; i++)
        {
            int j = rng.Range(i, size);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        var result = new int[count];
        System.Array.Copy(pool, result, count);
        
        return result;
    }

    private BoundingBox GetGlobalWorldSize()
    {
        return stageGenerator.GetWorldSize();
    }
    
    private void ClearObjectsAndBounds()
    {
        var container = stageGenerator.GetPrefabContainer();
        
        for (int i = container.transform.childCount - 1; i >= 0; i--)
        {
            var child = container.transform.GetChild(i);
            
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }
        
        _spawnedObjects.Clear();
        _spawnedAnchorBounds.Clear();
        _spawnedObjectBounds.Clear();
        groundZones.ClearZones();
    }

#if UNITY_EDITOR
    private int _currentHash;

    private void DrawLabel(Vector2 pos, string text)
    {
        pos += Vector2.up * 0.5f ;
        var style = new GUIStyle(EditorStyles.boldLabel);
        style.normal.textColor = Color.white;
        Handles.Label(pos, text, style);
    }

    private void DrawBoundsLabels(IBounds bounds)
    {
        // center
        var box = bounds.EncaseInRectangle();
        var center = box.GetCenter();
        DrawLabel(center, center.ToString());

        // corners
        var topLeft = new Vector2(box.min.x, box.max.y);
        var bottomRight = new Vector2(box.max.x, box.min.y);
        
        DrawLabel(box.min, box.min.ToString());
        DrawLabel(box.max, box.max.ToString());
        
        DrawLabel(topLeft, topLeft.ToString());
        DrawLabel(bottomRight, bottomRight.ToString());
    }
    
    private void OnDrawGizmosSelected()
    {
        var hash = ComputeStateHash();

        if (_currentHash != hash)
        {
            _currentHash = hash;

            RunRuleParser();

            _gizmosBounds.Clear();
            _gizmosBounds.AddRange(_spawnedAnchorBounds);
            _gizmosBounds.AddRange(_spawnedObjectBounds);
        }
        
        foreach (var obj in _gizmosBounds)
        {
            SetGizmosColorByDepth(obj.depth);
            
            switch (obj.bounds)
            {
                case BoundingBox box:
                    // Debug.Log($"drawing box center {box.GetCenter()} size {box.GetSize()} box itself {box.ToString()}");
                    Gizmos.DrawWireCube(box.GetCenter(), box.GetSize());

                    Gizmos.color = Color.aliceBlue;
                    Gizmos.DrawWireSphere(box.GetCenter(), 3f); // center of the box
                    break;
                case BoundingCircle circle:
                    Gizmos.DrawWireSphere(circle.GetCenter(), circle.radius);
                    break;
            }

            if (!useLabels) continue;
            
            DrawBoundsLabels(obj.bounds);
            if (obj.bounds is BoundingBox) continue;
            
            Gizmos.color = Color.white;
            Gizmos.DrawWireCube(obj.bounds.GetCenter(), obj.bounds.GetSize());
        }
    }

    private void SetGizmosColorByDepth(int depth)
    {
        Color c = depth switch
        {
            0 => Color.red,
            1 => Color.green,
            2 => Color.cornflowerBlue,
            3 => Color.blueViolet,
            4 => Color.darkOrange,
            _ => Color.blanchedAlmond
        };
        
        Gizmos.color = c;
    }
    
    private int ComputeStateHash()
    {
        var hash = new HashCode();

        if (spawnRuleset != null)
        {
            hash.Add(spawnRuleset.GetInstanceID());
            hash.Add(EditorUtility.GetDirtyCount(spawnRuleset));
        }

        if (stageGenerator != null)
        {
            hash.Add(stageGenerator.GetInstanceID());
            hash.Add(EditorUtility.GetDirtyCount(stageGenerator));
        }

        hash.Add(seed);

        return hash.ToHashCode();
    }
#endif
}
