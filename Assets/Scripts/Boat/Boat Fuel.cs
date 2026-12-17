using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gas for the boat, bought at the marketplace (Boat Resources). The boat ping burns it while the boat drives, and an
/// expedited sale burns it to ship your fish faster (they spoil less, so they sell for more). The better the boat, the bigger the bonus.
/// An expedited sale ends the day: a new day starts at 8:00 (see Wake Hour).
/// Added to the player automatically by the FishBag. Prices, bonuses and gas costs can be changed in the Inspector.
/// </summary>
public class BoatFuel : MonoBehaviour
{
    [Serializable]
    public class Express
    {
        [Tooltip("Name of the boat model prefab")] public string prefab;
        [Tooltip("0.4 = the fish sell for 40% more")] public float bonus;
        [Tooltip("Gas one expedited sale uses")] public float gas;
    }

    [Header("Gas")]
    public float capacity = 100f;
    [Tooltip("Gas you start with")] public float startGas = 0f;
    public float pricePerUnit = 5f;
    [Tooltip("Gas you get each time you press Buy")] public float buyUnits = 25f;

    [Header("Expedited sale (Motor Boat and up)")]
    public List<Express> express = new List<Express>
    {
        new Express { prefab = "Wood_BoatV2", bonus = 0.10f, gas = 8f },
        new Express { prefab = "Fisher_Boat", bonus = 0.20f, gas = 14f },
        new Express { prefab = "Scout_Boat", bonus = 0.30f, gas = 18f },
        new Express { prefab = "Speed_Boat", bonus = 0.40f, gas = 22f },
    };
    [Tooltip("Hour of the day (clock time) a new day starts at after an expedited sale")] public float wakeHour = 8f;
    [Tooltip("Turn on to end the day with every sale, not only expedited ones")] public bool normalSellEndsDay = false;

    public float Gas { get; private set; }
    public int Day { get; private set; } = 1;
    public float Capacity01 => Gas / Mathf.Max(1f, capacity);
    public event Action Changed;

    BoatManager boat;
    FishBag bag;
    PlayerStats stats;

    void Awake() { Gas = Mathf.Clamp(startGas, 0f, capacity); bag = GetComponent<FishBag>(); }

    BoatManager Boat { get { if (boat == null) boat = FindAnyObjectByType<BoatManager>(); return boat; } }

    /// <summary>The expedited sale of the boat you have now (null = this boat can't do it).</summary>
    public Express Current
    {
        get
        {
            var b = Boat;
            if (b == null || b.Current == null || b.Current.prefab == null) return null;
            foreach (var e in express) if (e != null && e.prefab == b.Current.prefab.name) return e;
            return null;
        }
    }

    public int BuyPrice => Mathf.RoundToInt(Mathf.Min(buyUnits, capacity - Gas) * pricePerUnit);

    public bool Buy(PlayerWallet wallet)
    {
        float units = Mathf.Min(buyUnits, capacity - Gas);
        if (units <= 0.01f) { Say("The tank is full."); return false; }
        int cost = Mathf.RoundToInt(units * pricePerUnit);
        if (wallet == null || !wallet.Spend(cost)) { Say("Not enough money for gas ($" + cost + ")."); return false; }
        Gas += units;
        Changed?.Invoke();
        Say("Bought " + Mathf.RoundToInt(units) + " gas.");
        return true;
    }

    /// <summary>Burns gas. Returns false once the tank is empty.</summary>
    public bool Use(float units)
    {
        Gas = Mathf.Max(0f, Gas - units);
        Changed?.Invoke();
        return Gas > 0.0001f;
    }

    /// <summary>Spends the gas of an expedited sale. False if there is not enough.</summary>
    public bool TrySpend(float units)
    {
        if (Gas + 0.0001f < units) return false;
        Gas = Mathf.Max(0f, Gas - units);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Ends the day: it is morning again, you are rested.</summary>
    public void StartNewDay()
    {
        Day++;
        if (DayNightCycle.Instance != null) DayNightCycle.Instance.timeOfDay = wakeHour;
        if (stats == null) stats = GetComponent<PlayerStats>();
        if (stats != null) stats.Rest();
        Changed?.Invoke();
        Say("Day " + Day + " begins.");
    }

    void Say(string text) { if (bag != null) bag.Say(text); }
}
