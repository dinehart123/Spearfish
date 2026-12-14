using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The fish you have caught on this dive (a simple stand-in until the real inventory / boat storage exists).
/// A fish put in the bag is hidden and counted by species. Listen to Added to hook up UI, weight, selling...
/// </summary>
public class FishBag : MonoBehaviour
{
    [Tooltip("Write each catch to the Console.")]
    public bool logCatches = true;

    readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    readonly List<Fish> fish = new List<Fish>();

    public int Count => fish.Count;
    public IReadOnlyDictionary<string, int> CountsBySpecies => counts;
    public IReadOnlyList<Fish> Caught => fish;
    public event Action<Fish> Added;

    public void Add(Fish f)
    {
        if (f == null || fish.Contains(f)) return;
        fish.Add(f);
        string sp = string.IsNullOrEmpty(f.speciesName) ? f.name : f.speciesName;
        counts[sp] = counts.TryGetValue(sp, out int n) ? n + 1 : 1;
        if (f.IsGrabbed) f.Release();
        f.gameObject.SetActive(false);
        Added?.Invoke(f);
        if (logCatches) Debug.Log("Caught a " + sp + " (" + counts[sp] + " " + sp + ", " + fish.Count + " fish in the bag).", this);
    }
}
