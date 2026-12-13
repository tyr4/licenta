using System;
using System.Collections.Generic;
using Alchemy.Inspector;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;

[Serializable]
public class SpawnRule
{
    private string _stableId;
    public string StableId => _stableId;
    
    public string ruleDescription;
    public int priority;
    
    [TabGroup("Tab", "Anchors")]
    public bool useAnchors;
    
    // anchors
    [TabGroup("Tab", "Anchors")]
    [Indent] [ShowIf(nameof(UseAnchors))] public bool forceAnchorsSpawn;
    
    [TabGroup("Tab", "Anchors")]
    [ValidateInput(nameof(LandmarkMoreThanOneAnchor), "Landmarks can be placed at only one Anchor")]
    [ShowIf(nameof(UseAnchors))] public AnchorFilter anchorFilter;
    
    [TabGroup("Tab", "Anchors")]
    [Indent] [ShowIf(nameof(FilterNAnchors))] public int anchorAmount;
    
    [TabGroup("Tab", "Anchors")]
    [ShowIf(nameof(UseAnchors))] public List<Anchor> anchors;
    
    // actions
    [TabGroup("Tab", "Actions")]
    // [HorizontalLine(0.812f, 0.153f, 0.153f)]
    public SpawnAction action;
    
    [TabGroup("Tab", "Actions")]
    [Indent] [ShowIf(nameof(ActionNonGroundZone))] public bool forceActionSpawn;
    
    [TabGroup("Tab", "Actions")]
    [Indent] [ShowIf(nameof(ActionNonGroundZone))] public List<TileType> allowedTiles;
   
    [TabGroup("Tab", "Actions")]
    [Indent] [ShowIf(nameof(ActionNonGroundZone))] public List<Palette> allowedPalettes;
    
    [TabGroup("Tab", "Actions")]
    [Indent] [PreviewField(128)] [ShowIf(nameof(ActionNonGroundZone))] public List<GameObject> prefabs;
    
    [TabGroup("Tab", "Actions")]
    [ValidateInput(nameof(LandmarkPoissonSampling))]
    [Indent] [ShowIf(nameof(AnyAction))] public PositionSampling pointSamplingMethod;
    
    [TabGroup("Tab", "Actions")]
    [Indent(2)] [ShowIf(nameof(AnySamplingAndNonLandmark))] [MinMaxSlider(1, 10000)] public Vector2Int spawnCount;
    
    // poisson disk parameters
    [TabGroup("Tab", "Actions")]
    [Indent(2)] [ShowIf(nameof(SamplingPoisson))] public int minimumSeparation;
    
    // normal distribution parameters
    [TabGroup("Tab", "Actions")]
    [Indent(2)] [ShowIf(nameof(SamplingNormal))] public float mean;
    
    [TabGroup("Tab", "Actions")]
    [Indent(2)] [ShowIf(nameof(SamplingNormal))] public float variance;

    // ground zone action & parameters
    // chooses a random amount of zones to spawn, zoneCount times
    [TabGroup("Tab", "Actions")]
    [Indent] [ShowIf(nameof(ActionGroundZone))] [MinMaxSlider(1, 100)] public Vector2Int zoneWidth;

    [TabGroup("Tab", "Actions")]
    [Indent] [ShowIf(nameof(ActionGroundZone))] [MinMaxSlider(1, 100)] public Vector2Int zoneHeight;
    
    [TabGroup("Tab", "Actions")]
    [Indent] [ShowIf(nameof(ActionGroundZone))] public List<ZoneSettings> possibleZoneChoices;
    
    // [HorizontalLine(0.812f, 0.153f, 0.153f)]
    [TabGroup("Tab", "Combo Rules")]
    public bool useComboRule;
    
    [TabGroup("Tab", "Combo Rules")]
    [Indent(2)] [ShowIf(nameof(UseComboRule))] [SerializeReference] public List<SpawnRule> comboRules;
    
    [Serializable]
    public class ZoneSettings
    {
        public Palette palette;
        public NoiseSettings noiseSettings;
    }
    
    public bool UseAnchors => useAnchors;
    public bool FilterNAnchors => useAnchors && anchorFilter == AnchorFilter.PickNAnchors;
    
    public bool ActionPrefab => action == SpawnAction.SpawnPrefab;
    public bool ActionGroundZone => action == SpawnAction.SpawnGroundZone;
    public bool ActionNonLandmark => action != SpawnAction.SpawnLandmark && action != SpawnAction.None;
    public bool ActionLandmark => action == SpawnAction.SpawnLandmark;
    public bool ActionNonGroundZone => action != SpawnAction.None && !ActionGroundZone;
    
    public bool AnyAction => action != SpawnAction.None;
    public bool AnySampling => pointSamplingMethod != PositionSampling.None;

    public bool SamplingPoisson => ActionNonLandmark && pointSamplingMethod == PositionSampling.PoissonDisk;
    // public bool SamplingUniform => ActionPrefab && samplingMethod == PositionSampling.Uniform;
    public bool SamplingNormal => pointSamplingMethod == PositionSampling.Normal;
    public bool AnySamplingAndNonLandmark => ActionNonLandmark && AnySampling;
    
    public bool UseComboRule => useComboRule;

    public bool LandmarkPoissonSampling(PositionSampling pos)
    {
        return !(pos == PositionSampling.PoissonDisk && ActionLandmark);
    }

    public bool LandmarkMoreThanOneAnchor(AnchorFilter filter)
    {
        return !(filter != AnchorFilter.PickOneAnchor && ActionLandmark);
    }

    public bool EmptyAction()
    {
        return action == SpawnAction.None;
    }

    public bool EmptySampling()
    {
        return pointSamplingMethod == PositionSampling.None;
    }
    
#if UNITY_EDITOR
    public bool EnsureId(HashSet<string> used)
    {
        if (!string.IsNullOrEmpty(_stableId) && used.Add(_stableId)) return false;

        do
        {
            _stableId = Guid.NewGuid().ToString("N");
        } while (!used.Add(_stableId));

        return true;
    }
#endif
}
