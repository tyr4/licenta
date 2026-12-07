using System.Collections.Generic;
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
    [SerializeField] private int seed; // TODO: change this from script sometime so its random
    [SerializeField] private bool useLabels;
    
    // private List<SpawnRule> _spawnRules;
    private List<SpawnedBounds> _spawnedObjectBounds = new();
    private List<SpawnedBounds> _spawnedAnchorBounds = new();
    // private List<IBounds> _cachedBounds;
    private BoundingBox _globalWorldSize;
    private List<SpawnedBounds> _gizmosBounds;

    private void Awake()
    {
        StageOneGenerator.OnTilemapGenerationFinished += OnTilemapGenerationFinished;
    }

    private void OnDestroy()
    {
        StageOneGenerator.OnTilemapGenerationFinished -= OnTilemapGenerationFinished;
    }

    [Button]
    private void OnTilemapGenerationFinished()
    {
        // TODO: cleanup of spawned objects etc
        RunParser(spawnRuleset.spawnRules);
        Debug.Log("ran parser");
    }
    
    private List<SpawnedBounds> RunParser(List<SpawnRule> rules, IBounds context = null, bool skipAction = false, int depth = 0)
    {
        Random.InitState(seed);
        
        var results = new List<SpawnedBounds>();
        if (context == null)
        {
            _globalWorldSize = GetGlobalWorldSize();
            context = _globalWorldSize;
        }
        
        // TODO: sort this by priority
        foreach (var rule in rules)
        {
            if (rule == null) continue;
            var anchorRng = RNG.Derive(seed, "anchor");
            
            var anchorBounds = ResolveAnchorBounds(rule, context, depth, anchorRng);
                
            foreach (var bounds in anchorBounds)
            {
                if (!skipAction) HandleAction(rule, bounds.bounds, depth);
                
                results.Add(bounds);

                if (!rule.useComboRule) continue;
                
                if (rule.comboRules == null || rule.comboRules.Count == 0)
                {
                    Debug.LogWarning("Using a combo rule but the rule is null or count is 0");
                    // continue;
                }
                    
                results.AddRange(RunParser(rule.comboRules, bounds.bounds, skipAction, depth + 1));
            }
        }
        
        return results;
    }
    
    private List<SpawnedBounds> ResolveAnchorBounds(SpawnRule rule, IBounds context, int depth, RNG rng)
    {
        var anchors = PickAnchors(rule);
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
    
    private List<Anchor> PickAnchors(SpawnRule rule)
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
        
        var indices = UniqueIndices(0, rule.anchors.Count, amount);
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

        // IBounds ShapeAt(Vector2 center)
        // {
        //     return anchor.CreateShape(center);
        // }

        var sampler = new PointSampler(rng, _spawnedAnchorBounds);
        var center = sampler.SimulateInsideBounds(context, depth, anchor.ignoreDepth? null : AcceptAnchor);

        return center;
    }

    private void HandleAction(SpawnRule rule, IBounds bounds, int depth)
    {
        var count = rule.ActionLandmark? 1 : rule.spawnCount;

        switch (rule.action)
        {
            case SpawnAction.SpawnPrefab:
            case SpawnAction.SpawnLandmark:
            {
                for (int i = 0; i < count; i++)
                {
                    // uniform mix of prefabs chosen
                    /* TODO: instead of preventing prefabs from spawning in a box or cicle,
                     make an outer box where they can spawn, larger than the bounding one,
                     and limit spawning only there for the effect of objects spawning close together
                    */
                    var choice = Random.Range(0, rule.prefabs.Count);
                    var prefab = rule.prefabs[choice];
            
                    SpawnPrefab(rule, prefab, bounds, depth);
                }

                break;
            }

            case SpawnAction.SpawnGroundZone:
            {
                // ...

                break;
            }

            default:
            {
                Debug.LogError($"Action {rule.action} is invalid");
                return;
            }
        }
    }

    private GameObject SpawnPrefab(SpawnRule rule, GameObject prefab, IBounds bounds, int depth)
    {
        var sampling = rule.pointSamplingMethod;
        // var spawnPoint = (Vector3)SimulateRandomPoint(sampling, bounds);
        var spawnPoint = Vector2.zero; // TODO: CHANGE THIS
        var container = stageGenerator.GetPrefabContainer();

        var obj = Instantiate(prefab, spawnPoint,  Quaternion.identity, container.transform);
        
        if (obj.TryGetComponent<ObjectBounds>(out var objectBounds))
        {
            var boundsType = objectBounds.GetBounds();
            boundsType.AssignNewCenter(spawnPoint);
            
            _spawnedObjectBounds.Add(new SpawnedBounds(boundsType, depth));
        }
        
        return obj;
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

            Debug.Log($"EXISTING {existing.GetCenter()} DEPTH {spawned.depth} NEW {shape.GetCenter()} DEPTH {depth}");
            Debug.Log($"EXISTING CONTAINS SHAPE CENTER {existing.Contains(shape.GetCenter())}");
            
            if (spawnedContainsNew || newContainsSpawned)
            {
                Debug.Log($"{shape.GetCenter()} overlaps with {existing.GetCenter()} at depth {depth} (box depth {spawned.depth})\n" +
                          $"new inside spawned: {spawnedContainsNew} spawned inside new: {newContainsSpawned}");
                return true;
            }
        }

        return false;
    }

    private int[] UniqueIndices(int minInclusive, int maxExclusive, int count)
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
            int j = Random.Range(i, size);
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
        _spawnedAnchorBounds.Clear();
        _spawnedObjectBounds.Clear();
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
            ClearObjectsAndBounds();
            _gizmosBounds = RunParser(spawnRuleset.spawnRules, skipAction: true);
            _currentHash = hash;
            Debug.Log("recomputed gizmos");
        }

        if (_gizmosBounds == null || _gizmosBounds.Count == 0) return;
        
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
