using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

public class RNG
{
    private Random _rng;
    
    public RNG(int seed)
    {
        _rng = new Random(seed);
    }

    public static RNG Derive(int masterSeed, string stream)
    {
        var seed = HashCode(masterSeed, stream);
        return new RNG(seed);
    }
    
    private static int HashCode(int seed, string s)
    {
        unchecked
        {
            int h = (int)2166136261 ^ seed;
            foreach (char c in s) h = (h ^ c) * 16777619;
            return h;
        }
    }

    public int NextInt()
    {
        return _rng.Next();
    }

    public float NextFloat()
    {
        return (float)_rng.NextDouble();
    }

    public Vector2 NextXYInt()
    {
        return new Vector2(NextInt(), NextInt());
    }

    public Vector2 NextXYFloat()
    {
        return new Vector2(NextFloat(), NextFloat());
    }

    public Vector2 NextXYNormal(float mean, float variance)
    {
        float u1 = 1 - NextFloat();
        float u2 = NextFloat();

        float stdDev = Mathf.Sqrt(variance);
        float radius = Mathf.Sqrt(-2f * Mathf.Log(u1));
        float angle = 2f * Mathf.PI * u2;
        
        float z1 = mean + stdDev * radius * Mathf.Cos(angle);
        float z2 = mean + stdDev * radius * Mathf.Sin(angle);
        
        return new Vector2(z1, z2);
    }
    
    public int Range(int minInclusive, int maxExclusive)
    {
        return _rng.Next(minInclusive, maxExclusive);
    }

    public float Range(float min, float max)
    {
        return min + NextFloat() * (max - min);
    }


}
