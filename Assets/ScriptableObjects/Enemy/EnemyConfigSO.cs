using UnityEngine;

[CreateAssetMenu(fileName = "EnemyStatsSO", menuName = "Scriptable Objects/EnemyStatsSO")]
public class EnemyConfigSO : ScriptableObject
{
    public float MaxHealth;

    public float MovementSpeed;
    public float RotationSpeed;
    public float Acceleration;

    public float Damage;

    public byte DangerLevel;

    public float ExpForKill;

    public bool IsMovingByCrawling;

    [Tooltip("Enables the tier shiny shader effect via MaterialPropertyBlock on enemies using this configuration.")]
    [SerializeField] private bool _isShiny;

    [SerializeField, Tooltip("Use the configured HDR colors instead of the material's shine and rim colors.")]
    private bool _overrideShineColors;

    [SerializeField, ColorUsage(false, true), Tooltip("HDR color of the tier shine glint.")]
    private Color _shineColor = Color.white;

    [SerializeField, ColorUsage(false, true), Tooltip("HDR color of the tier rim light.")]
    private Color _rimColor = Color.white;

    public bool IsShiny => _isShiny;
    public bool OverrideShineColors => _overrideShineColors;
    public Color ShineColor => _shineColor;
    public Color RimColor => _rimColor;
}
