using System;
using UnityEngine;

/// <summary>Magnet (pulls coins), Shield (absorbs one hit) and x2 coin multiplier.</summary>
public class RunnerPowerUps : MonoBehaviour
{
    public PlayerRunner runner;
    public float magnetDuration = 10f;
    public float multiplierDuration = 12f;

    public float MagnetTime { get; private set; }
    public float MultiplierTime { get; private set; }
    public int CoinMultiplier => MultiplierTime > 0f ? 2 : 1;

    public event Action<PickupKind> OnActivated;

    void OnEnable()  => Pickup.Collected += HandlePickup;
    void OnDisable() => Pickup.Collected -= HandlePickup;

    void Update()
    {
        if (runner == null || !runner.IsRunning) { Pickup.MagnetActive = false; return; }
        MagnetTime = Mathf.Max(0f, MagnetTime - Time.deltaTime);
        MultiplierTime = Mathf.Max(0f, MultiplierTime - Time.deltaTime);
        Pickup.MagnetActive = MagnetTime > 0f;
    }

    void HandlePickup(PickupKind kind, Vector3 _) => Activate(kind);

    public void Activate(PickupKind kind)
    {
        switch (kind)
        {
            case PickupKind.Magnet:     MagnetTime = magnetDuration; break;
            case PickupKind.Multiplier: MultiplierTime = multiplierDuration; break;
            case PickupKind.Shield:     if (runner != null) runner.HasShield = true; break;
            default: return;
        }
        OnActivated?.Invoke(kind);
    }

    public void ResetAll()
    {
        MagnetTime = 0f;
        MultiplierTime = 0f;
        Pickup.MagnetActive = false;
        if (runner != null) runner.HasShield = false;
    }
}
