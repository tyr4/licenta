using System;
using System.Collections.Generic;
using UnityEngine;

public class PointSampler
{
    private float _minSeparation;
    private float _mean, _variance;
    private PositionSampling _method;

    private List<SpawnedBounds> _existingBounds;
    private List<SpawnedBounds> _spawnedBounds = new(); 
    
    public RNG rng;

    public PointSampler(RNG rng, List<SpawnedBounds> existingBounds = null, PositionSampling method = PositionSampling.Uniform, float mean = 0.5f,
        float variance = 0.05f, float minSeparation = 0)
    {
        this.rng = rng;
        _existingBounds = existingBounds;
        _method = method;
        _minSeparation = minSeparation;
        _mean = mean;
        _variance = variance;
    }

    public static PointSampler ForRule(SpawnRule rule, RNG rng, List<SpawnedBounds> existingBounds = null)
    {
        return new PointSampler(rng, existingBounds, rule.pointSamplingMethod, rule.mean, rule.variance, 
            rule.SamplingPoisson? rule.minimumSeparation : 0f);
    }
    
    public bool TrySimulateInsideBounds(IBounds bounds, out Vector2 pos, int depth = 0, Func<Vector2, bool> accept = null)
    {
        int maxTries = 100;
        pos = Vector2.zero;

        for (int tries = 0; tries < maxTries; tries++)
        {
            pos = SimulatePointInsideBox(bounds);

            if (accept != null && !accept(pos)) continue;
            if (ShouldSkipPoint(pos, bounds, depth)) continue;

            return true;
        }
        
        Debug.LogError($"Reached maximum tries for context {bounds.GetCenter()}, spawning inside bounds");
        return false;
    }

    private bool ShouldSkipPoint(Vector2 pos, IBounds bounds, int depth)
    {
        // not inside the specified bounds
        if (!bounds.Contains(pos)) return true;
        
        // poisson sampling min dist requirement
        if (!MinPoissonDistanceCriteria(pos)) return true;
        
        return false;
    }

    private bool MinPoissonDistanceCriteria(Vector2 pos)
    {
        if (_minSeparation <= 0 || _existingBounds == null) return true;
        
        var minSquared = _minSeparation * _minSeparation;
        foreach (var existing in _existingBounds)
        {
            var dist = (pos - existing.bounds.GetCenter()).sqrMagnitude;
            if (dist <= minSquared)
            {
                // Debug.Log($"min dist {pos} {dist} {minSquared}");
                return false;
            }
        }

        return true;
    }

    private Vector2 GetPositionByDistribution(PositionSampling method)
    {
        switch (method)
        {
            case PositionSampling.None:
            case PositionSampling.PoissonDisk:
            case PositionSampling.Uniform:
                return rng.NextXYFloat();
            
            case PositionSampling.Normal:
                return rng.NextXYNormal(_mean, _variance);
            
            default:
                throw new ArgumentOutOfRangeException(nameof(method), method, null);
        }
    }

    private Vector2 SimulatePointInsideBox(IBounds bounds)
    {
        var pos = GetPositionByDistribution(_method);
        var box = bounds.EncaseInRectangle();
        
        pos = box.min + pos * (box.max - box.min);
        return pos;
    }
}
