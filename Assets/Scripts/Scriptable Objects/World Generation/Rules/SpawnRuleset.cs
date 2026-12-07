using System.Collections.Generic;
using System.Linq;
using Alchemy.Inspector;
using UnityEngine;

[CreateAssetMenu(fileName = "Spawn Rule", menuName = "Scriptable Objects/Rules/Spawn Ruleset")]
public class SpawnRuleset : ScriptableObject
{
    public List<SpawnRule> spawnRules;
    
    [Button]
    public void SortByPriority()
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Sort Spawn Rules");
#endif

        var sorted = spawnRules
            .Select((rule, index) => (rule, index))
            .OrderByDescending(x => x.rule.priority)
            .ThenBy(x => x.index)
            .Select(x => x.rule)
            .ToList();

        spawnRules.Clear();
        spawnRules.AddRange(sorted);

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);

        // rebuild next editor tick, not in the middle of the button callback
        UnityEditor.EditorApplication.delayCall += () =>
            UnityEditor.ActiveEditorTracker.sharedTracker.ForceRebuild();
#endif
    }
}
