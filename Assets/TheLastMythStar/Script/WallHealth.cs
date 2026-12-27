using System;
using UnityEngine;

public class WallHealth : MonoBehaviour
{
    [Header("Configuration")]
    [SerializeField] private PlayerDataSO playerData;

    private float maxHP;
    private float currentHP;
    private float wallArmor;

    public event Action<float, float> OnHealthChanged;
    public event Action<float> OnDamaged;
    public event Action<float> OnHealed;
    public event Action OnWallDestroyed;

    public float MaxHP => maxHP;
    public float CurrentHP => currentHP;
    public float WallArmor => wallArmor;
    public float HealthNormalized => maxHP > 0f ? currentHP / maxHP : 0f;
    public bool IsDestroyed => currentHP <= 0f;

    private void Awake()
    {
        if (playerData == null)
        {
            Debug.LogError("[WallHealth] PlayerDataSO belum di-assign di Inspector!", this);
            return;
        }

        ResetHealth();
    }

    public void Initialize(PlayerDataSO data)
    {
        playerData = data;
        ResetHealth();
    }

    public void ResetHealth()
    {
        if (playerData == null) return;

        maxHP = Mathf.Max(1f, playerData.baseWallMaxHP);
        currentHP = maxHP;
        wallArmor = Mathf.Clamp(playerData.baseWallArmor, 0f, 0.9f);

        OnHealthChanged?.Invoke(currentHP, maxHP);
    }

    public void TakeDamage(float rawDamage)
    {
        if (IsDestroyed || rawDamage <= 0f) return;

        float finalDamage = rawDamage * (1f - wallArmor);
        currentHP = Mathf.Max(0f, currentHP - finalDamage);

        OnDamaged?.Invoke(finalDamage);
        OnHealthChanged?.Invoke(currentHP, maxHP);

        if (currentHP <= 0f)
        {
            OnWallDestroyed?.Invoke();
        }
    }

    public void Heal(float amount)
    {
        if (IsDestroyed || amount <= 0f) return;

        float previousHP = currentHP;
        currentHP = Mathf.Min(maxHP, currentHP + amount);
        float actualHealed = currentHP - previousHP;

        if (actualHealed > 0f)
        {
            OnHealed?.Invoke(actualHealed);
            OnHealthChanged?.Invoke(currentHP, maxHP);
        }
    }

    /// <summary>
    /// Menyembuhkan tembok berdasarkan persentase Max HP (misal 0.40f untuk Field Repair 40%).
    /// </summary>
    public void HealByPercent(float percentOfMaxHP)
    {
        if (percentOfMaxHP <= 0f) return;
        Heal(maxHP * percentOfMaxHP);
    }

    /// <summary>
    /// Menambah Max HP berdasarkan persentase (misal 0.15f untuk Fortified Masonry +15% Max HP).
    /// </summary>
    public void IncreaseMaxHPByPercent(float percent)
    {
        if (IsDestroyed || percent <= 0f) return;

        maxHP += maxHP * percent;
        OnHealthChanged?.Invoke(currentHP, maxHP);
    }

    #region Greybox Debug Tools

    [ContextMenu("Debug/Log Wall Health")]
    private void DebugLogHealth()
    {
        Debug.Log($"[WallHealth] HP: {currentHP:F1} / {maxHP:F1} ({HealthNormalized * 100f:F0}%) | Armor: {wallArmor * 100f:F0}%", this);
    }

    [ContextMenu("Debug/Take 50 Damage")]
    private void DebugTakeDamage()
    {
        TakeDamage(50f);
        DebugLogHealth();
    }

    [ContextMenu("Debug/Apply Fortified Masonry (+15% MaxHP, Heal 25%)")]
    private void DebugApplyFortifiedMasonry()
    {
        IncreaseMaxHPByPercent(0.15f);
        HealByPercent(0.25f);
        DebugLogHealth();
    }

    [ContextMenu("Debug/Apply Field Repair (Heal 40%)")]
    private void DebugApplyFieldRepair()
    {
        HealByPercent(0.40f);
        DebugLogHealth();
    }

    #endregion
}
