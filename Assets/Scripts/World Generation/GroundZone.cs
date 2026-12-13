using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
public class GroundZones : MonoBehaviour
{
    private static readonly int ZoneTex = Shader.PropertyToID("_ZoneTex");
    private static readonly int ZoneMaskTex = Shader.PropertyToID("_ZoneMaskTex");
    private static readonly int ZoneRect = Shader.PropertyToID("_ZoneRect");
    private static readonly int ZoneMaskWorld = Shader.PropertyToID("_MaskWorld");
    private static readonly int ZoneStyle = Shader.PropertyToID("_ZoneStyle");
    private static readonly int ZoneCount = Shader.PropertyToID("_ZoneCount");

    private static readonly int PaletteCount = Shader.PropertyToID("_PaletteCount");
    private static readonly int PaletteInfo = Shader.PropertyToID("_PaletteInfo");
   
    private static readonly int Size = Shader.PropertyToID("_Size");
    private static readonly int Out = Shader.PropertyToID("_Out");


    [Header("Texture quality")]
    [SerializeField] private int textureSize = 512;
    [SerializeField] private float texelsPerUnit = 4;

    [Header("Shader")] 
    [SerializeField] private ComputeShader bakeShader;
    [SerializeField] private bool recomputeWhilePlaying;
    
    [Header("Zone Data")]
    [SerializeField] private List<Zone> zones = new();

    private List<Zone> _filteredZones;    
    private List<Palette> _filteredPalettes;
    
    private const int MaxZones = 256;
    private const int MaxPalettes = 16;
    
    private Texture2DArray _textures;
    private int _signature;

    private byte[][] _maskBytes;
    private RenderTexture _maskRT;
    private int _maskSignature;
    private int _bytesWidth, _bytesHeight;
    private Vector2 _bytesWorldMin;
    private bool _dirty;
    private bool _syncReadback;

    private int _width, _height;
    private Vector2 _worldMin, _worldSize;

    public event Action OnGroundZonesUpdated;

    private void OnEnable()
    {
        Apply(true);
    }

    private void OnValidate()
    {
        Apply(false);
    }

    private void Update()
    {
        if (recomputeWhilePlaying || !Application.isPlaying)
            Apply(false);
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(ZoneCount, 0);
    }

    private void OnDestroy()
    {
        Kill();
    }

    private void Kill()
    {
        KillMask();
        KillTexture();
    }

    private void KillMask()
    {
        if (_maskRT == null) return;
        if (Application.isPlaying) Destroy(_maskRT);
        else DestroyImmediate(_maskRT);

        _maskRT = null;
    }

    private void KillTexture()
    {
        if (_textures == null) return;
        
        if (Application.isPlaying) Destroy(_textures); 
        else DestroyImmediate(_textures);
        
        _textures = null;
    }
    
    private void Apply(bool forceRebuild)
    {
        if (zones.Count == 0)
        {
            Shader.SetGlobalFloat(ZoneCount, 0);
            return;
        }
        
        int sig = 17;
        int maskSig = 17;

        _filteredZones = zones.FindAll(z => z != null&& z.noiseSettings);
        _filteredPalettes = _filteredZones.Select(z => z.palette)
                                          .Where(p => p && p.matR && p.matG && p.matB)
                                          .Distinct()
                                          .ToList();

        // handle exit cases
        if (_filteredPalettes.Count == 0 || zones.Count == 0)
        {
            Shader.SetGlobalFloat(ZoneCount, 0);
            return;
        }

        // out of bounds cases
        if (_filteredZones.Count > MaxZones)
        {
            _filteredZones = _filteredZones.GetRange(0, MaxZones);
        }

        if (_filteredPalettes.Count > MaxPalettes)
        {
            _filteredPalettes = _filteredPalettes.GetRange(0, MaxPalettes);
        }
        
        // set palette indexes
        for (int i = 0; i < _filteredZones.Count; i++)
        {
            var zone = _filteredZones[i];
            zone.paletteIndex = _filteredPalettes.IndexOf(zone.palette);
        }
        
        // recompute the signature and decide on updating the texture
        foreach (var zone in _filteredZones)
        {
            var palette = _filteredPalettes[zone.paletteIndex];
            var noise = zone.noiseSettings;
            
            sig = sig * 31 + palette.matR.GetInstanceID() * 7 + palette.matG.GetInstanceID() * 13 +  palette.matB.GetInstanceID();
            maskSig = HashCode.Combine(maskSig, zone.paletteIndex, zone.boundingBox.min, zone.boundingBox.max, noise.noiseStrength,
                noise.noiseScale, noise.softness);
        }
        maskSig = HashCode.Combine(maskSig, texelsPerUnit, _filteredPalettes.Count);
        
        if (forceRebuild || _textures == null || sig != _signature)
        {
            RebuildTexture(_filteredPalettes);
            _signature = sig;
        }

        if (!_textures) return;

        // rectangles and styles are cheap, so they're uploaded every time
        var style = new Vector4[_filteredZones.Count];
        for (int i = 0; i < _filteredZones.Count; i++)
        {
            var zone = _filteredZones[i];

            var noise = zone.noiseSettings;
            style[i] = new Vector4(noise.noiseStrength, noise.noiseScale, zone.paletteIndex, noise.softness);
        }

        if (forceRebuild || _maskRT == null || maskSig != _maskSignature)
        {
            BakeNoise(style);
            _maskSignature = maskSig;
        }
        
        var info = new Vector4[MaxPalettes];
        for (int i = 0; i < _filteredPalettes.Count; i++)
        {
            info[i] = new Vector4(_filteredPalettes[i].textureScale, 0, 0, 0);
        }

        Shader.SetGlobalTexture(ZoneTex, _textures);
        
        Shader.SetGlobalFloat(ZoneCount, _filteredZones.Count);
        Shader.SetGlobalFloat(PaletteCount, _filteredPalettes.Count);
        
        // Shader.SetGlobalVectorArray(ZoneStyle, style);
        Shader.SetGlobalVectorArray(PaletteInfo, info);
    }

