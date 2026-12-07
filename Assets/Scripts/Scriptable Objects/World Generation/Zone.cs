using Alchemy.Inspector;
using UnityEngine;

[System.Serializable]
public class Zone
{
    public Palette palette;
        
    [HideInInspector]
    public int paletteIndex;

    [Header("Rectangle (world coordinates")]
    [HideInPlayMode]
    public Vector2 min, max;
    
    [Header("Blend")]
    public NoiseSettings noiseSettings;
}