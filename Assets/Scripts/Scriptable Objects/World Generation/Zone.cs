using Alchemy.Inspector;
using UnityEngine;

[System.Serializable]
public class Zone
{
    public Zone(Palette palette, NoiseSettings noiseSettings, BoundingBox boundingBox)
    {
        this.palette = palette;
        this.boundingBox = boundingBox;
        this.noiseSettings = noiseSettings;
    }
    
    public Palette palette;
        
    [HideInInspector]
    public int paletteIndex;

    [Header("Rectangle (world coordinates")] [HideInPlayMode]
    public BoundingBox boundingBox;
    
    [Header("Blend")]
    public NoiseSettings noiseSettings;
}