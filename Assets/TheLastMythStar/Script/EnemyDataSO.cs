using UnityEngine;

public enum EnemyType
{
    Grunt,
    Swarm,
    Shielded,
    Ranged,
    Elite,
    Boss
}

[CreateAssetMenu(fileName = "EnemyData", menuName = "The Last Myth Star/Enemy Data")]
public class EnemyDataSO : ScriptableObject
{
    [Header("Identity")]
    public string enemyName = "Infantry (Grunt)";
    public EnemyType enemyType = EnemyType.Grunt;

    [Header("Base Combat Stats (Wave 1)")]
    [Min(1f)]
    [Tooltip("Base HP before wave scaling (Grunt: 45, Swarm: 25, Shielded: 160, Ranged: 60).")]
    public float baseMaxHP = 45f;

    [Range(0f, 0.9f)]
    [Tooltip("Damage reduction ratio 0..0.9 (Grunt: 0, Shielded: 0.35, Ranged: 0.10).")]
    public float armor = 0f;

    [Min(0.1f)]
    [Tooltip("Movement speed in units/sec (Grunt: 1.1, Swarm: 2.1, Shielded: 0.65, Ranged: 1.0).")]
    public float moveSpeed = 1.1f;

    [Min(1f)]
    [Tooltip("Base damage dealt to the wall per attack (Grunt: 12, Swarm: 8, Shielded: 28, Ranged: 15).")]
    public float baseAttackDamage = 12f;

    [Min(0.1f)]
    [Tooltip("Seconds between attacks against the wall (Grunt: 1.5, Swarm: 1.0, Shielded: 2.0, Ranged: 2.2).")]
    public float attackInterval = 1.5f;

    [Header("Positioning")]
    [Min(0.1f)]
    [Tooltip("Stopping distance from wall Y position (Melee: ~0.6, Ranged: 5.0).")]
    public float attackRange = 0.6f;

    public bool isRanged = false;

    [Header("Audio SFX (Optional)")]
    [Tooltip("Suara langkah / gerakan unik tipe musuh ini saat berjalan menuju tembok.")]
    public AudioClip walkSfx;

    [Min(0.1f)]
    [Tooltip("Jeda (detik) antar suara langkah musuh saat berjalan (sesuai kecepatan tiap tipe).")]
    public float walkSfxInterval = 0.55f;

    [Tooltip("Suara serangan musuh saat menghantam tembok atau menembak.")]
    public AudioClip attackSfx;

    [Tooltip("Opsional: suara saat musuh mati.")]
    public AudioClip deathSfx;

    /// <summary>
    /// Mengembalikan interval langkah yang aman (fallback otomatis berdasarkan tipe musuh bila bernilai 0).
    /// </summary>
    public float EffectiveWalkSfxInterval
    {
        get
        {
            if (walkSfxInterval > 0.05f) return walkSfxInterval;

            switch (enemyType)
            {
                case EnemyType.Swarm: return 0.30f;
                case EnemyType.Shielded: return 0.72f;
                case EnemyType.Elite: return 0.75f;
                case EnemyType.Boss: return 0.90f;
                default: return 0.52f;
            }
        }
    }
}