    private void BakeNoise(Vector4[] styles)
    {
        int zoneCount = _filteredZones.Count;
        int paletteCount = _filteredPalettes.Count;
        
        Vector2 low = new(float.MaxValue, float.MaxValue);
        Vector2 high = new(float.MinValue, float.MinValue);
        float margin = 0;

        for (int i = 0; i < zoneCount; i++)
        {
            low = Vector2.Min(low, _filteredZones[i].boundingBox.min);
            high = Vector2.Max(high, _filteredZones[i].boundingBox.max);
            margin = Mathf.Max(margin, 1.0f * styles[i].x + styles[i].w + 2f);
        }

        // snap the baked area to a fixed world lattice so editing settings never shifts the texel grid
        const float snap = 8f;
        Vector2 lo = low - Vector2.one * margin;
        Vector2 hi = high + Vector2.one * margin;

        _worldMin = new Vector2(Mathf.Floor(lo.x / snap), Mathf.Floor(lo.y / snap)) * snap;
        Vector2 worldMax = new Vector2(Mathf.Ceil(hi.x / snap), Mathf.Ceil(hi.y / snap)) * snap;
        _worldSize = worldMax - _worldMin;

        int texels = Mathf.Max(1, Mathf.RoundToInt(texelsPerUnit));
        _width = Mathf.RoundToInt(_worldSize.x * texels);
        _height = Mathf.RoundToInt(_worldSize.y * texels);

        if (_maskRT != null)
        {
            _maskRT.Release();
            if (Application.isPlaying) Destroy(_maskRT);
            else DestroyImmediate(_maskRT);
        }

        _maskRT = new RenderTexture(_width, _height, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear)
        {
            dimension = TextureDimension.Tex2DArray,
            volumeDepth = paletteCount,
            enableRandomWrite = true,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        _maskRT.Create();

        var rects = new Vector4[MaxZones];
        for (int i = 0; i < zoneCount; i++)
        {
            var box = _filteredZones[i].boundingBox;
            
            rects[i] = new Vector4(box.min.x, box.min.y, box.max.x, box.max.y);
        }

        int kernel = bakeShader.FindKernel("Bake");
        bakeShader.SetVectorArray(ZoneRect, rects);
        bakeShader.SetVectorArray(ZoneStyle, styles);
        
        bakeShader.SetInt(ZoneCount, zoneCount);
        bakeShader.SetInt(PaletteCount, paletteCount);
        
        bakeShader.SetVector(ZoneMaskWorld, new Vector4(_worldMin.x, _worldMin.y, _worldSize.x, _worldSize.y));
        bakeShader.SetInts(Size, _width, _height);
        
        bakeShader.SetTexture(kernel, Out, _maskRT);
        // Debug.Log($"zones {zoneCount}, style0 {styles[0]}, rect0 {_filteredZones[0].min}-{_filteredZones[0].max}, area {_worldMin} {_worldSize}, size {_width}x{_height}");
        bakeShader.Dispatch(kernel, Mathf.CeilToInt(_width / 8f), Mathf.CeilToInt(_height / 8f), 1);
        
        int w = _width, h  = _height;
        var rt = _maskRT;
        var min = _worldMin;

        void Store(AsyncGPUReadbackRequest req)
        {
            if (req.hasError || rt != _maskRT) return;

            var bytes = new byte[paletteCount][];
            for (int p = 0; p < paletteCount; p++)
            {
                bytes[p] = req.GetData<byte>(p).ToArray();
            }

            _maskBytes = bytes;
            _bytesWidth = w;
            _bytesHeight = h;
            _bytesWorldMin = min;
            
            OnGroundZonesUpdated?.Invoke();
        }

        if (_syncReadback)
        {
            var req = AsyncGPUReadback.Request(_maskRT, 0);
            req.WaitForCompletion();
            Store(req);
        }
        else
        {
            AsyncGPUReadback.Request(_maskRT, 0, Store);
        }
        
        Shader.SetGlobalTexture(ZoneMaskTex, _maskRT);
        Shader.SetGlobalVector(ZoneMaskWorld, new Vector4(_worldMin.x, _worldMin.y, _worldSize.x, _worldSize.y));
    }

    public void EnsureBaked()
    {
        if (!_dirty) return;

        _dirty = false;
        _syncReadback = true;
        Apply(true);
        _syncReadback = false;
    }

    private void RebuildTexture(List<Palette> paletteList)
    {
        Kill();

        _textures = new Texture2DArray(textureSize, textureSize, paletteList.Count * 3,
            TextureFormat.RGBA32, false, false);   // last false = sRGB
        _textures.hideFlags = HideFlags.HideAndDontSave;
        _textures.wrapMode = TextureWrapMode.Repeat;
        _textures.filterMode = FilterMode.Bilinear;

        var rt = RenderTexture.GetTemporary(textureSize, textureSize, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var readback = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false, false);
        var prev = RenderTexture.active;

        for (int i = 0; i < paletteList.Count; i++)
        {
            var palette = paletteList[i];
            
            UploadTexture(palette.matR, i * 3 + 0, rt, readback);
            UploadTexture(palette.matG, i * 3 + 1, rt, readback);
            UploadTexture(palette.matB, i * 3 + 2, rt, readback);
        }

        _textures.Apply(false);

        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        
        if (Application.isPlaying) Destroy(readback);
        else DestroyImmediate(readback);
    }

    private void UploadTexture(Texture2D src, int slice, RenderTexture rt, Texture2D readback)
    {
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;
        readback.ReadPixels(new Rect(0, 0, textureSize, textureSize), 0, 0);
        readback.Apply(false);
        _textures.SetPixels32(readback.GetPixels32(), slice);
    }
    
    private void OnDrawGizmosSelected()
    {
        foreach (var zone in zones)
        {
            if (zone == null) continue;
            var box = zone.boundingBox;

            var center = box.GetCenter();
            var size = box.GetSize();
            
            // Gizmos.color = new Color(0.208f, 0.647f, 0.941f, 1f);

            Gizmos.color = zone.palette.hasCollision ? Color.cyan : Color.rebeccaPurple;
            
            Gizmos.DrawWireCube(center, size);
            // Gizmos.color = new Color(0.427f, 0.663f, 0.82f, 0.4f);
            //
            // if (!zone.noiseSettings) continue;
            // Gizmos.DrawWireCube(center, size - Vector2.one * 2f * zone.noiseSettings.softness);   // where the fade ends
        }
    }

    private Vector2Int WorldToTexel(Vector2 world)
    {
        var texels = Mathf.Max(1, Mathf.RoundToInt(texelsPerUnit));
        
        int x = Mathf.FloorToInt((world.x - _bytesWorldMin.x) * texels);
        int y = Mathf.FloorToInt((world.y - _bytesWorldMin.y) * texels);

        return new Vector2Int(x, y);
    }

    private Vector2 TexelToWorld(int x, int y)
    {
        var texels = Mathf.Max(1, Mathf.RoundToInt(texelsPerUnit));

        return _bytesWorldMin + new Vector2(x + 0.5f, y + 0.5f) / texels;
    }
    
    public Palette SamplePalette(Vector2 world, float threshold = 0.5f)
    {
        if (_maskBytes == null || _filteredPalettes == null) return null;
        
        var t = WorldToTexel(world);
        if (t.x < 0 || t.y < 0 || t.x >= _bytesWidth || t.y >= _bytesHeight) return null;

        for (int i = _filteredPalettes.Count - 1; i >= 0; i--)
        {
            var value = _maskBytes[i][t.y * _bytesWidth + t.x] / 255f;

            if (value >= threshold) return _filteredPalettes[i];
        }

        return null;
    }

    public bool SampleMask(Vector2 world, float threshold = 0.5f)
    {
        var palette = SamplePalette(world, threshold);

        return palette && palette.hasCollision;
    }
    public void AddZone(Zone zone)
    {
        zones.Add(zone);
        _dirty = true;
    }

    public void ClearZones()
    {
        zones.Clear();
        _maskBytes = null;
        _dirty = true;
    }
}