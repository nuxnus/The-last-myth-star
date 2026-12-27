using UnityEngine;

[CreateAssetMenu(fileName = "PlayerData", menuName = "The Last Myth Star/Player Data")]
public class PlayerDataSO : ScriptableObject
{
    [Header("Auto-Attack Stats")]
    [Min(1f)]
    [Tooltip("Base damage per auto-attack arrow (GDD default: 15).")]
    public float baseAttackDamage = 15f;

    [Min(0.1f)]
    [Tooltip("Attacks per second (GDD default: 1.2).")]
    public float baseAttackSpeed = 1.2f;

    [Range(0f, 1f)]
    [Tooltip("Critical hit chance from 0 to 1 (GDD default: 0.05 = 5%).")]
    public float baseCritChance = 0.05f;

    [Min(1f)]
    [Tooltip("Critical damage multiplier (GDD default: 1.5 = 150%).")]
    public float baseCritMultiplier = 1.5f;

    [Min(1)]
    [Tooltip("Base arrows fired per auto-attack (GDD default: 1).")]
    public int baseArrowsPerShot = 1;

    [Header("Wall Stats")]
    [Min(1f)]
    [Tooltip("Initial maximum HP of the city wall (GDD default: 500).")]
    public float baseWallMaxHP = 500f;

    [Range(0f, 0.9f)]
    [Tooltip("Damage reduction ratio from 0 to 0.9 (GDD default: 0).")]
    public float baseWallArmor = 0f;

    [Header("Projectile")]
    public GameObject arrowPrefab;
}
