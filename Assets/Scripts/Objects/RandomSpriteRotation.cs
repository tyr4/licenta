using System;
using System.Linq;
using UnityEngine;
using Alchemy.Inspector;


public class RandomSpriteRotation : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Texture2D spritesheet;
    [SerializeField] private Sprite[] slices;

    public float Rotation { get; private set; }
    
#if UNITY_EDITOR
    public void AssignSpritesheet(Texture2D tex)
    {
        spritesheet = tex;
    }
    
    [Button]
    private void LoadSlices()
    {
        if (spritesheet == null)
        {
            Debug.LogError("Spritesheet is missing");
            return;
        }
        
        string path = UnityEditor.AssetDatabase.GetAssetPath(spritesheet);
        slices = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(s => int.Parse(s.name.Substring("frame_".Length)))
                .ToArray();

        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif

    public void InitState(RNG rng)
    {
        if (slices.Length == 0)
        {
            Debug.LogError("Spritesheet slices length is 0");
            return;
        }
        
        int len = slices.Length;
        int slice = rng.Range(0, len);
        
        Rotation = 360f / len;
        spriteRenderer.sprite = slices[slice];
    }
}