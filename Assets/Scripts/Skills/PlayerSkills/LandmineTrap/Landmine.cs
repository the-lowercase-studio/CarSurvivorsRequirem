using System.Collections.Generic;
using Assets.ScriptableObjects.Skills.PlayerSkills.LandmineSkill;
using Assets.Scripts.Audio;
using Assets.Scripts.Extensions;
using Assets.Scripts.Initializers;
using Assets.Scripts.LayerMasks;
using Assets.Scripts.Skills.Constants;
using Assets.Scripts.StatusEffects;
using Assets.Scripts.VFX;
using UnityEngine;

namespace Assets.Scripts.Skills.PlayerSkills.LandmineTrap
{
    public class Landmine : MonoBehaviour, IInitializableWithScriptableConfig<LandmineSkillUpgradeableConfigSO>
    {
        [SerializeField] private LandmineSkillUpgradeableConfigSO _config;
        [SerializeField] private GameObject _landmineVisual;
        [SerializeField] private VFXPlayer _deathVfxPlayer;

        private readonly HashSet<IDamageable> _damagedOwners = new();
        private IAudioClipPlayer _audioClipPlayer;
        private bool _isInitialized;

        private void Awake()
        {
            _audioClipPlayer = GetComponentInChildren<IAudioClipPlayer>();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_landmineVisual.activeSelf || !EntityLayers.Enemies.ContainsLayer(other.gameObject.layer))
            {
                return;
            }

            Explode();

            if (_audioClipPlayer != null)
            {
                _audioClipPlayer.Play("Explosion");
            }
        }

        private void OnDrawGizmos()
        {
            if (_config is not null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(transform.position, _config.ExplosionRadius.Value);
            }
        }

        private void OnEnable()
        {
            if (_deathVfxPlayer != null)
            {
                _deathVfxPlayer.OnVFXFinished += OnDeathVfxFinished;
            }

            _landmineVisual.SetActive(true);
        }

        private void OnDisable()
        {
            if (_deathVfxPlayer != null)
            {
                _deathVfxPlayer.OnVFXFinished -= OnDeathVfxFinished;
            }
        }

        private void OnDeathVfxFinished(object sender, System.EventArgs e)
        {
            DestroySelf();
        }

        private void Explode()
        {
            Collider[] colliders = Physics.OverlapSphere(transform.position, _config.ExplosionRadius.Value, EntityLayers.Enemies, QueryTriggerInteraction.Collide);

            if (colliders.Length == 0)
            {
                return;
            }

            float timeToArriveAtLocation = _config.KnockbackRange.Value * SkillConstants.TIME_TO_ARRIVE_AT_LOCATION_MULTIPLIER;
            try
            {
                foreach (Collider collider in colliders)
                {
                    if (EntityManipulationHelper.TryGetDamageable(collider, out IDamageable damageable) &&
                        _damagedOwners.Add(damageable))
                    {
                        EntityManipulationHelper.Damage(damageable, _config.Damage.Value, collider.bounds.center);
                    }

                    ApplyExplosionKnockbackOnKnockableEntity(collider, timeToArriveAtLocation);
                }
            }
            finally
            {
                _damagedOwners.Clear();
            }

            _landmineVisual.SetActive(false);

            if (_deathVfxPlayer != null)
            {
                _deathVfxPlayer.Play(new VFXPlayConfig(scale: _config.ExplosionRadius.Value));
            }
            else
            {
                DestroySelf();
            }
        }

        private void DestroySelf()
        {
            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }

        private void ApplyExplosionKnockbackOnKnockableEntity(Collider collider, float timeToArriveAtLocation)
        {
            Vector3 dir = (collider.transform.position - transform.position).normalized;
            EntityManipulationHelper.Knockback(collider, dir, _config.KnockbackRange.Value, timeToArriveAtLocation);
        }

        public void Initialize(LandmineSkillUpgradeableConfigSO config)
        {
            _config = config;

            transform.localScale = new Vector3(_config.Size.Value, transform.localScale.y, _config.Size.Value);

            gameObject.SetActive(true);

            _isInitialized = true;
        }

        public bool IsInitialized()
        {
            return _isInitialized;
        }
    }
}

