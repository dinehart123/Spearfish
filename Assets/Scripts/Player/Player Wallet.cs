using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's money. Selling fish at the boat adds to it; shops and upgrades can Spend it later.
/// Added to the player automatically by the FishBag.
/// </summary>
public class PlayerWallet : MonoBehaviour
{
    [Tooltip("Money at the start of the game")]
    public int startingMoney = 0;

    [Tooltip("For testing: in the Unity editor, press F8 to get $1000")]
    public bool debugMoneyKey = true;

    public int Money { get; private set; }
    /// <summary>New amount after every change.</summary>
    public event Action<int> Changed;

    void Awake() { Money = startingMoney; }

    void Update()
    {
#if UNITY_EDITOR
        if (debugMoneyKey && Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame) Add(1000);
#endif
    }

    public void Add(int amount)
    {
        if (amount <= 0) return;
        Money += amount;
        Changed?.Invoke(Money);
    }

    /// <summary>Takes the money if there is enough. Returns false (and takes nothing) otherwise.</summary>
    public bool Spend(int amount)
    {
        if (amount < 0 || amount > Money) return false;
        Money -= amount;
        Changed?.Invoke(Money);
        return true;
    }
}
